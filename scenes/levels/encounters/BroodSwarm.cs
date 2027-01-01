using Godot;

/// <summary>
/// The newborn a dying nest is still full of: far too small to fight, they pour out, drop to the floor and run off
/// every way until the dark or the foot of a wall swallows them.
/// </summary>
[GlobalClass]
public partial class BroodSwarm : BurstEffect
{
	private const float Gravity = 14, VanishSeconds = .25f;
	// How many ways it feels for walls; each newborn goes by the nearer wall of the two ways beside its own.
	private const int Feelers = 16;

	[Export] public Mesh Newborn { get; set; }
	[Export] public Material Material { get; set; }
	[Export(PropertyHint.Range, "1,150,1")] public int Count { get; set; } = 70;
	[Export] public Vector2 Sizes { get; set; } = new(.7f, 1.3f);
	/// <summary>How far around this node, and between which heights, they come out.</summary>
	[Export(PropertyHint.Range, "0,3,0.05,suffix:m")] public float Radius { get; set; } = .8f;
	[Export] public Vector2 Heights { get; set; } = new(.3f, 2.2f);
	/// <summary>Running speed.</summary>
	[Export] public Vector2 Speeds { get; set; } = new(2.6f, 5.2f);
	/// <summary>How far they get.</summary>
	[Export] public Vector2 Reaches { get; set; } = new(3.5f, 8);
	/// <summary>They come out over this long, most of them at once.</summary>
	[Export(PropertyHint.Range, "0,3,0.05,suffix:s")] public float PourSeconds { get; set; } = .8f;

	private struct Runner
	{
		public Vector3 At, Way, Velocity;
		public float Wait, Size, Speed, Left, Phase, Gone;
		public bool Landed;
	}

	private MultiMeshInstance3D _view;
	private Runner[] _runners;

	public override float Life => PourSeconds + Reaches.Y / Speeds.X + 1 + VanishSeconds;

	protected override void Begin()
	{
		_runners = new Runner[Count];
		_view = CreateView(Newborn, Material, Count, new Aabb(new(-Reaches.Y - 2, -1, -Reaches.Y - 2), new(Reaches.Y * 2 + 4, 6, Reaches.Y * 2 + 4)), customData: true);
		_view.TopLevel = true;
		_view.GlobalTransform = new Transform3D(Basis.Identity, GlobalPosition);
		var space = GetWorld3D().DirectSpaceState;
		var from = GlobalPosition + Vector3.Up * .4f;
		using var ray = PhysicsRayQueryParameters3D.Create(from, from, WorldSight.Walls);
		var room = new float[Feelers];
		for (int i = 0; i < Feelers; i++)
		{
			ray.To = from + Vector3.Right.Rotated(Vector3.Up, Mathf.Tau * i / Feelers) * Reaches.Y;
			var wall = space.IntersectRay(ray);
			room[i] = wall.Count > 0 ? Mathf.Max(.2f, from.DistanceTo(wall["position"].AsVector3()) - .1f) : Reaches.Y;
		}
		for (int i = 0; i < Count; i++)
		{
			float turn = (i + GD.Randf()) / Count * 7 % 1;
			var way = Vector3.Right.Rotated(Vector3.Up, Mathf.Tau * turn);
			int feeler = (int)(turn * Feelers) % Feelers;
			// Through no wall: the ones that would reach it are gone at its foot.
			float reach = Mathf.Min(Between(Reaches), Mathf.Min(room[feeler], room[(feeler + 1) % Feelers]));
			float start = Mathf.Min(Radius * Mathf.Sqrt(GD.Randf()), reach);
			_runners[i] = new Runner
			{
				At = way * start + Vector3.Up * Between(Heights), Way = way,
				Velocity = way * (float)GD.RandRange(1.5, 4.5) + Vector3.Up * (float)GD.RandRange(.5, 4),
				Wait = PourSeconds * GD.Randf() * GD.Randf(), Size = Between(Sizes),
				Speed = Between(Speeds), Left = reach - start, Phase = GD.Randf(),
			};
			_view.Multimesh.SetInstanceTransform(i, Nowhere);
			_view.Multimesh.SetInstanceCustomData(i, new Color(_runners[i].Phase, 0, 0));
		}
	}

	private static Transform3D Nowhere => new(Basis.FromScale(Vector3.One * .001f), Vector3.Down);

	protected override void Advance(float step)
	{
		for (int i = 0; i < _runners.Length; i++)
		{
			ref var runner = ref _runners[i];
			if (Age < runner.Wait || runner.Gone >= VanishSeconds) continue;
			var way = runner.Way;
			if (!runner.Landed)
			{
				runner.Velocity += Vector3.Down * Gravity * step;
				runner.At += runner.Velocity * step;
				runner.Left -= runner.Velocity.Horizontal().Length() * step;
				if (runner.Left <= 0) runner.Velocity = runner.Velocity with { X = 0, Z = 0 };
				if (runner.At.Y <= 0)
				{
					runner.At.Y = 0;
					runner.Landed = true;
				}
			}
			else if (runner.Left > 0)
			{
				// Never straight: it darts from side to side.
				way = way.Rotated(Vector3.Up, .7f * Mathf.Sin(Age * 5 + runner.Phase * 40));
				runner.At += way * runner.Speed * step;
				runner.Left -= runner.Speed * way.Dot(runner.Way) * step;
			}
			else runner.Gone += step;
			float size = Mathf.Max(runner.Size * (1 - runner.Gone / VanishSeconds), .001f);
			_view.Multimesh.SetInstanceTransform(i, new Transform3D(Basis.LookingAt(way, Vector3.Up, true).Scaled(Vector3.One * size), runner.At));
		}
	}

	protected override void End() => _view.QueueFree();
}
