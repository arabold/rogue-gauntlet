using Godot;

/// <summary>
/// Shows an actor cowering (<see cref="ActorState.Cowering"/>): a humanoid ducks with bent knees and its arms before its
/// face, any other body flattens itself, and all of them tremble. No clip of theirs shows fear, so the pose is laid over
/// whichever one plays.
/// </summary>
[GlobalClass]
public partial class CoweringPoseComponent : Node
{
	[Export] public Node3D VisualRoot { get; set; }
	[Export] public BuffController Statuses { get; set; }
	[Export] public ActorActionGateComponent Gate { get; set; }
	/// <summary>How far a humanoid's hips sink, as a share of the height of its legs.</summary>
	[Export(PropertyHint.Range, "0,0.8,0.05")] public float CrouchDepth { get; set; } = .45f;
	[Export] public float BendDegrees { get; set; } = 38;
	/// <summary>The share of its height any other body keeps.</summary>
	[Export(PropertyHint.Range, "0.3,1,0.05")] public float FlattenedHeight { get; set; } = .65f;
	[Export] public float TrembleDegrees { get; set; } = 2.5f;
	[Export] public float TremblesPerSecond { get; set; } = 9;
	[Export] public float DuckSeconds { get; set; } = .14f;
	[Export] public float RiseSeconds { get; set; } = .35f;

	private Cower _pose;
	private float _weight;
	private float _phase;

	/// <summary>What the actor cannot break off, or is held or knocked into, keeps its own pose.</summary>
	private bool IsShown => !Statuses.Health.IsDead && Statuses.HasState(ActorState.Cowering)
		&& Gate is not ({ Disabled: true } or { IsStatusLocked: true } or { IsStaggered: true } or { IsUnstoppable: true });

	public override void _Ready()
	{
		SetPhysicsProcess(false);
		this.SubscribeUntilExit(Statuses, s => s.BuffsChanged += Sync, s => s.BuffsChanged -= Sync);
		Sync();
	}

	private void Sync()
	{
		if (IsInstanceValid(_pose) || !Statuses.HasState(ActorState.Cowering)) return;
		if (CharacterModel.FindSkeleton(VisualRoot) is not { } rig) return;
		_pose = new Cower(rig) { Active = false };
		rig.AddChild(_pose);
		SetPhysicsProcess(true);
	}

	public override void _PhysicsProcess(double delta)
	{
		bool shown = IsShown;
		_weight = Mathf.MoveToward(_weight, shown ? 1 : 0, (float)delta / Mathf.Max(.01f, shown ? DuckSeconds : RiseSeconds));
		if (!IsInstanceValid(_pose) || (_weight <= 0 && !Statuses.HasState(ActorState.Cowering)))
		{
			if (IsInstanceValid(_pose)) _pose.QueueFree();
			_pose = null;
			_weight = _phase = 0;
			SetPhysicsProcess(false);
			return;
		}
		_phase = (_phase + Mathf.Tau * TremblesPerSecond * (float)delta) % (Mathf.Tau * 10);
		_pose.Active = _weight > 0;
		_pose.Weight = Mathf.SmoothStep(0, 1, _weight);
		_pose.Depth = CrouchDepth;
		_pose.Bend = Mathf.DegToRad(BendDegrees);
		_pose.Height = FlattenedHeight;
		// Two rates that never line up, so it shivers instead of swinging.
		_pose.Tremble = Mathf.DegToRad(TrembleDegrees) * (.65f * Mathf.Sin(_phase) + .35f * Mathf.Sin(1.7f * _phase));
	}

	/// <summary>Changes the evaluated pose in skeleton space, in which every rig faces positive Z and stands on Y = 0.</summary>
	private partial class Cower : SkeletonModifier3D
	{
		public float Weight, Depth, Bend, Height, Tremble;
		private readonly int _hips, _spine, _chest, _head;
		private readonly Limb[] _legs, _arms;
		private readonly bool _humanoid;

		/// <summary>Three bones of a limb: its root, its joint and its end.</summary>
		private readonly record struct Limb(int Root, int Joint, int End)
		{
			public bool IsBound => Root >= 0 && Joint >= 0 && End >= 0;
		}

		public Cower() { }

		public Cower(Skeleton3D rig)
		{
			(_hips, _spine, _chest, _head) = (rig.FindBone("hips"), rig.FindBone("spine"), rig.FindBone("chest"), rig.FindBone("head"));
			_legs = [LimbOf(rig, "upperleg", "lowerleg", "foot", "l"), LimbOf(rig, "upperleg", "lowerleg", "foot", "r")];
			_arms = [LimbOf(rig, "upperarm", "lowerarm", "wrist", "l"), LimbOf(rig, "upperarm", "lowerarm", "wrist", "r")];
			_humanoid = _hips >= 0 && _spine >= 0 && _chest >= 0 && _head >= 0
				&& System.Array.TrueForAll(_legs, static leg => leg.IsBound) && System.Array.TrueForAll(_arms, static arm => arm.IsBound);
		}

		private static Limb LimbOf(Skeleton3D rig, string root, string joint, string end, string side)
		{
			int tip = rig.FindBone($"{end}.{side}");
			return new(rig.FindBone($"{root}.{side}"), rig.FindBone($"{joint}.{side}"), tip >= 0 ? tip : rig.FindBone($"hand.{side}"));
		}

		public override void _ProcessModificationWithDelta(double delta)
		{
			var rig = GetSkeleton();
			if (_humanoid) Duck(rig);
			else Flatten(rig);
		}

		private void Flatten(Skeleton3D rig)
		{
			float spread = Mathf.Lerp(1, 1.08f, Weight);
			var squash = new Transform3D(new Basis(Vector3.Back, Tremble * Weight).Scaled(new Vector3(spread, Mathf.Lerp(1, Height, Weight), spread)), Vector3.Zero);
			foreach (int bone in rig.GetParentlessBones()) rig.SetBoneGlobalPose(bone, squash * rig.GetBoneGlobalPose(bone));
		}

		private void Duck(Skeleton3D rig)
		{
			Transform3D[] feet = [rig.GetBoneGlobalPose(_legs[0].End), rig.GetBoneGlobalPose(_legs[1].End)];
			Transform3D hips = rig.GetBoneGlobalPose(_hips);
			float legs = rig.GetBoneGlobalPose(_legs[0].Root).Origin.Y - feet[0].Origin.Y;
			hips.Origin += Vector3.Down * (legs * Depth * Weight);
			rig.SetBoneGlobalPose(_hips, hips);
			for (int i = 0; i < _legs.Length; i++)
			{
				Reach(rig, _legs[i], feet[i].Origin, Vector3.Back, 1);
				rig.SetBoneGlobalPose(_legs[i].End, feet[i] with { Origin = rig.GetBoneGlobalPose(_legs[i].End).Origin });
			}
			Rotate(rig, _spine, new Quaternion(Vector3.Right, Bend * .6f * Weight) * new Quaternion(Vector3.Back, Tremble * Weight));
			Rotate(rig, _chest, new Quaternion(Vector3.Right, Bend * .4f * Weight));
			Rotate(rig, _head, new Quaternion(Vector3.Up, Tremble * 1.5f * Weight));
			Vector3 face = rig.GetBoneGlobalPose(_head).Origin;
			foreach (var arm in _arms)
			{
				Vector3 shoulder = rig.GetBoneGlobalPose(arm.Root).Origin;
				float side = Mathf.Sign(shoulder.X - face.X), length = legs;
				Reach(rig, arm, face + new Vector3(side * length * .3f, length * .55f, length * 1.05f), new Vector3(side, -1, .4f), Weight);
			}
		}

		/// <summary>Bends <paramref name="limb"/> so its end meets <paramref name="target"/>, or comes as near as it can, its joint pointing to <paramref name="pole"/>.</summary>
		private static void Reach(Skeleton3D rig, Limb limb, Vector3 target, Vector3 pole, float weight)
		{
			Vector3 root = rig.GetBoneGlobalPose(limb.Root).Origin, joint = rig.GetBoneGlobalPose(limb.Joint).Origin;
			float upper = root.DistanceTo(joint), lower = joint.DistanceTo(rig.GetBoneGlobalPose(limb.End).Origin);
			Vector3 way = target - root;
			if (upper < .001f || lower < .001f || way.LengthSquared() < 1e-6f) return;
			float distance = Mathf.Clamp(way.Length(), Mathf.Abs(upper - lower) + .001f, upper + lower - .001f);
			way = way.Normalized();
			Vector3 aside = pole - way * pole.Dot(way);
			if (aside.LengthSquared() < 1e-6f) return;
			float along = (upper * upper + distance * distance - lower * lower) / (2 * distance);
			Vector3 bent = root + way * along + aside.Normalized() * Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along));
			Swing(rig, limb.Root, joint - root, bent - root, weight);
			joint = rig.GetBoneGlobalPose(limb.Joint).Origin;
			Swing(rig, limb.Joint, rig.GetBoneGlobalPose(limb.End).Origin - joint, root + way * distance - joint, weight);
		}

		private static void Swing(Skeleton3D rig, int bone, Vector3 from, Vector3 to, float weight)
		{
			if (from.LengthSquared() < 1e-8f || to.LengthSquared() < 1e-8f) return;
			Rotate(rig, bone, Quaternion.Identity.Slerp(new Quaternion(from.Normalized(), to.Normalized()), weight));
		}

		private static void Rotate(Skeleton3D rig, int bone, Quaternion rotation)
		{
			Transform3D pose = rig.GetBoneGlobalPose(bone);
			pose.Basis = new Basis(rotation) * pose.Basis;
			rig.SetBoneGlobalPose(bone, pose);
		}
	}
}