using Godot;

/// <summary>Configures a static Fire Wall visual's width and ember emission span without altering its height.</summary>
public partial class FireWallVisual : VisualEffectInstance
{
	private static readonly StringName WidthScaleKey = "width_scale";
	private static readonly StringName HeatBiasKey = "heat_bias";

	[Export] public Node3D WidthScaler { get; set; }
	[Export] public GpuParticles3D Embers { get; set; }
	[Export] public float UnitWidth { get; set; } = 4.0f;

	public void ConfigureWall(int level, float width, float depth, float duration)
	{
		int tier = Mathf.Clamp(level, 1, SpellLevels.Max);
		float ratio = UnitWidth > 0 ? Mathf.Max(0.1f, width / UnitWidth) : 1f;
		float heightScale = 0.92f + 0.10f * (tier - 1);
		if (WidthScaler != null)
			WidthScaler.Scale = new Vector3(ratio, heightScale, 1f);
		if (Timeline != null)
		{
			Timeline.Duration = duration;
			Timeline.StopEmittersOnFadeOut = true;
			Timeline.SetShaderParameter(WidthScaleKey, ratio);
			Timeline.SetShaderParameter(HeatBiasKey, 0.04f * (tier - 1));
			Timeline.SetLightMultiplier(1f + 0.12f * (tier - 1));
			if (Timeline.Lights is { Length: > 0 } lights && IsInstanceValid(lights[0]))
				lights[0].OmniRange = Mathf.Clamp(width * 0.7f + 3f, 7.5f, 18f);
		}
		if (Embers?.ProcessMaterial is ParticleProcessMaterial process)
		{
			var copy = (ParticleProcessMaterial)process.Duplicate();
			copy.EmissionBoxExtents = new Vector3(Mathf.Max(0.2f, width * 0.48f), 0.25f, Mathf.Max(0.15f, depth * 0.35f));
			Embers.ProcessMaterial = copy;
			Embers.Amount = Mathf.Clamp(Mathf.RoundToInt(width * 9f), 16, 220);
			Embers.VisibilityAabb = new Aabb(
				new Vector3(-(width * 0.5f + 2f), -1f, -(depth * 0.5f + 2f)),
				new Vector3(width + 4f, 6f, depth + 4f));
		}
	}
}