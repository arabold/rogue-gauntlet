using System.Collections.Generic;
using Godot;

/// <summary>
/// Rocks blown out of a wall along +Z, with the dust that hides where they came from. The rocks tumble, bounce once or
/// twice and sink into the floor after a while. Cosmetic: they neither hit nor block anything.
/// </summary>
[GlobalClass]
public partial class RockBurst : Node3D
{
	[Export] public PackedScene RockScene { get; set; }
	[Export(PropertyHint.Range, "1,60,1")] public int Count { get; set; } = 26;
	/// <summary>The part of the wall that comes apart, around this node.</summary>
	[Export] public Vector3 Extents { get; set; } = new(3.4f, 3.2f, .5f);
	[Export] public Vector2 Sizes { get; set; } = new(.25f, 1.1f);
	[Export] public Vector2 Speeds { get; set; } = new(3f, 9f);
	/// <summary>How far below this node the floor lies.</summary>
	[Export(PropertyHint.Range, "0,10,0.1,suffix:m")] public float FloorDepth { get; set; } = 3.6f;
	/// <summary>How long the rocks lie before they sink.</summary>
	[Export(PropertyHint.Range, "0,20,0.1,suffix:s")] public float RestSeconds { get; set; } = 4f;
	/// <summary>One-shot dust, started with the burst.</summary>
	[Export] public GpuParticles3D[] Dust { get; set; } = [];

	[Export] public SoundCueProfile BurstCue { get; set; }

	private const float Gravity = 17f, SinkSeconds = 1.6f;
	private readonly List<Rock> _rocks = [];
	private float _age;

	private sealed class Rock
	{
		public Node3D Node;
		public Vector3 Velocity, Axis;
		public float Spin, Radius;
	}

	public override void _Ready() => SetProcess(false);

	public void Play()
	{
		_age = 0;
		for (int i = 0; i < Count; i++)
		{
			// Mostly small rocks, a few big ones.
			float size = Mathf.Lerp(Sizes.X, Sizes.Y, Mathf.Pow(GD.Randf(), 2));
			var from = new Vector3(Spread(Extents.X), Spread(Extents.Y), Spread(Extents.Z));
			var node = RockScene.Instantiate<Node3D>();
			AddChild(node);
			node.Transform = new Transform3D(new Basis(RandomAxis(), GD.Randf() * Mathf.Tau).Scaled(Vector3.One * size), from);
			// Out of the wall and away from its middle.
			var outward = new Vector3(from.X * .28f + Spread(.3f), from.Y * .16f + .25f, 1).Normalized();
			_rocks.Add(new Rock
			{
				Node = node, Radius = size * .4f, Axis = RandomAxis(), Spin = (float)GD.RandRange(3.0, 11.0),
				Velocity = outward * Mathf.Lerp(Speeds.Y, Speeds.X, size / Sizes.Y) * (float)GD.RandRange(.6, 1.0),
			});
		}
		foreach (var dust in Dust) dust.Restart();
		if (BurstCue != null) SignalBus.EmitWorldSoundEmitted(BurstCue, this, GlobalPosition);
		SetProcess(true);
	}

	public override void _Process(double delta)
	{
		float step = (float)delta;
		_age += step;
		foreach (var rock in _rocks)
		{
			var position = rock.Node.Position;
			float ground = rock.Radius - FloorDepth;
			if (_age > RestSeconds) ground -= rock.Radius * 3 * Mathf.SmoothStep(0, 1, (_age - RestSeconds) / SinkSeconds);
			rock.Velocity.Y -= Gravity * step;
			position += rock.Velocity * step;
			if (position.Y <= ground)
			{
				position.Y = ground;
				rock.Velocity = rock.Velocity.Y < -2 ? new Vector3(rock.Velocity.X * .55f, -rock.Velocity.Y * .28f, rock.Velocity.Z * .55f) : Vector3.Zero;
				rock.Spin *= rock.Velocity == Vector3.Zero ? 0 : .5f;
			}
			rock.Node.Position = position;
			rock.Node.Basis = new Basis(rock.Axis, rock.Spin * step) * rock.Node.Basis;
		}
		if (_age < RestSeconds + SinkSeconds) return;
		foreach (var rock in _rocks) rock.Node.QueueFree();
		_rocks.Clear();
		SetProcess(false);
	}

	private static float Spread(float extent) => (float)GD.RandRange(-extent, extent);
	private static Vector3 RandomAxis() => new Vector3(Spread(1), Spread(1), Spread(1) + 1.01f).Normalized();
}
