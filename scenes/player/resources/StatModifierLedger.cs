using System;
using System.Collections.Generic;

/// <summary>Applies the shared flat-then-percent rule and keeps each modifier owned by its activation.</summary>
public sealed class StatModifierLedger
{
	public readonly record struct Entry(object Source, StatModifier Modifier, bool HandLocal);
	private readonly List<Entry> _entries = [];
	// Each object with modifiers registered, once, in the order it first registered: worn items, buffs.
	private readonly List<object> _sources = [];
	public IReadOnlyList<Entry> Entries => _entries;
	public IReadOnlyList<object> Sources => _sources;

	public int Register(object source, IEnumerable<StatModifier> modifiers, bool handLocal = false)
	{
		if (source == null || modifiers == null) return 0;
		int added = 0;
		foreach (var modifier in modifiers)
		{
			if (modifier == null) continue;
			_entries.Add(new Entry(source, modifier, handLocal && IsAttackStat(modifier.Stat)));
			added++;
		}
		if (added > 0) AddSource(source);
		return added;
	}

	public int Remove(object source)
	{
		_sources.RemoveAll(known => ReferenceEquals(known, source));
		return _entries.RemoveAll(entry => ReferenceEquals(entry.Source, source));
	}

	/// <summary>
	/// Folds the modifiers of <paramref name="stat"/> into <paramref name="baseValue"/>, flat before percent. Hand-local
	/// modifiers count only for <paramref name="weapon"/>, those of <paramref name="excluding"/> not at all, and
	/// <paramref name="extraPercent"/> joins the percent sum.
	/// </summary>
	public float Resolve(StatType stat, float baseValue, Weapon weapon = null, object excluding = null, float extraPercent = 0)
	{
		float flat = 0, percent = extraPercent;
		foreach (var entry in _entries)
		{
			if (entry.Modifier.Stat != stat || (entry.HandLocal && !ReferenceEquals(entry.Source, weapon))
				|| (excluding != null && ReferenceEquals(entry.Source, excluding))) continue;
			if (entry.Modifier.Op == ModifierOp.Percent) percent += entry.Modifier.Value;
			else flat += entry.Modifier.Value;
		}
		return (baseValue + flat) * (1 + percent);
	}

	public void CopyTo(StatModifierLedger destination, Func<Entry, bool> include)
	{
		foreach (Entry entry in _entries)
		{
			if (!include(entry)) continue;
			destination._entries.Add(entry);
			destination.AddSource(entry.Source);
		}
	}

	private void AddSource(object source)
	{
		foreach (object known in _sources)
			if (ReferenceEquals(known, source)) return;
		_sources.Add(source);
	}

	public static bool IsAttackStat(StatType stat) => stat is StatType.MinDamage or StatType.MaxDamage or StatType.CritChance
		|| WeaponElement.ForStat(stat) != DamageElement.None;
}