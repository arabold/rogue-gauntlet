using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Generation-time Unique sets: the piece of the run's set that lies on this depth.</summary>
public partial class MapGenerator
{
	/// <summary>
	/// Lays the piece the run schedules for this depth (<see cref="UniqueSetProfile"/>) on open floor, never behind a secret
	/// door, so every run can complete its set. It draws from its own stream and, on a cramped floor, settles for less
	/// spacing rather than go missing.
	/// </summary>
	private void PlaceUniquePiece(List<Vector3> placedLootPoints)
	{
		if (LooseItemScene == null || Atlas?.UniqueSets?.PieceAt(RunSeed, DungeonDepth) is not { } piece) return;
		string id = $"depth:{DungeonDepth}:unique";
		using var rng = GenerationRandom.Create(Seed, GenerationRandom.UniqueSets, id);
		var hidden = TilesBehindSecrets();
		var spots = Floor.OpenTileCandidates().Where(point => !hidden.Contains(Map.WorldToTile(point))).ToList();
		GenerationRandom.Shuffle(spots, rng);
		int index = spots.FindIndex(point => !IsBlockedLootPoint(point, placedLootPoints, LootSpawnSpacing));
		if (index < 0) index = spots.FindIndex(point => !IsBlockedLootPoint(point, placedLootPoints, RewardSpacing, arrivalClearance: 0f));
		if (index < 0)
		{
			GD.PrintErr($"No spot for the Unique {piece.Name} on depth {DungeonDepth}.");
			return;
		}
		SpawnPickup(ItemFactory.Create(piece, Atlas.UniqueSets.CreationPolicy, CurrentPlace, rng, $"{id}:drop:0"), 1, id, spots[index]);
		placedLootPoints.Add(spots[index]);
	}
}