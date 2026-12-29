using System.Collections.Immutable;
using Common.Contracts;
using Common.Validation;

namespace Core.Weather;

public enum Freshness { Unknown, Fresh, Stale }
public enum Availability { NeverSeen, Reporting, Overdue, Offline, Unknown }
public enum Health { Unknown, LossOfCommunication }

public sealed record FieldView<T>(Attempt<T>? LatestDated, Attempt<T>? LastValid, Attempt<T>? Untimed,
	Freshness Freshness, TimeSpan? Age, T? Current, Availability Availability, Health Health,
	Attempt<T>? BeforeConflict) where T : struct
{
	public Validity State => (Untimed ?? LatestDated)?.State ?? Validity.Missing;
	public PacketStamp? LastSupplied => Untimed is null || LatestDated?.Stamp.ReceiptSequence > Untimed.Stamp.ReceiptSequence
		? LatestDated?.Stamp : Untimed.Stamp;
	public bool TrustedTiming => Current.HasValue && LatestDated?.Stamp.Quality == TimestampState.Valid;
}

internal readonly record struct Evaluation(long Ticks, long Frequency, long InvalidThrough);

public sealed class StationView
{
	internal StationSnapshot Snapshot { get; }
	public StationId Station => Snapshot.Target.Station;
	public IdentityQuality Identity => Snapshot.Target.Quality;
	public long Version => Snapshot.Version;
	public CommittedChangeSet Commit { get; }
	public DateTimeOffset EvaluatedUtc { get; }
	public StreamView? Local { get; }
	public StreamView? Cloud { get; }

	internal StationView(Entry entry, DateTimeOffset utc, Evaluation evaluation, WeatherPolicy policy)
	{
		Snapshot = entry.Snapshot;
		Commit = entry.Commit;
		EvaluatedUtc = utc;
		if (Snapshot.Local != null) Local = new(Snapshot.Local, evaluation, policy.Local);
		if (Snapshot.Cloud != null) Cloud = new(Snapshot.Cloud, evaluation, policy.Cloud);
	}
}

public sealed class StreamView
{
	private readonly StreamSnapshot _stream;
	private readonly Evaluation _evaluation;
	private readonly ImmutableDictionary<Family, TimeSpan> _limits;
	internal StreamView(StreamSnapshot stream, Evaluation evaluation,
		ImmutableDictionary<Family, TimeSpan> limits)
		=> (_stream, _evaluation, _limits) = (stream, evaluation, limits);

	public PacketStamp Contact => _stream.Contact;
	public PacketStamp? LastObservation => _stream.LastObservation;
	public ImmutableHashSet<FieldKey> Presence => _stream.Presence;
	public Strike? LastStrike => _stream.LastStrike;
	public Health DetectorHealth => Health.Unknown;
	public Health BatteryHealth => Health.Unknown;

	private TimeSpan? AgeOf(PacketStamp? stamp, bool includeDelay)
	{
		if (stamp == null || stamp.ReceiptSequence <= _evaluation.InvalidThrough ||
			_evaluation.Frequency <= 0 || _evaluation.Ticks < stamp.ReceivedTicks) return null;
		var initial = includeDelay && stamp.ObservedUtc is { } observed
			? Math.Max(0, (stamp.ReceivedUtc - observed).Ticks) : 0;
		var elapsed = ((Int128)_evaluation.Ticks - stamp.ReceivedTicks) * TimeSpan.TicksPerSecond / _evaluation.Frequency;
		return TimeSpan.FromTicks((long)Int128.Min(long.MaxValue, initial + elapsed));
	}

	public TimeSpan? ContactAge => AgeOf(Contact, false);

	public FieldView<T> Get<T>(FieldKey<T> key) where T : struct
	{
		ArgumentNullException.ThrowIfNull(key);
		var field = (FieldChange<T>?)_stream.Values.Get(key);
		var limit = _limits[key.Family];
		var age = AgeOf(field?.LastValid?.Stamp, true);
		var freshness = age == null ? Freshness.Unknown : age < limit ? Freshness.Fresh : Freshness.Stale;
		var dated = field?.LatestDated;
		var report = field?.Untimed ?? dated;
		var lastSupplied = dated?.Stamp.ReceiptSequence > report?.Stamp.ReceiptSequence ? dated : report;
		var offline = report?.Value is LeakSensorState.LossOfCommunication;
		var availability = AgeOf(lastSupplied?.Stamp, false) switch
		{
			_ when offline => Availability.Offline,
			null => report == null ? Availability.NeverSeen : Availability.Unknown,
			var elapsed => elapsed < limit ? Availability.Reporting : Availability.Overdue
		};
		var usable = freshness == Freshness.Fresh && field?.Untimed == null &&
			dated is { State: Validity.Valid, Reason: Reason.None } && !offline;
		return new(dated, field?.LastValid, field?.Untimed, freshness, age, usable ? dated!.Value : null,
			availability, offline ? Health.LossOfCommunication : Health.Unknown, field?.BeforeConflict);
	}
}
