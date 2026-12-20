using Godot;

/// <summary>Frost pressure and airborne ice scale independently of the radius of the advancing front.</summary>
public partial class FlashFreezeVisual : WaterSpellVisual
{
	private static readonly StringName PowerKey = "frost_power";
	[Export] public GpuParticles3D Spray { get; set; }
	[Export] public GpuParticles3D Motes { get; set; }
	[Export] public GpuParticles3D Mist { get; set; }

	/// <summary>Configure a new wave before its one-shot particles start. Keep the centre clear as the spray thickens.</summary>
	public override void ConfigureLevel(int level)
	{
		float power = Mathf.Clamp((level - 1f) / (SpellLevels.Max - 1), 0f, 1f);
		if (power == 0) return;
		Timeline.SetShaderParameter(PowerKey, power);
		Timeline.SetLightMultiplier(1f + .22f * power);
		Spray.Amount = Mathf.RoundToInt(Spray.Amount * (1f + 1.25f * power));
		Motes.Amount = Mathf.RoundToInt(Motes.Amount * (1f + .75f * power));
		Mist.Amount = Mathf.RoundToInt(Mist.Amount * (1f + .35f * power));
		var ice = (ParticleProcessMaterial)Spray.ProcessMaterial.Duplicate();
		ice.InitialVelocityMax *= 1f + 1.4f * power;
		ice.ScaleMax *= 1f + .65f * power;
		Spray.ProcessMaterial = ice;
	}
}