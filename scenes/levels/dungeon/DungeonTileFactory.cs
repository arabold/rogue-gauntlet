using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Corridor floors and their wall family, drawn from
/// a floor material's whole-tile slabs and a wall style, so each realm's corridors match its rooms. Corridor floors are
/// laid unturned, so seam-matched studio floors join; corridor walls never carry pillars. A floor keeps one wall family
/// for all its corridors; <see cref="MotifWalls"/> change it from floor to floor. Optional <see cref="Steps"/>
/// decorate corridor walls and straight spans after boundaries are placed, each on the floors its motifs allow.
/// </summary>
[Tool]
[GlobalClass]
public partial class DungeonTileFactory : Resource
{
	[Export] public FloorMaterial Floor { get; set; }
	[Export] public WallStyle Walls { get; set; }
	/// <summary>
	/// Wall families for floors carrying a motif, in order: on each floor the first whose <see cref="WallStyle.Motifs"/>
	/// the floor carries replaces <see cref="Walls"/>, so order settles overlaps and no randomness is drawn.
	/// </summary>
	[Export] public WallStyle[] MotifWalls { get; set; } = [];
	[Export] public CorridorStep[] Steps { get; set; } = [];
	/// <summary>Seeded probability that each corridor light fixture starts lit.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float FixtureLitChance { get; set; } = .85f;

	/// <summary>Rejects broken corridor authoring before generation starts, through the level's normal failure path.</summary>
	public void ValidateOrThrow()
	{
		var errors = Validate();
		if (errors.Length > 0) throw new InvalidOperationException(string.Join("\n", errors));
	}

	/// <summary>The corridors' wall family on a floor carrying <paramref name="motifs"/>; <see cref="Walls"/> without motifs (previews).</summary>
	public WallStyle WallsFor(IReadOnlySet<WorldTag> motifs) =>
		motifs == null ? Walls : MotifWalls.FirstOrDefault(style => style != null && style.Motifs.Any(motifs.Contains)) ?? Walls;

	public int GetCorridorTileIndex(RandomNumberGenerator rng) => Floor.Library.FindItemByName(Weighted.Pick(Floor.Large, rng));

	public string[] Validate()
	{
		if (!float.IsFinite(FixtureLitChance) || FixtureLitChance < 0 || FixtureLitChance > 1)
			return [$"{ResourcePath}: fixture lit chance must be between zero and one."];
		if (Floor == null || Walls == null) return [$"{ResourcePath}: assign the corridor floor material and wall style."];
		string[] slabs = Floor.Large.Count == 0 ? [$"{ResourcePath}: the corridor floor needs whole-tile slabs."] : [];
		string[] steps = (Steps ?? []).SelectMany(step => step == null ? [$"{ResourcePath}: corridor step is null."] : step.Validate()).ToArray();
		string[] motifWalls = MotifWalls.SelectMany(style => style == null || style.Motifs.Length == 0
			? [$"{ResourcePath}: every motif wall family needs a style naming its motifs."] : style.Validate()).ToArray();
		return [.. slabs, .. Floor.Validate(), .. Walls.Validate(), .. motifWalls, .. steps];
	}
}