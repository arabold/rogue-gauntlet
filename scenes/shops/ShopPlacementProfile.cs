using Godot;

/// <summary>
/// A keeper the generator stands on one floor of a realm, near where the hero arrives. The realm lists its shops, so a
/// keeper moves with the realm's depth band instead of being tied to an absolute depth.
/// </summary>
[Tool] // Exported by the tool Realm script: a tool script's exports must be tool types in the editor.
[GlobalClass]
public partial class ShopPlacementProfile : Resource
{
	/// <summary>Stable save key, unique among the realm's shops.</summary>
	[Export] public string Id { get; set; } = "";
	/// <summary>
	/// The realm floor the keeper stands on, from 1 for the realm's first depth (<see cref="Realm.FloorOf"/>). Shops greet
	/// the hero on the first floor after a gatekeeper, whose floor is the realm's last.
	/// </summary>
	[Export(PropertyHint.Range, "1,10,1,or_greater")] public int Floor { get; set; } = 1;
	[Export] public PackedScene KeeperScene { get; set; }
	/// <summary>The room the shop trades in, placed as its floor's headline; without one, or when it does not fit, the keeper stands near the arrival.</summary>
	[Export] public RoomDefinition Room { get; set; }
	/// <summary>The prop in <see cref="Room"/> the keeper stands beside.</summary>
	[Export] public Prop Stall { get; set; }
	/// <summary>Outside a shop room, the keeper prefers a spot this far ahead of the arrival, in the direction the hero walks off the stairs.</summary>
	[Export(PropertyHint.Range, "0,30,0.1,or_greater,suffix:m")] public float DistanceFromArrival { get; set; } = 7f;
	[Export(PropertyHint.Range, "0,30,0.1,or_greater,suffix:m")] public float MinimumDistanceFromArrival { get; set; } = 3f;
}