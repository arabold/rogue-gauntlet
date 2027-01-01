using Godot;

/// <summary>
/// Torn scraps of web that fly off, are caught by the air at once and drift down, shrinking to nothing. Playing it again
/// throws the same scraps anew.
/// </summary>
[GlobalClass]
public partial class SilkBurst : BurstEffect
{
	private const float Drag = 3.2f, Fall = 2.2f;

	[Export] public Mesh Scrap { get; set; }
	[Export] public Material Material { get; set; }
	[Export(PropertyHint.Range, "1,80,1")] public int Count { get; set; } = 16;
	[Export(PropertyHint.Range, "0,3,0.05,suffix:m")] public float Radius { get; set; } = .5f;
	/// <summary>Where they fly, in this node's space; they scatter around it by <see cref="Spread"/>.</summary>
	[Export] public Vector3 Heading { get; set; } = Vector3.Up;
	/// <summary>0 keeps them on the heading, 1 sends them every way.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float Spread { get; set; } = .6f;
	[Export] public Vector2 Speeds { get; set; } = new(4, 9);
	[Export] public Vector2 Sizes { get; set; } = new(.6f, 1.3f);
	[Export(PropertyHint.Range, "0.2,6,0.1,suffix:s")] public float Seconds { get; set; } = 1.8f;

	private struct Piece
	{
		public Vector3 At, Velocity, Axis;
		public Basis Turn;
		public float Size, Spin, Seconds;
	}

	private MultiMeshInstance3D _view;
	private Piece[] _pieces;
	private Vector3 _middle;

	public override float Life => Seconds;

	protected override void Begin()
	{
		if (_view == null)
		{
			_middle = Scrap.GetAabb().GetCenter();
			_pieces = new Piece[Count];
			_view = CreateView(Scrap, Material, Count, new Aabb(new(-6, -3, -6), new(12, 10, 12)));
		}
		for (int i = 0; i < Count; i++)
		{
			var way = Heading.Normalized().Lerp(TumblingPiece.RandomDirection(), Spread).Normalized();
			_pieces[i] = new Piece
			{
				At = TumblingPiece.RandomDirection() * Radius * GD.Randf(), Velocity = way * Between(Speeds), Axis = TumblingPiece.RandomDirection(),
				Turn = new Basis(TumblingPiece.RandomDirection(), GD.Randf() * Mathf.Tau), Size = Between(Sizes),
				Spin = (float)GD.RandRange(2, 9), Seconds = Seconds * (float)GD.RandRange(.6f, 1),
			};
		}
		_view.Visible = true;
	}

	protected override void Advance(float step)
	{
		float slow = Mathf.Exp(-Drag * step);
		for (int i = 0; i < _pieces.Length; i++)
		{
			ref var piece = ref _pieces[i];
			piece.Velocity = piece.Velocity * slow + Vector3.Down * Fall * step;
			piece.At += piece.Velocity * step;
			piece.Turn = new Basis(piece.Axis, piece.Spin * Mathf.Max(.15f, 1 - Age / piece.Seconds) * step) * piece.Turn;
			float size = piece.Size * (1 - Mathf.SmoothStep(.55f, 1, Age / piece.Seconds));
			var basis = piece.Turn.Orthonormalized().Scaled(Vector3.One * Mathf.Max(size, .001f));
			_view.Multimesh.SetInstanceTransform(i, new Transform3D(basis, piece.At - basis * _middle));
		}
	}

	protected override void End() => _view.Visible = false;
}
