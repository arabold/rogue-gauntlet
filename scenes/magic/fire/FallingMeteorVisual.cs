using Godot;

/// <summary>
/// Fades a falling meteor (or a thrown lava blob) in, runs its trail while it flies, and spawns its optional impact
/// visuals through <see cref="ScenePool"/> once it lands. Pooled scenes replay it on every spawn.
/// </summary>
public partial class FallingMeteorVisual : Node, IPooledNode
{
	[Export] public VisualEffectTimeline Timeline { get; set; }
	[Export] public Node3D VisualRoot { get; set; }
	[Export] public Node3D Meteor { get; set; }
	[Export] public FallingBodyMotion Fall { get; set; }
	[Export] public MeshInstance3D Rock { get; set; }
	[Export] public MeshInstance3D Shell { get; set; }
	[Export] public GpuParticles3D[] Emitters { get; set; } = [];
	[Export] public PackedScene LandingImpact { get; set; }
	[Export] public PackedScene GroundCracks { get; set; }
	[Export] public float FadeInTime { get; set; } = .12f;
	[Export] public float FadeAfterImpact { get; set; } = .55f;
	private BaseMaterial3D _rockMaterial;
	private ShaderMaterial _shellMaterial;
	private float _rockOpacity;
	private bool _started;
	public override void _Ready()
	{
		if (Timeline == null || VisualRoot == null || Meteor == null || Fall == null || System.Array.Exists(Emitters, emitter => emitter == null))
		{ GD.PushError("Meteor requires a timeline, falling motion and valid assigned visuals."); SetProcess(false); return; }
		if (Rock?.GetActiveMaterial(0) is BaseMaterial3D stone)
		{
			_rockMaterial = (BaseMaterial3D)stone.Duplicate();
			_rockMaterial.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
			_rockOpacity = _rockMaterial.AlbedoColor.A; Rock.MaterialOverride = _rockMaterial;
		}
		if (Shell?.MaterialOverride is ShaderMaterial shell)
		{
			_shellMaterial = (ShaderMaterial)shell.Duplicate(); Shell.MaterialOverride = _shellMaterial;
		}
		Fall.Impact += OnImpact;
		Rewind();
	}
	/// <summary>Hides the body until its timeline starts, or shows it now when it starts without a delay.</summary>
	private void Rewind()
	{
		_started = false;
		SetOpacity(0);
		Meteor.Visible = Timeline.StartDelay <= 0;
		if (!Meteor.Visible) foreach (var emitter in Emitters) emitter.Emitting = false;
	}
	public void OnSpawnedFromPool()
	{
		if (IsProcessing()) Rewind();
	}
	public void OnDespawnedToPool()
	{
		foreach (var emitter in Emitters) emitter.Emitting = false;
	}
	private void SetOpacity(float opacity)
	{
		if (_rockMaterial != null) { Color color = _rockMaterial.AlbedoColor; color.A = _rockOpacity * opacity; _rockMaterial.AlbedoColor = color; }
		_shellMaterial?.SetShaderParameter("effect_fade", opacity);
	}
	public override void _Process(double delta)
	{
		if (!Timeline.Started) return;
		if (!_started)
		{
			_started = true; Meteor.Visible = true;
			foreach (var emitter in Emitters) { emitter.Restart(); emitter.Emitting = true; }
		}
		float time = Timeline.Elapsed;
		SetOpacity(Mathf.SmoothStep(0, Mathf.Max(FadeInTime, .001f), time) * (1 - Mathf.SmoothStep(Fall.FlightTime, Fall.FlightTime + Mathf.Max(FadeAfterImpact, .001f), time)));
	}
	private void OnImpact()
	{
		Vector3 landing = Meteor.GlobalPosition with { Y = VisualRoot.GlobalPosition.Y };
		if (LandingImpact != null) Spawn(LandingImpact, landing + Vector3.Up * .08f);
		if (GroundCracks != null) Spawn(GroundCracks, landing);
		foreach (var emitter in Emitters) emitter.Emitting = false;
	}
	private void Spawn(PackedScene scene, Vector3 position)
	{
		var effect = ScenePool.Spawn<Node3D>(scene, VisualRoot.GetParent());
		effect.GlobalPosition = position; effect.Scale = VisualRoot.Scale;
		effect.ResetPhysicsInterpolation();
	}
}