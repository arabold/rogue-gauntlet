using Godot;
using System;

/// <summary>
/// The top of an actor's head as it moves, for marks that float over it such as the dazed halo. It follows the bone
/// named head through every animation, at the height the model and anything worn on the head (hats, helmets) reach above
/// that bone, measured once. An actor without a head bone gets the top of its whole body over its skeleton or model.
/// Hand-held props never count. Skin is measured through its bind pose, since several rigs bind their vertices at
/// another scale than their nodes show, and from mesh bounds only: reading vertices back stalls the GPU.
/// </summary>
public sealed class HeadTop
{
	private readonly Node3D _frame;
	private readonly int _bone;
	private readonly float _rise;

	private HeadTop(Node3D frame, int bone, float rise)
	{
		_frame = frame;
		_bone = bone;
		_rise = rise;
	}

	/// <summary>False once the measured model is gone, e.g. after a class swap replaced it.</summary>
	public bool IsValid => GodotObject.IsInstanceValid(_frame) && _frame.IsInsideTree();

	/// <summary>The head of the visible model under <paramref name="model"/>; null when it shows no meshes.</summary>
	public static HeadTop Measure(Node3D model)
	{
		if (model == null || !model.IsInsideTree()) return null;
		Skeleton3D skeleton = null;
		int head = -1;
		Visit(model, node =>
		{
			if (node is not Skeleton3D found || head >= 0) return;
			skeleton ??= found;
			int bone = FindHead(found);
			if (bone >= 0) (skeleton, head) = (found, bone);
		});
		var top = new HeadTop((Node3D)skeleton ?? model, head, 0);
		float? highest = null;
		Visit(model, node =>
		{
			if (node is MeshInstance3D { Mesh: not null } mesh && top.RiseOf(mesh, skeleton) is float rise)
				highest = Mathf.Max(highest ?? rise, rise);
		});
		return highest is float y ? new HeadTop(top._frame, head, y) : null;
	}

	/// <summary>The top of the head now, in <paramref name="space"/>'s local coordinates.</summary>
	public Vector3 In(Node3D space) => space.GlobalTransform.AffineInverse() * (Anchor() + Vector3.Up * _rise);

	/// <summary>Where the head bone, or the skeleton or model without one, is now, or at rest.</summary>
	private Vector3 Anchor(bool rest = false) => _bone < 0 ? _frame.GlobalPosition
		: _frame.GlobalTransform * (rest ? ((Skeleton3D)_frame).GetBoneGlobalRest(_bone) : ((Skeleton3D)_frame).GetBoneGlobalPose(_bone)).Origin;

	/// <summary>
	/// How far <paramref name="mesh"/> reaches above the anchor at rest, whatever pose the actor is caught in: skin
	/// through the bind of the head (or its first bind), which places the head exactly; a rigid mesh when worn on the head
	/// or a bone under it, or, for a whole body, attached to no bone. Null when it does not count.
	/// </summary>
	private float? RiseOf(MeshInstance3D mesh, Skeleton3D skeleton)
	{
		Aabb bounds = mesh.GetAabb();
		if (mesh.Skin is { } skin)
		{
			if (skeleton == null || mesh.GetNodeOrNull(mesh.Skeleton) != skeleton || skin.GetBindCount() == 0) return null;
			int bind = 0;
			for (int i = 0; i < skin.GetBindCount(); i++)
				if (Bone(skin, i, skeleton) == _bone && _bone >= 0) bind = i;
			int bone = Bone(skin, bind, skeleton);
			if (bone < 0) return null;
			return (skeleton.GlobalTransform * skeleton.GetBoneGlobalRest(bone) * skin.GetBindPose(bind) * bounds).End.Y - Anchor(rest: true).Y;
		}
		for (Node node = mesh.GetParent(); node != null; node = node.GetParent())
		{
			if (node is not BoneAttachment3D attachment) continue;
			int bone = AttachedBone(attachment, skeleton);
			if (_bone < 0 || attachment.GetParent() != skeleton || !IsUnderHead(skeleton, bone)) return null;
			// Worn on the bone at rest, so the pose the actor is caught in does not tilt it.
			Transform3D worn = (skeleton.GlobalTransform * skeleton.GetBoneGlobalPose(bone)).AffineInverse() * mesh.GlobalTransform;
			return (skeleton.GlobalTransform * skeleton.GetBoneGlobalRest(bone) * worn * bounds).End.Y - Anchor(rest: true).Y;
		}
		return _bone < 0 ? (mesh.GlobalTransform * bounds).End.Y - Anchor().Y : null;
	}

	private bool IsUnderHead(Skeleton3D skeleton, int bone)
	{
		for (; bone >= 0; bone = skeleton.GetBoneParent(bone))
			if (bone == _bone) return true;
		return false;
	}

	private static int Bone(Skin skin, int bind, Skeleton3D skeleton) =>
		skin.GetBindBone(bind) is int bone and >= 0 ? bone : skeleton.FindBone(skin.GetBindName(bind));

	private static int AttachedBone(BoneAttachment3D attachment, Skeleton3D skeleton) =>
		attachment.BoneIdx >= 0 ? attachment.BoneIdx : skeleton.FindBone(attachment.BoneName);

	private static int FindHead(Skeleton3D skeleton)
	{
		for (int bone = 0; bone < skeleton.GetBoneCount(); bone++)
			if (string.Equals(skeleton.GetBoneName(bone), "head", StringComparison.OrdinalIgnoreCase)) return bone;
		return -1;
	}

	/// <summary>Every visible node under <paramref name="node"/>, skipping effect helpers such as x-ray silhouettes.</summary>
	private static void Visit(Node node, Action<Node> visit)
	{
		if (VisualHelper.IsHelper(node) || node is Node3D { Visible: false }) return;
		visit(node);
		foreach (Node child in node.GetChildren()) Visit(child, visit);
	}
}