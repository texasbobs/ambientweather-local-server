using System.Collections.Immutable;
using Common.Contracts;
using Common.Validation;

namespace Core.Weather;

public interface IWeatherReader
{
	ImmutableArray<StationId> Stations { get; }
	StationView? Read(StationId station);
}

internal interface IWeatherIngestor
{
	WeatherObservation Prepare(IAmbientWeatherMetrics dto, string? rawDate = null);
	IngestResult Ingest(WeatherObservation packet);
}

public enum Disposition { Published, Unchanged, Empty, Unassigned, CapacityExceeded }
public sealed record IngestResult(Disposition Disposition, CommittedChangeSet? Commit = null,
	int Advanced = 0, int Duplicate = 0, int Older = 0, int Conflicted = 0, int Untimed = 0);

public sealed record CommittedChangeSet(StationId Station, Source Source, long Version, PacketStamp Stamp,
	ImmutableArray<FieldChange> Changes, bool ContactChanged, Strike? EventChange);

public sealed record Strike(StrikeTime Time, PacketStamp FirstReport, StrikeDistance? Distance,
	PacketStamp? DistanceReport, bool DistanceConflict = false)
{
	internal static Strike? Merge(Strike? previous, WeatherObservation packet)
	{
		var time = packet.Reports.OfType<Report<StrikeTime>>().SingleOrDefault()?.Input.Value;
		if (time is null || time.Value.Utc < previous?.Time.Utc) return previous;
		var distance = packet.Reports.OfType<Report<StrikeDistance>>().SingleOrDefault()?.Input.Value;
		if (previous == null || time.Value.Utc > previous.Time.Utc)
			return new(time.Value, packet.Stamp, distance, distance.HasValue ? packet.Stamp : null);
		if (distance == null || previous.DistanceConflict || distance == previous.Distance) return previous;
		return previous.Distance == null
			? previous with { Distance = distance, DistanceReport = packet.Stamp }
			: previous with { DistanceConflict = true };
	}
}

internal sealed record StreamSnapshot(PacketStamp Contact, PacketStamp? LastObservation,
	ImmutableHashSet<FieldKey> Presence, FieldGroups Values, Strike? LastStrike);

internal sealed record StationSnapshot(Target Target, long Version, StreamSnapshot? Local, StreamSnapshot? Cloud);
internal sealed record Entry(StationSnapshot Snapshot, CommittedChangeSet Commit);

internal sealed class WeatherStore : IWeatherReader, IWeatherIngestor, IStationFeedSource
{
	private readonly Lock _gate = new();
	private readonly WeatherPolicy _policy;
	private readonly TimeProvider _clock;
	private ImmutableDictionary<StationId, Entry> _entries = ImmutableDictionary<StationId, Entry>.Empty;
	private ImmutableDictionary<Identity, Target> _automatic = ImmutableDictionary<Identity, Target>.Empty;
	private long _sequence;
	private long _lastTicks = long.MinValue;
	private long _invalidThrough;
	private StationFeed? _feed;

	public void Attach(StationFeed feed)
	{
		lock (_gate)
		{
			if (_feed != null || _entries.ContainsKey(feed.Station)) throw new InvalidOperationException();
			_feed = feed;
		}
	}

	internal void ReportLoss(Source source, string? mac = null)
	{
		if (_feed is not { } feed || feed.Source != source) return;
		if (!string.IsNullOrWhiteSpace(mac) && _policy.Configured(new(source, WeatherPolicy.Normalize(mac))) is { } known
			&& known.Station != feed.Station) return;
		feed.Invalidate();
		feed.Signal();
	}

	private Instant Now() => new(_clock.GetUtcNow(), SampleTicks(), _clock.TimestampFrequency, _invalidThrough);

	public Cursor Capture(bool dequeue)
	{
		if (!_gate.TryEnter(50)) throw new TimeoutException();
		try
		{
			// Compare against the authoritative head, even if the handoff failed
			// before recording the last version and no further packet arrives.
			var feed = _feed!;
			var head = _entries.GetValueOrDefault(feed.Station)?.Snapshot.Version ?? 0;
			return feed.Capture(Now(), head, dequeue);
		}
		finally { _gate.Exit(); }
	}

	public StationView Project(Entry entry, Instant now) =>
		new(entry, now.Utc, new(now.Ticks, now.Frequency, now.InvalidThrough), _policy);

	internal bool WatchesCloud => _feed?.Source == Source.Cloud;
	internal bool MatchesCloud(string? mac) => _feed != null && _policy.Configured(new(Source.Cloud, WeatherPolicy.Normalize(mac)))?.Station == _feed.Station;

	// Called only under the gate. Once the monotonic clock goes backwards,
	// samples from the previous clock epoch must not become fresh again.
	private long SampleTicks()
	{
		var ticks = _clock.GetTimestamp();
		if (ticks < _lastTicks) { _invalidThrough = _sequence; _feed?.Invalidate(); }
		_lastTicks = ticks;
		return ticks;
	}

	internal WeatherStore(WeatherOptions options, TimeProvider clock, ushort pollSeconds = 60)
	{
		_policy = new(options, pollSeconds);
		_clock = clock;
	}

	public WeatherObservation Prepare(IAmbientWeatherMetrics dto, string? rawDate = null)
	{
		DateTimeOffset utc;
		long ticks, sequence;
		lock (_gate)
		{
			utc = _clock.GetUtcNow();
			ticks = SampleTicks();
			sequence = checked(++_sequence);
		}
		return WeatherObservation.Prepare(dto, rawDate, utc, ticks, sequence);
	}

	public ImmutableArray<StationId> Stations
	{
		get { lock (_gate) return _policy.Reserved.IsEmpty ? [.. _entries.Keys] : _policy.Reserved; }
	}

	public StationView? Read(StationId station)
	{
		Entry entry;
		DateTimeOffset utc;
		long ticks, invalidThrough;
		lock (_gate)
		{
			if (!_entries.TryGetValue(station, out entry!)) return null;
			utc = _clock.GetUtcNow();
			ticks = SampleTicks();
			invalidThrough = _invalidThrough;
		}
		return new(entry, utc, new(ticks, _clock.TimestampFrequency, invalidThrough), _policy);
	}

	public IngestResult Ingest(WeatherObservation packet)
	{
		if (packet.Reports.IsEmpty) return new(Disposition.Empty);
		if (packet.Identity is not { } identity) return new(Disposition.Unassigned);
		if (identity.Source != packet.Source || packet.Reports.Length > Fields.For(packet.Source).Length)
			throw new InvalidOperationException("Invalid weather packet.");
		var configured = _policy.Configured(identity);
		IngestResult result;
		if (configured == null && !_policy.Reserved.IsEmpty) return new(Disposition.Unassigned);
		lock (_gate)
		{
			var identities = _automatic;
			if (configured is not { } target && !identities.TryGetValue(identity, out target))
			{
				if (identities.Count >= _policy.Limit) return new(Disposition.CapacityExceeded);
				target = new(new($"station-{identities.Count + 1}"),
					identity.Address == null ? IdentityQuality.Provisional : IdentityQuality.Automatic);
				identities = identities.Add(identity, target);
			}

			var station = _entries.GetValueOrDefault(target.Station)?.Snapshot;
			var local = packet.Source == Source.Local;
			var old = local ? station?.Local : station?.Cloud;
			var contact = old == null || packet.Stamp.ReceiptSequence > old.Contact.ReceiptSequence;
			var values = old?.Values ?? FieldGroups.For(packet.Source);
			FieldGroups.Builder? builder = null;
			var changes = ImmutableArray.CreateBuilder<FieldChange>();
			int advanced = 0, duplicate = 0, older = 0, conflicted = 0, untimed = 0;
			foreach (var report in packet.Reports)
			{
				var (outcome, change) = report.Merge(values.Get(report.Key));
				switch (outcome)
				{
					case Outcome.Advanced: advanced++; break;
					case Outcome.Duplicate: duplicate++; break;
					case Outcome.Older:
						older++;
						if (_feed is { } feed && feed.Station == target.Station && packet.Source == feed.Source && feed.Requires(report.Key))
							feed.Invalidate();
						break;
					case Outcome.Conflicted: conflicted++; break;
					case Outcome.Untimed: untimed++; break;
				}
				if (change == null) continue;
				(builder ??= new(values)).Set(change);
				changes.Add(change);
			}

			if (packet.Presence.Count != packet.Reports.Length)
				throw new InvalidOperationException("Inconsistent weather field set.");
			var strike = Strike.Merge(old?.LastStrike, packet);
			var eventChange = ReferenceEquals(strike, old?.LastStrike) ? null : strike;
			if (!contact && changes.Count == 0 && eventChange == null)
				return new(Disposition.Unchanged, null, advanced, duplicate, older, conflicted, untimed);

			var observation = old?.LastObservation;
			if (packet.Stamp.ObservedUtc is { } time && (observation == null || time > observation.ObservedUtc))
				observation = packet.Stamp;
			var stream = new StreamSnapshot(contact ? packet.Stamp : old!.Contact, observation,
				contact ? packet.Presence : old!.Presence, builder?.Freeze() ?? values, strike);
			var version = checked((station?.Version ?? 0) + 1);
			var next = new StationSnapshot(target, version, local ? stream : station?.Local, local ? station?.Cloud : stream);
			var commit = new CommittedChangeSet(target.Station, packet.Source, version, packet.Stamp,
				changes.ToImmutable(), contact, eventChange);
			result = new IngestResult(Disposition.Published, commit, advanced, duplicate, older, conflicted, untimed);
			// All allocations, including admission, finish before either reference becomes visible.
			var entry = new Entry(next, commit);
			_entries = _entries.SetItem(target.Station, entry);
			_automatic = identities;
			if (_feed?.Station != target.Station) return result;
			try { _feed.Publish(entry, Now()); }
			catch (Exception) { _feed.Invalidate(); }
		}
		_feed.Signal();
		return result;
	}
}
