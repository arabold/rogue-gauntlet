using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The quality odds rolled equipment draws from. Each <see cref="QualityLevel"/> is introduced at its band's start and grows from
/// there, so later qualities gradually outweigh earlier ones; it also sets the base-stat band and affix count. Where in
/// those ranges a roll lands leans with depth (<see cref="Lean"/>), so the same quality rolls low where it first drops and
/// high deep down.
/// </summary>
[Tool]
[GlobalClass]
public partial class QualityLadder : Resource
{
	[Export] public QualityLevel[] Levels { get; set; } = [];
	/// <summary>The words a Rare's own name is rolled from; none leaves Rares named by their affixes.</summary>
	[Export] public RareNameProfile RareNames { get; set; }
	/// <summary>
	/// The share of a range one roll can land in. The window slides from the range's bottom, where its band starts, to its
	/// top, where the band ends, so a roll is never maxed out early nor bottomed out late, and averages the range's middle
	/// over the band; 1 rolls the whole range anywhere.
	/// </summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float RollSpread { get; set; } = 0.5f;

	/// <summary>
	/// Where in a range a roll lands, from 0 (its bottom) to 1 (its top), at <paramref name="progress"/> through its band:
	/// uniform inside a <see cref="RollSpread"/>-wide window that slides up with the progress. Past the band's end
	/// (progress over 1, the last gear tier's) the window slides on past the top.
	/// </summary>
	public float Lean(float progress, RandomNumberGenerator rng)
	{
		float spread = Mathf.Clamp(RollSpread, 0f, 1f);
		return Mathf.Max(0f, progress) * (1f - spread) + spread * rng.Randf();
	}

	/// <summary>Rolls a quality for a drop on the floor at <paramref name="place"/>; Normal when no eligible level matches.</summary>
	public ItemQuality Roll(FloorPlace place, RandomNumberGenerator rng, System.Predicate<ItemQuality> filter = null)
	{
		QualityLevel[] levels = (Levels ?? []).Where(level => level != null && (filter == null || filter(level.Quality))).ToArray();
		float[] weights = levels.Select(level => level.WeightAt(place)).ToArray();
		return weights.Sum() > 0f ? levels[rng.RandWeighted(weights)].Quality : ItemQuality.Normal;
	}

	/// <summary>
	/// A base-stat scale in the quality's band, leaning (<see cref="Lean"/>) with <paramref name="progress"/> through the
	/// item's gear band (<see cref="WorldAtlas.GearProgress"/>): past the last tier's band it grows beyond the top. 1 when
	/// the quality has no level.
	/// </summary>
	public float RollScale(ItemQuality quality, float progress, RandomNumberGenerator rng)
	{
		QualityLevel level = Level(quality);
		return level == null ? 1f : Mathf.Lerp(level.MinScale, level.MaxScale, Lean(progress, rng));
	}

	/// <summary>
	/// An affix count in the quality's range, leaning with the quality's progress through the run
	/// (<see cref="QualityLevel.ProgressAt"/>): a Rare where Rares first drop carries the fewest affixes, a deep one the most,
	/// each within the <see cref="RollSpread"/> window.
	/// </summary>
	public int RollAffixCount(ItemQuality quality, FloorPlace place, RandomNumberGenerator rng)
	{
		QualityLevel level = Level(quality);
		if (level == null || level.MaxAffixes <= 0) { return 0; }
		int min = Mathf.Max(0, level.MinAffixes), max = Mathf.Max(min, level.MaxAffixes);
		return Mathf.Clamp(min + Mathf.FloorToInt(Lean(level.ProgressAt(place), rng) * (max - min + 1)), min, max);
	}

	public QualityLevel Level(ItemQuality quality) => Levels?.FirstOrDefault(level => level?.Quality == quality);

	/// <summary>Authoring problems: every quality needs exactly one level, with ordered scale and affix ranges.</summary>
	public string[] Validate()
	{
		var problems = new List<string>();
		foreach (ItemQuality quality in System.Enum.GetValues<ItemQuality>())
		{
			QualityLevel[] matches = (Levels ?? []).Where(level => level?.Quality == quality).ToArray();
			if (matches.Length != 1) { problems.Add($"{quality} has {matches.Length} levels; expected 1."); continue; }
			QualityLevel level = matches[0];
			if (!(level.MinScale > 0f && level.MinScale <= level.MaxScale)) { problems.Add($"{quality} has an invalid scale band."); }
			if (level.MinAffixes < 0 || level.MinAffixes > level.MaxAffixes) { problems.Add($"{quality} has an invalid affix range."); }
			if (level.Placement != null) { problems.AddRange(level.Placement.Validate($"{quality}")); }
		}
		return problems.ToArray();
	}
}
