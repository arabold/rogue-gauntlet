using Godot;

/// <summary>
/// What handling an item sounds like. Items of one make share a profile, so a new item sounds right by pointing at one;
/// an empty cue falls back to the inventory's <see cref="PlayerInventoryController.DefaultSounds"/>.
/// </summary>
[Tool, GlobalClass]
public partial class ItemSoundProfile : Resource
{
	[Export] public SoundCueProfile PickupCue { get; set; }
	[Export] public SoundCueProfile DropCue { get; set; }
	[Export] public SoundCueProfile EquipCue { get; set; }
	/// <summary>Drinking, reading or eating it.</summary>
	[Export] public SoundCueProfile UseCue { get; set; }
}
