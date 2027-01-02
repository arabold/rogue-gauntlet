using Godot;

/// <summary>Applies bounded feedback offsets to one unanimated visual root; gameplay bodies stay fixed.</summary>
[GlobalClass]
public partial class CombatVisualMotionComponent : Node
{
	/// <summary>Radians a recoiling body leans back per metre it is knocked.</summary>
	private const float RecoilLean = .6f;
	/// <summary>Shudders a second while a struck body is held.</summary>
	private const float ShudderRate = 30;
	/// <summary>The share of its throw a killed body has moved while it is still held.</summary>
	private const float HeldThrow = .25f;
	/// <summary>How high a killed body flies per metre it is thrown.</summary>
	private const float ThrowRise = .35f;
	private Vector3 _baseline;
	private Basis _baselineBasis = Basis.Identity;
	private Vector3 _offset;
	private Vector3 _recoil;
	private Vector3 _recoilTarget;
	private float _recoilRemaining;
	private float _recoilDuration;
	private float _holdRemaining;
	private bool _staysThrown;
	private double _poseHeld;
	private bool _holdsPose;
	private Vector3 _joltDirection;
	private float _joltRemaining;
	private float _joltStrength;
	private bool _enabled = true;

	[Export] public Node3D Actor { get; set; }
	[Export] public Node3D VisualOffsetRoot { get; set; }
	/// <summary>Optional: the animation a struck body freezes in for its hold. It catches up afterwards, so the pose never lags the gameplay.</summary>
	[Export] public AnimationMixer Animation { get; set; }
	[Export]
	public bool Enabled
	{
		get => _enabled;
		set { _enabled = value; if (!value) Clear(); }
	}
	/// <summary>How high a <see cref="Jolt"/> throws the body off its feet.</summary>
	[Export(PropertyHint.Range, "0,1,0.01,suffix:m")] public float JoltHeight { get; set; } = .24f;
	/// <summary>How far a <see cref="Jolt"/> throws the body away from the blow before it settles back.</summary>
	[Export(PropertyHint.Range, "0,1,0.01,suffix:m")] public float JoltDistance { get; set; } = .32f;
	/// <summary>How far a <see cref="Jolt"/> tips the body back, pivoting on its feet.</summary>
	[Export(PropertyHint.Range, "0,45,0.5,suffix:°")] public float JoltTilt { get; set; } = 16f;
	[Export(PropertyHint.Range, "0.05,1.5,0.01,suffix:s")] public float JoltDuration { get; set; } = .5f;

	public override void _Ready()
	{
		if (VisualOffsetRoot == null)
		{
			GD.PushWarning($"{Name}: no visual offset root is assigned; cosmetic motion is disabled.");
			SetProcess(false);
			return;
		}
		_baseline = VisualOffsetRoot.Position;
		_baselineBasis = VisualOffsetRoot.Basis;
		VisualOffsetRoot.Position = _baseline;
		SetProcess(false);
	}

	public override void _Process(double delta)
	{
		if (_recoilRemaining <= 0 && _joltRemaining <= 0 || !GodotObject.IsInstanceValid(VisualOffsetRoot)) return;
		float step = (float)delta;
		StepRecoil(step);
		Vector3 jolt = StepJolt(step, out Basis lean);
		if (!_staysThrown && _recoil.LengthSquared() > .000001f)
			lean = new Basis(Vector3.Up.Cross(_recoil).Normalized(), _recoil.Length() * RecoilLean) * lean;
		_offset = _recoil + jolt;
		VisualOffsetRoot.Position = _baseline + _offset;
		VisualOffsetRoot.Basis = lean * _baselineBasis;
		if (_recoilRemaining > 0 || _joltRemaining > 0) return;
		if (_staysThrown) SetProcess(false);
		else Clear();
	}

	private void StepRecoil(float step)
	{
		if (_holdRemaining > 0)
		{
			_holdRemaining = Mathf.Max(0, _holdRemaining - step);
			_poseHeld += step;
			_recoil = _recoilTarget * (_staysThrown ? HeldThrow : 1) * (.7f + .3f * Mathf.Cos(_holdRemaining * ShudderRate * Mathf.Tau));
			if (_holdRemaining <= 0) ReleasePose();
		}
		else if (_recoilRemaining > 0)
		{
			_recoilRemaining = Mathf.Max(0, _recoilRemaining - step);
			float left = _recoilRemaining / _recoilDuration;
			// The blow throws the body back at once; it eases home, unless it was killed and lands where it was thrown.
			_recoil = _staysThrown ? _recoilTarget * Mathf.Lerp(1, HeldThrow, left * left) + Vector3.Up * (_recoilTarget.Length() * ThrowRise * Mathf.Sin(Mathf.Pi * left))
				: _recoilTarget * (left * left);
		}
	}

	private Vector3 StepJolt(float step, out Basis lean)
	{
		lean = Basis.Identity;
		if (_joltRemaining <= 0) return Vector3.Zero;
		_joltRemaining = Mathf.Max(0, _joltRemaining - step);
		float t = 1 - _joltRemaining / JoltDuration;
		// Off its feet for the first part, landing before the throw settles back to where the body stands.
		float lift = Mathf.Sin(Mathf.Pi * Mathf.Min(t / .62f, 1));
		float thrown = Mathf.Sin(Mathf.Pi * t);
		Vector3 jolt = (_joltDirection * JoltDistance * thrown + Vector3.Up * JoltHeight * lift) * _joltStrength;
		Vector3 axis = Vector3.Up.Cross(_joltDirection);
		if (axis.LengthSquared() > .0001f) lean = new Basis(axis.Normalized(), Mathf.DegToRad(JoltTilt) * thrown * _joltStrength);
		return jolt;
	}

	/// <summary>
	/// Throws the body a killing blow struck <paramref name="distance"/> metres off its feet, after the same freeze as a
	/// <see cref="Recoil"/>; it stays where it lands. Only the visual moves, so the caller keeps it out of walls.
	/// </summary>
	public bool Throw(Vector3 worldDirection, float distance, float duration, float hold)
	{
		if (!Recoil(worldDirection, distance, duration, hold)) return false;
		_staysThrown = true;
		return true;
	}

	/// <summary>
	/// Knocks the body back <paramref name="distance"/> metres at once; it freezes and shudders there for
	/// <paramref name="hold"/> seconds, then eases home over <paramref name="duration"/>. Only the visual moves.
	/// </summary>
	public bool Recoil(Vector3 worldDirection, float distance, float duration, float hold = 0)
	{
		if (!Enabled || VisualOffsetRoot == null || distance <= 0 || duration <= 0
			|| !TryLocalDirection(worldDirection, out Vector3 direction)) return false;
		_staysThrown = false;
		_recoilTarget = direction * distance;
		_recoilDuration = duration;
		_recoilRemaining = duration;
		_holdRemaining = Mathf.Max(0, hold);
		if (_holdRemaining > 0) HoldPose();
		else ReleasePose();
		SetProcess(true);
		return true;
	}

	/// <summary>
	/// Throws the body off its feet away from a blow through the ground (a tremor's wave) or a body's crash: it hops, tips back and lands
	/// where it stands. <paramref name="strength"/> scales the throw. Only the visual moves.
	/// </summary>
	public bool Jolt(Vector3 worldDirection, float strength = 1)
	{
		if (!Enabled || VisualOffsetRoot == null || strength <= 0 || JoltDuration <= 0
			|| !TryLocalDirection(worldDirection, out Vector3 direction)) return false;
		_joltDirection = direction;
		_joltStrength = strength;
		_joltRemaining = JoltDuration;
		SetProcess(true);
		return true;
	}

	/// <summary>
	/// Stops the animation's own frame processing. Changing its callback mode or <c>Active</c> instead would restart a
	/// tree's state machine from <c>Start</c>, which has a struck skeleton climb out of the ground again.
	/// </summary>
	private void HoldPose()
	{
		if (_holdsPose || !GodotObject.IsInstanceValid(Animation) || !Animation.Active || !Animation.IsProcessingInternal()) return;
		_holdsPose = true;
		_poseHeld = 0;
		Animation.SetProcessInternal(false);
	}

	/// <summary>Runs the animation on by the time it was held, unless a status has stopped it or another pose has stopped or restarted it meanwhile.</summary>
	private void ReleasePose()
	{
		if (!_holdsPose) return;
		_holdsPose = false;
		if (!GodotObject.IsInstanceValid(Animation) || !Animation.Active || Animation.IsProcessingInternal()) return;
		Animation.SetProcessInternal(true);
		if (Animation.IsInsideTree() && Animation.CanProcess()) Animation.Advance(_poseHeld);
	}

	/// <summary>Return only anchors under the visual root to their gameplay position.</summary>
	public Vector3 UnshiftedWorldPosition(Node3D anchor)
	{
		if (!GodotObject.IsInstanceValid(anchor) || !GodotObject.IsInstanceValid(VisualOffsetRoot)
			|| !VisualOffsetRoot.IsAncestorOf(anchor)) return anchor?.GlobalPosition ?? Vector3.Zero;
		var parent = VisualOffsetRoot.GetParent<Node3D>();
		Vector3 shift = parent == null ? _offset : parent.GlobalBasis * _offset;
		return anchor.GlobalPosition - shift;
	}

	public void Clear()
	{
		_recoilRemaining = _holdRemaining = _joltRemaining = 0;
		_staysThrown = false;
		ReleasePose();
		_offset = _recoil = Vector3.Zero;
		SetProcess(false);
		// Before _Ready no baseline is captured yet, and the root still holds its authored pose.
		if (!IsNodeReady() || !GodotObject.IsInstanceValid(VisualOffsetRoot)) return;
		VisualOffsetRoot.Position = _baseline;
		VisualOffsetRoot.Basis = _baselineBasis;
	}

	/// <summary>The flat direction in the visual root's parent space, so offsets follow the actor as it turns.</summary>
	private bool TryLocalDirection(Vector3 worldDirection, out Vector3 direction)
	{
		worldDirection.Y = 0;
		direction = Vector3.Zero;
		if (worldDirection.LengthSquared() < 0.0001f) return false;
		var parent = VisualOffsetRoot.GetParent<Node3D>();
		direction = parent == null ? worldDirection.Normalized() : parent.GlobalBasis.Inverse() * worldDirection.Normalized();
		return true;
	}
}
