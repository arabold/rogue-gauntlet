using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Clears a hanging prop (a chandelier, a cage on a chain) out of the way while it would hide the hero. The game looks
/// down at an angle, so a piece overhead covers the floor well behind it: the test runs along the line of sight from the
/// hero to the camera, which takes in the hero standing right underneath too. A faded piece is hidden, so it costs
/// nothing to draw; its light stays, so the room does not flicker. At rest every mesh keeps its own surface.
/// </summary>
[GlobalClass]
public partial class HangingPropComponent : Node
{
	private const double CheckInterval = .1;
	private const float FadeSeconds = .25f;
	/// <summary>The hero's middle, the point that has to stay in view.</summary>
	private const float HeroHeight = 1.1f;
	private static readonly StringName PlayerGroup = "player";
	private static readonly StringName Opacity = "opacity";

	/// <summary>Everything that fades: the model, its chain and its flames.</summary>
	[Export] public Node3D Visual { get; set; }
	/// <summary>The part of <see cref="Visual"/> that wears its own opaque surface until it fades; none when all of it already fades out overhead.</summary>
	[Export] public Node3D Body { get; set; }
	/// <summary>Flames, which have no opacity of their own and go out of sight as soon as the piece starts to fade.</summary>
	[Export] public Node3D Flames { get; set; }
	/// <summary>Worn by <see cref="Body"/>'s meshes only while fading, so the piece is opaque the rest of the time.</summary>
	[Export] public ShaderMaterial FadeMaterial { get; set; }
	/// <summary>How far from the chain the piece may hide the hero, with some margin around the model.</summary>
	[Export(PropertyHint.Range, "0.1,6,0.05,suffix:m")] public float Radius { get; set; } = 1.8f;
	/// <summary>Height of the model's top above the floor; the thin chain above hides nobody.</summary>
	[Export(PropertyHint.Range, "0.5,12,0.1,suffix:m")] public float Top { get; set; } = 5;

	/// <summary>True while the piece is out of the hero's way.</summary>
	public bool IsCleared => !_fade.IsShown;

	private MeshInstance3D[] _body = [];
	private MeshInstance3D[] _meshes = [];
	private AlphaFade _fade;
	private double _elapsed;

	public override void _Ready()
	{
		if (Visual == null || (Body != null && FadeMaterial == null))
		{
			GD.PushError($"{Name}: assign the hanging prop's Visual, and a FadeMaterial for its Body.");
			SetProcess(false);
			return;
		}
		if (Body != null) _body = Meshes(Body).ToArray();
		_meshes = Meshes(Visual).ToArray();
		_fade = new AlphaFade(Visual, Apply);
		_fade.Set(true, 0);
		// Pieces of one room take turns instead of all checking on the same frame.
		_elapsed = GetIndex() * .03 % CheckInterval;
	}

	public override void _Process(double delta)
	{
		_elapsed += delta;
		if (_elapsed < CheckInterval) return;
		_elapsed = 0;
		bool covers = GetTree().GetFirstNodeInGroup(PlayerGroup) is Node3D hero && GetViewport().GetCamera3D() is { } camera
			&& Covers(hero.GlobalPosition + Vector3.Up * HeroHeight, camera.GlobalBasis.Z, Visual.GlobalPosition, Radius, Top);
		_fade.Set(!covers, FadeSeconds);
	}

	/// <summary>
	/// Whether a piece hanging at <paramref name="foot"/> (the floor point below its chain) crosses the sight line that
	/// rises from <paramref name="hero"/> along <paramref name="towardCamera"/>, anywhere up to its top.
	/// </summary>
	public static bool Covers(Vector3 hero, Vector3 towardCamera, Vector3 foot, float radius, float top)
	{
		float climb = foot.Y + top - hero.Y;
		if (climb <= 0 || towardCamera.Y <= .01f) return false;
		var start = new Vector2(hero.X, hero.Z);
		var end = start + new Vector2(towardCamera.X, towardCamera.Z) * (climb / towardCamera.Y);
		var axis = new Vector2(foot.X, foot.Z);
		return Geometry2D.GetClosestPointToSegment(axis, start, end).DistanceSquaredTo(axis) < radius * radius;
	}

	private void Apply(float opacity)
	{
		bool opaque = opacity >= 1;
		foreach (var mesh in _body) mesh.MaterialOverride = opaque ? null : FadeMaterial;
		foreach (var mesh in _meshes) mesh.SetInstanceShaderParameter(Opacity, opacity);
		if (Flames != null) Flames.Visible = opaque;
	}

	private static IEnumerable<MeshInstance3D> Meshes(Node root) =>
		root.FindChildren("*", nameof(MeshInstance3D), true, false).OfType<MeshInstance3D>();
}
