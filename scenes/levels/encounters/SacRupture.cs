using Godot;

/// <summary>
/// A silk sac splitting from its crown down: its walls peel open in flaps, drop to the floor and lie there until they fall
/// apart. The flaps are two shapes baked into its meshes (`asset-studio/godot/build_sac_rupture.gd`): peeled open, and lying.
/// </summary>
[GlobalClass]
public partial class SacRupture : BurstEffect
{
	private static readonly StringName Opacity = "opacity";
	private const int Open = 0, Lying = 1;
	// Falls after which the flaps have stopped flopping.
	private const float Settled = 3;

	/// <summary>The felted wall.</summary>
	[Export] public MeshInstance3D Wall { get; set; }
	/// <summary>The threads wound over it, which let go one by one in the end.</summary>
	[Export] public MeshInstance3D Threads { get; set; }
	[Export(PropertyHint.Range, "0.05,2,0.01,suffix:s")] public float PeelSeconds { get; set; } = .2f;
	[Export(PropertyHint.Range, "0.05,2,0.01,suffix:s")] public float DropSeconds { get; set; } = .45f;
	[Export(PropertyHint.Range, "0,10,0.1,suffix:s")] public float LieSeconds { get; set; } = 2;
	[Export(PropertyHint.Range, "0.1,5,0.1,suffix:s")] public float DecaySeconds { get; set; } = 1.6f;

	public override float Life => PeelSeconds + DropSeconds + LieSeconds + DecaySeconds;

	public override void _Ready()
	{
		base._Ready();
		Visible = false;
	}

	protected override void Begin()
	{
		PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
		Visible = true;
	}

	protected override void Advance(float step)
	{
		float peel = Mathf.Clamp(Age / PeelSeconds, 0, 1), fall = Mathf.Max(0, (Age - PeelSeconds) / DropSeconds);
		peel = 1 - (1 - peel) * (1 - peel);
		// It falls faster and faster, and the flaps flop once as they land.
		float lie = fall < 1 ? fall * fall : 1 - .09f * Mathf.Exp(-(fall - 1) * 3) * Mathf.Abs(Mathf.Sin((fall - 1) * 6));
		float decay = Mathf.Clamp((Age - PeelSeconds - DropSeconds - LieSeconds) / DecaySeconds, 0, 1);
		if (fall < Settled)
		{
			Shape(Wall, peel, lie);
			Shape(Threads, peel, lie);
		}
		Threads.SetInstanceShaderParameter(Opacity, 1 - decay);
		// The wall shrivels into the floor under them.
		Wall.Scale = new Vector3(1 - .25f * decay, Mathf.Max(1 - decay, .01f), 1 - .25f * decay);
		Wall.Position = Vector3.Down * (.12f * decay);
	}

	private static void Shape(MeshInstance3D mesh, float peel, float lie)
	{
		mesh.SetBlendShapeValue(Open, peel * (1 - lie));
		mesh.SetBlendShapeValue(Lying, peel * lie);
	}

	protected override void End() => Visible = false;
}
