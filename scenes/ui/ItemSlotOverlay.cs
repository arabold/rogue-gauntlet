using Godot;

/// <summary>
/// One badge and corner number shared by the pack, quick actions and equipped hands. It redraws when the run learns an
/// item type, so a host only says what the slot holds.
/// </summary>
[Tool]
[GlobalClass]
public partial class ItemSlotOverlay : Control
{
	private static readonly StringName CountLook = "CountLabel";
	private static readonly StringName BonusLook = "CountBonusLabel";
	private static readonly StringName PenaltyLook = "CountPenaltyLabel";

	[Export] public TextureRect EffectIcon { get; set; }
	/// <summary>
	/// The upper right's number: a stack's count, or a weapon's or armor's <see cref="EquipableItem.BonusOverBase"/>, as
	/// gear never stacks.
	/// </summary>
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

	/// <summary>Stackable items show a count, including an assigned but depleted stack; gear its bonus unless it has none.</summary>
	public void ShowItem(Item item, int quantity)
	{
		_item = item;
		_quantity = quantity;
		EffectIcon.ShowEffectIcon(item);
		int bonus = (item as EquipableItem)?.BonusOverBase ?? 0;
		CornerLabel.Text = item is { CanStack: true } ? $"x{quantity}" : bonus != 0 ? StatModifier.FormatValue(bonus, false) : "";
		CornerLabel.ThemeTypeVariation = bonus switch { > 0 => BonusLook, < 0 => PenaltyLook, _ => CountLook };
		CornerLabel.Visible = CornerLabel.Text != "";
	}

	private void OnItemIdentified(string typeId) => ShowItem(_item, _quantity);
}