using Godot;

/// <summary>
/// One badge and stack count shared by the pack, quick actions and equipped hands. It redraws when the run learns an
/// item type, so a host only says what the slot holds.
/// </summary>
[Tool]
[GlobalClass]
public partial class ItemSlotOverlay : Control
{
	[Export] public TextureRect EffectIcon { get; set; }
	/// <summary>The upper right's number: a stack's count, or the hits a weapon's coating still lasts.</summary>
	[Export] public Label CornerLabel { get; set; }

	/// <summary>
	/// Whether weapons and their loads show an element or effect. The HUD does, for the shot about to be fired; in the menus
	/// the item's details tell it. Potions and scrolls always do, since a run gives them their looks at random, and so does
	/// a coated weapon, since its coating wears off.
	/// </summary>
	[Export] public bool ShowsWeaponEffects { get; set; } = true;

	/// <summary>
	/// How far the badge and the count stand in from the corners. A round button's hang over its rim; a square niche has
	/// the room to keep them inside.
	/// </summary>
	[Export] public float Inset { get; set; }

	private Item _item;
	private int _quantity;

	public override void _Ready()
	{
		if (Engine.IsEditorHint()) return;
		EffectIcon.Position += new Vector2(Inset, Inset);
		CornerLabel.OffsetRight -= Inset;
		CornerLabel.OffsetTop += Inset;
		// Learning a type from another stack or size, or a spell weapon's spell, reveals the badge in place.
		this.SubscribeUntilExit(
			SignalBus.Instance,
			signalBus => signalBus.ItemIdentified += OnItemIdentified,
			signalBus => signalBus.ItemIdentified -= OnItemIdentified);
	}

	/// <summary>Stackable items show a count, including an assigned but depleted stack.</summary>
	public void ShowItem(Item item, int quantity)
	{
		_item = item;
		_quantity = quantity;
		var coated = item is Weapon { Coating: not null } weapon ? weapon : null;
		EffectIcon.ShowEffectIcon(ShowsWeaponEffects || item is ConsumableItem || coated != null ? item : null);
		CornerLabel.Text = item is { CanStack: true } ? $"×{quantity}"
			: coated != null ? $"×{coated.CoatingHits}" : "";
		CornerLabel.Visible = CornerLabel.Text != "";
	}

	private void OnItemIdentified(string typeId) => ShowItem(_item, _quantity);
}