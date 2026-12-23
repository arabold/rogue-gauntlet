using Godot;

/// <summary>
/// The impact of an <see cref="UnfurlingProjectile"/> whose artwork outlives its flight: it takes the artwork over exactly
/// as it struck and settles it around the struck body, or on the wall it hit, along its timeline.
/// </summary>
[GlobalClass]
public partial class TetheredImpact : VisualEffectInstance
{
	private static readonly StringName Landing = "landing", LandingNormal = "landing_normal", LandingSize = "landing_size",
		OnBody = "on_body", Duration = "duration";

	/// <summary>The flight's artwork again, with the same mesh and shader.</summary>
	[Export] public MeshInstance3D Tether { get; set; }
	/// <summary>The settled artwork's size on a wall or prop, against 1 around a body.</summary>
	[Export] public float SurfaceSize { get; set; } = 0.62f;

	/// <summary>
	/// Continues the flight from its last <paramref name="pivot"/> after <paramref name="travel"/> metres and settles it at
	/// <paramref name="landing"/>, whose surface faces <paramref name="normal"/>.
	/// </summary>
	public void Attach(Transform3D pivot, float travel, Vector3 landing, Vector3 normal, bool onSurface)
	{
		Tether.GlobalTransform = pivot;
		Tether.SetInstanceShaderParameter(UnfurlingProjectile.Travel, travel);
		Tether.SetInstanceShaderParameter(Landing, landing);
		Tether.SetInstanceShaderParameter(LandingNormal, normal);
		Tether.SetInstanceShaderParameter(LandingSize, onSurface ? SurfaceSize : 1);
		Tether.SetInstanceShaderParameter(OnBody, onSurface ? 0 : 1);
		Timeline.SetShaderParameter(Duration, Timeline.Duration);
	}
}
