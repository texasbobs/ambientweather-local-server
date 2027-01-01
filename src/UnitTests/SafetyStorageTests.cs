using Core.Safety;
using NUnit.Framework;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace UnitTests;

public sealed partial class SafetyTests
{
	private sealed class FaultIo : StateIo
	{
		internal Action<FileStream, byte[]>? OnWrite;
		internal Action<FileStream>? OnFlush;
		internal Action? OnRead;

		internal override void Write(FileStream file, byte[] bytes)
		{
			OnWrite?.Invoke(file, bytes);
			base.Write(file, bytes);
		}

		internal override void Flush(FileStream file)
		{
			OnFlush?.Invoke(file);
			base.Flush(file);
		}

		internal override void Read(FileStream file, byte[] bytes)
		{
			OnRead?.Invoke();
			base.Read(file, bytes);
		}
	}

	private void Arm(FaultIo io)
	{
		Start(io: io);
		Assert.That(Next().IsSafe, Is.False);
		Assert.That(Next().IsSafe, Is.True);
	}

	[TestCase(1, "tear")]
	[TestCase(2, "tear")]
	[TestCase(1, "flush")]
	[TestCase(2, "flush")]
	public void CommissioningFailureNeverLowersReservation(int target, string fault)
	{
		int writes = 0;
		var io = new FaultIo
		{
			OnWrite = (file, bytes) =>
			{
				if (++writes != target || fault != "tear") return;
				file.Write(bytes.AsSpan(0, 93));
				throw new IOException();
			},
			OnFlush = _ =>
			{
				if (writes == target && fault == "flush") throw new IOException();
			}
		};
		Assert.Throws<IOException>(() => Reservation.Commission(Policy, 17, io));
		Assert.That(writes, Is.EqualTo(target));
		// FileStream disposal can leave two complete slots after a failed
		// second flush. Even that image owes the larger migration guard.
		if (target == 2 && fault == "flush")
		{
			using var disk = Reservation.Open(Policy);
			Assert.That(disk.Guard, Is.EqualTo(17));
		}
		else Assert.Throws<StateFault>(() => Reservation.Open(Policy));
	}

	[TestCase(3, "tear")]
	[TestCase(4, "tear")]
	[TestCase(3, "flush")]
	[TestCase(4, "flush")]
	[TestCase(3, "full")]
	[TestCase(4, "full")]
	[TestCase(3, "readback")]
	[TestCase(4, "readback")]
	[TestCase(3, "denied")]
	public void FailedHazardOrClearanceCommitCannotPublishPermission(int generation, string fault)
	{
		var io = new FaultIo();
		Arm(io);
		if (generation == 4)
		{
			Reason(Next(95), "humidity_high");
			_clock.Advance(3);
			Reason(Next(), "recovering");
		}
		long slot = -1;
		io.OnWrite = (file, bytes) =>
		{
			slot = file.Position / 4096;
			if (fault == "full") throw new IOException("simulated ENOSPC", 28);
			if (fault == "denied") throw new UnauthorizedAccessException();
			if (fault == "tear")
			{
				file.Write(bytes.AsSpan(0, 100));
				throw new IOException();
			}
		};
		io.OnFlush = _ =>
		{
			if (fault == "flush") throw new IOException();
			if (fault == "readback") io.OnRead = () => throw new IOException();
		};
		Assert.Catch(() => Next(generation == 3 ? 95 : 50));
		Assert.That(slot, Is.EqualTo(generation % 2));
		Reason(_worker.Read(), "storage_fault");
		Assert.Throws<StateFault>(() => _worker.Step(_disk!));
		_disk!.Dispose();
		_worker.Dispose();
		if (fault == "tear")
			Assert.Throws<StateFault>(() => Reservation.Open(Policy));
		else
		{
			Start(false);
			Reason(_worker.Read(), "initializing");
			Assert.That(Next().IsSafe, Is.False);
		}
	}

	[TestCase("timeout")]
	[TestCase("newHazard")]
	[TestCase("fault")]
	[TestCase("stop")]
	public async Task ClearanceFlushCannotOvertakeLaterVeto(string race)
	{
		var io = new FaultIo();
		Arm(io);
		Reason(Next(98), "humidity_high");
		_clock.Advance(3);
		Reason(Next(), "recovering");
		using var entered = new ManualResetEventSlim();
		using var release = new ManualResetEventSlim();
		io.OnFlush = _ =>
		{
			entered.Set();
			if (!release.Wait(TimeSpan.FromSeconds(5))) throw new TimeoutException();
		};
		_clock.Advance(1);
		Send();
		var step = Task.Run(() => _worker.Step(_disk!));
		try
		{
			Assert.That(entered.Wait(TimeSpan.FromSeconds(3)), Is.True);
			Reason(_worker.Read(), "persistence_pending");
			switch (race)
			{
				case "timeout": _clock.Advance(2); break;
				case "newHazard": _clock.Advance(1); Send(99); break;
				case "fault": _store.ReportLoss(global::Common.Contracts.Source.Local); break;
				case "stop": _worker.Revoke(); break;
			}
			Assert.That(_worker.Read().IsSafe, Is.False);
		}
		finally { release.Set(); }
		try { await step; }
		catch (StateFault error) when (race == "timeout" && error.Code == "storage_fault") { }
		Assert.That(_worker.Read().IsSafe, Is.False);
		if (race == "timeout") Reason(_worker.Read(), "storage_fault");
		if (race is "newHazard" or "fault")
		{
			_worker.Step(_disk!);
			Reason(_worker.Read(), race == "fault" ? "delivery_gap" : "humidity_high");
			if (race == "newHazard")
				Assert.That(_disk!.OutstandingHolds, Does.Contain("humidity/humidity_high"));
		}
	}

	[Test]
	public void PeriodicCheckRevokesWhileBlockedEvenWithoutNewPackets()
	{
		var io = new FaultIo();
		_settings.Timing = _settings.Timing with { StorageCheckSeconds = 4 };
		Arm(io);
		_clock.Advance(4);
		io.OnRead = () =>
		{
			Reason(_worker.Read(), "persistence_pending");
			throw new IOException();
		};
		Assert.Throws<IOException>(() => _worker.Step(_disk!));
		Reason(_worker.Read(), "storage_fault");
	}

	[TestCase("truncate")]
	[TestCase("sameGeneration")]
	[TestCase("rollback")]
	[TestCase("schema")]
	[TestCase("lost")]
	public void InvalidSlotPairAndMissingVolumeCannotArm(string defect)
	{
		Reservation.Commission(Policy, 0);
		var bytes = File.ReadAllBytes(FileName);
		switch (defect)
		{
			case "truncate": Array.Resize(ref bytes, 4097); break;
			case "lost":
				var moved = _directory.FullName + "-offline";
				Directory.Move(_directory.FullName, moved);
				try { Assert.Throws<StateFault>(() => Reservation.Open(Policy)); }
				finally { Directory.Move(moved, _directory.FullName); }
				return;
			default:
				// Recompute the checksum to exercise semantic validation.
				var slot = bytes.AsSpan(0, 4096);
				var node = JsonNode.Parse(slot.Slice(4, BinaryPrimitives.ReadInt32LittleEndian(slot)))!;
				if (defect == "schema") node["Format"] = 8;
				else node["Generation"] = defect == "sameGeneration" ? 1 : 6;
				var payload = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(node);
				BinaryPrimitives.WriteInt32LittleEndian(slot, payload.Length);
				payload.CopyTo(slot[4..]);
				SHA256.HashData(slot[..^32], slot[^32..]);
				break;
		}
		File.WriteAllBytes(FileName, bytes);
		Assert.Throws<StateFault>(() => Reservation.Open(Policy));
	}

	[Test]
	public void RollbackToIntactPairAndRestartDuringRecoveryGiveNoDowntimeCredit()
	{
		Reservation.Commission(Policy, 0);
		var earlier = File.ReadAllBytes(FileName);
		Start(false);
		Reason(Next(99), "humidity_high");
		_clock.Advance(3);
		Reason(Next(), "recovering");
		_disk!.Dispose();
		_worker.Dispose();
		File.WriteAllBytes(FileName, earlier);
		_clock.Advance(5000);
		Start(false);
		Reason(_worker.Read(), "initializing");
		Assert.That(Next().IsSafe, Is.False);
		Assert.That(Next().IsSafe, Is.True);
	}

	[Test]
	public void ShorterPolicyNeedsExplicitMigrationAndKeepsPreviousGuard()
	{
		Reservation.Commission(Policy, 9);
		int prior;
		using (var old = Reservation.Open(Policy)) prior = old.Guard;
		_settings.Rules["humidity"] = _settings.Rules["humidity"] with { MinUnsafeSeconds = 1 };
		Assert.Throws<StateFault>(() => Reservation.Open(Policy));
		_settings.State = _settings.State with { Revision = 2, Directory = _directory.CreateSubdirectory("migrated").FullName };
		Reservation.Commission(Policy, prior);
		Start(false);
		Reason(_worker.Read(), "initializing");
		for (var second = 0; second < 7; second++)
		{
			_clock.Advance(1);
			_worker.Step(_disk!);
		}
		Assert.That(Next().IsSafe, Is.False);
		var recovered = Next();
		Assert.That(recovered.IsSafe, Is.True, string.Join(",", recovered.Reasons.Select(x => x.Code)));
	}
}
