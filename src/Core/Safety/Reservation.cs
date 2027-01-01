using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;

namespace Core.Safety;

internal sealed class StateFault(string code) : Exception
{
	internal string Code => code;
}

// Keep file ownership, encoding, ordering and read-back in Reservation even
// when a test substitutes a failing device at an individual I/O boundary.
internal class StateIo
{
	internal virtual void Write(FileStream file, byte[] bytes) => file.Write(bytes);
	internal virtual void Flush(FileStream file) => file.Flush(true);
	internal virtual void Read(FileStream file, byte[] bytes) => file.ReadExactly(bytes);
}

// The full restart guard is reserved in BOTH slots, even when no hazard is active.
internal sealed class Reservation : IDisposable
{
	private const int Size = 4096;
	private sealed record Slot(int Format, long Generation, Guid Installation, string Fingerprint,
		int Guard, string[] Holds, DateTime? ChangedUtc);
	private readonly FileStream _file;
	private readonly StateIo _io;
	private readonly Policy _policy;
	private Slot _current = null!;
	internal int Guard => _current.Guard;
	internal long Generation => _current.Generation;
	internal string[] OutstandingHolds => [.. _current.Holds];

	private static string Location(Policy policy)
	{
		var directory = new DirectoryInfo(policy.State.Directory);
		if (!directory.Exists) throw new StateFault("state_missing");
		for (var part = directory; part != null; part = part.Parent)
			if (part.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new StateFault("storage_fault");
		var path = Path.Combine(directory.FullName, "als-safety.bin");
		if (new FileInfo(path).LinkTarget != null) throw new StateFault("storage_fault");
		return path;
	}

	private Reservation(Policy policy, FileMode mode, StateIo? io)
	{
		_policy = policy;
		_io = io ?? new();
		var options = new FileStreamOptions
		{
			Mode = mode, Access = FileAccess.ReadWrite, Share = FileShare.None, BufferSize = 1,
			Options = FileOptions.WriteThrough
		};
		if (!OperatingSystem.IsWindows() && mode == FileMode.CreateNew)
			options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
		_file = new(Location(policy), options);
	}

	internal static void Commission(Policy policy, int previousGuard, StateIo? io = null)
	{
		if (previousGuard is < 0 or > Policy.MaxSeconds) throw new ArgumentException();
		using var state = new Reservation(policy, FileMode.CreateNew, io);
		state._file.SetLength(Size * 2);
		var first = new Slot(1, 1, policy.State.InstallationId, policy.Fingerprint, Math.Max(policy.Guard, previousGuard), [], null);
		state.Write(first);
		state.Write(first with { Generation = 2 });
		state.Verify();
	}

	internal static Reservation Open(Policy policy, StateIo? io = null)
	{
		if (!File.Exists(Location(policy))) throw new StateFault("state_missing");
		var state = new Reservation(policy, FileMode.Open, io);
		try { state.Verify(); return state; }
		catch { state.Dispose(); throw; }
	}

	private void Write(Slot slot)
	{
		var buffer = new byte[Size];
		var bytes = JsonSerializer.SerializeToUtf8Bytes(slot);
		if (bytes.Length > Size - 36) throw new StateFault("storage_fault");
		BinaryPrimitives.WriteInt32LittleEndian(buffer, bytes.Length);
		bytes.CopyTo(buffer, 4);
		SHA256.HashData(buffer.AsSpan(0, Size - 32), buffer.AsSpan(Size - 32));
		_file.Position = slot.Generation % 2 * Size;
		_io.Write(_file, buffer);
		_io.Flush(_file);
	}

	private Slot Read(int index)
	{
		var buffer = new byte[Size];
		_file.Position = index * Size;
		_io.Read(_file, buffer);
		var length = BinaryPrimitives.ReadInt32LittleEndian(buffer);
		if (length is <= 0 or > Size - 36 ||
			!SHA256.HashData(buffer.AsSpan(0, Size - 32)).AsSpan().SequenceEqual(buffer.AsSpan(Size - 32)))
			throw new StateFault("state_corrupt");
		var slot = JsonSerializer.Deserialize<Slot>(buffer.AsSpan(4, length));
		if (slot == null || slot.Format != 1 || slot.Generation <= 0 || slot.Generation % 2 != index ||
			slot.Guard > Policy.MaxSeconds || slot.Holds == null) throw new StateFault("state_corrupt");
		if (slot.Installation != _policy.State.InstallationId || slot.Fingerprint != _policy.Fingerprint ||
			slot.Guard < _policy.Guard) throw new StateFault("state_mismatch");
		return slot;
	}

	internal void Verify()
	{
		var path = Location(_policy);
		if (!File.Exists(path)) throw new StateFault("state_missing");
		// An independent open must conflict with our exclusive handle. A replacement
		// at the original path must never silently redirect future restarts.
		try
		{
			using var probe = File.OpenRead(path);
			throw new StateFault("state_mismatch");
		}
		catch (IOException error) when ((error.HResult & 0xffff) == (OperatingSystem.IsWindows() ? 32 : 11)) { }
		if (_file.Length != 2 * Size) throw new StateFault("state_corrupt");
		var a = Read(0);
		var b = Read(1);
		if (Math.Abs(a.Generation - b.Generation) != 1 || a.Guard != b.Guard)
			throw new StateFault("state_corrupt");
		var latest = a.Generation > b.Generation ? a : b;
		if (_current != null && latest.Generation != _current.Generation) throw new StateFault("state_mismatch");
		_current = latest;
	}

	internal bool HasChanges(string[] holds) => !_current.Holds.SequenceEqual(holds);

	internal void Update(string[] holds, DateTime utc, bool verify)
	{
		if (!HasChanges(holds))
		{
			if (verify) Verify();
			return;
		}
		Verify();
		var next = _current with { Generation = checked(_current.Generation + 1), Holds = holds, ChangedUtc = utc };
		Write(next);
		_current = next;
		Verify();
		if (!_current.Holds.SequenceEqual(holds)) throw new StateFault("storage_fault");
	}

	public void Dispose() => _file.Dispose();
}
