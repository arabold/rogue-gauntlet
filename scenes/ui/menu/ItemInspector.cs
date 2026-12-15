using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The right half of a run-menu tab of items: the selected item large on its shade, its name in its quality's color
/// with the stack count, its details, and a button for each thing the tab offers for it, each carrying its shortcut.
/// </summary>
public partial class ItemInspector : VBoxContainer
{
	/// <summary>An action button was pressed: the action it stands for, as its shortcut shows it.</summary>
	[Signal] public delegate void ActionPressedEventHandler(StringName action);

	[Export] public Preview Preview { get; set; }
	[Export] public Label NameLabel { get; set; }
	[Export] public Label QuantityLabel { get; set; }
	[Export] public ItemDetailsView Details { get; set; }
	/// <summary>Holds the action buttons, laid out as the tab wants them.</summary>
	[Export] public Container Actions { get; set; }
	[Export] public PackedScene ButtonScene { get; set; }
	/// <summary>Size of each action button.</summary>
	[Export] public Vector2 ButtonSize { get; set; } = new(350, 92);

	private static readonly StringName PrimaryButton = "PrimaryButton";

	/// <summary>Shows <paramref name="entry"/>'s item as <paramref name="viewer"/> knows it; nothing for no entry.</summary>
	public void ShowItem(InventoryItemSlot entry, Player viewer)
	{
		Item item = entry?.Item;
		// The large model renders live only while it shows something.
		Preview.ShowItem(item);
		Preview.Animated = item != null;
		NameLabel.Text = item != null ? ItemIdentity.ResolveDisplayName(item) : "";
		NameLabel.SelfModulate = GamePalette.Quality(item);
		NameLabel.GetAncestorOrNull<AutoScrollViewport>()?.ResetScroll();
		QuantityLabel.Text = entry is { Quantity: > 1 } ? $"×{entry.Quantity}" : "";
		Details.SetItem(item, viewer);
	}

	/// <summary>
	/// One button per prompt of a single action, in order, the first as the primary one. A range of actions (the quick
	/// slots) gets none: its keys and the quick row do it. Buttons are made as needed and kept, so moving between items
	/// with different verbs keeps the others where they were.
	/// </summary>
	public void ShowActions(IEnumerable<MenuPrompt> prompts)
	{
		int shown = 0;
		foreach (MenuPrompt prompt in prompts.Where(prompt => prompt.Actions.Length == 1))
		{
			ShortcutButton button = shown < Actions.GetChildCount() ? Actions.GetChild<ShortcutButton>(shown) : AddButton(shown == 0);
			button.Text = prompt.Label;
			button.ShowShortcut(prompt.Actions[0]);
			button.Show();
			shown++;
		}
		for (int i = shown; i < Actions.GetChildCount(); i++)
		{
			Actions.GetChild<Control>(i).Hide();
		}
	}

	private ShortcutButton AddButton(bool primary)
	{
		var button = ButtonScene.Instantiate<ShortcutButton>();
		button.CustomMinimumSize = ButtonSize;
		if (primary) button.ThemeTypeVariation = PrimaryButton;
		button.Pressed += () => EmitSignalActionPressed(button.Hint.ActionBinding);
		Actions.AddChild(button);
		return button;
	}
}