using System.Collections.Generic;
using Godot;

/// <summary>
/// Something standing on the floor that comes apart: its pieces fly away from its middle and tumble to rest. The pieces
/// start within <see cref="Radius"/> around this node, which stands on the floor. Cosmetic: they neither hit nor block.
/// </summary>
[GlobalClass]
public partial class DebrisBurst : BurstEffect
{
	/// <summary>The shapes thrown, in turn.</summary>
	[Export] public Mesh[] Pieces { get; set; } = [];
	/// <summary>Replaces the pieces' own look, for meshes baked without one.</summary>
	[Export] public Material Material { get; set; }
	[Export(PropertyHint.Range, "0,40,1")] public int Count { get; set; } = 10;
	/// <summary>Nodes of the scene that are thrown as they stand, beside the <see cref="Pieces"/>.</summary>
	[Export] public Node3D[] Loose { get; set; } = [];
	[Export(PropertyHint.Range, "0,4,0.05,suffix:m")] public float Radius { get; set; } = .6f;
	/// <summary>Between which heights the pieces start.</summary>
	[Export] public Vector2 Heights { get; set; } = new(.3f, 1f);
	[Export] public Vector2 Sizes { get; set; } = new(.8f, 1.2f);
	/// <summary>Speed away from the middle.</summary>
	[Export] public Vector2 Outward { get; set; } = new(1.5f, 4f);
	/// <summary>Speed off the floor.</summary>
	[Export] public Vector2 Upward { get; set; } = new(2f, 5f);
	[Export] public Vector2 Spins { get; set; } = new(3f, 11f);
	/// <summary>How long the pieces lie before they sink.</summary>
	[Export(PropertyHint.Range, "0,20,0.1,suffix:s")] public float RestSeconds { get; set; } = 3f;

	// One view per shape draws all its pieces at once; a piece is the copy of it with this index.
	private readonly List<MultiMeshInstance3D> _views = [];
	private readonly List<(MultiMesh View, int Index, TumblingPiece Piece)> _pieces = [];
	private readonly List<(Node3D Node, TumblingPiece Piece)> _thrown = [];

	/// <summary>How long until every piece is gone.</summary>
	public override float Life => TumblingPiece.Life(RestSeconds);

	protected override void Begin()
	{
		// Far enough for a piece that flies and bounces all the while it is up.
		float reach = Radius + Outward.Y * 2 + 1;
		var bounds = new Aabb(new Vector3(-reach, -2, -reach), new Vector3(reach * 2, 10, reach * 2));
		for (int shape = 0; shape < Mathf.Min(Pieces.Length, Count); shape++)
			_views.Add(CreateView(Pieces[shape], Material, (Count - shape + Pieces.Length - 1) / Pieces.Length, bounds));
		for (int i = 0; i < Count; i++)
		{
			float size = Between(Sizes);
			// Evenly around, so no side stays empty.
			var away = Vector3.Right.Rotated(Vector3.Up, Mathf.Tau * (i + GD.Randf() * .8f) / Count);
			var pose = new Transform3D(new Basis(TumblingPiece.RandomAxis(), GD.Randf() * Mathf.Tau).Scaled(Vector3.One * size),
				away * Radius * Mathf.Sqrt(GD.Randf()) + Vector3.Up * Between(Heights));
			var extent = Pieces[i % Pieces.Length].GetAabb().Size * size;
			_pieces.Add((_views[i % Pieces.Length].Multimesh, i / Pieces.Length, Throw(pose, away, extent[(int)extent.MinAxisIndex()] * .5f, extent)));
		}
		foreach (var node in Loose)
		{
			node.Reparent(this);
			node.PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
			_thrown.Add((node, Throw(node.Transform, (node.Position.Horizontal() + new Vector3(TumblingPiece.Spread(.1f), 0, .1f)).Normalized(), .1f, Vector3.Zero)));
		}
	}

	private TumblingPiece Throw(Transform3D pose, Vector3 outward, float radius, Vector3 extent) => new()
	{
		Pose = pose, Radius = radius, Extent = extent, Spin = Between(Spins),
		Velocity = outward * Between(Outward) + Vector3.Up * Between(Upward),
	};

	protected override void Advance(float step)
	{
		foreach (var (view, index, piece) in _pieces)
			if (piece.Step(step, Age, RestSeconds, 0)) view.SetInstanceTransform(index, piece.Pose);
		foreach (var (node, piece) in _thrown)
			if (piece.Step(step, Age, RestSeconds, 0)) node.Transform = piece.Pose;
	}

	protected override void End()
	{
		foreach (var view in _views) view.QueueFree();
		foreach (var (node, _) in _thrown) node.QueueFree();
		_views.Clear();
		_pieces.Clear();
		_thrown.Clear();
	}
}
