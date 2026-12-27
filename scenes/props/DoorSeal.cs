using System.Linq;
using Godot;

/// <summary>
/// What visibly holds a sealed door shut, such as chains or a lump of slime across its leaves. The <see cref="Door"/> shows
/// it while it is sealed. Lifting the seal breaks it, once: it drops to the floor, slips off the door onto its back and
/// fades there like a dead body, or fades on the door if it is no solid thing.
/// </summary>
[Tool, GlobalClass]
public partial class DoorSeal : Node3D
{
	/// <summary>The pooled effect that flies off the seal as it breaks; none breaks it without one.</summary>
	[Export] public PackedScene Burst { get; set; }
	/// <summary>Where the bursts fly off, relative to the seal.</summary>
	[Export] public Vector3[] BurstPoints { get; set; } = [];
	/// <summary>Off for a seal without weight, such as a burning brand.</summary>
	[Export] public bool Falls { get; set; } = true;
	/// <summary>How hard a falling seal slaps the floor, as wide as it is tall.</summary>
	[Export] public GroundImpact Ground { get; set; }
	/// <summary>How long it lies before it fades.</summary>
	[Export(PropertyHint.Range, "0,5,0.05,suffix:s")] public float RestSeconds { get; set; } = .7f;
	[Export(PropertyHint.Range, "0.1,5,0.05,suffix:s")] public float FadeSeconds { get; set; } = .9f;

	private const float Gravity = 16f, SlipSeconds = .5f, BounceSeconds = .2f, BounceDegrees = 5f;
	/// <summary>A floor's tiles top out this high above its plane.</summary>
	private const float FloorSurface = .06f;
	private Tween _tween;
	private bool _down;

	/// <summary>Whether nothing of it is left across the leaves: it has landed, or faded where it hung.</summary>
	public bool IsClear => _down || !Visible;

	public override void _Ready()
	{
		// The editor keeps showing it, to be placed.
		if (!Engine.IsEditorHint()) Visible = false;
	}

	public void Appear() => Visible = true;

	public void Break()
	{
		if (!Visible || _tween != null) return;
		if (Burst != null)
			foreach (var point in BurstPoints)
			{
				// Beside the seal, so it runs on with the door in a cutscene that holds the game paused.
				var burst = ScenePool.Spawn<Node3D>(Burst, GetParent());
				burst.GlobalPosition = ToGlobal(point);
				burst.ResetPhysicsInterpolation();
			}
		_tween = CreateTween();
		if (Falls) Fall();
		_tween.TweenCallback(Callable.From(() => { FadeOutComponent.FadeOutAndFree(this, FadeSeconds, freeOnFinish: false); }));
		_tween.TweenInterval(FadeSeconds);
		_tween.TweenCallback(Callable.From(Hide));
	}

	private void Fall()
	{
		var meshes = FindChildren("*", nameof(MeshInstance3D), true, false).OfType<MeshInstance3D>().ToList();
		if (meshes.Count == 0) return;
		var toSeal = GlobalTransform.AffineInverse();
		var bounds = meshes.Select(mesh => toSeal * mesh.GlobalTransform * mesh.GetAabb()).Aggregate((all, next) => all.Merge(next));
		// Everything turns about the lower edge of its back, which rests against the door.
		var edge = new Vector3(0, bounds.Position.Y, bounds.Position.Z);
		Vector3 from = Position + edge;
		float drop = Mathf.Max(0, from.Y - FloorSurface);
		_tween.TweenMethod(Callable.From<float>(time => Place(Mathf.Min(drop, Gravity * time * time / 2), 0)), 0f, Mathf.Sqrt(2 * drop / Gravity), Mathf.Sqrt(2 * drop / Gravity) + .01f);
		_tween.TweenMethod(Callable.From<float>(angle => Place(drop, angle)), 0f, 90f, SlipSeconds).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
		_tween.TweenCallback(Callable.From(() =>
		{
			var middle = GetParent<Node3D>().ToGlobal(new Vector3(from.X, from.Y - drop, from.Z + bounds.Size.Y / 2));
			Ground?.Play(GetParent<Node3D>(), middle, Mathf.Max(bounds.Size.X, bounds.Size.Y) / 2);
		}));
		_tween.TweenMethod(Callable.From<float>(time => Place(drop, 90 - BounceDegrees * 4 * time * (1 - time))), 0f, 1f, BounceSeconds);
		_tween.TweenCallback(Callable.From(() => _down = true));
		_tween.TweenInterval(RestSeconds);

		// The lower edge slips into the room as the upper one slides down the door, so the front ends up facing the ceiling.
		void Place(float fallen, float degrees)
		{
			float angle = Mathf.DegToRad(degrees);
			var basis = new Basis(Vector3.Right, -angle);
			Transform = new Transform3D(basis, from + new Vector3(0, -fallen, bounds.Size.Y * Mathf.Sin(angle)) - basis * edge);
		}
	}
}