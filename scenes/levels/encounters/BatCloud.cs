using Godot;

/// <summary>
/// The young bats of a roost that is breaking up: too small to fight, they burst off it in a cloud and wind upward until
/// the dark swallows them.
/// </summary>
[GlobalClass]
public partial class BatCloud : BurstEffect
{
	private const float Ahead = .03f;

	[Export] public Mesh Newborn { get; set; }
	[Export] public Material Material { get; set; }
	[Export(PropertyHint.Range, "1,150,1")] public int Count { get; set; } = 60;
	[Export] public Vector2 Sizes { get; set; } = new(.8f, 1.5f);
	/// <summary>How far around this node they start.</summary>
	[Export(PropertyHint.Range, "0,3,0.05,suffix:m")] public float Radius { get; set; } = 1;
	/// <summary>How far out they circle by the end.</summary>
	[Export] public Vector2 Reaches { get; set; } = new(3, 6.5f);
	[Export] public Vector2 Climbs { get; set; } = new(4, 9);
	/// <summary>How far around the roost they get.</summary>
	[Export] public Vector2 Turns { get; set; } = new(.5f, 1.2f);
	[Export] public Vector2 FlightSeconds { get; set; } = new(1.6f, 2.8f);
	/// <summary>They take off over this long, most of them at once.</summary>
	[Export(PropertyHint.Range, "0,3,0.05,suffix:s")] public float PourSeconds { get; set; } = .7f;

	private struct Flyer
	{
		public Vector3 From;
		public float Wait, Seconds, Size, Reach, Climb, Turn, Phase;

		/// <summary>Where it is, <paramref name="t"/> of the way: straight off at first, then around and up.</summary>
		public readonly Vector3 At(float t)
		{
			var way = From.Horizontal().Normalized().Rotated(Vector3.Up, Turn * Mathf.Tau * t * t);
			float reach = Mathf.Lerp(From.Horizontal().Length(), Reach, 1 - (1 - t) * (1 - t));
			return way * reach + Vector3.Up * (From.Y + Climb * t * t + .25f * Mathf.Sin((t * 3 + Phase) * Mathf.Tau) * t);
		}
	}

	private MultiMeshInstance3D _view;
	private Flyer[] _flyers;

	public override float Life => PourSeconds + FlightSeconds.Y;

	protected override void Begin()
	{
		_flyers = new Flyer[Count];
		float side = Reaches.Y * 2 + 2;
		_view = CreateView(Newborn, Material, Count, new Aabb(new(-side / 2, -2, -side / 2), new(side, Climbs.Y + 4, side)), customData: true);
		for (int i = 0; i < Count; i++)
		{
			_flyers[i] = new Flyer
			{
				From = Vector3.Right.Rotated(Vector3.Up, Mathf.Tau * GD.Randf()) * Radius * (.2f + .8f * GD.Randf()) + Vector3.Up * TumblingPiece.Spread(Radius * .6f),
				Wait = PourSeconds * GD.Randf() * GD.Randf(), Seconds = Between(FlightSeconds), Size = Between(Sizes), Reach = Between(Reaches),
				Climb = Between(Climbs), Turn = Between(Turns) * (i % 3 == 0 ? -1 : 1), Phase = GD.Randf(),
			};
			_view.Multimesh.SetInstanceCustomData(i, new Color(_flyers[i].Phase, 0, 0));
		}
	}

	protected override void Advance(float step)
	{
		for (int i = 0; i < _flyers.Length; i++)
		{
			ref readonly var flyer = ref _flyers[i];
			float t = Mathf.Clamp((Age - flyer.Wait) / flyer.Seconds, 0, 1);
			float size = flyer.Size * Mathf.SmoothStep(0, .08f, t) * (1 - Mathf.SmoothStep(.75f, 1, t));
			var at = flyer.At(t);
			var facing = Basis.LookingAt(flyer.At(t + Ahead) - at, Vector3.Up, useModelFront: true);
			_view.Multimesh.SetInstanceTransform(i, new Transform3D(facing.Scaled(Vector3.One * Mathf.Max(size, .001f)), at));
		}
	}

	protected override void End() => _view.QueueFree();
}
