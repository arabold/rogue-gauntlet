using Godot;

/// <summary>Bank into a dive and pull up into a hover. Only the model moves, leaving the reserved floor position intact.</summary>
[GlobalClass]
public partial class DescentSpawnComponent : SpawnAnimationComponent
{
	[Export] public Node3D Model { get; set; }
	[Export] public SurfaceAppearanceController Surface { get; set; }
	[Export] public SurfaceAppearanceProfile Fade { get; set; }
	[Export] public float Stagger { get; set; } = .105f;
	[Export] public float Height { get; set; } = 5f;
	[Export] public float Duration { get; set; } = .86f;

	/// <summary>Phasing creatures coalesce at their destination without diving.</summary>
	[Export] public bool MaterializeInPlace { get; set; }

	[Export] public SoundCueProfile DiveCue { get; set; }

	private Transform3D _rest;
	private float _elapsed;
	private float _side;

	public override void Begin()
	{
		_rest = Model.Transform;
		_elapsed = -BatchIndex * Stagger;
		// Different approach angles for siblings without consuming gameplay randomness.
		_side = (BatchIndex % 2 == 0 ? 1 : -1) * (.76f + .24f * Mathf.Cos(Model.GlobalPosition.X * 3));
		Surface.Acquire(this, "descent", Fade, 1);
		Pose(0);
		Model.ResetPhysicsInterpolation();
	}

	public override bool Advance(double delta)
	{
		bool waiting = _elapsed <= 0;
		_elapsed += (float)delta;
		if (_elapsed <= 0) return false;
		if (waiting) DiveCue?.EmitFrom(this);
		if (_elapsed >= Duration) return true;
		float t = _elapsed / Duration;
		Pose(t);
		Surface.SetAmount(this, 1 - Mathf.SmoothStep(0, MaterializeInPlace ? 1 : .48f, t));
		return false;
	}

	private void Pose(float t)
	{
		if (MaterializeInPlace) return;
		float dive = Mathf.Min(1, t / .78f);
		float settle = Mathf.Max(0, (t - .78f) / .22f);
		float bank = _side * Mathf.Sin(Mathf.Pi * dive);
		float y = Height * (1 - Mathf.SmoothStep(0, .82f, t)) - .32f * Mathf.Sin(Mathf.Pi * settle);
		var roll = new Basis(Vector3.Back, bank * .58f);
		var pitch = new Basis(Vector3.Right, -.48f * Mathf.Sin(Mathf.Tau * dive));
		Model.Transform = new Transform3D(roll * pitch * _rest.Basis,
			_rest.Origin + new Vector3((1 - dive) * _side * 2.3f, y, -1.2f * (1 - dive)));
	}

	public override void Finish()
	{
		Model.Transform = _rest;
		Surface.Release(this);
	}
}