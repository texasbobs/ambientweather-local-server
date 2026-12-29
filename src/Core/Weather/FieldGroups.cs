using System.Collections.Immutable;
using Common.Contracts;

namespace Core.Weather;

/// <summary>One fixed array per family. Copy a group only on its first change in a publication.</summary>
internal sealed class FieldGroups
{
	private readonly ImmutableArray<ImmutableArray<FieldChange?>> _groups;
	private readonly ImmutableDictionary<FieldKey, int> _slots;
	private static readonly FieldGroups Local = Empty(Source.Local);
	private static readonly FieldGroups Cloud = Empty(Source.Cloud);

	private FieldGroups(ImmutableArray<ImmutableArray<FieldChange?>> groups, ImmutableDictionary<FieldKey, int> slots)
		=> (_groups, _slots) = (groups, slots);

	private static FieldGroups Empty(Source source)
	{
		var slots = ImmutableDictionary.CreateBuilder<FieldKey, int>();
		var groups = ImmutableArray.CreateBuilder<ImmutableArray<FieldChange?>>();
		foreach (var family in Enum.GetValues<Family>())
		{
			var group = ImmutableArray.CreateBuilder<FieldChange?>();
			foreach (var key in Fields.For(source).Where(k => k.Family == family))
			{
				slots.Add(key, group.Count);
				group.Add(null);
			}
			groups.Add(group.ToImmutable());
		}
		return new(groups.ToImmutable(), slots.ToImmutable());
	}

	internal static FieldGroups For(Source source) => source == Source.Local ? Local : Cloud;

	private int Slot(FieldKey key) => _slots.TryGetValue(key, out var slot) ? slot :
		throw new ArgumentException("Invalid field for source.");

	internal FieldChange? Get(FieldKey key) => _groups[(int)key.Family][Slot(key)];

	internal sealed class Builder(FieldGroups original)
	{
		private readonly ImmutableArray<FieldChange?>.Builder?[] _changed = new ImmutableArray<FieldChange?>.Builder?[original._groups.Length];

		internal void Set(FieldChange change)
		{
			var group = (int)change.Key.Family;
			var fields = _changed[group] ??= original._groups[group].ToBuilder();
			fields[original.Slot(change.Key)] = change;
		}

		internal FieldGroups Freeze()
		{
			var groups = original._groups.ToBuilder();
			for (var i = 0; i < _changed.Length; i++)
				if (_changed[i] is { } fields) groups[i] = fields.MoveToImmutable();
			return new(groups.MoveToImmutable(), original._slots);
		}
	}
}
