using Godot;
using System;
using System.Collections.Generic;

/// <summary>Shared preferences for drawing and placing a monster in an ordinary land encounter.</summary>
[Tool, GlobalClass]
public partial class MonsterSpawnProfile : Resource
{
	/// <summary>Room tags (<see cref="RoomDefinition.Tags"/>) in preference order. An empty list gives no room bias.</summary>
	[Export] public WorldTag[] PreferredRoomTags { get; set; } = [];
	/// <summary>Chance to choose a preferred room while there is room for a spawn.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float PreferredRoomChance { get; set; } = .85f;
	/// <summary>Relative weight for every formation that includes this monster type.</summary>
	[Export(PropertyHint.Range, "0.01,4,0.01,or_greater,or_less")] public float SpawnWeightMultiplier { get; set; } = 1;
	/// <summary>Extra weight factor when the floor has no usable room with any preferred tag.</summary>
	[Export(PropertyHint.Range, "0.01,1,0.01,or_less")] public float OutsideHabitatWeight { get; set; } = 1;

	/// <summary>The room tag's position in the preference list, or -1 when absent.</summary>
	internal int PreferenceRank(WorldTag tag) => Array.IndexOf(PreferredRoomTags, tag);

	internal void Validate(MonsterValidationContext context)
	{
		context.Check(MonsterValidationContext.IsProbability(PreferredRoomChance), "PreferredRoomChance: must be in [0, 1].");
		context.Check(MonsterValidationContext.IsPositive(SpawnWeightMultiplier), "SpawnWeightMultiplier: must be positive and finite.");
		context.Check(OutsideHabitatWeight is > 0 and <= 1, "OutsideHabitatWeight: must be in (0, 1].");
		if (!context.Check(PreferredRoomTags != null, "PreferredRoomTags: use an empty list to give no room preference.")) return;
		var tags = new HashSet<WorldTag>();
		foreach (var tag in PreferredRoomTags)
		{
			if (context.Check(tag?.Kind == WorldTagKind.Room, "PreferredRoomTags: each entry needs a room tag."))
				context.Check(tags.Add(tag), $"PreferredRoomTags: '{tag}' appears more than once.");
		}
	}
}