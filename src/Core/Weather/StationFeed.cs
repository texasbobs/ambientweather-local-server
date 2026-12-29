using Common.Contracts;
using System.Collections.Immutable;

namespace Core.Weather;

internal readonly record struct Instant(DateTimeOffset Utc, long Ticks, long Frequency, long InvalidThrough)
{
	internal TimeSpan Since(long ticks) => TimeSpan.FromTicks(checked((long)
		(((Int128)Ticks - ticks) * TimeSpan.TicksPerSecond / Frequency)));
	internal long After(TimeSpan duration) => checked(Ticks + (long)((Int128)duration.Ticks * Frequency / TimeSpan.TicksPerSecond));
}

internal readonly record struct Publication(Entry Entry, Instant At);
internal readonly record struct Cursor(Instant Now, long Head, long Fault, Publication? Next);

// Reader operations only. A consumer never owns the authoritative head.
internal interface IStationFeedSource
{
	void Attach(StationFeed feed);
	Cursor Capture(bool dequeue);
	StationView Project(Entry entry, Instant now);
}

// Single subscriber. Indices and head share the station publication gate.
// Faults are sticky across empty queues, dropped records and failed input attempts.
internal sealed class StationFeed(StationId station, Source source, ImmutableHashSet<FieldKey> required)
{
	private readonly Publication[] _ring = new Publication[64];
	private int _start, _count;
	private long _fault;
	internal StationId Station => station;
	internal Source Source => source;
	internal SemaphoreSlim Wake { get; } = new(0, 1);
	internal int PeakDepth { get; private set; }
	internal long Overruns { get; private set; }
	internal long Fault => Interlocked.Read(ref _fault);
	internal void Invalidate() => Interlocked.Increment(ref _fault);
	internal bool Requires(FieldKey key) => required.Contains(key);
	internal void Signal()
	{
		try { if (Wake.CurrentCount == 0) Wake.Release(); }
		catch (SemaphoreFullException) { }
	}

	internal void Publish(Entry entry, Instant at)
	{
		if (_count == _ring.Length)
		{
			Invalidate();
			Overruns++;
			_count = 0;
		}
		_ring[(_start + _count++) % _ring.Length] = new(entry, at);
		PeakDepth = Math.Max(PeakDepth, _count);
	}

	internal Cursor Capture(Instant now, long stationHead, bool dequeue)
	{
		Publication? next = null;
		if (dequeue && _count > 0)
		{
			next = _ring[_start];
			_ring[_start] = default;
			_start = (_start + 1) % _ring.Length;
			_count--;
		}
		return new(now, stationHead, Fault, next);
	}
}
