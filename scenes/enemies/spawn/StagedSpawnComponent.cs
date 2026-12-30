using Godot;

/// <summary>
/// An entrance that begins on the <see cref="EntranceStage"/> of the monster's landmark: whatever there is to see there,
/// then the monster walks to where it stands. One that slams the ground in a fight may end on that blow; the others settle
/// into their stance. Subclasses play the opening.
/// </summary>
[GlobalClass]
public abstract partial class StagedSpawnComponent : SpawnAnimationComponent
{
	[Export] public Node3D Model { get; set; }
	[Export] public CombatAnimationComponent Pose { get; set; }

	[ExportGroup("Walk")]
	[Export(PropertyHint.Range, "0.1,6,0.05,suffix:s")] public float WalkSeconds { get; set; } = 1.9f;
	[Export] public StringName WalkClip { get; set; } = "";
	/// <summary>Speed of the walk clip against the distance covered.</summary>
	[Export(PropertyHint.Range, "0.1,3,0.05")] public float WalkClipSpeed { get; set; } = 1f;

	[ExportGroup("Strike")]
	/// <summary>The monster's own ground attack; empty for one that has none.</summary>
	[Export] public StringName StrikeClip { get; set; } = "";
	[Export(PropertyHint.Range, "0.1,3,0.05")] public float StrikeClipSpeed { get; set; } = 1.5f;
	/// <summary>When in the clip the blow lands.</summary>
	[Export(PropertyHint.Range, "0,5,0.01,suffix:s")] public float StrikeContact { get; set; } = 1f;
	[Export] public GroundImpact StrikeImpact { get; set; }
	[Export(PropertyHint.Range, "0.5,8,0.1,suffix:m")] public float StrikeRadius { get; set; } = 3.5f;

	private const string IdleClip = "Idle_A";
	/// <summary>How long a monster without a strike takes to come to a stand.</summary>
	private const float SettleSeconds = .5f;

	private bool Strikes => !StrikeClip.IsEmpty;

	private Transform3D _rest;
	private Vector3 _from;
	private bool _walking, _arrived;
	private float _before;
	private int _steps;

	protected EntranceStage Stage { get; private set; }
	public override Node Landmark => Stage;
	/// <summary>Only in front of its own landmark; anywhere else the monster arrives like any other.</summary>
	public override bool IsAvailable => IsInsideTree() && NearestStage != null;

	private EntranceStage NearestStage => Owner is EnemyBase monster ? EntranceStage.Near(monster) : null;

	/// <summary>Seconds since the entrance started.</summary>
	protected float Elapsed { get; private set; }
	/// <summary>When the monster sets off.</summary>
	protected abstract float OpeningSeconds { get; }

	/// <summary>Whether this frame passes <paramref name="moment"/>, counted from the start.</summary>
	protected bool Reaches(float moment) => _before <= moment && Elapsed > moment;

	/// <summary>Plays the opening. It still runs on the frame that ends it.</summary>
	protected abstract void Open();

	/// <summary>Where the monster is at <paramref name="t"/> of its walk: metres from its spot, +Z behind it, zero at 1.</summary>
	private Vector3 Along(float t)
	{
		Vector3 at = _from * (1 - t);
		if (Stage.StepsDepth > 0) at.Y = _from.Y * Mathf.Max(0, 1 - _from.Horizontal().Length() * t / Stage.StepsDepth);
		return at;
	}

	public override void Begin()
	{
		Stage = NearestStage;
		_from = GlobalBasis.Inverse() * (Stage.GlobalPosition - GlobalPosition);
		_rest = Model.Transform;
		Elapsed = 0;
		_steps = 0;
		_walking = _arrived = false;
		StandAt(Along(0));
		Model.ResetPhysicsInterpolation();
	}

	// The rig hangs in a pivot that may be turned from the actor.
	private void StandAt(Vector3 offset) =>
		Model.Transform = new Transform3D(_rest.Basis, _rest.Origin + Model.GetParent<Node3D>().GlobalBasis.Inverse() * (GlobalBasis * offset));

	public override bool Advance(double delta)
	{
		_before = Elapsed;
		Elapsed += (float)delta;
		float walking = Elapsed - OpeningSeconds;
		if (!_walking) Open();
		if (walking < 0) return false;
		if (!_walking)
		{
			_walking = true;
			Model.Visible = true;
			Model.ResetPhysicsInterpolation();
			Pose.BeginPose(this, WalkClip, blend: .2, loop: true);
		}
		if (walking < WalkSeconds)
		{
			StandAt(Along(walking / WalkSeconds));
			Step(walking / WalkSeconds);
			Pose.SamplePose(this, walking * WalkClipSpeed);
			return false;
		}
		if (!_arrived)
		{
			_arrived = true;
			Model.Transform = _rest;
			Pose.BeginPose(this, Strikes ? StrikeClip : IdleClip, blend: .2);
		}
		if (!Strikes)
		{
			Pose.SamplePose(this, walking - WalkSeconds);
			return walking >= WalkSeconds + SettleSeconds;
		}
		float strike = (walking - WalkSeconds) * StrikeClipSpeed;
		Pose.SamplePose(this, strike);
		if (Reaches(OpeningSeconds + WalkSeconds + StrikeContact / StrikeClipSpeed))
			StrikeImpact?.Play(this, GlobalPosition - GlobalBasis.Z.Normalized() * 1.5f, StrikeRadius);
		return strike >= Pose.PoseLength(this);
	}

	/// <summary>Only the rig walks, so the monster's own footfalls are counted off along the way here.</summary>
	private void Step(float t)
	{
		if (Owner is not EnemyBase { Definition: { StepDistance: > 0 } walker }) return;
		int steps = Mathf.FloorToInt(_from.Horizontal().Length() * t / walker.StepDistance);
		if (steps > _steps) walker.FootstepCue?.EmitFrom(this);
		_steps = steps;
	}

	public override void Finish()
	{
		Pose.EndPose(this);
		Model.Transform = _rest;
		Model.Visible = true;
		Model.ResetPhysicsInterpolation();
	}
}
