using Godot;

/// <summary>
/// A chain that hangs from this node: held to a wrist it pulls taut or sags with it, snapped it whips back and swings
/// from its ring until it comes to rest. It only shows once <see cref="Hold"/> is called. Purely visual; it neither
/// holds nor blocks anything.
/// </summary>
[GlobalClass]
public partial class HangingChain : Node3D
{
	[Export] public MultiMeshInstance3D Links { get; set; }
	/// <summary>One-shot sparks where the chain breaks.</summary>
	[Export] public GpuParticles3D Sparks { get; set; }
	/// <summary>From one link's middle to the next.</summary>
	[Export(PropertyHint.Range, "0.05,2,0.01,suffix:m")] public float Pitch { get; set; } = .4f;
	/// <summary>Length of the chain against the way to the wrist when it is put on.</summary>
	[Export(PropertyHint.Range, "1,2,0.01")] public float Slack { get; set; } = 1.05f;
	/// <summary>The wall the chain hangs before, on this node's -Z side.</summary>
	[Export(PropertyHint.Range, "-2,2,0.05,suffix:m")] public float WallDepth { get; set; }

	/// <summary>The round link is drawn out to this many times its width.</summary>
	[Export(PropertyHint.Range, "1,3,0.05")] public float Stretch { get; set; } = 1.4f;

	private const float Gravity = 22f, Damping = .985f, Step = 1 / 60f, SwingSeconds = 7f;
	private const int Passes = 14;
	private Vector3[] _points = [], _last = [];
	private Node3D _wrist;
	private float _pitch, _pending, _swinging;

	/// <summary>Whether it still holds something.</summary>
	public bool IsHolding => IsInstanceValid(_wrist);

	public override void _Ready()
	{
		Links.TopLevel = true;
		Links.GlobalTransform = Transform3D.Identity;
		Links.Visible = false;
		SetProcess(false);
	}

	/// <summary>Chains <paramref name="wrist"/> to this node. The chain hangs still until <see cref="Wake"/>.</summary>
	public void Hold(Node3D wrist)
	{
		_wrist = wrist;
		Vector3 from = GlobalPosition, way = wrist.GlobalPosition - from;
		float length = way.Length() * Slack;
		int count = Mathf.Max(2, Mathf.RoundToInt(length / Pitch));
		_pitch = length / count;
		_points = new Vector3[count + 1];
		for (int i = 0; i <= count; i++) _points[i] = from + way * i / count;
		_last = (Vector3[])_points.Clone();
		// The multimesh of a scene is shared by all its chains.
		var mesh = (MultiMesh)Links.Multimesh.Duplicate();
		mesh.InstanceCount = count;
		Links.Multimesh = mesh;
		Links.Visible = true;
		for (int i = 0; i < 60; i++) Swing(); // Hangs still from the start.
		Draw();
	}

	/// <summary>Lets the chain follow the wrist.</summary>
	public void Wake() => SetProcess(true);

	/// <summary>Breaks the chain at the wrist.</summary>
	public void Snap(bool sparks = true)
	{
		if (!IsHolding) return;
		if (sparks && Sparks != null)
		{
			Sparks.GlobalPosition = _points[^1];
			Sparks.Restart();
		}
		_wrist = null;
		_swinging = SwingSeconds;
		Wake();
		// The pull it was under throws the loose end back.
		Vector3 back = (GlobalPosition - _points[^1]).Normalized() * .16f;
		for (int i = 1; i < _points.Length; i++) _last[i] = _points[i] - back * i / _points.Length;
	}

	public override void _Process(double delta)
	{
		if (!IsHolding)
		{
			if (_wrist != null) Snap(sparks: false);
			_swinging -= (float)delta;
			if (_swinging <= 0) SetProcess(false);
		}
		_pending = Mathf.Min(_pending + (float)delta, Step * 4);
		for (; _pending >= Step; _pending -= Step) Swing();
		Draw();
	}

	private void Swing()
	{
		int end = _points.Length - 1;
		bool held = IsHolding;
		Transform3D here = GlobalTransform, toLocal = here.AffineInverse();
		_points[0] = here.Origin;
		Vector3 wrist = held ? _wrist.GlobalPosition : default;
		for (int i = 1; i <= end; i++)
		{
			Vector3 moved = (_points[i] - _last[i]) * Damping;
			_last[i] = _points[i];
			_points[i] += moved + Vector3.Down * Gravity * Step * Step;
		}
		for (int pass = 0; pass < Passes; pass++)
		{
			if (held) _points[end] = wrist;
			for (int i = 0; i < end; i++)
			{
				Vector3 way = _points[i + 1] - _points[i];
				float length = way.Length();
				if (length < .0001f) continue;
				Vector3 fix = way * ((length - _pitch) / length);
				bool firstFixed = i == 0, lastFixed = held && i + 1 == end;
				if (!firstFixed) _points[i] += fix * (lastFixed ? 1 : .5f);
				if (!lastFixed) _points[i + 1] -= fix * (firstFixed ? 1 : .5f);
			}
		}
		for (int i = 1; i <= end; i++)
		{
			Vector3 local = toLocal * _points[i];
			if (local.Z < WallDepth) _points[i] = here * new Vector3(local.X, local.Y, WallDepth);
		}
	}

	private void Draw()
	{
		for (int i = 0; i + 1 < _points.Length; i++)
		{
			Vector3 way = _points[i + 1] - _points[i];
			Vector3 along = way.LengthSquared() > .000001f ? way.Normalized() : Vector3.Down;
			Vector3 side = along.Cross(Mathf.Abs(along.Y) < .95f ? Vector3.Up : Vector3.Right).Normalized();
			// Every other link is turned a quarter about the chain.
			if (i % 2 == 1) side = along.Cross(side);
			Links.Multimesh.SetInstanceTransform(i, new Transform3D(new Basis(along * Stretch, side, along.Cross(side)), (_points[i] + _points[i + 1]) / 2));
		}
	}
}
