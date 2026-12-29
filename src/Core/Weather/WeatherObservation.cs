using Common.Contracts;
using Common.Validation;
using System.Collections.Immutable;

namespace Core.Weather;

internal sealed record WeatherObservation(Identity? Identity, Source Source, PacketStamp Stamp,
	ImmutableArray<Report> Reports, ImmutableHashSet<FieldKey> Presence)
{
	internal static WeatherObservation Prepare(IAmbientWeatherMetrics dto, string? rawDate,
		DateTimeOffset received, long ticks, long sequence)
	{
		var timestamp = dto is IObservationTimestampSource cloud
			? cloud.ClassifyObservationTimestamp(received)
			: ObservationValidator.ParseLocalCustomServerTimestamp(rawDate, received);
		var issue = timestamp.State switch
		{
			TimestampState.Missing => TimeIssue.Missing,
			TimestampState.Invalid when (dto.Source == Source.Cloud ? dto.DateUtc.HasValue :
				ObservationValidator.ParseLocalCustomServerTimestamp(rawDate, DateTimeOffset.MaxValue).Value.HasValue)
				=> TimeIssue.ExcessiveFuture,
			TimestampState.Invalid => TimeIssue.UnsupportedOrMalformed,
			_ => TimeIssue.None
		};
		var stamp = new PacketStamp(timestamp.Value, timestamp.State, issue, received, ticks, sequence);
		var reports = ImmutableArray.CreateBuilder<Report>();
		foreach (var key in Fields.For(dto.Source))
			if (key.Read(dto, stamp) is { } report) reports.Add(report);
		return new(WeatherPolicy.Resolve(dto), dto.Source, stamp, reports.ToImmutable(),
			reports.Select(r => r.Key).ToImmutableHashSet());
	}
}

internal enum Outcome { Advanced, Duplicate, Older, Conflicted, Untimed }

public abstract record FieldChange(FieldKey Key);
public sealed record FieldChange<T>(FieldKey<T> Field, Attempt<T>? LatestDated, Attempt<T>? LastValid,
	Attempt<T>? Untimed, Attempt<T>? BeforeConflict = null) : FieldChange(Field) where T : struct;

internal abstract record Report(FieldKey Key)
{
	internal abstract (Outcome, FieldChange?) Merge(FieldChange? previous);
}

internal sealed record Report<T>(FieldKey<T> Field, Attempt<T> Input) : Report(Field) where T : struct
{
	internal override (Outcome, FieldChange?) Merge(FieldChange? previous)
	{
		var state = (FieldChange<T>?)previous ?? new(Field, null, null, null);
		var latest = state.LatestDated;
		var untimed = state.Untimed;
		if (Input.Stamp.ObservedUtc is not { } time)
		{
			if (Input.Stamp.ReceiptSequence <= untimed?.Stamp.ReceiptSequence ||
				latest?.Stamp.Quality == TimestampState.Valid && Input.Stamp.ReceiptSequence <= latest.Stamp.ReceiptSequence)
				return (Outcome.Older, null);
			return (Outcome.Untimed, state with { Untimed = Input });
		}
		if (time < latest?.Stamp.ObservedUtc) return (Outcome.Older, null);
		if (latest != null && time == latest.Stamp.ObservedUtc)
		{
			if (latest.State == Validity.Conflict) return (Outcome.Conflicted, null);
			// Event skew is also receipt-relative. Preserve the first classification.
			var equal = Input.Value is StrikeTime a && latest.Value is StrikeTime b
				? a.Utc == b.Utc : Nullable.Equals(Input.Value, latest.Value);
			if (latest.State == Input.State && latest.Reason == Input.Reason && equal)
				return (Outcome.Duplicate, null);
			return (Outcome.Conflicted, state with
			{
				BeforeConflict = latest,
				LatestDated = new(Validity.Conflict, Reason.Conflict, null, Input.Stamp)
			});
		}
		if (Input.Stamp.ReceiptSequence > untimed?.Stamp.ReceiptSequence &&
			Input.Stamp.Quality == TimestampState.Valid) untimed = null;
		return (Outcome.Advanced, new FieldChange<T>(Field, Input,
			Input.State == Validity.Valid ? Input : state.LastValid, untimed));
	}
}
