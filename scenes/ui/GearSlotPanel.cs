using Godot;

/// <summary>What pressing a button of the inventory would do to a gear niche.</summary>
public enum GearSlotHint
{
	None,
	/// <summary>The selected item goes here.</summary>
	Takes,
	/// <summary>What is here comes off for the selected item.</summary>
	Loses,
}

/// <summary>
/// A painted niche of the run menu's Inventory, for worn gear, the pack and the quick slots alike. On top of a plain slot
/// it marks an unidentified or cursed item (never more than one mark: gear the hero cannot wear, then cursed, then
/// unidentified, then better or in use), names the quick slot an item sits in, and outlines where an item would go.
/// Square niches hold things; a round one stands for a button of the game.
/// </summary>
public partial class GearSlotPanel : ItemSlotPanel
{
	/// <summary>Lower right: "?" on an item with something left to learn, a skull on a cursed one.</summary>
	[Export] public PanelContainer LoreMark { get; set; }
	[Export] public Label LoreLabel { get; set; }
	[Export] public TextureRect LoreSkull { get; set; }
	/// <summary>On the lower rim, as on the game's quick slots: the key of the quick slot holding the item.</summary>
	[Export] public KeyBinding QuickKey { get; set; }
	[Export] public Panel Outline { get; set; }
	/// <summary>What belongs in the niche, shown as a dark shape while it is empty.</summary>
	[Export] public Item Ghost { get; set; }
	/// <summary>Draws the slot as the game's own round buttons, which is what a quick slot is during play.</summary>
	[Export] public bool Round { get; set; }

	private static readonly StringName TakesLook = "GearHintPanel", LosesLook = "GearLosePanel", Unknown = "UnknownDisc",
		Cursed = "CursedDisc";
	private const float EchoAlpha = 0.4f;

	/// <summary>The quick slot whose key shows, from 1; 0 for none.</summary>
	public int QuickNumber
	{
		get;
		set
		{
			field = value;
			QuickKey.Visible = value > 0;
			if (value > 0) QuickKey.ActionBinding = $"quick_item_{value}";
			FollowInputDevice();
		}
	}

	/// <summary>Shows the key as the active device has it: a number, or a direction of the D-pad.</summary>
	public void FollowInputDevice() => QuickKey.UseGamepad = KeyBinding.GamepadActive;

	public GearSlotHint Hint
	{
		get;
		set
		{
			field = value;
			Outline.Visible = value != GearSlotHint.None;
			if (Outline.Visible) Outline.ThemeTypeVariation = value == GearSlotHint.Takes ? TakesLook : LosesLook;
		}
	}

	/// <summary>Drawn faintly in the empty niche: the two-handed weapon that also fills the off hand, or the used-up item a quick slot
	/// waits for, with its badge and a count of none as in play.</summary>
	public Item Echo
	{
		get;
		set
		{
			if (field == value) return;
			field = value;
			Update();
		}
	}

	protected override Item Pictured => base.Pictured ?? Echo ?? Ghost;

	public override void _Draw()
	{
		if (Round) RoundSlot.DrawCircleRim(this);
	}

	protected override void Update()
	{
		base.Update();
		Item item = Slot?.Item;
		bool cursed = item is ICursable { IsKnownCursed: true };
		LoreMark.Visible = !IsUnwearable && (cursed || item != null && !ItemIdentity.IsFullyIdentified(item));
		if (LoreMark.Visible) Mark.Visible = false;
		LoreMark.ThemeTypeVariation = cursed ? Cursed : Unknown;
		LoreSkull.Visible = cursed;
		LoreLabel.Visible = !cursed;
		bool echoes = item == null && Echo != null;
		if (echoes) ThemeTypeVariation = FilledLook;
		Icon.ShapeOnly = item == null && !echoes;
		if (echoes && Echo is ConsumableItem) Overlay.ShowItem(Echo, 0);
		Icon.Modulate = Overlay.EffectIcon.Modulate = new Color(1, 1, 1, echoes ? EchoAlpha : 1);
	}
}