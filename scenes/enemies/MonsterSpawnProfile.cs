using Godot;
using System;
using System.Collections.Generic;

/// <summary>Shared preferences for drawing and placing a monster in an ordinary land encounter.</summary>
[Tool, GlobalClass]
public partial class MonsterSpawnProfile : Resource
{
	/// <summary>Room types in preference order. An empty list gives no room bias.</summary>
	[Export] public RoomType[] PreferredRooms { get; set; } = [];
	/// <summary>Chance to choose a preferred room while there is room for a spawn.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float PreferredRoomChance { get; set; } = .85f;
	/// <summary>Relative weight for every formation that includes this monster type.</summary>
	[Export(PropertyHint.Range, "0.01,4,0.01,or_greater,or_less")] public float SpawnWeightMultiplier { get; set; } = 1;
	/// <summary>Extra weight factor when the floor has no usable room of any preferred type.</summary>
	[Export(PropertyHint.Range, "0.01,1,0.01,or_less")] public float OutsideHabitatWeight { get; set; } = 1;

	/// <summary>The room's position in the preference list, or -1 when absent.</summary>
	internal int PreferenceRank(string typeId) => Array.FindIndex(PreferredRooms, room => room.Id == typeId);

	internal void Validate(MonsterValidationContext context)
	{
		context.Check(MonsterValidationContext.IsProbability(PreferredRoomChance), "PreferredRoomChance: must be in [0, 1].");
		context.Check(MonsterValidationContext.IsPositive(SpawnWeightMultiplier), "SpawnWeightMultiplier: must be positive and finite.");
		context.Check(OutsideHabitatWeight is > 0 and <= 1, "OutsideHabitatWeight: must be in (0, 1].");
		if (!context.Check(PreferredRooms != null, "PreferredRooms: use an empty list to give no room preference.")) return;
		var ids = new HashSet<string>();
		foreach (var room in PreferredRooms)
		{
			if (context.Check(!string.IsNullOrWhiteSpace(room?.Id), "PreferredRooms: each entry needs a room type with a stable ID."))
				context.Check(ids.Add(room.Id), $"PreferredRooms: '{room.Id}' appears more than once.");
		}
	}
}