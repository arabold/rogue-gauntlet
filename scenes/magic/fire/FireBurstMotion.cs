using Godot;

/// <summary>Expands a fire ribbon using the effect's shared clock.</summary>
public partial class FireBurstMotion : Node
{
	[Export] public VisualEffectTimeline Timeline { get; set; }
	[Export] public MeshInstance3D[] Ribbons { get; set; } = [];
	/// <summary>Extra ring lights that fill the larger ring from level 2; hidden as a group at level 1.</summary>
	[Export] public Node3D HigherLevelLights { get; set; }
	[Export] public float ExpansionEnd { get; set; } = .72f;
	[Export] public float ExpansionPower { get; set; } = 1.55f;
	[Export] public float StartingRadius { get; set; } = .05f;
	private int _level = 1;
	private bool _shown;
	public void ConfigureLevel(int level) => _level = Mathf.Clamp(level, 1, SpellLevels.Max);
	/// <summary>The ribbons' expansion, which reaches the gameplay radius at full scale; area contacts follow it.</summary>
	public AreaFront Front => new(0, ExpansionEnd * Timeline.Duration, StartingRadius, 1, ExpansionPower);
	public override void _Ready()
	{
		if (Timeline == null || Ribbons.Length == 0 || System.Array.Exists(Ribbons, ribbon => ribbon == null))
		{ GD.PushError("Fire burst requires a timeline and assigned ribbons."); SetProcess(false); return; }
		_shown = Timeline.StartDelay <= 0;
		ApplyScale(StartingRadius);
		foreach (var ribbon in Ribbons)
		{
			ribbon.PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
			ribbon.Visible = _shown;
			ribbon.ResetPhysicsInterpolation();
			if (ribbon.MaterialOverride is ShaderMaterial material) material.SetShaderParameter("brightness", 1.25f + .12f * _level);
		}
		if (HigherLevelLights != null) HigherLevelLights.Visible = _level >= 2;
	}
	public override void _Process(double delta)
	{
		if (!Timeline.Started) return;
		float radius = Front.Travel(Timeline.Elapsed);
		ApplyScale(radius);
		if (!_shown)
		{
			_shown = true;
			foreach (var ribbon in Ribbons) ribbon.Visible = true;
		}
		if (radius >= 1f) SetProcess(false);
	}
	private void ApplyScale(float radius)
	{
		var scale = new Vector3(radius, Mathf.Lerp(.65f, 1.0f, radius), radius);
		foreach (var ribbon in Ribbons) ribbon.Scale = scale;
	}
}