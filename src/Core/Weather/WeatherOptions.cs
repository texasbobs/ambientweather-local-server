using Common.Contracts;
using System.Collections.Immutable;

namespace Core.Weather;

public sealed class WeatherOptions
{
	public int StationLimit { get; set; } = 16;
	public int MetricIdentityLimit { get; set; } = 64;
	public StationBinding[] Stations { get; set; } = [];
	public AgeLimits Local { get; set; } = new();
	public AgeLimits Cloud { get; set; } = new();
}

public sealed class StationBinding
{
	public string Id { get; set; } = "";
	public string? LocalMac { get; set; }
	public string? CloudMac { get; set; }
	public bool SingleSenderLocal { get; set; }
}

public sealed class AgeLimits
{
	public double? Seconds { get; set; }
	public Dictionary<string, double> Families { get; set; } = [];

	internal ImmutableDictionary<Family, TimeSpan> Freeze(double fallback)
	{
		static TimeSpan Age(double seconds)
		{
			if (!double.IsFinite(seconds) || seconds < 1d / TimeSpan.TicksPerSecond ||
				seconds >= TimeSpan.MaxValue.TotalSeconds)
				throw new ArgumentException("Invalid weather age.");
			return TimeSpan.FromSeconds(seconds);
		}

		var standard = Age(Seconds ?? fallback);
		var values = Enum.GetValues<Family>().ToDictionary(f => f, _ => standard);
		var seen = new HashSet<Family>();
		foreach (var (name, seconds) in Families)
		{
			if (!Enum.TryParse<Family>(name, true, out var family) ||
				!family.ToString().Equals(name, StringComparison.OrdinalIgnoreCase) ||
				!Enum.IsDefined(family) || !seen.Add(family))
				throw new ArgumentException("Invalid weather family.");
			values[family] = Age(seconds);
		}
		return values.ToImmutableDictionary();
	}
}

public readonly record struct StationId(string Value);
public enum IdentityQuality { Provisional, Automatic, Administrative }
internal readonly record struct Identity(Source Source, string? Address);
internal readonly record struct Target(StationId Station, IdentityQuality Quality);

internal sealed class WeatherPolicy
{
	private readonly Dictionary<Identity, StationId> _bindings = [];
	internal readonly ImmutableDictionary<Family, TimeSpan> Local, Cloud;
	internal readonly int Limit;
	internal readonly ImmutableArray<StationId> Reserved;

	internal WeatherPolicy(WeatherOptions options, ushort pollSeconds)
	{
		if (options.StationLimit is < 1 or > 64 || options.Stations.Length > options.StationLimit ||
			options.MetricIdentityLimit is < 1 or > 256)
			throw new ArgumentException("Invalid weather capacity.");
		Limit = options.StationLimit;
		Local = options.Local.Freeze(180);
		Cloud = options.Cloud.Freeze(3 * pollSeconds + 60);
		var ids = new HashSet<StationId>();
		foreach (var binding in options.Stations)
		{
			var id = new StationId(binding.Id);
			if (!Allowed(binding.Id) || !ids.Add(id) ||
				(binding.SingleSenderLocal && binding.LocalMac != null) ||
				(!binding.SingleSenderLocal && binding.LocalMac == null && binding.CloudMac == null))
				throw new ArgumentException("Invalid station binding.");
			void Bind(Source source, string? mac)
			{
				if ((mac != null && !Allowed(mac)) || !_bindings.TryAdd(new(source, Normalize(mac)), id))
					throw new ArgumentException("Invalid or overlapping station binding.");
			}
			if (binding.LocalMac != null || binding.SingleSenderLocal) Bind(Source.Local, binding.LocalMac);
			if (binding.CloudMac != null) Bind(Source.Cloud, binding.CloudMac);
		}
		Reserved = [.. ids];
	}

	private static bool Allowed(string? id) => !string.IsNullOrWhiteSpace(id) && id.Length <= 64 && !id.Any(char.IsControl);

	internal static string? Normalize(string? mac)
	{
		if (mac is null) return null;
		if (mac.Length == 12 && mac.All(char.IsAsciiHexDigit)) return mac.ToUpperInvariant();
		if (mac.Length == 17 && mac[2] is ':' or '-' &&
			mac.Select((c, i) => i % 3 == 2 ? c == mac[2] : char.IsAsciiHexDigit(c)).All(ok => ok))
			return mac.Replace(mac[2].ToString(), "").ToUpperInvariant();
		return mac;
	}

	internal static Identity? Resolve(IAmbientWeatherMetrics dto)
	{
		var mac = dto.Mac;
		if (string.IsNullOrWhiteSpace(mac))
			return dto.Source == Source.Local ? new(Source.Local, null) : null;
		if (!Allowed(mac)) return null;
		var address = Normalize(mac)!;
		if (!string.IsNullOrEmpty(dto.PassKey) && (mac.Contains(dto.PassKey, StringComparison.OrdinalIgnoreCase)
			|| address.Contains(dto.PassKey, StringComparison.OrdinalIgnoreCase))) return null;
		return new(dto.Source, address);
	}

	internal Target? Configured(Identity identity) =>
		_bindings.TryGetValue(identity, out var id) ? new(id, IdentityQuality.Administrative) : null;
}
