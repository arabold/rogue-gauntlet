using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The game's Unique sets and where a run finds one: the run seed picks a single set and lays its pieces out one by one,
/// in a shuffled order, over equal bands of the depths from <see cref="FirstDepth"/> to <see cref="LastDepth"/>. So every
/// run can complete its set, no two pieces come close together, and the hero mostly finds a piece before being able to
/// handle it: keep it or sell it. Stateless: the run seed is passed in.
/// </summary>
[Tool, GlobalClass]
public partial class UniqueSetProfile : Resource
{
	/// <summary>Every set's pieces, grouped by their <see cref="EquipableItem.SetName"/>.</summary>
	[Export] public EquipableItem[] Pieces { get; set; } = [];
	[Export(PropertyHint.Range, "1,100")] public uint FirstDepth { get; set; } = 12;
	[Export(PropertyHint.Range, "1,100")] public uint LastDepth { get; set; } = 23;
	/// <summary>How a found piece rolls its affixes; its quality is always Unique.</summary>
	[Export] public ItemCreationPolicy CreationPolicy { get; set; }

	/// <summary>The piece the run lays on <paramref name="depth"/>, or null.</summary>
	public EquipableItem PieceAt(ulong runSeed, uint depth) => Schedule(runSeed).GetValueOrDefault(depth);

	/// <summary>The pieces of the run's set by the depth each lies on.</summary>
	public Dictionary<uint, EquipableItem> Schedule(ulong runSeed)
	{
		var schedule = new Dictionary<uint, EquipableItem>();
		var sets = Sets();
		if (sets.Length == 0 || LastDepth < FirstDepth) return schedule;
		using var rng = GenerationRandom.Create(runSeed, GenerationRandom.UniqueSets);
		var pieces = sets[rng.RandiRange(0, sets.Length - 1)].ToList();
		GenerationRandom.Shuffle(pieces, rng);
		int span = (int)(LastDepth - FirstDepth) + 1;
		for (int i = 0; i < pieces.Count; i++)
		{
			int low = span * i / pieces.Count, high = span * (i + 1) / pieces.Count - 1;
			schedule[FirstDepth + (uint)rng.RandiRange(low, high)] = pieces[i];
		}
		return schedule;
	}

	public string[] Validate()
	{
		var errors = new List<string>();
		string name = string.IsNullOrEmpty(ResourcePath) ? nameof(UniqueSetProfile) : ResourcePath;
		if (Pieces.Any(piece => piece == null)) errors.Add($"{name}: remove empty pieces.");
		foreach (var piece in Pieces.Where(piece => piece != null && (piece.Quality != ItemQuality.Unique || piece.SetName.Length == 0)))
			errors.Add($"{piece.ResourcePath}: a set piece needs Unique quality and a set name.");
		int depths = (int)LastDepth - (int)FirstDepth + 1;
		if (Sets().Any(set => set.Count() > depths)) errors.Add($"{name}: a set has more pieces than the {depths} depths it lies on.");
		if (CreationPolicy?.QualityLadder == null) errors.Add($"{name}: assign a creation policy with a quality ladder.");
		return [.. errors];
	}

	private IGrouping<string, EquipableItem>[] Sets() => [.. Pieces.Where(piece => piece != null).GroupBy(piece => piece.SetName)];
}