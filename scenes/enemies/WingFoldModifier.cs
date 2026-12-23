using Godot;

/// <summary>
/// Folds a pair of wings over whatever pose the rig plays, so a body can hold them closed and spread them without a clip
/// of its own. Each wing hangs down the back like a cape when folded, drawn in to <see cref="FoldedScale"/>; opening, the
/// shoulder and arm swing out first and the ribs fan open behind them.
/// </summary>
[GlobalClass]
public partial class WingFoldModifier : SkeletonModifier3D
{
	/// <summary>1 folded, 0 as the pose has the wings; a little below 0 spreads them wider, for an overshoot.</summary>
	[Export(PropertyHint.Range, "-0.3,1,0.01")] public float Fold { get; set => field = Mathf.Clamp(value, -.3f, 1); }
	/// <summary>Left wing bones from the shoulder outward, parents before children; the right wing's end in <c>.r</c>.</summary>
	[Export] public string[] LeftBones { get; set; } = [];
	/// <summary>Where each left bone points when folded, in the skeleton's space; the right wing mirrors it.</summary>
	[Export] public Vector3[] FoldedDirections { get; set; } = [];
	/// <summary>How far into the opening each bone starts to move, so the wing unfurls from the shoulder.</summary>
	[Export] public float[] OpeningDelays { get; set; } = [];
	[Export(PropertyHint.Range, "0.1,1,0.05")] public float FoldedScale { get; set; } = .6f;
	private int[] _bones;

	public override void _ProcessModificationWithDelta(double delta)
	{
		if (Fold == 0 || GetSkeleton() is not { } skeleton) return;
		_bones ??= FindBones(skeleton);
		int count = LeftBones.Length;
		for (int side = 0; side < 2; side++)
		{
			// Every bone turns from its animated direction, so read them all before the first one moves its children.
			System.Span<Basis> animated = stackalloc Basis[count];
			for (int i = 0; i < count; i++)
				if (_bones[side * count + i] is >= 0 and var bone) animated[i] = skeleton.GetBoneGlobalPose(bone).Basis;
			for (int i = 0; i < count; i++)
			{
				int bone = _bones[side * count + i];
				if (bone < 0) continue;
				float share = ShareOf(i);
				Vector3 folded = FoldedDirections[i].Normalized();
				if (side == 1) folded.X = -folded.X;
				Basis pose = animated[i].Orthonormalized();
				Vector3 axis = pose.Y.Cross(folded);
				if (axis.LengthSquared() > .000001f) pose = new Basis(axis.Normalized(), pose.Y.AngleTo(folded) * share) * pose;
				Basis parent = skeleton.GetBoneGlobalPose(skeleton.GetBoneParent(bone)).Basis.Orthonormalized();
				skeleton.SetBonePoseRotation(bone, (parent.Inverse() * pose).GetRotationQuaternion());
				if (i == 0) skeleton.SetBonePoseScale(bone, Vector3.One * Mathf.Lerp(1, FoldedScale, share));
			}
		}
	}

	/// <summary>A bone's own fold: it holds until its delay, then opens over what is left and overshoots with the rest.</summary>
	private float ShareOf(int bone)
	{
		float delay = bone < OpeningDelays.Length ? OpeningDelays[bone] : 0;
		return Mathf.Min(1, Fold / Mathf.Max(.05f, 1 - delay));
	}

	private int[] FindBones(Skeleton3D skeleton)
	{
		if (FoldedDirections.Length != LeftBones.Length)
			GD.PushError($"{Name}: give every left wing bone a folded direction.");
		int count = LeftBones.Length;
		var bones = new int[count * 2];
		for (int i = 0; i < bones.Length; i++)
		{
			string name = LeftBones[i % count];
			bones[i] = FoldedDirections.Length != count ? -1 : skeleton.FindBone(i < count ? name : name.TrimSuffix(".l") + ".r");
		}
		return bones;
	}
}
