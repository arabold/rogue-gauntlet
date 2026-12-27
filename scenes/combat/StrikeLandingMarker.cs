using Godot;

/// <summary>
/// Pooled floor ring marking where a falling strike (<see cref="FallingStrikeDelivery"/>) will land, filling cleanly
/// over <c>LeadTime + FlightTime</c> before impact.
/// </summary>
[GlobalClass]
public partial class StrikeLandingMarker : Node3D, IPooledNode
{
	private static readonly StringName ColorKey = "color";
	private static readonly StringName FillProgressKey = "fill_progress";
	private static readonly StringName StageKey = "stage";
	private static readonly StringName ThreatLevelKey = "threat_level";

	[Export] public MeshInstance3D Ring { get; set; }
	[Export] public AttackThreatTier ThreatTier { get; set; } = AttackThreatTier.Normal;
	[Export(PropertyHint.Range, "0,1,0.01")] public float Opacity { get; set; } = 0.78f;

	private ShaderMaterial _material;
	private float _delay;
	private float _duration;
	private float _elapsed;
	private bool _active;

	public override void _Ready()
	{
		if (Ring?.GetActiveMaterial(0) is ShaderMaterial material)
		{
			_material = (ShaderMaterial)material.Duplicate();
			Ring.MaterialOverride = _material;
			ApplyThreatStyle();
		}
		if (!_active) ResetIdle();
	}

	private void ApplyThreatStyle()
	{
		if (_material == null) return;
		_material.SetShaderParameter(ColorKey, GamePalette.Warning(ThreatTier) with { A = Mathf.Clamp(Opacity, 0f, 1f) });
		_material.SetShaderParameter(ThreatLevelKey, ThreatTier == AttackThreatTier.Normal ? 0f : 1f);
	}

	public void OnSpawnedFromPool()
	{
		_elapsed = 0;
		ResetIdle();
	}

	public void OnDespawnedToPool() => ResetIdle();

	private void ResetIdle()
	{
		_active = false;
		Visible = false;
		SetProcess(false);
	}

	/// <summary>Shows the marker at <paramref name="position"/> sized to <paramref name="radius"/> after <paramref name="delay"/> s.</summary>
	public void Show(Vector3 position, float radius, float delay, float duration, AttackThreatTier? threatTier = null, AreaVisibility visibility = null)
	{
		if (threatTier is { } tier) ThreatTier = tier;
		if (visibility != null && _material != null) visibility.Apply(_material);
		else _material?.SetShaderParameter("area_clip_enabled", false);
		ApplyThreatStyle();
		GlobalPosition = position;
		Scale = Vector3.One * Mathf.Max(radius, 0.1f);
		ResetPhysicsInterpolation();
		_delay = Mathf.Max(0f, delay);
		_duration = Mathf.Max(0.1f, duration);
		_elapsed = 0f;
		_active = true;
		ApplyProgress(0f);
		Visible = _delay <= 0f;
		SetProcess(true);
	}

	public override void _Process(double delta)
	{
		if (!_active)
		{
			SetProcess(false);
			return;
		}
		_elapsed += (float)delta;
		if (_elapsed < _delay) return;
		if (!Visible) Visible = true;
		float progress = Mathf.Clamp((_elapsed - _delay) / _duration, 0f, 1f);
		ApplyProgress(progress);
		if (progress >= 1f)
		{
			_active = false;
			SetProcess(false);
			ScenePool.Despawn(this);
		}
	}

	private void ApplyProgress(float progress)
	{
		if (_material == null) return;
		_material.SetShaderParameter(FillProgressKey, progress);
		_material.SetShaderParameter(StageKey, progress >= 0.99f ? 1 : 0);
	}
}