using Godot;

/// <summary>
/// A shot whose artwork opens over the distance flown, so a wake or web never reaches back behind the shooter: its
/// strands' shaders read the metres travelled from the <c>travel</c> instance parameter. A <see cref="TetheredImpact"/>
/// carries them on after it strikes.
/// </summary>
public partial class UnfurlingProjectile : Projectile
{
	internal static readonly StringName Travel = "travel";
	[Export] public MeshInstance3D[] Strands { get; set; } = [];

	public override void _Process(double delta)
	{
		foreach (var strand in Strands)
			strand.SetInstanceShaderParameter(Travel, DistanceTravelled);
	}

	protected override void OnImpactSpawned(Node3D effect, Node struck, bool onSurface)
	{
		if (effect is not TetheredImpact impact || Strands.Length == 0) return;
		// A body wears its effects at its host's origin; a shot that ends in the air drops about the height it flew at.
		Vector3 landing = onSurface ? effect.GlobalPosition
			: WorldEffectHost.Of(struck)?.OriginAnchor?.GlobalPosition ?? (struck as Node3D)?.GlobalPosition ?? GlobalPosition + Vector3.Down;
		impact.Attach(Strands[0].GlobalTransform, DistanceTravelled, landing, onSurface ? effect.GlobalBasis.Z.Normalized() : Vector3.Up, onSurface);
		// A shot that hit a wall lingers a moment before it is freed, and its artwork is the impact's now.
		Hide();
	}
}
