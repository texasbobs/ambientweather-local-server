using Common.Contracts;
using Core.Weather;
using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json;

namespace Core.Safety;

internal sealed record Timing(int SilenceSeconds, int EvaluationGapSeconds, int DeliverySeconds,
	int ClockToleranceSeconds, int RecoverySeconds, int ClearObservations, int StorageCheckSeconds, int StorageTimeoutSeconds);
internal sealed record StateSettings(string Directory, Guid InstallationId, int Revision);
internal sealed record Rule(bool? Enabled, int MinUnsafeSeconds = 0, int RecoverySeconds = 0, int ClearObservations = 0,
	double? Trip = null, double? Clear = null, int Exceedances = 0, int WindowSeconds = 0, double? ImmediateTrip = null,
	double? DailyIncreaseMm = null);
internal sealed record Requirement(int MaxAgeSeconds);

internal sealed class SafetySettings
{
	public string StationId { get; set; } = "";
	public string Source { get; set; } = "";
	public Timing Timing { get; set; } = null!;
	public StateSettings State { get; set; } = null!;
	public Dictionary<string, Requirement> RequiredSensors { get; set; } = [];
	public Dictionary<string, Rule> Rules { get; set; } = [];
}

internal sealed record Check(string Name, Rule Rule, string[] Inputs);
internal sealed record Policy(StationId Station, Source Source, Timing Timing, StateSettings State,
	ImmutableDictionary<string, FieldKey> Keys, ImmutableDictionary<string, TimeSpan> Ages,
	Check[] Checks, string[] Excluded, int Guard, string Fingerprint)
{
	internal const int MaxSeconds = 31_536_000;
	internal static Policy Create(SafetySettings s, WeatherOptions weather, bool cloudActive, ushort pollSeconds)
	{
		static void Require(bool valid)
		{
			if (!valid) throw new ArgumentException("Invalid safety policy.");
		}
		static bool Duration(int seconds) => seconds is > 0 and <= MaxSeconds;
		static bool Count(int n) => n is >= 2 and <= 4096;
		static bool Threshold(double? value) => value is >= 0 and < double.PositiveInfinity;

		var binding = weather.Stations.Single(b => b.Id == s.StationId);
		var source = s.Source.ToLowerInvariant() switch
		{
			"local" when binding.SingleSenderLocal || binding.LocalMac != null => Source.Local,
			"cloud" when cloudActive && binding.CloudMac != null => Source.Cloud,
			_ => throw new ArgumentException()
		};
		var local = source == Source.Local;
		var t = s.Timing;
		Require(Duration(t.SilenceSeconds) && t.EvaluationGapSeconds >= 2 && Duration(t.EvaluationGapSeconds)
			&& Duration(t.DeliverySeconds) && Duration(t.ClockToleranceSeconds) && Duration(t.RecoverySeconds)
			&& Count(t.ClearObservations) && Duration(t.StorageCheckSeconds) && Duration(t.StorageTimeoutSeconds));
		Require(s.State.InstallationId != Guid.Empty && s.State.Revision > 0 && Path.IsPathFullyQualified(s.State.Directory)
			&& !s.State.Directory.StartsWith("//", StringComparison.Ordinal)
			&& !s.State.Directory.StartsWith(@"\\", StringComparison.Ordinal));

		Dictionary<string, string[]> dependencies = new(StringComparer.OrdinalIgnoreCase)
		{
			["wind"] = ["WindSpeedMph"], ["gust"] = ["WindGustMph"], ["humidity"] = ["Humidity"],
			["dewSpread"] = ["TempF", "Humidity"], ["rain"] = local ? ["HourlyRainIn", "DailyRainIn"] : ["HourlyRainIn"],
			["lightning"] = []
		};
		var rules = s.Rules.ToDictionary(StringComparer.OrdinalIgnoreCase);
		Require(rules.Count == dependencies.Count && rules["lightning"].Enabled == false);
		var catalog = Fields.For(source).ToDictionary(k => k.Name, StringComparer.OrdinalIgnoreCase);
		var keys = ImmutableDictionary.CreateBuilder<string, FieldKey>();
		var ages = ImmutableDictionary.CreateBuilder<string, TimeSpan>();
		var limits = local ? weather.Local.Freeze(180) : weather.Cloud.Freeze(3 * pollSeconds + 60);
		foreach (var (name, requirement) in s.RequiredSensors)
		{
			var key = catalog[name];
			Require(dependencies.Values.Any(fields => fields.Contains(key.Name)) && Duration(requirement.MaxAgeSeconds));
			keys.Add(key.Name, key);
			var age = TimeSpan.FromSeconds(requirement.MaxAgeSeconds);
			ages.Add(key.Name, age < limits[key.Family] ? age : limits[key.Family]);
		}

		List<Check> checks = [];
		List<string> excluded = [];
		int guard = 0;
		foreach (var (name, inputs) in dependencies)
		{
			var rule = rules[name];
			Require(rule.Enabled.HasValue);
			if (rule.Enabled == false) { excluded.Add(name); continue; }
			Require(inputs.All(keys.ContainsKey) && Duration(rule.MinUnsafeSeconds) && Duration(rule.RecoverySeconds)
				&& Count(rule.ClearObservations) && Threshold(rule.Trip) && Threshold(rule.Clear));
			Require(name == "dewSpread" ? rule.Clear > rule.Trip : rule.Clear < rule.Trip);
			if (name == "humidity") Require(rule.Trip <= 100);
			if (name == "dewSpread") Require(rule.Clear <= 105);
			if (name == "gust")
				Require(Count(rule.Exceedances) && Duration(rule.WindowSeconds) &&
					(rule.ImmediateTrip == null || Threshold(rule.ImmediateTrip) && rule.ImmediateTrip > rule.Trip));
			else Require(rule.Exceedances == 0 && rule.WindowSeconds == 0 && rule.ImmediateTrip == null);
			if (name == "rain" && local) Require(Threshold(rule.DailyIncreaseMm) && rule.DailyIncreaseMm > 0);
			else Require(rule.DailyIncreaseMm == null);
			guard = Math.Max(guard, Math.Max(rule.MinUnsafeSeconds, rule.WindowSeconds));
			checks.Add(new(name, rule, inputs));
		}
		Require(checks.Count > 0);
		var identity = JsonSerializer.SerializeToUtf8Bytes(new
		{
			Schema = 1, s.StationId, source, Address = WeatherPolicy.Normalize(local ? binding.LocalMac : binding.CloudMac),
			s.State, t, Checks = checks, Ages = ages.OrderBy(x => x.Key, StringComparer.Ordinal).ToArray()
		});
		return new(new(s.StationId), source, t, s.State, keys.ToImmutable(), ages.ToImmutable(),
			[.. checks], [.. excluded], guard, Convert.ToHexString(SHA256.HashData(identity)));
	}
}
