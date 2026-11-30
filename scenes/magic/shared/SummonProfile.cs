using Godot;

/// <summary>One cast's roster, capacity and distance from its caster.</summary>
[Tool, GlobalClass]
public partial class SummonProfile : Resource
{
	[Export] public PackedScene Monster { get; set; }
	[Export(PropertyHint.Range, "1,16,1")] public int BatchSize { get; set; } = 2;
	[Export(PropertyHint.Range, "1,16,1")] public int MaximumAlive { get; set; } = 2;
	[Export(PropertyHint.Range, "0.1,10,0.05")] public float MinimumDistance { get; set; } = 1.1f;
	[Export(PropertyHint.Range, "0.1,10,0.05")] public float MaximumDistance { get; set; } = 2.0f;

	public bool IsValid => Monster != null && BatchSize > 0 && MaximumAlive > 0
		&& float.IsFinite(MinimumDistance) && float.IsFinite(MaximumDistance)
		&& MinimumDistance > 0 && MaximumDistance >= MinimumDistance;
}
