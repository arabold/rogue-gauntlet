using Godot;

/// <summary>One cluster per frozen actor. On thaw the same crystals break loose in world space.</summary>
[GlobalClass]
public partial class FrozenEffect : WorldEffectInstance
{
	[Export] public MultiMeshInstance3D Crystals { get; set; }
	[Export] public Mesh Shard { get; set; }
	[Export(PropertyHint.Range, "4,32")] public int Count { get; set; } = 20;

	[Export(PropertyHint.Range, "1,5,0.1")] public float DebrisLifetime { get; set; } = 2.4f;
	public override float TailDuration => Mathf.Max(ExitTime, DebrisLifetime);

	private readonly record struct Splinter(Vector3 Root, Vector3 Direction, float Height, float Width,
		float Lean, float Delay, float Lift, float Speed, float FadeStart);
	private Splinter[] _pieces;
	private float _growthStart;
	private bool _settled;
	private float _power;

	/// <summary>Raise a denser crown and leave larger fragments when the ice breaks.</summary>
	public void ConfigureLevel(int level) => _power = Mathf.Clamp((level - 1f) / (SpellLevels.Max - 1), 0f, 1f);

	public override bool Validate(SurfaceAppearanceController controller) =>
		Crystals != null && Shard != null && Count >= 4 && base.Validate(controller);

	/// <summary>Grow uneven fans along the torso, with a few isolated points at shoulder height.</summary>
	public override void Start(WorldEffectHost host, uint seed)
	{
		// Conditions can share a cosmetic seed across an entire pack.
		var cell = (Vector2I)(new Vector2(GlobalPosition.X, GlobalPosition.Z) * 10).Round();
		using var random = new RandomNumberGenerator { Seed = seed ^ (uint)(cell.X * 73856093 ^ cell.Y * 19349663) };
		float body = host.OverheadAnchor == null ? 2f : Mathf.Clamp(ToLocal(host.OverheadAnchor.GlobalPosition).Y - .35f, .65f, 4f);
		float radius = Mathf.Clamp(body * .21f, .22f, .8f);
		int count = Mathf.RoundToInt(Count * (1f + .5f * _power));
		_pieces = new Splinter[count];
		float angle = random.Randf() * Mathf.Tau;
		for (int i = 0; i < count; i++)
		{
			// A broken spiral connects the low fans to the higher outcrops.
			float level = i / (count - 1f);
			if (i % 3 == 0) angle += random.RandfRange(1.7f, 3.6f);
			var direction = Vector3.Right.Rotated(Vector3.Up, angle + random.RandfRange(-.52f, .52f));
			float rise = Mathf.Max(0, level - .22f) * (.86f + .14f * _power);
			float length = random.RandfRange(.27f, .58f) * (1 - rise * .27f);
			// Leave gaps between the tall blades instead of enlarging the entire silhouette.
			length *= 1f + _power * (i % 3 == 0 ? .55f : .14f);
			float lean = random.RandfRange(.12f, .78f) + .18f * rise;
			// Position the upper tier inside the silhouette so the tips emerge from the armor.
			float reach = Mathf.Lerp(.86f, .99f, Mathf.SmoothStep(.15f, .55f, rise));
			var root = direction * radius * reach * random.RandfRange(.78f, 1.03f) + Vector3.Up * (body * rise);
			_pieces[i] = new(root, direction, length * body, radius * random.RandfRange(.22f, .50f) * (1f + .24f * _power),
				lean, rise * (.96f - .15f * _power) + random.RandfRange(0, .08f), random.RandfRange(2.3f, 5.7f),
				random.RandfRange(1.35f, 3.65f), random.RandfRange(.57f, .82f));
		}
		Crystals.Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
			UseColors = true, Mesh = Shard, InstanceCount = count };
		base.Start(host, seed);
	}

	protected override void ApplyVisuals()
	{
		base.ApplyVisuals();
		if (IsEnding != Crystals.TopLevel)
		{
			Crystals.TopLevel = IsEnding;
			if (!IsEnding)
			{
				Crystals.Transform = Transform3D.Identity;
				_growthStart = Elapsed;
			}
			Crystals.ResetPhysicsInterpolation();
		}
		if (!IsEnding && _settled) return;
		float progress = (Elapsed - _growthStart - ExitElapsed) / Mathf.Max(.01f, EnterTime);
		_settled = !IsEnding && progress >= 1;
		var mesh = Crystals.Multimesh;
		for (int i = 0; i < _pieces.Length; i++)
		{
			var piece = _pieces[i];
			float growth = Mathf.SmoothStep(piece.Delay, piece.Delay + .27f, progress);
			float fade = 1 - Mathf.SmoothStep(piece.FadeStart, 1, ExitElapsed / TailDuration);
			mesh.SetInstanceColor(i, new Color(1, 1, 1, growth * fade));
			mesh.SetInstanceTransform(i, Pose(piece, growth, ExitElapsed));
		}
	}

	/// <summary>Anchor growth at the body. After thaw, freeze the pose at landing while opacity falls.</summary>
	private static Transform3D Pose(in Splinter piece, float growth, float time)
	{
		var axis = Vector3.Up.Cross(piece.Direction);
		var center = piece.Root + Vector3.Up.Rotated(axis, piece.Lean) * (.5f * piece.Height * growth);
		float lean = piece.Lean;
		float height = piece.Height;
		if (time > 0)
		{
			float floor = piece.Width * .78f;
			float impact = (piece.Lift + Mathf.Sqrt(piece.Lift * piece.Lift + 48 * Mathf.Max(0, center.Y - floor))) / 24;
			float bounce = Mathf.Clamp(time - impact, 0, .22f);
			float skid = Mathf.Clamp(time - impact - .22f, 0, .23f);
			float flight = Mathf.Min(time, impact);
			center += piece.Direction * piece.Speed * (flight + .4f * bounce + .4f * skid * (1 - skid / .46f));
			center.Y = time < impact ? center.Y + time * (piece.Lift - 12 * time)
				: floor + 12 * bounce * (.22f - bounce);
			lean += (flight + bounce) * piece.Speed * 5;
			height = Mathf.Lerp(height, piece.Width * 1.8f, Mathf.SmoothStep(0, .13f, time));
		}
		var basis = new Basis(axis, lean) * Basis.FromScale(new Vector3(piece.Width, height, piece.Width) * Mathf.Max(.001f, growth));
		return new Transform3D(basis, center);
	}
}