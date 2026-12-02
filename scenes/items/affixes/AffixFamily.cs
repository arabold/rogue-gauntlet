using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// One affix family's tiers (<see cref="Affix.Family"/>) as a ladder its rolls climb with depth, seen from one floor. The
/// tiers stand in the order they are introduced (<see cref="PlacementProfile.FirstDepthIn"/>), and the floor sits at a
/// <see cref="Position"/> on the ladder: 0 where the first tier is introduced, 1 where the second is, growing steadily in
/// between and on past the last tier at the ladder's average pace. A roll lands up to one tier below that position, so a
/// family rolls its first tier's weakest value where it appears, a tier's strongest only as the next arrives, a new tier
/// starts at its weakest, and the last keeps growing past its range: no tier switches in at full strength, and the odds of
/// stronger bonuses rise on every floor.
/// </summary>
public sealed class AffixFamily
{
	private readonly Affix[] _tiers;

	private AffixFamily(Affix[] tiers, uint[] introductions, uint depth, uint lastDepth)
	{
		_tiers = tiers;
		Position = PositionAt(introductions, depth, lastDepth);
	}

	/// <summary>The family's key, shared by its tiers; an item holds one affix per family.</summary>
	public string Key => _tiers[0].Family;

	/// <summary>The floor's place on the ladder: tier index plus the share of the way to the next; negative before the first tier.</summary>
	public float Position { get; }

	/// <summary>
	/// The family's weight among the others on this floor: every tier's <see cref="Affix.Weight"/>, each phasing in over
	/// the rung below its introduction, so a family grows likelier as its tiers arrive, without a step. 0 before it appears.
	/// </summary>
	public float Weight => Position < 0 ? 0f
		: _tiers.Select((tier, index) => Mathf.Max(0f, tier.Weight) * (index == 0 ? 1f : Mathf.Clamp(Position - index + 1, 0f, 1f))).Sum();

	/// <summary>
	/// The families among <paramref name="affixes"/> that can roll on the floor at <paramref name="place"/>: their tiers the
	/// run includes there (tags and run chance; the ladder measures the depths), and only families already introduced.
	/// </summary>
	public static List<AffixFamily> Open(IEnumerable<Affix> affixes, FloorPlace place)
	{
		if (place == null) return [];
		uint lastDepth = place.Atlas?.LastDepth ?? place.Depth;
		return [.. (affixes ?? []).Where(affix => affix != null && (affix.Placement?.AdmitsAtAnyDepth(place, $"affix:{affix.ResourcePath}") ?? true))
			.GroupBy(affix => affix.Family)
			.Select(group =>
			{
				var tiers = group.OrderBy(affix => affix.Placement?.FirstDepthIn(place.Atlas) ?? 1).ToArray();
				return new AffixFamily(tiers, [.. tiers.Select(affix => affix.Placement?.FirstDepthIn(place.Atlas) ?? 1)], place.Depth, lastDepth);
			})
			.Where(family => family.Position >= 0)];
	}

	/// <summary>Rolls the family as one named affix: a tier and a value within one tier below the floor's position.</summary>
	public RolledAffix Roll(AffixKind kind, RandomNumberGenerator rng)
	{
		float rung = Mathf.Max(0f, Position - 1f) + rng.Randf() * Mathf.Min(1f, Position);
		int tier = Math.Min((int)rung, _tiers.Length - 1);
		return _tiers[tier].Roll(kind, rung - tier);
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
