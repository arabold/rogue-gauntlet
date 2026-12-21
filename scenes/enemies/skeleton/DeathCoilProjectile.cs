using Godot;

/// <summary>Unfurl both strands over the distance flown so the wake never extends behind the caster.</summary>
public partial class DeathCoilProjectile : Projectile
{
	private static readonly StringName Travel = "travel";
	[Export] public MeshInstance3D[] Strands { get; set; } = [];

	public override void _Process(double delta)
	{
		foreach (var strand in Strands)
			strand.SetInstanceShaderParameter(Travel, DistanceTravelled);
	}
}