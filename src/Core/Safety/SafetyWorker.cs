using Core.Weather;
using Microsoft.Extensions.Hosting;

namespace Core.Safety;

internal sealed class SafetyWorker : BackgroundService
{
	private sealed record Published(Decision Decision, long Version, long Fault, Instant EvaluatedAt, Instant ProgressAt,
		Instant Anchor, long Expiry, long StorageDeadline);
	private readonly Policy _policy;
	private readonly IStationFeedSource _store;
	private readonly StationFeed _feed;
	private volatile Published? _published;
	private volatile string _status = "initializing";
	private volatile bool _stopping;
	private bool _failed;
	private Instant _anchor;
	private Instant? _progress;
	private Entry? _entry;
	private Evaluator? _rules;
	private long _version, _fault, _expiry = long.MaxValue, _storageDeadline, _sequence;
	private Timing Limits => _policy.Timing;

	internal SafetyWorker(Policy policy, IStationFeedSource store)
	{
		_policy = policy;
		_store = store;
		_feed = new(policy.Station, policy.Source, [.. policy.Keys.Values]);
		store.Attach(_feed);
	}

	internal (int PeakDepth, long Overruns) Retention => (_feed.PeakDepth, _feed.Overruns);

	internal void Revoke() => _stopping = true;

	private string? ClockIssue(Instant now, Instant last, Instant anchor)
	{
		if (now.Frequency <= 0 || now.Frequency != last.Frequency || now.Ticks < last.Ticks ||
			now.Utc < last.Utc || now.InvalidThrough != last.InvalidThrough ||
			(now.Utc - anchor.Utc - now.Since(anchor.Ticks)).Duration() >= TimeSpan.FromSeconds(Limits.ClockToleranceSeconds))
			return "clock_fault";
		return null;
	}

	private bool ProgressExpired(Instant now, Instant progress) => now.Frequency != progress.Frequency ||
		now.Ticks < progress.Ticks || now.Since(progress.Ticks) >= TimeSpan.FromSeconds(Limits.EvaluationGapSeconds);

	internal Decision Read()
	{
		try
		{
			if (_stopping) return Decision.Fault("stopping");
			var saved = _published;
			if (saved == null) return Decision.Fault(_status);
			var (now, head, fault, _) = _store.Capture(false);
			if (_stopping) return Decision.Fault("stopping");
			if (!ReferenceEquals(saved, _published)) return Decision.Fault("delivery_pending");
			if (ClockIssue(now, saved.ProgressAt, saved.Anchor) is { } issue)
			{
				_feed.Invalidate();
				return Decision.Fault(issue);
			}
			if (ProgressExpired(now, saved.ProgressAt))
			{
				_feed.Invalidate();
				return Decision.Fault("evaluation_gap");
			}
			if (fault != saved.Fault) return Decision.Fault("delivery_gap");
			if (head != saved.Version)
				return saved.Decision with { IsSafe = false, StationVersion = head, Reasons = [new("delivery_pending")], CalculatedDewPoint = null };
			if (now.Ticks >= saved.StorageDeadline) return Decision.Fault("storage_fault");
			if (now.Ticks >= saved.Expiry) return Decision.Fault("stale");
			return saved.Decision;
		}
		catch
		{
			_feed.Invalidate();
			return Decision.Fault("internal_fault");
		}
	}

	// A synchronous flush may stall this worker. The HTTP barrier expires independently.
	internal TimeSpan Step(Reservation disk)
	{
		if (_failed || _stopping) throw new StateFault(_stopping ? "stopping" : _status);
		try { return Process(disk); }
		catch (Exception error)
		{
			Fail(error);
			throw;
		}
	}

	private void Fail(Exception error)
	{
		_failed = true;
		_status = error switch
		{
			StateFault fault => fault.Code,
			IOException or UnauthorizedAccessException => "storage_fault",
			_ => "internal_fault"
		};
		_published = null;
	}

	private TimeSpan Process(Reservation disk)
	{
		var (now, head, fault, next) = _store.Capture(true);
		var previousProgress = _progress;
		var issue = _rules == null ? "restart_guard" : previousProgress is { } last
			? ClockIssue(now, last, _anchor) : "restart_guard";
		if (issue == null && previousProgress is { } progress && ProgressExpired(now, progress)) issue = "evaluation_gap";
		if (_fault != fault) issue = "delivery_gap";
		if (_rules != null && now.Ticks >= _expiry) issue ??= "stale";
		if (_storageDeadline != 0 && now.Ticks >= _storageDeadline) issue ??= "storage_fault";
		if (next is { } item)
		{
			var commit = item.Entry.Commit;
			if (commit.Station != _policy.Station || item.Entry.Snapshot.Target.Station != _policy.Station ||
				commit.Version != item.Entry.Snapshot.Version || commit.Version <= _version || commit.Version > head ||
				item.Entry.Snapshot.Target.Quality != IdentityQuality.Administrative ||
				commit.Source is not (Common.Contracts.Source.Local or Common.Contracts.Source.Cloud))
				throw new StateFault("delivery_gap");
			if (commit.Version != _version + 1 ||
				now.Since(item.At.Ticks) >= TimeSpan.FromSeconds(Limits.DeliverySeconds) ||
				item.At.Ticks > now.Ticks || item.At.Ticks < commit.Stamp.ReceivedTicks ||
				commit.Source == _policy.Source && now.Since(commit.Stamp.ReceivedTicks) >= TimeSpan.FromSeconds(Limits.DeliverySeconds))
				issue = "delivery_gap";
			if (_rules != null && item.At.Ticks >= _anchor.Ticks)
			{
				var drift = item.At.Utc - _anchor.Utc - item.At.Since(_anchor.Ticks);
				if (drift.Duration() >= TimeSpan.FromSeconds(Limits.ClockToleranceSeconds)) issue = "clock_fault";
			}
			_entry = item.Entry;
			_version = commit.Version;
		}
		else if (_version != head) throw new StateFault("delivery_gap");
		if (issue != null)
		{
			_status = issue;
			_published = null;
			_anchor = now;
			_rules = new(_policy, now, disk.Guard, issue);
		}
		_fault = fault;
		var result = _rules!.Evaluate(_entry == null ? null : _store.Project(_entry, now), now);
		_expiry = result.Expiry;
		bool verify = _storageDeadline == 0 || now.After(TimeSpan.FromSeconds(Limits.StorageTimeoutSeconds)) >= _storageDeadline
			|| result.Decision.IsSafe == true && _published?.Decision.IsSafe != true;
		if (verify || disk.HasChanges(result.Holds))
		{
			// A periodic check may hang without a new station version. Revoke
			// the old decision before touching storage, including on that path.
			_status = "persistence_pending";
			_published = null;
			disk.Update(result.Holds, now.Utc.UtcDateTime, verify);
		}
		var end = _store.Capture(false);
		if (end.Now.Since(now.Ticks) >= TimeSpan.FromSeconds(Limits.StorageTimeoutSeconds))
			throw new StateFault("storage_fault");
		if (verify) _storageDeadline = now.After(TimeSpan.FromSeconds(Limits.StorageCheckSeconds + Limits.StorageTimeoutSeconds));
		if (ClockIssue(end.Now, now, _anchor) != null)
			_feed.Invalidate();
		var progressBaseline = previousProgress ?? now;
		if (ProgressExpired(end.Now, progressBaseline))
		{
			_status = "evaluation_gap";
			_published = null;
			_feed.Invalidate();
			return TimeSpan.Zero;
		}
		if (_stopping || end.Fault != fault || end.Head != _version || _feed.Fault != fault)
			return TimeSpan.Zero;
		_progress = end.Now;
		_published = new(result.Decision with { DecisionSequence = ++_sequence }, _version, fault, now, end.Now,
			_anchor, _expiry, _storageDeadline);
		return TimeSpan.FromSeconds(Math.Clamp((double)(_expiry - end.Now.Ticks) / now.Frequency, 0.001, 1));
	}

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		try
		{
			using var disk = Reservation.Open(_policy);
			while (!stoppingToken.IsCancellationRequested)
			{
				var delay = Step(disk);
				if (delay > TimeSpan.Zero) await _feed.Wake.WaitAsync(delay, stoppingToken);
			}
		}
		catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
		catch (Exception error)
		{
			Fail(error);
		}
		finally
		{
			_published = null;
		}
	}
}
