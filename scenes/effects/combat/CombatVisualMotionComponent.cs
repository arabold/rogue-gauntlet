using Godot;

/// <summary>Applies bounded feedback offsets to one unanimated visual root; gameplay bodies stay fixed.</summary>
[GlobalClass]
public partial class CombatVisualMotionComponent : Node
{
	private Vector3 _baseline;
	private Basis _baselineBasis = Basis.Identity;
	private Vector3 _offset;
	private Vector3 _recoil;
	private Vector3 _recoilStart;
	private Vector3 _recoilTarget;
	private float _recoilRemaining;
	private float _recoilDuration;
	private Vector3 _joltDirection;
	private float _joltRemaining;
	private float _joltStrength;
	private bool _enabled = true;

	[Export] public Node3D Actor { get; set; }
	[Export] public Node3D VisualOffsetRoot { get; set; }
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
		if (_recoilRemaining > 0)
		{
			_recoilRemaining = Mathf.Max(0, _recoilRemaining - step);
			float t = _recoilDuration <= 0 ? 1 : 1 - _recoilRemaining / _recoilDuration;
			// A recoil eases out to its offset, then snaps back once it ends.
			_recoil = _recoilRemaining > 0 ? _recoilStart.Lerp(_recoilTarget, Mathf.Clamp(t, 0, 1)) : Vector3.Zero;
		}
		Vector3 jolt = Vector3.Zero;
		Basis lean = Basis.Identity;
		if (_joltRemaining > 0)
		{
			_joltRemaining = Mathf.Max(0, _joltRemaining - step);
			float t = 1 - _joltRemaining / JoltDuration;
			// Off its feet for the first part, landing before the throw settles back to where the body stands.
			float lift = Mathf.Sin(Mathf.Pi * Mathf.Min(t / .62f, 1));
			float thrown = Mathf.Sin(Mathf.Pi * t);
			jolt = (_joltDirection * JoltDistance * thrown + Vector3.Up * JoltHeight * lift) * _joltStrength;
			Vector3 axis = Vector3.Up.Cross(_joltDirection);
			if (axis.LengthSquared() > .0001f) lean = new Basis(axis.Normalized(), Mathf.DegToRad(JoltTilt) * thrown * _joltStrength);
		}
		_offset = _recoil + jolt;
		VisualOffsetRoot.Position = _baseline + _offset;
		VisualOffsetRoot.Basis = lean * _baselineBasis;
		if (_recoilRemaining <= 0 && _joltRemaining <= 0) Clear();
	}

	public bool Recoil(Vector3 worldDirection, float distance, float duration)
	{
		if (!Enabled || VisualOffsetRoot == null || distance <= 0 || duration <= 0
			|| !TryLocalDirection(worldDirection, out Vector3 direction)) return false;
		_recoilStart = _recoil;
		_recoilTarget = _recoil + direction * distance;
		_recoilDuration = duration;
		_recoilRemaining = duration;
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
		_recoilRemaining = _joltRemaining = 0;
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
