using System.Linq;
using Godot;

/// <summary>
/// Swings the loose cloth of a worn suit. The suit brings chains of its own bones (<c>cloth_&lt;chain&gt;_&lt;joint&gt;</c>,
/// the Studio's `core/cloth.py`), which this adds to the wearer's skeleton and lets hang from it as springs, kept off
/// the trunk and legs. The wearer's animations do not know them.
/// <para>Godot's own <see cref="SpringBoneSimulator3D"/> steps once per skeleton update instead of by elapsed time.
/// Attacks and dodges update the skeleton in the physics step and again in the frame, which threw a cape over the head.</para>
/// </summary>
public partial class WornCloth : SkeletonModifier3D
{
	private const string Prefix = "cloth_";
	/// <summary>Chains around the hips, which hold their shape more than a cape's.</summary>
	private const string Skirt = Prefix + "skirt";
	private const float CapeStiffness = .9f, CapeDrag = .35f, SkirtStiffness = 2.2f, SkirtDrag = .5f;
	private const float Fall = .9f, Thickness = .05f;
	/// <summary>Stiffness, drag and fall are what the cloth gains and loses in one step at this rate.</summary>
	private const float StepsPerSecond = 60;
	private const float LongestStep = 1f / 30;
	/// <summary>The cloth feels no more than this of the wearer's speed, so a dodge or teleport does not whip it.</summary>
	private const float FeltSpeed = 8;
	/// <summary>The body the cloth lies on: bone, radius, height and the middle of the capsule along the bone.</summary>
	private static readonly (string Bone, float Radius, float Height, float Middle)[] Body =
	[
		("spine", .36f, .95f, .1f), ("upperleg.l", .17f, .5f, .12f), ("upperleg.r", .17f, .5f, .12f),
		("lowerleg.l", .17f, .5f, .12f), ("lowerleg.r", .17f, .5f, .12f),
	];

	/// <summary>A cloth bone and its tip, which lags behind in the world.</summary>
	private sealed class Joint
	{
		public int Bone, Parent;
		public Vector3 Axis, Tip, LastTip;
		public float Length, Stiffness, Drag;
	}

	private Joint[] _joints;
	private (int Bone, float Reach, float Half, float Middle)[] _body;
	private Vector3 _at;
	private float _lastStep;

	/// <summary>
	/// Hangs the cloth bones of <paramref name="suit"/> on <paramref name="wearer"/> and returns what swings them, or null
	/// for a suit without any. Bones cannot be removed from a skeleton, so a suit worn again finds its own.
	/// </summary>
	public static WornCloth Hang(Skeleton3D wearer, Skeleton3D suit)
	{
		if (suit == null) return null;
		int[] bones = [.. Enumerable.Range(0, suit.GetBoneCount()).Where(bone => suit.GetBoneName(bone).StartsWith(Prefix))
			.OrderBy(bone => suit.GetBoneName(bone), System.StringComparer.Ordinal)];
		if (bones.Length == 0) return null;
		var joints = new Joint[bones.Length];
		for (int i = 0; i < bones.Length; i++)
		{
			string name = suit.GetBoneName(bones[i]);
			Transform3D rest = suit.GetBoneRest(bones[i]);
			int own = wearer.FindBone(name), parent = wearer.FindBone(suit.GetBoneName(suit.GetBoneParent(bones[i])));
			if (own < 0) own = wearer.AddBone(name);
			wearer.SetBoneParent(own, parent);
			wearer.SetBoneRest(own, rest);
			wearer.ResetBonePose(own);
			// A bone reaches to the next of its chain; the last one goes on like the one before it.
			bool last = i + 1 == bones.Length || suit.GetBoneParent(bones[i + 1]) != bones[i];
			Vector3 reach = last ? rest.Basis.Inverse() * rest.Origin : suit.GetBoneRest(bones[i + 1]).Origin;
			bool skirt = name.StartsWith(Skirt);
			joints[i] = new Joint
			{
				Bone = own, Parent = parent, Axis = reach.Normalized(), Length = reach.Length(),
				Stiffness = skirt ? SkirtStiffness : CapeStiffness, Drag = skirt ? SkirtDrag : CapeDrag,
			};
		}
		var cloth = new WornCloth
		{
			Name = "WornCloth", _joints = joints,
			_body = [.. Body.Select(part => (wearer.FindBone(part.Bone), part.Radius + Thickness, part.Height / 2 - part.Radius, part.Middle))
				.Where(part => part.Item1 >= 0)],
		};
		wearer.AddChild(cloth);
		return cloth;
	}

	/// <summary>Steps the cloth by the time that has passed, or only holds it where it is when none has.</summary>
	public override void _ProcessModificationWithDelta(double delta)
	{
		Skeleton3D rig = GetSkeleton();
		if (rig == null || _joints == null) return;
		Transform3D world = rig.IsPhysicsInterpolatedAndEnabled() ? rig.GetGlobalTransformInterpolated() : rig.GlobalTransform;
		float scale = world.Basis.Scale.X;
		if (scale < .01f) return;
		float step = Mathf.Min((float)delta, LongestStep);
		bool hung = _lastStep > 0;
		if (step > 0 && hung)
		{
			Vector3 moved = world.Origin - _at;
			Vector3 unfelt = moved - moved.LimitLength(FeltSpeed * step);
			foreach (Joint joint in _joints) { joint.Tip += unfelt; joint.LastTip += unfelt; }
		}
		foreach (Joint joint in _joints)
		{
			Transform3D pose = world * rig.GetBoneGlobalPose(joint.Bone);
			Vector3 along = (pose.Basis * joint.Axis).Normalized();
			float length = joint.Length * scale;
			if (!hung) joint.Tip = joint.LastTip = pose.Origin + along * length;
			else if (step > 0)
			{
				Vector3 swing = (joint.Tip - joint.LastTip) * (step / _lastStep) * Mathf.Pow(1 - joint.Drag, step * StepsPerSecond);
				Vector3 pull = (along * joint.Stiffness + Vector3.Down * Fall) * (step * step * StepsPerSecond);
				Vector3 tip = pose.Origin + (joint.Tip + swing + pull - pose.Origin).Normalized() * length;
				tip = OffTheBody(rig, world, scale, tip);
				joint.LastTip = joint.Tip;
				joint.Tip = pose.Origin + (tip - pose.Origin).Normalized() * length;
			}
			var turn = new Quaternion(along, (joint.Tip - pose.Origin).Normalized());
			Quaternion parent = (world.Basis * rig.GetBoneGlobalPose(joint.Parent).Basis).GetRotationQuaternion();
			rig.SetBonePoseRotation(joint.Bone, parent.Inverse() * turn * pose.Basis.GetRotationQuaternion());
		}
		if (step <= 0) return;
		_at = world.Origin;
		_lastStep = step;
	}

	/// <summary>Pushes a point out of the capsules of <see cref="Body"/>.</summary>
	private Vector3 OffTheBody(Skeleton3D rig, Transform3D world, float scale, Vector3 point)
	{
		foreach (var (bone, reach, half, middle) in _body)
		{
			Transform3D part = world * rig.GetBoneGlobalPose(bone);
			Vector3 up = part.Basis.Y.Normalized();
			Vector3 heart = part.Origin + up * (middle * scale);
			Vector3 nearest = heart + up * Mathf.Clamp((point - heart).Dot(up), -half * scale, half * scale);
			Vector3 away = point - nearest;
			if (away.LengthSquared() < reach * reach * scale * scale && !away.IsZeroApprox())
				point = nearest + away.Normalized() * (reach * scale);
		}
		return point;
	}
}
