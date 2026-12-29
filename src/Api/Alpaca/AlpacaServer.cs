using Common;
using Common.Contracts;
using Core.Safety;
using Core.Weather;
using Microsoft.AspNetCore.Cors;
using System.Globalization;

namespace Api.Alpaca;

internal sealed record Registration(string DeviceName, string DeviceType, uint DeviceNumber, Guid UniqueID)
{
	internal string Path => $"/api/v1/{DeviceType.ToLowerInvariant()}/";
	internal string Setup => $"/setup/v1/{DeviceType.ToLowerInvariant()}/{DeviceNumber}/setup";
}
internal sealed record DeviceBinding(Registration Registration, StationId Station, Source Source);
internal sealed record Device(Registration Registration, Func<string, string, Arguments, Reply> Invoke);

internal sealed class AlpacaServer
{
	private Discovery? _discovery;
	private DeviceBinding? _weather;
	private Registration? _monitor;
	private Policy? _policy;
	private SafetyWorker? _worker;
	private bool _requested;
	internal string State => _weather == null ? "invalidConfiguration" : _discovery!.State;
	internal string MonitorState => _monitor == null ? "invalidConfiguration" : _discovery!.State;
	internal Decision? ReadSafety() => !_requested ? null : _worker?.Read() ?? Decision.Fault("configuration_invalid");

	internal static AlpacaServer Register(IServiceCollection services, AppConfiguration config, WeatherOptions weather,
		IConfiguration provider, bool cloudActive)
	{
		var settings = config.Integrations.Alpaca;
		var oc = settings.ObservingConditions;
		var sm = settings.SafetyMonitor;
		var server = new AlpacaServer { _requested = sm.Enabled };
		var upload = config.Api.IngestionPath.TrimEnd('/').ToLowerInvariant() + "/";
		var validPort = ushort.TryParse(settings.DiscoveryPort, NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port != 0;
		Registration? RegisterDevice(string type, string name, string number, string? guid)
		{
			if (!validPort || !Guid.TryParseExact(guid, "D", out var id) || id == Guid.Empty ||
				!uint.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ||
				string.IsNullOrWhiteSpace(name) || name.Length > 64 || name.Any(c => c < ' ' || c > '~') ||
				upload.StartsWith("/management/", StringComparison.Ordinal) || upload.StartsWith("/setup/", StringComparison.Ordinal))
				return null;
			var registration = new Registration(name, type, n, id);
			return upload.StartsWith(registration.Path, StringComparison.Ordinal) ? null : registration;
		}

		if (oc.Enabled)
		{
			var station = weather.Stations.SingleOrDefault(s => s.Id == oc.StationId);
			var source = oc.Source?.ToLowerInvariant() switch
			{
				"local" when station != null && (station.SingleSenderLocal || station.LocalMac != null) => Source.Local,
				"cloud" when station?.CloudMac != null => Source.Cloud,
				_ => Source.Unknown
			};
			if (source != Source.Unknown && RegisterDevice("ObservingConditions", oc.Name, oc.DeviceNumber, oc.UniqueId) is { } identity)
				server._weather = new(identity, new(station!.Id), source);
			else Console.Error.WriteLine("ALS warning. Integrations:Alpaca:ObservingConditions is inactive. Check StationId and Source, UniqueId, DeviceNumber, Name, DiscoveryPort and IngestionPath.");
		}

		if (sm.Enabled)
		{
			var identity = RegisterDevice("SafetyMonitor", sm.Name, sm.DeviceNumber, sm.UniqueId);
			if (identity == null || identity.UniqueID == server._weather?.Registration.UniqueID)
				Console.Error.WriteLine("ALS warning. Integrations:Alpaca:SafetyMonitor is inactive. Check identity, DiscoveryPort and IngestionPath.");
			else
			{
				server._monitor = identity;
				try
				{
					var options = new SafetySettings();
					provider.GetSection("Safety").Bind(options, binder => binder.ErrorOnUnknownConfiguration = true);
					server._policy = Policy.Create(options, weather, cloudActive, config.AmbientWeatherSettings.PollingFrequencySeconds);
					services.AddHostedService(sp => server._worker = new SafetyWorker(server._policy, sp.GetRequiredService<WeatherStore>()));
				}
				catch (Exception)
				{
					Console.Error.WriteLine("ALS warning. SafetyMonitor is unsafe. Check Safety policy and station binding.");
				}
			}
		}
		if (server._weather != null || server._monitor != null)
		{
			server._discovery = new(port);
			services.AddHostedService(_ => server._discovery);
		}
		return server;
	}

	internal void Commission(string? previousGuard)
	{
		if (_policy == null || !int.TryParse(previousGuard, NumberStyles.None, CultureInfo.InvariantCulture, out var guard))
			throw new ConfigurationProblem("Commissioning requires valid SafetyMonitor settings and PreviousGuardSeconds.");
		Reservation.Commission(_policy, guard);
		Console.WriteLine("Safety restart reservation created. Verify storage before starting ALS.");
	}

	internal void Map(WebApplication app)
	{
		if (_discovery == null) return;
		List<Device> devices = [];
		if (_weather != null)
			devices.Add(new(_weather.Registration, new ObservingConditions(_weather, app.Services.GetRequiredService<IWeatherReader>()).Invoke));
		if (_monitor != null)
		{
			devices.Add(new(_monitor, new SafetyMonitor(_monitor, () => ReadSafety()!).Invoke));
			app.Lifetime.ApplicationStopping.Register(() => _worker?.Revoke());
		}
		var protocol = new AlpacaProtocol([.. devices]);
		app.Lifetime.ApplicationStarted.Register(() => _discovery.StartListening(app.Urls));
		var group = app.MapGroup("").WithMetadata(new DisableCorsAttribute()).ExcludeFromDescription();
		foreach (var path in devices.Select(d => d.Registration.Path).Append("/management/").Append("/setup/"))
			group.Map(path + "{**path}", (Func<HttpContext, Task<IResult>>)protocol.Handle);
	}
}
