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
	/// <summary>The upper right's number: a stack's count.</summary>
	[Export] public Label CornerLabel { get; set; }

	private Item _item;
	private int _quantity;

	public override void _Ready()
	{
		if (Engine.IsEditorHint()) return;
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
		EffectIcon.ShowEffectIcon(item);
		CornerLabel.Text = item is { CanStack: true } ? $"x{quantity}" : "";
		CornerLabel.Visible = CornerLabel.Text != "";
	}

	private void OnItemIdentified(string typeId) => ShowItem(_item, _quantity);
}