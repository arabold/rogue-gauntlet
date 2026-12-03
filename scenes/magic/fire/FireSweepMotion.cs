using Godot;

/// <summary>Animates tiered flame ribbons around the caster.</summary>
public partial class FireSweepMotion : Node
{
	[Export] public VisualEffectTimeline Timeline { get; set; }
	[Export] public Node3D[] Orbits { get; set; } = [];
	[Export] public Node3D[] Arms { get; set; } = [];
	[Export] public Node3D[] Heads { get; set; } = [];
	[Export] public GpuParticles3D[] Emitters { get; set; } = [];
	[Export] public float Revolutions { get; set; } = 2.8f;
	[Export] public float InnerRadius { get; set; } = 1.35f;
	private int _level = 1;
	private float _outerRadius;
	private bool _emittersStopped;
	/// <summary>Number of active serpents at the configured level (2 at tier 1 up to 5 at tiers 4–5).</summary>
	public int ActiveCount => Mathf.Min(Orbits.Length, _level + 1);
	public void ConfigureLevel(int level) => _level = Mathf.Clamp(level, 1, SpellLevels.Max);
	public void ConfigureArea(int level, float radius) { ConfigureLevel(level); _outerRadius = radius; }
	public override void _Ready()
	{
		if (Timeline == null || Orbits.Length == 0 || Arms.Length != Orbits.Length || Heads.Length != Orbits.Length || Emitters.Length != Orbits.Length
			|| System.Array.Exists(Orbits, node => node == null) || System.Array.Exists(Arms, node => node == null)
			|| System.Array.Exists(Heads, node => node == null) || System.Array.Exists(Emitters, node => node == null))
		{ GD.PushError("Fire sweep requires a timeline and matching orbit, arm, head and emitter assignments."); SetProcess(false); return; }
		int activeCount = ActiveCount;
		float maxR = MaxRadius();
		Vector3 headScale = Vector3.One * (1f + .14f * (_level - 1));
		for (int i = 0; i < Orbits.Length; i++)
		{
			bool active = i < activeCount;
			Heads[i].Position = new Vector3(MinRadius(i, activeCount, maxR), .95f, 0);
			Heads[i].Scale = headScale;
			Orbits[i].Visible = active;
			Orbits[i].ProcessMode = active ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
			Emitters[i].Emitting = active;
		}
	}
	public override void _Process(double delta)
	{
		if (!Timeline.Started) return;
		int activeCount = ActiveCount;
		float maxR = MaxRadius();
		for (int i = 0; i < activeCount; i++)
		{
			float phase = Mathf.Tau * i / activeCount;
			Arms[i].Rotation = Vector3.Up * (-Timeline.Progress * Mathf.Tau * Revolutions + phase);
			float band = Band(i, activeCount);
			float minR = MinRadius(i, activeCount, maxR);
			float highR = Mathf.Lerp(Mathf.Lerp(InnerRadius, maxR, .85f), maxR, band);
			float radialWave = .5f - .5f * Mathf.Cos(Timeline.Progress * Mathf.Tau * 2f + phase);
			float radius = Mathf.Lerp(minR, highR, radialWave);
			Heads[i].Position = new Vector3(radius, .95f + .32f * Mathf.Sin(Timeline.Elapsed * 5.5f + phase), 0);
		}
		if (!_emittersStopped && Timeline.Progress >= Timeline.FadeOutStart)
		{
			_emittersStopped = true;
			foreach (var emitter in Emitters) emitter.Emitting = false;
		}
	}
	private static float Band(int index, int activeCount) => activeCount > 1 ? index / (float)(activeCount - 1) : 0f;
	private float MinRadius(int index, int activeCount, float maxR) => Mathf.Lerp(InnerRadius, Mathf.Lerp(InnerRadius, maxR, .35f), Band(index, activeCount));
	private float MaxRadius() => _outerRadius > 0
		? Mathf.Max(InnerRadius + 1.6f, _outerRadius - .65f)
		: InnerRadius + 2.2f + (_level - 1) * 1.1f;
}