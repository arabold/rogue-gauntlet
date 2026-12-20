using Godot;

/// <summary>Configures guard wisps and briefly flashes its surface when struck.</summary>
public partial class FireGuardMotion : Node
{
	private static readonly StringName WispCountKey = "wisp_count";
	private static readonly StringName HitFlashKey = "hit_flash";
	private static readonly StringName RimWidthKey = "rim_width";

	[Export] public VisualEffectTimeline Timeline { get; set; }
	[Export] public MeshInstance3D[] Surfaces { get; set; } = [];
	[Export] public GpuParticles3D[] Embers { get; set; } = [];
	[Export] public int EmbersPerLevel { get; set; } = 16;
	[Export] public float FlashDecay { get; set; } = 4f;
	private int _level = 1;
	private float _flash;
	private float _baseLightMultiplier = 1f;
	public void ConfigureLevel(int level) => _level = Mathf.Clamp(level, 1, SpellLevels.Max);
	public override void _Ready()
	{
		if (Timeline == null || System.Array.Exists(Surfaces, surface => surface == null) || System.Array.Exists(Embers, emitter => emitter == null))
		{ GD.PushError("Fire guard requires a timeline and valid assigned visuals."); SetProcess(false); return; }
		_baseLightMultiplier = 0.85f + 0.15f * _level;
		Timeline.SetLightMultiplier(_baseLightMultiplier);
		foreach (var surface in Surfaces)
			if (surface.MaterialOverride is ShaderMaterial material)
			{
				material.SetShaderParameter(WispCountKey, _level + 1);
				material.SetShaderParameter(RimWidthKey, 0.38f + 0.04f * _level);
			}
		foreach (var emitter in Embers) emitter.Amount = Mathf.Min(80, EmbersPerLevel * _level);
		SetProcess(false);
	}
	public void Flash()
	{
		_flash = 1;
		SetProcess(true);
	}
	public override void _Process(double delta)
	{
		if (_flash <= 0) { SetProcess(false); return; }
		_flash = Mathf.Max(0, _flash - (float)delta * FlashDecay);
		foreach (var surface in Surfaces)
			if (surface.MaterialOverride is ShaderMaterial material) material.SetShaderParameter(HitFlashKey, _flash);
		Timeline.SetLightMultiplier(_baseLightMultiplier + _flash);
		if (_flash <= 0) SetProcess(false);
	}
}