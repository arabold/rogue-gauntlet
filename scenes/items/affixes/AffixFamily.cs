using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// One affix family's tiers (<see cref="Affix.Family"/>), in the order they are introduced, as a ladder its rolls climb
/// with depth, seen from one floor (docs/stats-and-itemization.md).
/// A roll lands up to one tier below the floor's <see cref="Position"/>, so no tier switches in at full strength, older
/// tiers fade out and the last keeps growing past its range.
/// </summary>
public sealed class AffixFamily
{
	private readonly Affix[] _tiers;

	private AffixFamily(Affix[] tiers, uint[] introductions, uint depth, uint lastDepth)
	{
		_tiers = tiers;
		WeaponDamage = tiers[0].Modifiers.Select(range => ResistanceRules.DamageElementOf(range.Stat))
			.FirstOrDefault(element => element != null) ?? DamageElement.None;
		Position = PositionAt(introductions, depth, lastDepth);
		Weight = Position < 0 ? 0f
			: tiers.Select((tier, index) => Mathf.Max(0f, tier.Weight) * (index == 0 ? 1f : Mathf.Clamp(Position - index + 1, 0f, 1f))).Sum();
	}

	/// <summary>The family's key, shared by its tiers; an item holds one affix per family.</summary>
	public string Key => _tiers[0].Family;

	/// <summary>All tiers of a weapon damage family grant the same element.</summary>
	public DamageElement WeaponDamage { get; }

	/// <summary>
	/// The floor's place on the ladder: 0 where the first tier is introduced, 1 where the second is, growing steadily in
	/// between and on past the last tier; negative before the first.
	/// </summary>
	public float Position { get; }

	/// <summary>
	/// The family's weight among the others on this floor: every tier's <see cref="Affix.Weight"/>, each phasing in over
	/// the rung below its introduction, so a family grows likelier as its tiers arrive, without a step.
	/// </summary>
	public float Weight { get; }

	/// <summary>
	/// The families among <paramref name="affixes"/> introduced by the floor at <paramref name="place"/>, from the tiers
	/// the run includes there (tags and run chance; the ladder measures the depths).
	/// </summary>
	public static List<AffixFamily> Open(IEnumerable<Affix> affixes, FloorPlace place)
	{
		if (place == null) return [];
		uint lastDepth = place.Atlas?.LastDepth ?? place.Depth;
		return [.. (affixes ?? []).Where(affix => affix != null && (affix.Placement?.AdmitsAtAnyDepth(place, $"affix:{affix.ResourcePath}") ?? true))
			.Select(affix => (Affix: affix, Introduction: affix.Placement?.FirstDepthIn(place.Atlas) ?? 1))
			.GroupBy(tier => tier.Affix.Family)
			.Select(group =>
			{
				var tiers = group.OrderBy(tier => tier.Introduction).ToArray();
				return new AffixFamily([.. tiers.Select(tier => tier.Affix)], [.. tiers.Select(tier => tier.Introduction)], place.Depth, lastDepth);
			})
			.Where(family => family.Position >= 0)];
	}

	/// <summary>Rolls the family as one named affix of <paramref name="kind"/>.</summary>
	public RolledAffix Roll(AffixKind kind, RandomNumberGenerator rng)
	{
		var (tier, through) = RollRung(rng);
		return tier.Roll(kind, through);
	}

	/// <summary>Rolls the family's modifiers alone, as a curse penalty carries them.</summary>
	public StatModifier[] RollModifiers(RandomNumberGenerator rng)
	{
		var (tier, through) = RollRung(rng);
		return tier.RollModifiers(through);
	}

	/// <summary>
	/// A tier and how far into its ranges a roll lands: anywhere up to one tier below <see cref="Position"/>, the same
	/// sliding window <see cref="QualityLadder.Lean"/> uses, one tier wide.
	/// </summary>
	private (Affix Tier, float Through) RollRung(RandomNumberGenerator rng)
	{
		float rung = Mathf.Max(0f, Position - 1f) + rng.Randf() * Mathf.Min(1f, Position);
		int tier = Math.Min((int)rung, _tiers.Length - 1);
		return (_tiers[tier], rung - tier);
	}

	/// <summary>
	/// The position at <paramref name="depth"/> on a ladder whose tiers arrive at <paramref name="introductions"/> (in
	/// order): linear between introductions, and past the last at the average pace between them, or for a lone tier over
	/// the run to <paramref name="lastDepth"/>.
	/// </summary>
	private static float PositionAt(uint[] introductions, uint depth, uint lastDepth)
	{
		if (depth < introductions[0]) return -1f;
		int last = introductions.Length - 1;
		for (int tier = 0; tier < last; tier++)
			if (depth < introductions[tier + 1])
				return tier + ((float)depth - introductions[tier]) / Math.Max(1u, introductions[tier + 1] - introductions[tier]);
		float pace = last > 0 && introductions[last] > introductions[0] ? ((float)introductions[last] - introductions[0]) / last
			: Math.Max(1f, ((float)lastDepth - introductions[0] + 1) / introductions.Length);
		return last + ((float)depth - introductions[last]) / pace;
	}
}