namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Finds attack clips whose body visibly comes down on the floor, so none is left without a <see cref="GroundImpact"/>.</summary>
internal static class GroundStrikes
{
	private const int Samples = 40;
	/// <summary>Hands this far down from where the clip starts are on the floor; plain swings stay well above it.</summary>
	private const float HandsDown = .5f;
	/// <summary>Hips this far up are a leap, which has to land.</summary>
	private const float Leap = 1.6f;

	/// <summary>The styles of <paramref name="profile"/> that strike the floor on this rig and name no impact.</summary>
	public static IEnumerable<string> Unmarked(AttackAnimationProfile profile, AnimationPlayer player)
	{
		var skeleton = player.GetParent().FindChildren("*", nameof(Skeleton3D), true, false).OfType<Skeleton3D>().FirstOrDefault();
		if (skeleton == null || skeleton.FindBone("hips") < 0) yield break;
		profile.InstallLibraries(player);
		foreach (var binding in profile.Bindings.Where(binding => binding.Ground == null))
			if (player.HasAnimation(binding.Clip) && Strikes(skeleton, player.GetAnimation(binding.Clip))) yield return binding.Style;
	}

	private static bool Strikes(Skeleton3D skeleton, Animation clip)
	{
		int hips = skeleton.FindBone("hips");
		int[] hands = [.. new[] { "hand.l", "hand.r" }.Select(skeleton.FindBone).Where(bone => bone >= 0)];
		var tracks = Enumerable.Range(0, clip.GetTrackCount())
			.Select(track => (Track: track, Bone: skeleton.FindBone(clip.TrackGetPath(track).GetConcatenatedSubNames()), Type: clip.TrackGetType(track)))
			.Where(track => track.Bone >= 0).ToArray();
		float standing = 0, reach = 0;
		for (int i = 0; i <= Samples; i++)
		{
			double time = clip.Length * i / Samples;
			foreach (var (track, bone, type) in tracks)
				if (type == Animation.TrackType.Position3D) skeleton.SetBonePosePosition(bone, clip.PositionTrackInterpolate(track, time));
				else if (type == Animation.TrackType.Rotation3D) skeleton.SetBonePoseRotation(bone, clip.RotationTrackInterpolate(track, time));
			float body = Height(skeleton, hips);
			float low = hands.Length == 0 ? float.MaxValue : hands.Min(bone => Height(skeleton, bone));
			if (i == 0) (standing, reach) = (body, low);
			else if (low < reach * HandsDown || body > standing * Leap) return true;
		}
		return false;
	}

	/// <summary>The posed bone's height; outside the tree a skeleton keeps returning its first global pose, so this walks the parents.</summary>
	private static float Height(Skeleton3D skeleton, int bone)
	{
		var pose = Transform3D.Identity;
		for (; bone >= 0; bone = skeleton.GetBoneParent(bone)) pose = skeleton.GetBonePose(bone) * pose;
		return pose.Origin.Y;
	}
}