using Godot;

/// <summary>
/// A stretch of plain rock that stands before a set piece until something breaks out of it. The set piece is hidden
/// while the rock is up; the burst swaps the two behind flying rocks and dust, so nobody sees the change. The rock only
/// exists once <see cref="Raise"/> is called: a floor whose gatekeeper is gone shows the broken place from the start.
/// Purely visual.
/// </summary>
[GlobalClass]
public partial class BreakableWall : Node3D
{
	/// <summary>The unbroken rock, standing in the same place as what it hides.</summary>
	[Export] public PackedScene RockScene { get; set; }
	/// <summary>What the rock hides until it bursts.</summary>
	[Export] public Node3D[] Hidden { get; set; } = [];
	/// <summary>Rocks and dust thrown out along +Z.</summary>
	[Export] public RockBurst Burst { get; set; }
	/// <summary>Dust shaken off the crest while something stirs inside.</summary>
	[Export] public PackedScene DustScene { get; set; }
	/// <summary>Where the dust runs down: the foot of the rock face, in front of it.</summary>
	[Export] public Vector3[] DustFeet { get; set; } = [];
	/// <summary>How far the rock jolts at full strength.</summary>
	[Export(PropertyHint.Range, "0,0.5,0.01,suffix:m")] public float Jolt { get; set; } = .09f;

	/// <summary>How long the dust has to cover the rock before it is gone.</summary>
	[Export(PropertyHint.Range, "0,1,0.01,suffix:s")] public float CoverSeconds { get; set; } = .22f;

	private Node3D _rock;
	private float _covering;

	/// <summary>Whether the rock still stands.</summary>
	public bool IsStanding => _rock != null;

	public override void _Ready() => SetProcess(false);

	public override void _Process(double delta)
	{
		_covering -= (float)delta;
		if (_covering <= 0) Open();
	}

	/// <summary>Puts the unbroken rock up.</summary>
	public void Raise()
	{
		if (IsStanding) return;
		_rock = RockScene.Instantiate<Node3D>();
		AddChild(_rock);
		Show(broken: false);
	}

	/// <summary>Shakes the rock, from still at a <paramref name="strength"/> of 0 to its full jolt at 1.</summary>
	public void Shake(float strength, float seconds)
	{
		if (IsStanding)
			_rock.Position = new Vector3(Mathf.Sin(seconds * 71), Mathf.Sin(seconds * 53) * .4f, Mathf.Sin(seconds * 97)) * Jolt * strength;
	}

	/// <summary>Lets dust run down the face at one of <see cref="DustFeet"/>.</summary>
	public void ShedDust(int foot, float strength)
	{
		if (DustFeet.Length == 0) return;
		ScenePool.Spawn<WallDust>(DustScene, this).Play(ToGlobal(DustFeet[foot % DustFeet.Length]), GlobalBasis.Z, strength);
	}

	/// <summary>Blows the rock apart; what it hid shows once the dust covers the change.</summary>
	public void Break()
	{
		if (!IsStanding) return;
		Burst.Play();
		_covering = CoverSeconds;
		SetProcess(true);
	}

	/// <summary>Takes the rock away without the spectacle.</summary>
	public void Open()
	{
		SetProcess(false);
		if (!IsStanding) return;
		_rock.QueueFree();
		_rock = null;
		Show(broken: true);
	}

	private void Show(bool broken)
	{
		foreach (var node in Hidden) node.Visible = broken;
	}
}
