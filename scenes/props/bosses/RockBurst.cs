using System.Collections.Generic;
using Godot;

/// <summary>
/// Rocks blown out of a wall along +Z, with the dust that hides where they came from. The rocks tumble, bounce once or
/// twice and sink into the floor after a while. Cosmetic: they neither hit nor block anything.
/// </summary>
[GlobalClass]
public partial class RockBurst : BurstEffect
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

	private readonly List<(Node3D Node, TumblingPiece Piece)> _rocks = [];

	public override float Life => TumblingPiece.Life(RestSeconds);

	protected override void Begin()
	{
		for (int i = 0; i < Count; i++)
		{
			// Mostly small rocks, a few big ones.
			float size = Mathf.Lerp(Sizes.X, Sizes.Y, Mathf.Pow(GD.Randf(), 2));
			var from = new Vector3(TumblingPiece.Spread(Extents.X), TumblingPiece.Spread(Extents.Y), TumblingPiece.Spread(Extents.Z));
			var node = RockScene.Instantiate<Node3D>();
			AddChild(node);
			node.Transform = new Transform3D(new Basis(TumblingPiece.RandomAxis(), GD.Randf() * Mathf.Tau).Scaled(Vector3.One * size), from);
			// Out of the wall and away from its middle.
			var outward = new Vector3(from.X * .28f + TumblingPiece.Spread(.3f), from.Y * .16f + .25f, 1).Normalized();
			_rocks.Add((node, new TumblingPiece
			{
				Pose = node.Transform, Radius = size * .4f, Spin = (float)GD.RandRange(3.0, 11.0),
				Velocity = outward * Mathf.Lerp(Speeds.Y, Speeds.X, size / Sizes.Y) * (float)GD.RandRange(.6, 1.0),
			}));
		}
		foreach (var dust in Dust) dust.Restart();
		BurstCue?.EmitFrom(this);
	}

	protected override void Advance(float step)
	{
		foreach (var (node, piece) in _rocks)
			if (piece.Step(step, Age, RestSeconds, -FloorDepth)) node.Transform = piece.Pose;
	}

	protected override void End()
	{
		foreach (var (node, _) in _rocks) node.QueueFree();
		_rocks.Clear();
	}
}
