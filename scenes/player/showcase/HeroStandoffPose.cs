using Godot;

/// <summary>
/// Shared skeletal standoff pose for any 43-joint KayKit hero model (<see cref="CharacterModel"/>): wide combat stance,
/// off-hand shield/weapon braced out left, right arm stretched downward with its held weapon extending straight along the
/// arm toward the floor.
/// </summary>
public static class HeroStandoffPose
{
	private static readonly Vector3 RightArmDir = new(-0.56f, -0.82f, 0.04f);

	/// <summary>Applies the boss/gate standoff pose in model space on <paramref name="skeleton"/>.</summary>
	public static void Apply(Skeleton3D skeleton)
	{
		if (skeleton == null)
		{
			return;
		}

		skeleton.ResetBonePoses();

		int hips = skeleton.FindBone("hips");
		if (hips >= 0)
		{
			Vector3 restOrigin = skeleton.GetBoneRest(hips).Origin;
			skeleton.SetBonePosePosition(hips, restOrigin + new Vector3(0f, -0.025f, 0f));
			skeleton.SetBonePoseRotation(hips, Quaternion.FromEuler(Deg(5f, -8f, 0f)));
		}

		AimBoneAxisInModel(skeleton, "upperleg.l", Vector3.Up, new Vector3(0.32f, -0.94f, 0.10f));
		AimBoneAxisInModel(skeleton, "lowerleg.l", Vector3.Up, new Vector3(0.24f, -0.96f, -0.08f));
		AimBoneAxisInModel(skeleton, "upperleg.r", Vector3.Up, new Vector3(-0.32f, -0.94f, -0.08f));
		AimBoneAxisInModel(skeleton, "lowerleg.r", Vector3.Up, new Vector3(-0.24f, -0.96f, -0.14f));

		int footL = skeleton.FindBone("foot.l");
		if (footL >= 0)
		{
			skeleton.SetBonePoseRotation(footL, skeleton.GetBoneRest(footL).Basis.GetRotationQuaternion() * Quaternion.FromEuler(Deg(8f, 0f, 0f)));
		}
		int footR = skeleton.FindBone("foot.r");
		if (footR >= 0)
		{
			skeleton.SetBonePoseRotation(footR, skeleton.GetBoneRest(footR).Basis.GetRotationQuaternion() * Quaternion.FromEuler(Deg(10f, 0f, 0f)));
		}

		SetBoneEuler(skeleton, "spine", 6f, 6f, 0f);
		SetBoneEuler(skeleton, "chest", 4f, 8f, 0f);
		SetBoneEuler(skeleton, "head", -14f, -4f, 0f);

		AimBoneAxisInModel(skeleton, "upperarm.l", Vector3.Up, new Vector3(0.74f, -0.66f, 0.14f), Mathf.DegToRad(15f));
		AimBoneAxisInModel(skeleton, "lowerarm.l", Vector3.Up, new Vector3(0.45f, -0.58f, 0.68f), Mathf.DegToRad(25f));

		AimBoneAxisInModel(skeleton, "upperarm.r", Vector3.Up, RightArmDir, Mathf.DegToRad(-15f));
		AimBoneAxisInModel(skeleton, "lowerarm.r", Vector3.Up, RightArmDir, 0f);
		// KayKit handslot.r aligns weapon shafts along local +Y, which equals hand.r's local -X (Vector3.Left).
		AimBoneAxisInModel(skeleton, "hand.r", Vector3.Left, RightArmDir, 0f);
	}

	private static void AimBoneAxisInModel(Skeleton3D skeleton, string boneName, Vector3 localAxis, Vector3 targetModelDir, float rollRad = 0f)
	{
		int idx = skeleton.FindBone(boneName);
		if (idx < 0)
		{
			return;
		}

		int parentIdx = skeleton.GetBoneParent(idx);
		Transform3D parentGlobal = parentIdx >= 0 ? skeleton.GetBoneGlobalPose(parentIdx) : Transform3D.Identity;
		Transform3D curGlobal = skeleton.GetBoneGlobalPose(idx);
		Vector3 curAxis = (curGlobal.Basis * localAxis).Normalized();
		Vector3 desired = targetModelDir.Normalized();
		var deltaGlobal = new Quaternion(curAxis, desired);
		if (Mathf.Abs(rollRad) > 0.0001f)
		{
			deltaGlobal = new Quaternion(desired, rollRad) * deltaGlobal;
		}

		Basis targetGlobalBasis = new Basis(deltaGlobal) * curGlobal.Basis;
		Basis localBasis = parentGlobal.Basis.Inverse() * targetGlobalBasis;
		skeleton.SetBonePoseRotation(idx, localBasis.GetRotationQuaternion().Normalized());
	}

	private static void SetBoneEuler(Skeleton3D skeleton, string boneName, float pitchDeg, float yawDeg, float rollDeg)
	{
		int idx = skeleton.FindBone(boneName);
		if (idx >= 0)
		{
			skeleton.SetBonePoseRotation(idx, Quaternion.FromEuler(Deg(pitchDeg, yawDeg, rollDeg)));
		}
	}

	private static Vector3 Deg(float pitchDeg, float yawDeg, float rollDeg) =>
		new(Mathf.DegToRad(pitchDeg), Mathf.DegToRad(yawDeg), Mathf.DegToRad(rollDeg));
}