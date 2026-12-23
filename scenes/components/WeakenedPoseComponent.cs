using Godot;

/// <summary>Layer exhaustion over the moving actor. Only a weakened humanoid needs a skeleton modifier.</summary>
[GlobalClass]
public partial class WeakenedPoseComponent : Node
{
	[Export] public Node3D VisualRoot { get; set; }
	[Export] public BuffController Statuses { get; set; }
	[Export] public StatusCondition Condition { get; set; }
	[Export] public ActorActionGateComponent Gate { get; set; }
	[Export] public float BendDegrees { get; set; } = 26;
	[Export] public float HeadDropDegrees { get; set; } = 15;
	[Export] public float BreathSeconds { get; set; } = 1.45f;
	private Exhaustion _pose;
	private bool _weakened;
	private float _weight;
	private float _phase;
	private float _headWeight;

	public override void _Ready()
	{
		SetPhysicsProcess(false);
		this.SubscribeUntilExit(Statuses, s => s.BuffsChanged += Sync, s => s.BuffsChanged -= Sync);
		this.SubscribeUntilExit(Statuses.Health, h => h.Died += Sync, h => h.Died -= Sync);
		Sync();
	}

	private void Sync()
	{
		_weakened = !Statuses.Health.IsDead && Statuses.HasCondition(Condition);
		if (_weakened && !IsInstanceValid(_pose))
		{
			var rig = CharacterModel.FindSkeleton(VisualRoot);
			if (rig == null || !Exhaustion.TryBind(rig, out _pose)) return;
			rig.AddChild(_pose);
		}
		if (IsInstanceValid(_pose)) SetPhysicsProcess(true);
	}

	public override void _PhysicsProcess(double delta)
	{
		if (!IsInstanceValid(_pose)) { SetPhysicsProcess(false); return; }
		float dt = (float)delta;
		// Give hand-authored strikes and defensive reactions full control of the weapon and shield.
		bool locked = Gate.IsStatusLocked || Gate.Disabled;
		bool attacking = Gate.CurrentKind is ActorActionKind.PrimaryAttack or ActorActionKind.SecondaryTechnique;
		bool suspended = Gate.IsBusy || locked;
		float headTarget = !_weakened || locked ? 0 : attacking ? .55f : Gate.IsBusy ? 0 : 1;
		_headWeight = Mathf.MoveToward(_headWeight, headTarget, dt / (suspended ? .12f : .35f));
		_weight = Mathf.MoveToward(_weight, _weakened && !suspended ? 1 : 0, dt / (suspended ? .09f : .35f));
		_phase = (_phase + Mathf.Tau * dt / Mathf.Max(.1f, BreathSeconds)) % Mathf.Tau;
		_pose.Active = _weight > 0 || _headWeight > 0;
		_pose.Weight = Mathf.SmoothStep(0, 1, _weight);
		_pose.Bend = Mathf.DegToRad(BendDegrees + 4.5f * Mathf.Sin(_phase));
		_pose.Drop = Mathf.DegToRad(HeadDropDegrees + 3 * Mathf.Sin(_phase - .6f)) * _headWeight;
		if (!_pose.Active && !_weakened)
		{
			_pose.QueueFree();
			_pose = null;
			_phase = 0;
			SetPhysicsProcess(false);
		}
	}

	/// <summary>Modify the evaluated pose in skeleton space. The shared humanoid rig faces positive Z.</summary>
	private partial class Exhaustion : SkeletonModifier3D
	{
		public float Weight, Bend, Drop;
		private int _spine, _chest, _head, _left, _right, _leftElbow, _rightElbow;

		public static bool TryBind(Skeleton3D rig, out Exhaustion pose)
		{
			pose = null;
			int spine = rig.FindBone("spine"), chest = rig.FindBone("chest"), head = rig.FindBone("head");
			int left = rig.FindBone("upperarm.l"), right = rig.FindBone("upperarm.r");
			int leftElbow = rig.FindBone("lowerarm.l"), rightElbow = rig.FindBone("lowerarm.r");
			if (spine < 0 || chest < 0 || head < 0 || left < 0 || right < 0 || leftElbow < 0 || rightElbow < 0
				|| rig.FindBone("upperleg.l") < 0 || rig.FindBone("upperleg.r") < 0) return false;
			pose = new Exhaustion
			{
				Active = false, _spine = spine, _chest = chest, _head = head,
				_left = left, _right = right, _leftElbow = leftElbow, _rightElbow = rightElbow,
			};
			return true;
		}

		public override void _ProcessModificationWithDelta(double delta)
		{
			var rig = GetSkeleton();
			Rotate(rig, _spine, new Quaternion(Vector3.Right, Bend * .6f * Weight));
			Rotate(rig, _chest, new Quaternion(Vector3.Right, Bend * .4f * Weight));
			Rotate(rig, _head, new Quaternion(Vector3.Right, Drop));
			Relax(rig, _left, _leftElbow);
			Relax(rig, _right, _rightElbow);
		}

		// Retain some of the original arm swing while gravity draws the elbows below the shoulders.
		private void Relax(Skeleton3D rig, int arm, int elbow)
		{
			Vector3 shoulder = rig.GetBoneGlobalPose(arm).Origin;
			Vector3 current = (rig.GetBoneGlobalPose(elbow).Origin - shoulder).Normalized();
			Vector3 down = new Vector3(Mathf.Sign(shoulder.X) * .28f, -1, .14f).Normalized();
			Rotate(rig, arm, Quaternion.Identity.Slerp(new Quaternion(current, down), .78f * Weight));
			Rotate(rig, elbow, new Quaternion(Vector3.Right, .46f * Weight));
		}

		private static void Rotate(Skeleton3D rig, int bone, Quaternion rotation)
		{
			Transform3D pose = rig.GetBoneGlobalPose(bone);
			pose.Basis = new Basis(rotation) * pose.Basis;
			rig.SetBoneGlobalPose(bone, pose);
		}
	}
}