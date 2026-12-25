using System.Linq;
using Godot;

/// <summary>
/// Content at named spots of the room, for floors whose layout is the design: an arena's cover and its lanes. Spots are
/// counted in tiles from the room's middle, across and along it, so they keep their pattern in a wider or longer room.
/// </summary>
[Tool, GlobalClass]
public partial class SpotsStep : FurnishingStep
{
	[Export] public Vector2[] Spots { get; set; } = [];
	/// <summary>Largest random shift from a spot in tiles, either way on both axes, so no two rooms stand quite the same.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float Shift { get; set; }
	/// <summary>Whether content may stand over a pool, such as a spire sunk in one.</summary>
	[Export] public bool OverPools { get; set; }
	/// <summary>Turns content relative to the room axis; 0 keeps its +Z toward the near end.</summary>
	[Export(PropertyHint.Range, "0,3")] public int QuarterTurns { get; set; }

	public override string[] Validate() => Spots.Length > 0 ? base.Validate() : [.. base.Validate(), $"Step {Id}: name its spots."];

	public override int Furnish(RoomBlueprint room, RandomNumberGenerator rng)
	{
		var middle = room.Interior.GetCenter();
		var turn = new Basis(Vector3.Up, QuarterTurns * Mathf.Pi / 2);
		int placed = 0;
		foreach (var spot in Spots.Take(Limit(room)))
		{
			var plan = Next(room, rng, out var choice);
			if (plan.IsEmpty) break;
			var at = middle + (spot + new Vector2(rng.RandfRange(-Shift, Shift), rng.RandfRange(-Shift, Shift))) * Room.TileSize;
			if (!room.TryPlace(plan, new Transform3D(turn, new Vector3(at.X, 0, at.Y)), allowPitOverhang: OverPools)) continue;
			room.RecordUse(choice);
			placed++;
		}
		return placed;
	}
}