using Godot;

/// <summary>One badge and stack readout shared by the pack, quick actions and equipped hands.</summary>
[Tool]
[GlobalClass]
public partial class ItemSlotOverlay : Control
{
	[Export] public TextureRect EffectIcon { get; set; }
	[Export] public Label QuantityLabel { get; set; }

	/// <summary>Only stackable items show a count, including an assigned but depleted stack.</summary>
	public void ShowItem(Item item, int quantity)
	{
		EffectIcon.ShowEffectIcon(item);
		bool stackable = item is { CanStack: true };
		QuantityLabel.Text = stackable ? $"x{quantity}" : "";
		QuantityLabel.Visible = stackable;
	}
}