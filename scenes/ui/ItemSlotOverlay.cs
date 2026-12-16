using Godot;

/// <summary>
/// One badge and stack readout shared by the pack, quick actions and equipped hands. It redraws its badge when the run
/// learns an item type, so a host only says what the slot holds.
/// </summary>
[Tool]
[GlobalClass]
public partial class ItemSlotOverlay : Control
{
	[Export] public TextureRect EffectIcon { get; set; }
	[Export] public Label QuantityLabel { get; set; }

	private Item _item;

	public override void _Ready()
	{
		if (Engine.IsEditorHint()) return;
		// Learning a type from another stack or size, or a spell weapon's spell, reveals the badge in place.
		this.SubscribeUntilExit(
			SignalBus.Instance,
			signalBus => signalBus.ItemIdentified += OnItemIdentified,
			signalBus => signalBus.ItemIdentified -= OnItemIdentified);
	}

	/// <summary>Only stackable items show a count, including an assigned but depleted stack.</summary>
	public void ShowItem(Item item, int quantity)
	{
		_item = item;
		EffectIcon.ShowEffectIcon(item);
		bool stackable = item is { CanStack: true };
		QuantityLabel.Text = stackable ? $"x{quantity}" : "";
		QuantityLabel.Visible = stackable;
	}

	private void OnItemIdentified(string typeId) => EffectIcon.ShowEffectIcon(_item);
}