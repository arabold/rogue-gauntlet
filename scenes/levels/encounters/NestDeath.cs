using System.Linq;
using Godot;

/// <summary>
/// How a nest goes: it may convulse (<see cref="ThroesSeconds"/>), then breaks, and what is left collapses. Each nest
/// authors its own end from these parts; whatever stays unassigned does not happen. Purely visual, so a nest that was
/// destroyed on an earlier visit never plays it.
/// </summary>
[GlobalClass]
public partial class NestDeath : Node3D
{
	private static readonly StringName Opacity = "opacity";

	/// <summary>It comes apart now: the moment for sound, loot and whatever was inside.</summary>
	[Signal] public delegate void BrokeEventHandler();
	/// <summary>Nothing of it moves anymore.</summary>
	[Signal] public delegate void FinishedEventHandler();

	/// <summary>What convulses and collapses, about its own origin on the floor.</summary>
	[Export] public Node3D Body { get; set; }

	[ExportGroup("Throes")]
	[Export(PropertyHint.Range, "0,3,0.05,suffix:s")] public float ThroesSeconds { get; set; }
	/// <summary>How far it bulges, each time further than before.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float Bulge { get; set; } = .2f;
	[Export(PropertyHint.Range, "1,6,1")] public int Bulges { get; set; } = 1;
	[Export(PropertyHint.Range, "0,0.4,0.01")] public float Shake { get; set; } = .06f;
	/// <summary>Gone from the first moment, such as its name.</summary>
	[Export] public Node3D[] HiddenAtOnce { get; set; } = [];

	[ExportGroup("Break")]
	/// <summary>Gone when it breaks: what the flying pieces stand for.</summary>
	[Export] public Node3D[] HiddenOnBreak { get; set; } = [];
	/// <summary>What bursts out of it: flying pieces, silk, a swarm.</summary>
	[Export] public BurstEffect[] Bursts { get; set; } = [];
	/// <summary>A splash of what was inside, scaled to <see cref="SplashRadius"/>.</summary>
	[Export] public PackedScene SplashScene { get; set; }
	[Export(PropertyHint.Range, "0.2,6,0.1,suffix:m")] public float SplashRadius { get; set; } = 2;
	/// <summary>Dust rolling away over the floor, out to <see cref="DustRadius"/>.</summary>
	[Export] public PackedScene DustScene { get; set; }
	[Export(PropertyHint.Range, "0.2,6,0.1,suffix:m")] public float DustRadius { get; set; } = 2;
	[Export] public CameraShakeProfile BreakShake { get; set; }

	[ExportGroup("Collapse")]
	[Export(PropertyHint.Range, "0.05,3,0.05,suffix:s")] public float CollapseSeconds { get; set; } = .5f;
	/// <summary>The body's shape as it breaks, before it collapses.</summary>
	[Export] public Vector3 BrokenScale { get; set; } = Vector3.One;
	[Export] public Vector3 CollapsedScale { get; set; } = Vector3.One;
	/// <summary>How springily it settles: 0 falls flat and stays.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float Spring { get; set; }
	/// <summary>Spider silk that lets go thread by thread, over <see cref="DissolveSeconds"/>.</summary>
	[Export] public GeometryInstance3D[] Silk { get; set; } = [];
	[Export(PropertyHint.Range, "0.05,5,0.05,suffix:s")] public float DissolveSeconds { get; set; } = 1;

	[ExportGroup("Spill")]
	/// <summary>A puddle that runs out to <see cref="SpillScale"/> times its size and dries up.</summary>
	[Export] public Node3D Spill { get; set; }
	[Export(PropertyHint.Range, "1,6,0.1")] public float SpillScale { get; set; } = 2;
	[Export(PropertyHint.Range, "0.1,5,0.1,suffix:s")] public float SpillSeconds { get; set; } = .7f;
	[Export(PropertyHint.Range, "0,20,0.1,suffix:s")] public float DrySeconds { get; set; } = 3;

	/// <summary>Seconds since it broke; negative during the throes.</summary>
	private float _sinceBreak;
	private Vector3 _spillSize;
	private bool _isPlaying, _broken;
	private float _length;

	/// <summary>How long it goes on after breaking.</summary>
	private float Length => Mathf.Max(Mathf.Max(CollapseSeconds, Silk.Length > 0 ? DissolveSeconds : 0),
		Mathf.Max(Bursts.Select(burst => burst.Life).DefaultIfEmpty().Max(), Spill == null ? 0 : SpillSeconds + DrySeconds));

	public override void _Ready() => SetProcess(false);

	/// <summary>Plays it once. Without <paramref name="throes"/> it breaks within this call.</summary>
	public void Play(bool throes = true)
	{
		if (_isPlaying) return;
		_isPlaying = true;
		foreach (var node in HiddenAtOnce)
		{
			node.Visible = false;
			// The nameplate of a nest that hatched rather than died would show itself again.
			node.ProcessMode = ProcessModeEnum.Disabled;
		}
		if (Body != null) Body.PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
		_sinceBreak = throes ? -ThroesSeconds : 0;
		SetProcess(true);
		if (_sinceBreak >= 0) Break();
	}

	public override void _Process(double delta)
	{
		_sinceBreak += (float)delta;
		if (_sinceBreak < 0)
		{
			Convulse(1 + _sinceBreak / ThroesSeconds);
			return;
		}
		if (!_broken) Break();
		Collapse();
		if (_sinceBreak < _length) return;
		SetProcess(false);
		EmitSignalFinished();
	}

	private void Convulse(float progress)
	{
		if (Body == null) return;
		float bulge = Bulge * progress * Mathf.Pow(Mathf.Sin(progress * Bulges * Mathf.Pi - Mathf.Pi * .5f) * .5f + .5f, .7f);
		// It ends on a full bulge whatever their number.
		bulge = Mathf.Max(bulge, Bulge * Mathf.SmoothStep(.8f, 1, progress));
		float shake = Shake * progress;
		Body.Scale = new Vector3(1 + bulge + shake * Mathf.Sin(_sinceBreak * 61), 1 + bulge * .5f, 1 + bulge + shake * Mathf.Sin(_sinceBreak * 73));
		Body.Rotation = new Vector3(Mathf.Sin(_sinceBreak * 57), 0, Mathf.Sin(_sinceBreak * 47)) * shake;
	}

	private void Break()
	{
		_broken = true;
		_length = Length;
		foreach (var node in HiddenOnBreak) node.Visible = false;
		foreach (var burst in Bursts) burst.Play();
		if (Body != null)
		{
			Body.Rotation = Vector3.Zero;
			Body.Scale = BrokenScale;
		}
		if (Spill != null) _spillSize = Spill.Scale;
		if (ScenePool.SpawnAt<Node3D>(SplashScene, this, GlobalPosition) is ScaledAreaVisual splash)
		{
			splash.Scale = Vector3.One * (SplashRadius / splash.AuthoredRadius);
			splash.ResetPhysicsInterpolation();
		}
		ScenePool.SpawnAt<GroundDustRing>(DustScene, this, GlobalPosition)?.Play(DustRadius);
		BreakShake?.EmitAt(GlobalPosition);
		EmitSignalBroke();
	}

	private void Collapse()
	{
		if (Body != null)
		{
			float t = Mathf.Clamp(_sinceBreak / CollapseSeconds, 0, 1);
			// Falls faster and faster, or swings past its rest and back.
			float fallen = Mathf.Lerp(t * t, 1 - Mathf.Exp(-5 * t) * Mathf.Cos(t * Mathf.Tau * 1.75f) * (1 - t), Spring);
			Body.Scale = BrokenScale.Lerp(CollapsedScale, fallen).Max(Vector3.One * .001f);
		}
		foreach (var silk in Silk) silk.SetInstanceShaderParameter(Opacity, 1 - Mathf.Clamp(_sinceBreak / DissolveSeconds, 0, 1));
		if (Spill == null) return;
		float run = 1 - Mathf.Pow(1 - Mathf.Clamp(_sinceBreak / SpillSeconds, 0, 1), 3);
		float dry = 1 - Mathf.SmoothStep(.35f, 1, (_sinceBreak - SpillSeconds) / DrySeconds);
		float size = Mathf.Lerp(1, SpillScale, run) * dry;
		Spill.Scale = (_spillSize * new Vector3(size, dry, size)).Max(Vector3.One * .001f);
	}
}
