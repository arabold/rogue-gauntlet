using Godot;

/// <summary>Immutable authored selection of stage walls and water for a debug arrangement.</summary>
[GlobalClass]
public partial class DebugArrangement : Resource
{
	[Export] public string DisplayName { get; set; } = "Arrangement";
	[Export] public int[] Walls { get; set; } = [];
	/// <summary>Optional water cut into the stage's floor, its areas in tiles from the floor's middle.</summary>
	[Export] public PoolStep Pool { get; set; }
}