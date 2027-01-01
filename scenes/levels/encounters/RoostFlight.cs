using Godot;

/// <summary>The bats that slept on a roost wake as it breaks, whirl up and are gone into the dark above.</summary>
[GlobalClass]
public partial class RoostFlight : BurstEffect
{
	/// <summary>The sleepers, each with an AnimationPlayer that already flies in its sleep.</summary>
	[Export] public Node3D[] Sleepers { get; set; } = [];
	[Export(PropertyHint.Range, "0.5,5,0.1,suffix:s")] public float FlightSeconds { get; set; } = 1.6f;
	[Export(PropertyHint.Range, "1,20,0.5,suffix:m")] public float FlightHeight { get; set; } = 9;
	[Export(PropertyHint.Range, "0,10,0.1,suffix:m")] public float FlightReach { get; set; } = 3.5f;
	[Export(PropertyHint.Range, "0.5,5,0.1")] public float WingSpeed { get; set; } = 2.2f;

	/// <summary>Each takes off this share of <see cref="FlightSeconds"/> after the last.</summary>
	private const float Stagger = .1f;

	private Transform3D[] _perches = [];

	public override float Life => FlightSeconds * (1 + Stagger * Sleepers.Length);

	protected override void Begin()
	{
		_perches = System.Array.ConvertAll(Sleepers, bat => bat.Transform);
		foreach (var bat in Sleepers)
		{
			bat.PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
			bat.GetNode<AnimationPlayer>("AnimationPlayer").SpeedScale = WingSpeed;
		}
	}

	protected override void Advance(float step)
	{
		for (int i = 0; i < Sleepers.Length; i++)
		{
			// One after the other, each on its own turn of the spiral.
			float t = Mathf.Clamp(Age / FlightSeconds - i * Stagger, 0, 1);
			float angle = Mathf.Tau * i / Sleepers.Length + t * 3.2f, size = 1 - Mathf.SmoothStep(.75f, 1, t);
			var way = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
			var perch = _perches[i];
			var position = perch.Origin + way * FlightReach * t + Vector3.Up * FlightHeight * t * t;
			// It faces along its flight, which runs around as well as out.
			var facing = (way + new Vector3(-way.Z, 0, way.X)).Normalized();
			var turned = Basis.LookingAt(facing, Vector3.Up, useModelFront: true).Scaled(perch.Basis.Scale * Mathf.Max(size, .001f));
			Sleepers[i].Transform = new Transform3D(turned, position);
			Sleepers[i].Visible = t < 1;
		}
	}

	protected override void End() { }
}