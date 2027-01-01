using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Shared base Resource for weighted room definitions (<see cref="RoomType"/> and <see cref="RoomGroup"/>).
/// Pure data: assembly belongs in <see cref="RoomAssembler"/>.
/// </summary>
[Tool]
[GlobalClass]
public abstract partial class RoomDefinition : Resource
{
	[Export] public string Id { get; set; } = "";
	[Export(PropertyHint.Range, "0.01,10,0.01")] public float Weight { get; set; } = 1f;
	/// <summary>Looks (<see cref="Realm.Look"/>) this definition can be built in; empty lets every look build it.</summary>
	[Export] public WorldTag[] Looks { get; set; } = [];
	/// <summary>
	/// Where floors draw this definition by chance, one placement per realm or role (<see cref="RealmFloor"/>). None leaves
	/// it to the plans and pool slots that name it: a floor plan's own rooms, entrances, exits and gauntlets.
	/// </summary>
	[Export] public PlacementProfile[] Placements { get; set; } = [];
	/// <summary>What kind of place the room is (room tags such as graves or crypt), so content that prefers such places
	/// finds it, like the monsters whose spawn profile names the tag (<see cref="MonsterSpawnProfile.PreferredRoomTags"/>).</summary>
	[Export] public WorldTag[] Tags { get; set; } = [];
	/// <summary>
	/// The motif this room puts on the whole floor when the run draws it there as its own room: a den's silk, goo or
	/// dead warn of it in every room and corridor around it. No other floor carries the motif; none leaves the floor alone.
	/// </summary>
	[Export] public WorldTag FloorMotif { get; set; }
	/// <summary>Most copies of this definition one floor holds; 0 leaves it unlimited.</summary>
	[Export(PropertyHint.Range, "0,10")] public int MaxPerFloor { get; set; }

	/// <summary>Estimated number of realized floor regions contributed when this definition is placed.</summary>
	public virtual int EstimatedRoomCount => 1;

	/// <summary>True when this definition can be assembled in <paramref name="look"/>; a null look (previews) takes every definition.</summary>
	public virtual bool SupportsLook(WorldTag look) => WorldTag.Allows(Looks, look);

	/// <summary>Whether the requested doorway range overlaps this room's. Groups check their members during assembly.</summary>
	internal bool SupportsDoorways(int? minimum, int? maximum = null) =>
		this is not RoomType room || (minimum == null || room.MaxDoorways >= minimum)
			&& (maximum == null || room.MinDoorways <= maximum);

	public abstract string[] Validate();

	/// <summary>The key placement <paramref name="index"/> draws its run chance with.</summary>
	public string PlacementKey(int index) => $"{Id}#{index}";

	/// <summary>Problems with the definition's placements, for <see cref="Validate"/>.</summary>
	protected IEnumerable<string> ValidatePlacements() => Placements.SelectMany((placement, index) =>
		placement?.Validate($"Room {Id} placement {index}") ?? [$"Room {Id}: remove empty placements."])
		.Concat(Tags.Any(tag => tag?.Kind != WorldTagKind.Room) ? [$"Room {Id}: its tags must be room tags."] : [])
		.Concat(FloorMotif is { Kind: not WorldTagKind.Motif } ? [$"Room {Id}: its floor motif must be a motif tag."] : []);
}