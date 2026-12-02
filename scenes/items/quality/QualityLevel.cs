using Godot;

/// <summary>
/// Authored rules for one <see cref="ItemQuality"/>: where it is introduced, how its weight grows from there, the band its <see cref="EquipableItem.MagnitudeScale"/> is rolled in, and how many affixes it carries.
/// </summary>
[Tool]
[GlobalClass]
public partial class QualityLevel : Resource
{
	[Export] public ItemQuality Quality { get; set; } = ItemQuality.Normal;
	/// <summary>Where this quality rolls: its band across realms, whose first depth introduces it, and any tags a floor
	/// must carry (<see cref="PlacementProfile"/>); none rolls it from depth 1 on.</summary>
	[Export] public PlacementProfile Placement { get; set; }
	/// <summary>Drop weight at the band's first depth. Equal to <see cref="WeightPerDepth"/>, the quality ramps in from
	/// nothing one depth before its introduction instead of appearing at once.</summary>
	[Export] public float StartWeight { get; set; }
	/// <summary>Weight gained per depth past the band's first depth; negative values let a quality thin out.</summary>
	[Export] public float WeightPerDepth { get; set; }
	/// <summary>Lower end of the base-stat band, as a multiple of the definition's authored values.</summary>
	[Export] public float MinScale { get; set; } = 1f;
	[Export] public float MaxScale { get; set; } = 1f;
	[Export] public int MinAffixes { get; set; }
	[Export] public int MaxAffixes { get; set; }

	/// <summary>The drop weight on the floor at <paramref name="place"/>: 0 outside the placement, otherwise
	/// <see cref="StartWeight"/> grown by <see cref="WeightPerDepth"/> for every depth past the band's first.</summary>
	public float WeightAt(FloorPlace place)
	{
		if (place == null || Placement?.Admits(place, $"quality:{ResourcePath}:{Quality}") == false) return 0f;
		float past = (float)place.Depth - (Placement?.FirstDepthIn(place.Atlas) ?? 1);
		return Mathf.Max(0f, StartWeight + WeightPerDepth * past);
	}

	/// <summary>How far <paramref name="place"/> lies from where this quality is introduced to the run's last depth: 0 to 1.</summary>
	public float ProgressAt(FloorPlace place)
	{
		if (place?.Atlas == null) return 0f;
		uint first = Placement?.FirstDepthIn(place.Atlas) ?? 1;
		return Mathf.Clamp(((float)place.Depth - first) / Mathf.Max(1, (float)place.Atlas.LastDepth - first), 0f, 1f);
	}
}
