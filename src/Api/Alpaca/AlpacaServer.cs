using Common;
using Common.Contracts;
using Core.Weather;
using Microsoft.AspNetCore.Cors;
using System.Globalization;

namespace Api.Alpaca;

internal sealed record Registration(string DeviceName, string DeviceType, uint DeviceNumber, Guid UniqueID);
internal sealed record DeviceBinding(Registration Registration, StationId Station, Source Source);

internal sealed class AlpacaServer(DeviceBinding? binding, Discovery? discovery)
{
	private const string DevicePath = "/api/v1/observingconditions/";
	internal string State => discovery?.State ?? "invalidConfiguration";

	internal static AlpacaServer Register(IServiceCollection services, AppConfiguration config, WeatherOptions weather)
	{
		var settings = config.Integrations.Alpaca;
		var device = settings.ObservingConditions;
		if (!device.Enabled) return new(null, null);

		var source = device.Source?.ToLowerInvariant() switch
		{
			"local" => Source.Local,
			"cloud" => Source.Cloud,
			_ => Source.Unknown
		};
		static AlpacaServer Inactive(string reason)
		{
			Console.Error.WriteLine($"ALS warning. Integrations:Alpaca:ObservingConditions is inactive. {reason}");
			return new(null, null);
		}

		var station = weather.Stations.SingleOrDefault(s => s.Id == device.StationId);
		if (station == null || source == Source.Unknown ||
			(source == Source.Local ? !station.SingleSenderLocal && station.LocalMac == null : station.CloudMac == null))
			return Inactive("Set StationId and Source (Local or Cloud) to match a Weather:Stations binding.");
		if (!Guid.TryParseExact(device.UniqueId, "D", out var id) || id == Guid.Empty)
			return Inactive("Set UniqueId to a stable, nonempty GUID with hyphens.");
		if (!uint.TryParse(device.DeviceNumber, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
			return Inactive("Set DeviceNumber to an unsigned 32-bit integer.");
		if (!ushort.TryParse(settings.DiscoveryPort, NumberStyles.None, CultureInfo.InvariantCulture, out var port) || port == 0)
			return Inactive("Set Integrations:Alpaca:DiscoveryPort to 1-65535.");
		if (string.IsNullOrWhiteSpace(device.Name) || device.Name.Length > 64 || device.Name.Any(c => c < ' ' || c > '~'))
			return Inactive("Use 1-64 printable ASCII characters for Name.");

		var upload = config.Api.IngestionPath.TrimEnd('/').ToLowerInvariant();
		if (upload.StartsWith(DevicePath, StringComparison.Ordinal) || upload.StartsWith("/management/", StringComparison.Ordinal) ||
			upload is "/setup" or "/management" or "/api/v1/observingconditions" || upload.StartsWith("/setup/", StringComparison.Ordinal))
			return Inactive("Choose an Api:IngestionPath outside /setup, /management and /api/v1/observingconditions.");

		var discovery = new Discovery(port);
		services.AddHostedService(_ => discovery);
		return new(new(new(device.Name, "ObservingConditions", number, id), new(station.Id), source), discovery);
	}

	internal void Map(WebApplication app)
	{
		if (binding == null || discovery == null) return;
		var device = new ObservingConditions(binding, app.Services.GetRequiredService<IWeatherReader>());
		var protocol = new AlpacaProtocol(binding.Registration, device.Invoke);
		app.Lifetime.ApplicationStarted.Register(() => discovery.StartListening(app.Urls));
		var group = app.MapGroup("").WithMetadata(new DisableCorsAttribute()).ExcludeFromDescription();
		foreach (var path in new[] { "/management/{**path}", "/setup/{**path}", DevicePath + "{**path}" })
			group.Map(path, (Func<HttpContext, Task<IResult>>)protocol.Handle);
	}
}
