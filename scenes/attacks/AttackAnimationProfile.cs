using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>Shared immutable animation mappings, authored per actor rig.</summary>
[GlobalClass]
public partial class AttackAnimationProfile : Resource
{
	[Export] public AttackAnimationBinding[] Bindings { get; set; } = [];
	/// <summary>
	/// Clip packs the bindings may name as <c>key/clip</c>, authored on another file of the same skeleton (KayKit's
	/// animation packs share the heroes' bones and rest pose). <see cref="InstallLibraries"/> adds them to the actor.
	/// </summary>
	[Export] public Godot.Collections.Dictionary<StringName, AnimationLibrary> Libraries { get; set; } = [];

	// Retargeted copies are shared by every actor whose skeleton sits at the same path; authored libraries stay untouched.
	private static readonly Dictionary<(ulong Library, string Skeleton), AnimationLibrary> Retargeted = [];

	/// <summary>Duplicate keys invalidate the profile rather than silently selecting an arbitrary clip.</summary>
	public bool TryGetBinding(StringName style, out AttackAnimationBinding binding)
	{
		binding = null;
		if (Bindings == null || Bindings.Any(value => value == null || !value.IsValid)
			|| Bindings.Select(value => value.Style).Distinct().Count() != Bindings.Length)
		{
			return false;
		}
		binding = Bindings.FirstOrDefault(value => value.Style == style);
		return binding != null;
	}

	/// <summary>
	/// Adds each of <see cref="Libraries"/> the player lacks, its bone tracks moved onto the skeleton under the player's
	/// root node by bone name; tracks that animate anything but a bone are dropped. Safe to call repeatedly. False when
	/// a library is missing and the player has no skeleton to receive it.
	/// </summary>
	public bool InstallLibraries(AnimationPlayer player)
	{
		if (Libraries == null || Libraries.Count == 0 || Libraries.Keys.All(player.HasAnimationLibrary)) return true;
		Node root = player.GetNodeOrNull(player.RootNode);
		Skeleton3D skeleton = root == null ? null : CharacterModel.FindSkeleton(root);
		if (skeleton == null) return false;
		string path = root.GetPathTo(skeleton);
		foreach ((StringName key, AnimationLibrary library) in Libraries)
		{
			if (library == null || player.HasAnimationLibrary(key)) continue;
			if (!Retargeted.TryGetValue((library.GetInstanceId(), path), out var copy))
				Retargeted[(library.GetInstanceId(), path)] = copy = Retarget(library, path);
			player.AddAnimationLibrary(key, copy);
		}
		return true;
	}

	private static AnimationLibrary Retarget(AnimationLibrary source, string skeletonPath)
	{
		var library = new AnimationLibrary();
		foreach (StringName name in source.GetAnimationList())
		{
			var animation = (Animation)source.GetAnimation(name).Duplicate();
			for (int i = animation.GetTrackCount() - 1; i >= 0; i--)
			{
				NodePath track = animation.TrackGetPath(i);
				if (track.GetSubNameCount() == 1) animation.TrackSetPath(i, new NodePath($"{skeletonPath}:{track.GetSubName(0)}"));
				else animation.RemoveTrack(i);
			}
			library.AddAnimation(name, animation);
		}
		return library;
	}
}
