using Godot;
using System.Collections.Generic;

[Tool]
[GlobalClass]
public partial class Item : ObservableResource
{
	[Export] public string Name { get; protected set => SetValue(ref field, value); }
	/// <summary>
	/// The item's own world model. Identifiable types (potions, scrolls, jewelry) leave it empty: they only ever
	/// show their run appearance, so read the shown model through <see cref="ItemIdentity.ResolveScene"/>.
	/// </summary>
	[Export] public PackedScene Scene { get; protected set => SetValue(ref field, value); }
	[Export] public int Value { get; protected set => SetValue(ref field, value); } = 0;
	[Export] public bool ShowInInventory { get; protected set => SetValue(ref field, value); } = true;
	[Export] public bool IsStackable { get; protected set => SetValue(ref field, value); } = false;
	[Export(PropertyHint.Range, "1,999")] public int MaxStackSize { get; protected set => SetValue(ref field, Mathf.Max(1, value)); } = 1;
	/// <summary>Runtime provenance and identity; definitions have neither.</summary>
	public string SourceDefinitionPath { get; internal set; } = "";
	public string InstanceId { get; internal set; } = "";
	public bool IsRuntimeInstance => !string.IsNullOrEmpty(InstanceId);
	public bool CanStack => IsStackable && this is not (EquipableItem or FoodItem) && MaxStackSize > 1;
	public string DefinitionPath => IsRuntimeInstance ? SourceDefinitionPath : ResourcePath;
	/// <summary>
	/// Quest items cannot be dropped or destroyed.
	/// </summary>
	[Export] public bool IsQuestItem { get; protected set => SetValue(ref field, value); } = false;

	/// <summary>
	/// What the item does, as a line icon in the style of the monsters' attack cues: a bolt's effect, a crystal's or spell
	/// weapon's spell shape. Slots show it beside their count, as the hand slot does, and the item details above their
	/// lines. Null for most items.
	/// </summary>
	public virtual Texture2D EffectIcon => null;
	/// <summary>The color <see cref="EffectIcon"/> is drawn in: white keeps an icon's own colors; a spell's or an elemental bolt's element tints its icon.</summary>
	public virtual Color EffectIconTint => Colors.White;

	/// <summary>
	/// The hidden type using, wearing or identifying this item reveals: its own, or for a spell weapon the spell of the
	/// crystal it holds. Null when nothing about it is hidden run-wide.
	/// </summary>
	public virtual IIdentifiable HiddenType => this as IIdentifiable;

	/// <summary>Reveals what the item hides about itself, short of its run-wide type: attributes, a curse status.</summary>
	public virtual void RevealOwnTraits() { }

	/// <summary>
	/// The item's own say over whether <paramref name="player"/> can take it now, before any room in the pack is
	/// counted: a backpack no larger than the worn one is refused. Every acquisition asks it, pickups and purchases alike.
	/// </summary>
	public virtual ItemOperationResult CanPickUp(Player player) => ItemOperationResult.Ok;

	public virtual void OnPickup(Player player, int quantity)
	{ }

	public virtual void OnDropped(Player player, int quantity)
	{ }

	public virtual void OnDestroyed(Player player, int quantity)
	{ }
}