using Godot;

/// <summary>Animated camera-facing lightning ribbon between two captured points.</summary>
public partial class LightningArc : MeshInstance3D
{
	[Export] public VisualEffectTimeline Timeline { get; set; }
	[Export] public MeshInstance3D Impact { get; set; }
	private const float DefaultWidth = .32f;
	[Export] public float Width { get; set; } = DefaultWidth;
	[Export] public float Jaggedness { get; set; } = .28f;
	/// <summary>Short branches that crackle out of the struck end, redrawn with the bolt; none on a plain arc.</summary>
	[Export(PropertyHint.Range, "0,8,1")] public int ImpactForks { get; set; }
	/// <summary>Optional aftermath where the arc strikes a body, such as sparks off it and a burn on the floor; it outlives the arc.</summary>
	[Export] public PackedScene ScorchScene { get; set; }
	/// <summary>Optional static left on the body the arc strikes, which clings to it and dies out on its own; it deals nothing.</summary>
	[Export] public WorldEffectDefinition Residue { get; set; }
	[Export] public EffectSoundComponent Sound { get; set; }
	/// <summary>The small snap of an arc that is not the spell's main strike (<see cref="Hush"/>).</summary>
	[Export] public SoundCueProfile FaintCue { get; set; }
	private Vector3 _start, _target, _end;
	private Vector3? _groundMark;
	private Node3D _struck;
	private ulong _seed;
	private float _age;
	private float _power;
	private int _frame;
	private bool _built;
	private readonly RandomNumberGenerator _random = new();
	private readonly SurfaceTool _surface = new();
	private readonly Vector3[] _points = new Vector3[17];

	/// <summary>
	/// Sets the endpoints and cosmetic seed before adding the arc to the tree. Once it starts, an arc that strikes a body,
	/// <paramref name="struck"/>, leaves its <see cref="ScorchScene"/> on the floor where that body stood now and its
	/// <see cref="Residue"/> on the body.
	/// </summary>
	public void Configure(Vector3 start, Vector3 end, ulong seed, Node3D struck = null)
	{
		_start = start;
		_target = end;
		_seed = seed;
		_struck = struck;
		_groundMark = struck?.GlobalPosition;
	}
	/// <summary>Makes this arc snap with <see cref="FaintCue"/> instead of cracking; call it before adding the arc to the tree.</summary>
	public void Hush()
	{
		if (Sound != null) Sound.Cue = FaintCue;
	}
	/// <summary>Grow the fork network faster than the white core so overlapping hops stay distinct.</summary>
	public void ConfigureLevel(int level)
	{
		int tier = Mathf.Clamp(level, 1, SpellLevels.Max);
		_power = (tier - 1f) / (SpellLevels.Max - 1);
		Width *= .85f + .26f * _power;
		if (ImpactForks > 0) ImpactForks = Mathf.Min(8, ImpactForks + tier - 1);
	}

	public override void _Ready()
	{
		GlobalPosition = _start;
		ResetPhysicsInterpolation();
		_end = ToLocal(_target);
		if (Impact != null) Impact.Position = _end;
		// Wider (higher-level) bolts flash brighter.
		Timeline?.SetLightMultiplier(Mathf.Clamp(Width / DefaultWidth, .5f, 1.65f));
		if (Timeline?.StartDelay > 0) return;
		Begin();
	}
	public override void _Process(double delta)
	{
		if (Timeline != null && !Timeline.Started) return;
		if (!_built) { Begin(); return; }
		_age += (float)delta;
		if (_age < .07f) return;
		_age = 0; _frame++; Rebuild();
	}
	private void Begin()
	{
		_built = true;
		Rebuild();
		if (Residue != null && IsInstanceValid(_struck))
		{
			var host = WorldEffectHost.Of(_struck);
			host?.PlayBurstConfigured(Residue, (uint)_seed, effect =>
			{
				if (effect is LightningResidue residue) residue.Power = _power;
				return true;
			});
		}
		// The scorch joins the cast's group beside the arc, which keeps the group alive until it has faded.
		if (_groundMark is not Vector3 mark || ScorchScene?.Instantiate() is not Node3D scorch) return;
		GetParent().AddChild(scorch);
		scorch.GlobalPosition = mark;
	}
	private void Rebuild()
	{
		const int steps = 16;
		_random.Seed = _seed + (ulong)_frame * 7919;
		Vector3 view = GetViewport()?.GetCamera3D()?.GlobalTransform.Basis.Z ?? Vector3.Back;
		var (direction, side, other) = GetCameraBasis(view, _end, Vector3.Right, Vector3.Up);
		_surface.Clear();
		_surface.Begin(Mesh.PrimitiveType.Triangles);
		float length = _end.Length();
		float tierBoost = Mathf.Max(1f + .48f * _power, Width / DefaultWidth);
		float jagged = Mathf.Max(Jaggedness, length * .055f) * (1f + .22f * _power);
		float forkScale = Mathf.Max(1f, length / 5f) * tierBoost;
		int forkSpacing = _power >= .5f ? 2 : 3;

		AddStrand(steps, side, other, .55f, 1f, jagged, true);
		AddStrand(steps, side, other, .4f * Mathf.Min(1.35f, tierBoost), .45f, jagged * 1.35f * Mathf.Min(1.25f, tierBoost), false);
		for (int i = 2; i < steps - 2; i += forkSpacing)
		{
			float sign = _random.Randf() > .5f ? 1 : -1;
			Vector3 fork = _points[i] + direction * _random.RandfRange(.35f, .85f) * forkScale + side * sign * _random.RandfRange(.35f, .8f) * forkScale;
			Vector3 mid = _points[i].Lerp(fork, .55f) + side * sign * _random.RandfRange(-.16f, .16f) * forkScale;
			AddSegment(_surface, _points[i], side * (Width * .46f), mid, side * (Width * .26f), 0, .55f);
			AddSegment(_surface, mid, side * (Width * .26f), fork, side * (Width * .10f), .55f, 1);
			// A finer split leaves the bend and dies short of the next body.
			if (_power > 0 && _random.Randf() < _power)
			{
				Vector3 split = mid + (direction * .38f - side * sign * .29f) * forkScale;
				Vector3 kink = mid.Lerp(split, .48f) + side * _random.RandfRange(-.16f, .16f);
				AddSegment(_surface, mid, side * (Width * .21f), kink, side * (Width * .15f), 0, .5f);
				AddSegment(_surface, kink, side * (Width * .15f), split, side * (Width * .04f), .5f, 1);
			}
		}
		// At the top two tiers a fine, wider path peels off and rejoins the same target.
		if (_power >= .75f)
			AddStrand(steps, side, other, .26f, .23f, jagged * 2.1f, false);
		AddImpactForks(side, view, tierBoost);
		Mesh = _surface.Commit();
	}

	private static (Vector3 Direction, Vector3 Side, Vector3 Up) GetCameraBasis(Vector3 view, Vector3 span, Vector3 fallbackDirection, Vector3 fallbackSide)
	{
		Vector3 direction = span.Normalized();
		if (direction.LengthSquared() < .001f) direction = fallbackDirection;
		Vector3 side = direction.Cross(view).Normalized();
		if (side.LengthSquared() < .001f) side = fallbackSide;
		Vector3 up = direction.Cross(side).Normalized();
		return (direction, side, up);
	}

	/// <summary>
	/// <see cref="ImpactForks"/> kinked branches whipping out of the struck end in every direction, mostly sideways and
	/// down around the body, each a ribbon turned to the camera.
	/// </summary>
	private void AddImpactForks(Vector3 fallbackSide, Vector3 view, float tierBoost)
	{
		if (ImpactForks <= 0) return;
		for (int i = 0; i < ImpactForks; i++)
		{
			Vector3 heading = new Vector3(_random.RandfRange(-1, 1), _random.RandfRange(-.9f, .45f), _random.RandfRange(-1, 1)).Normalized();
			Vector3 side = heading.Cross(view).Normalized();
			if (side.LengthSquared() < .001f) side = fallbackSide;
			float reach = _random.RandfRange(.4f, .95f) * tierBoost;
			Vector3 tip = _end + heading * reach;
			Vector3 kink = _end.Lerp(tip, _random.RandfRange(.35f, .6f)) + side * _random.RandfRange(-.22f, .22f) * reach;
			AddSegment(_surface, _end, side * (Width * .4f), kink, side * (Width * .22f), 0, .55f);
			AddSegment(_surface, kink, side * (Width * .22f), tip, side * (Width * .05f), .55f, 1);
		}
	}

	private void AddStrand(int steps, Vector3 side, Vector3 other, float baseTaper, float widthScale, float jagged, bool recordPoints)
	{
		Vector3 previous = Vector3.Zero;
		float prevTaper = baseTaper;
		for (int i = 1; i <= steps; i++)
		{
			float t = i / (float)steps;
			float envelope = Mathf.Sin(Mathf.Pi * t);
			float taper = baseTaper + (1f - baseTaper) * envelope;
			Vector3 point = _end * t + (side * _random.RandfRange(-1, 1) + other * _random.RandfRange(-.5f, .5f)) * jagged * envelope;
			AddSegment(_surface, previous, side * (Width * widthScale * prevTaper), point, side * (Width * widthScale * taper), (i - 1f) / steps, t);
			previous = point;
			prevTaper = taper;
			if (recordPoints) _points[i] = point;
		}
	}

	public static void AddSegment(SurfaceTool surface, Vector3 a, Vector3 sideA, Vector3 b, Vector3 sideB, float u0, float u1)
	{
		AddVertex(surface, a - sideA, u0, 0);
		AddVertex(surface, a + sideA, u0, 1);
		AddVertex(surface, b - sideB, u1, 0);
		AddVertex(surface, b - sideB, u1, 0);
		AddVertex(surface, a + sideA, u0, 1);
		AddVertex(surface, b + sideB, u1, 1);
	}

	private static void AddVertex(SurfaceTool surface, Vector3 point, float u, float v)
	{
		surface.SetUV(new Vector2(u, v)); surface.AddVertex(point);
	}
}