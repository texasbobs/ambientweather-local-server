using Common.Contracts;
using Core.Weather;

namespace Core.Safety;

public sealed record Veto(string Code, string? Rule = null, string? Field = null, int? RemainingSeconds = null, string? Cause = null);
public sealed record Decision(bool? IsSafe, Veto[] Reasons, string? StationId = null, string? Source = null,
	DateTime? EvaluatedUtc = null, long? StationVersion = null, long? ProcessedVersion = null, long DecisionSequence = 0,
	string[]? EnabledRules = null, string[]? ExcludedRules = null, OutdoorDewPoint? CalculatedDewPoint = null)
{
	public bool LightningAvailable => false;
	internal static Decision Fault(string code) => new(false, [new(code)]);
}

internal readonly record struct Evidence(double Value, PacketStamp Stamp);
internal sealed record EvaluationResult(Decision Decision, long Expiry, string[] Holds);

// Mutable transition state belongs exclusively to one evaluator. No clock reads or I/O here.
internal sealed class Evaluator(Policy policy, Instant start, int guard, string initial = "restart_guard")
{
	private sealed class Recovery
	{
		private long _since;
		private int _count;
		private readonly Dictionary<string, DateTimeOffset> _last = [];
		internal bool Clear { get; private set; }

		internal void Reset()
		{
			_last.Clear();
			_count = 0;
			Clear = false;
		}

		internal bool Advance(Instant now, long barrier, IEnumerable<string> inputs, Dictionary<string, Evidence> data,
			int seconds, int count)
		{
			if (Clear) return true;
			foreach (var key in inputs)
			{
				var stamp = data[key].Stamp;
				if (stamp.ReceivedTicks <= barrier || stamp.ObservedUtc <= _last.GetValueOrDefault(key) ||
					stamp.ObservedUtc <= now.Utc - now.Since(barrier)) return false;
			}
			foreach (var key in inputs) _last[key] = data[key].Stamp.ObservedUtc!.Value;
			if (_count == 0) _since = now.Ticks;
			if (_count < count) _count++;
			return Clear = _count >= count && now.Since(_since) >= TimeSpan.FromSeconds(seconds);
		}
	}

	private sealed class RuleState
	{
		internal readonly Recovery Recovery = new();
		internal long Until = long.MinValue;
		internal string? Cause;
		internal bool Invalid;
		internal DateTimeOffset Last;
		internal readonly Queue<DateTimeOffset> Gusts = new();
		internal double? Daily;
		internal bool Stable;

		internal void Block(Instant now, Rule rule, string cause)
		{
			Recovery.Reset();
			Until = Math.Max(Until, now.After(TimeSpan.FromSeconds(rule.MinUnsafeSeconds)));
			Cause = cause;
		}
	}

	private readonly Dictionary<string, RuleState> _states = policy.Checks.ToDictionary(x => x.Name, _ => new RuleState());
	private readonly Recovery _global = new();
	private readonly long _guardEnd = start.After(TimeSpan.FromSeconds(guard));
	private long _globalBarrier = start.After(TimeSpan.FromSeconds(guard));
	private long _sequence;

	internal EvaluationResult Evaluate(StationView? view, Instant now)
	{
		var stream = policy.Source == Source.Local ? view?.Local : view?.Cloud;
		var errors = new List<Veto>();
		var data = new Dictionary<string, Evidence>();
		long expiry = long.MaxValue;
		if (now.Ticks < _guardEnd) errors.Add(new(initial, RemainingSeconds: Remaining(_guardEnd)));
		int Remaining(long until) => (int)Math.Ceiling((double)(until - now.Ticks) / now.Frequency);

		void Read<T>(FieldKey<T> key, Func<T, double> value) where T : struct
		{
			var field = stream!.Get(key);
			var limit = policy.Ages[key.Name];
			string? issue = field switch
			{
				{ State: Validity.Missing } => "missing",
				{ State: Validity.Conflict } => "conflict",
				{ Health: Health.LossOfCommunication } => "offline",
				{ Untimed: not null } => "time_untrusted",
				{ State: not Validity.Valid } => "invalid",
				{ Age: null } => "time_untrusted",
				_ when field.Age >= limit || field.Freshness != Freshness.Fresh => "stale",
				_ when !field.TrustedTiming || field.Availability != Availability.Reporting => "time_untrusted",
				_ => null
			};
			if (issue != null) { errors.Add(new(issue, Field: key.Name)); return; }
			var stamp = field.LatestDated!.Stamp;
			var deadline = (now with { Ticks = stamp.ReceivedTicks }).After(limit - (stamp.ReceivedUtc - stamp.ObservedUtc!.Value));
			expiry = Math.Min(expiry, deadline);
			data.Add(key.Name, new(value(field.Current!.Value), stamp));
		}

		var silence = TimeSpan.FromSeconds(policy.Timing.SilenceSeconds);
		if (stream?.ContactAge is not { } contact || contact >= silence)
			errors.Add(new(stream == null ? "initializing" : "source_unavailable"));
		else expiry = (now with { Ticks = stream.Contact.ReceivedTicks }).After(silence);
		if (stream != null)
		{
			foreach (var key in policy.Keys.Values)
			{
				switch (key)
				{
					case FieldKey<Celsius> k: Read(k, v => v.Value); break;
					case FieldKey<Percent> k: Read(k, v => v.Value); break;
					case FieldKey<MetresPerSecond> k: Read(k, v => v.Value); break;
					case FieldKey<Millimetres> k: Read(k, v => v.Value); break;
					case FieldKey<MillimetresPerHour> k: Read(k, v => v.Value); break;
					default: throw new InvalidOperationException();
				}
			}
		}
		var dew = stream == null ? null : OutdoorDewPoint.Calculate(stream);
		var holds = new List<string>();
		foreach (var (name, rule, inputs) in policy.Checks)
		{
			var state = _states[name];
			var missing = !inputs.All(data.ContainsKey);
			if (missing || name == "dewSpread" && dew == null)
			{
				if (!missing) errors.Add(new("pair_mismatch", name));
				if (stream != null && (!state.Invalid || view!.Commit.Source == policy.Source &&
					view.Version != _lastVersion && view.Commit.Changes.Any(c => inputs.Contains(c.Key.Name)))) state.Block(now, rule, missing ? "invalid" : "pair_mismatch");
				state.Invalid = true;
				state.Daily = null;
				state.Stable = false;
			}
			else
			{
				state.Invalid = false;
				var sample = data[inputs[0]];
				var observed = sample.Stamp.ObservedUtc!.Value;
				var x = sample.Value;
				if (name == "dewSpread") x -= dew!.Celsius;
				var low = name == "dewSpread";
				var trip = low ? x <= rule.Trip : x >= rule.Trip;
				var clear = low ? x >= rule.Clear : x <= rule.Clear;
				var distinct = observed > state.Last;
				var cause = name switch
				{
					"dewSpread" => "dew_spread_low", "rain" => "rain_detected", _ => name + "_high"
				};
				if (name == "gust")
				{
					while (state.Gusts.TryPeek(out var first) && observed - first >= TimeSpan.FromSeconds(rule.WindowSeconds))
						state.Gusts.Dequeue();
					if (distinct && trip)
					{
						if (state.Gusts.Count == rule.Exceedances) state.Gusts.Dequeue();
						state.Gusts.Enqueue(observed);
					}
					trip = x >= rule.ImmediateTrip || trip && state.Gusts.Count >= rule.Exceedances;
				}
				if (distinct) state.Last = observed;
				if (trip)
				{
					if (distinct) state.Block(now, rule, cause);
					errors.Add(new(cause, name, inputs[0]));
				}
				if (name == "rain" && inputs.Length == 2)
				{
					var daily = data["DailyRainIn"];
					if (daily.Stamp.ObservedUtc > _lastDaily || state.Daily == null)
					{
						var previous = state.Daily;
						state.Stable = previous == daily.Value;
						if (daily.Value < previous) state.Block(now, rule, "counter_uncertain");
						if (previous == null && daily.Value > 0 || daily.Value - previous >= rule.DailyIncreaseMm)
						{
							state.Block(now, rule, cause);
							errors.Add(new(cause, name, "DailyRainIn"));
						}
						state.Daily = daily.Value;
						_lastDaily = daily.Stamp.ObservedUtc!.Value;
					}
					if (!state.Stable)
					{
						state.Recovery.Reset();
						errors.Add(new("counter_uncertain", name, "DailyRainIn"));
						clear = false;
					}
				}

				if (!clear && !state.Recovery.Clear) state.Recovery.Reset();
				if (clear && !trip && now.Ticks > Math.Max(_guardEnd, state.Until))
					state.Recovery.Advance(now, Math.Max(_guardEnd, state.Until), inputs, data, rule.RecoverySeconds, rule.ClearObservations);
				if (!state.Recovery.Clear && !trip)
					errors.Add(new(clear ? "recovering" : "hysteresis", name));
			}
			if (state.Cause != null && !state.Recovery.Clear) holds.Add(name + "/" + state.Cause);
			if (now.Ticks < state.Until)
				errors.Add(new("minimum_hold", name, RemainingSeconds: Remaining(state.Until), Cause: state.Cause));
		}
		if (data.Count != policy.Keys.Count || stream?.ContactAge is not { } age || age >= silence)
		{
			_global.Reset();
			_globalBarrier = Math.Max(_globalBarrier, now.Ticks);
		}
		else if (now.Ticks <= _globalBarrier || !_global.Advance(now, _globalBarrier, policy.Keys.Keys, data,
			policy.Timing.RecoverySeconds, policy.Timing.ClearObservations)) errors.Add(new("recovering"));

		_lastVersion = view?.Version ?? 0;
		var reasons = errors.Distinct().OrderBy(e => e.Rule, StringComparer.Ordinal).ThenBy(e => e.Field, StringComparer.Ordinal)
			.ThenBy(e => e.Code, StringComparer.Ordinal).ToArray();
		return new(new(reasons.Length == 0, reasons, policy.Station.Value, policy.Source.ToString().ToLowerInvariant(),
			now.Utc.UtcDateTime, view?.Version ?? 0, view?.Version ?? 0, ++_sequence,
			policy.Checks.Select(c => c.Name).ToArray(), policy.Excluded, dew), expiry, [.. holds]);
	}

	private long _lastVersion;
	private DateTimeOffset _lastDaily;
}
