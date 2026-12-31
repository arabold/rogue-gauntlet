using Godot;
using System;

/// <summary>Whether a slot is a valid pick while the inventory is in targeting mode.</summary>
public enum SlotTargetingState
{
	None,
	Eligible,
	Ineligible,
}

public partial class ItemSlotPanel : PanelContainer
{
	/// <summary>The slot was chosen: by the accept key while it holds the focus, or by a click with either mouse button.</summary>
	[Signal] public delegate void ItemSelectedEventHandler(ItemSlotPanel itemSlotPanel);
	/// <summary>The slot took the focus, by keys or by the pointer moving onto it; its item is the one to describe.</summary>
	[Signal] public delegate void ItemHighlightedEventHandler(ItemSlotPanel itemSlotPanel);

	[Export] public Button Button { get; set; }
	[Export] public ItemIcon Icon { get; set; }
	[Export] public ItemSlotOverlay Overlay { get; set; }
	/// <summary>Shows one of the marks below, in a lower corner.</summary>
	[Export] public TextureRect Mark { get; set; }
	/// <summary>The selection glow, drawn behind the item so the model stands on it rather than under it.</summary>
	[Export] public Panel Glow { get; set; }
	/// <summary>The quality color, cut to the inside of the niche so it never covers the rim.</summary>
	[Export] public Panel Tint { get; set; }
	/// <summary>Opacity of the quality tint (<see cref="GamePalette.Quality(ItemQuality)"/>) behind Magic and Rare equipment.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float QualityTintAlpha { get; set; } = 0.45f;
	/// <summary>Fades the slot back without disabling it, e.g. gear that does not fit the slot being filled.</summary>
	public bool Dimmed { get; set { field = value; ApplyModulate(); } }

	/// <summary>Marks a worn item.</summary>
	[Export] public Texture2D EquippedMark { get; set; }
	/// <summary>Takes <see cref="EquippedMark"/>'s place on gear the hero cannot wear, in the refusal color.</summary>
	[Export] public Texture2D UnwearableMark { get; set; }
	/// <summary>Takes the same place on gear that beats what the hero wears and that it can wear.</summary>
	[Export] public Texture2D BetterMark { get; set; }

	/// <summary>The niche's look while it is empty, while it holds an item, and while the item in it is worn.</summary>
	[Export] public StringName EmptyLook { get; set; } = "SlotPanel";
	[Export] public StringName FilledLook { get; set; } = "SlotPanel";
	[Export] public StringName WornLook { get; set; } = "GildedSlotPanel";

	private SlotTargetingState _targeting;
	private Action _unsubscribeSlot = () => { };
	private Action _unsubscribeItem = () => { };
	/// <summary>The item whose own <c>Changed</c> relabels this slot, e.g. when its attributes or curse are revealed.</summary>
	private Item _observedItem;
	private bool _isPointedAt;

	public bool IsEquipped { get; private set; }
	protected bool IsUnwearable { get; private set; }
	private bool _isBetter;
	public InventoryItemSlot Slot { get; private set; }

	public override void _Ready()
	{
		Button.Pressed += () => EmitSignalItemSelected(this);
		// The right button means the same as the left: both ask what to do with the item.
		Button.GuiInput += @event =>
		{
			if (!Button.Disabled && @event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right })
			{
				EmitSignalItemSelected(this);
			}
		};
		// Pointing at a slot only lights it; a click or the keys select it. The focused item comes alive; every other
		// slot stays a still, render-once icon.
		Button.MouseEntered += () => SetPointedAt(true);
		Button.MouseExited += () => SetPointedAt(false);
		Button.FocusEntered += () => { OnFocusChanged(); EmitSignalItemHighlighted(this); };
		Button.FocusExited += OnFocusChanged;

		Update();
	}

	/// <summary>Gives the slot the keyboard focus, if it can take it.</summary>
	public void FocusSlot()
	{
		if (!Button.Disabled && Button.FocusMode != FocusModeEnum.None) { Button.GrabFocus(); }
	}

	/// <summary>Whether the slot can be focused; an empty pack niche cannot.</summary>
	public bool Selectable
	{
		get;
		set
		{
			field = value;
			// Empty niches stay out of keyboard navigation, but a click on one still clears the inspection.
			Button.FocusMode = value ? FocusModeEnum.All : FocusModeEnum.None;
		}
	} = true;

	/// <summary>
	/// Shows <paramref name="slot"/>, and how its gear suits <paramref name="viewer"/>: whether they can wear it, and
	/// whether it beats what they wear.
	/// </summary>
	public void SetItem(InventoryItemSlot slot, bool isEquipped, Player viewer = null)
	{
		_unsubscribeSlot();
		Slot = slot;
		IsEquipped = isEquipped;
		var gear = slot?.Item as EquipableItem;
		IsUnwearable = viewer?.InventoryController.Shortfalls(gear).Length > 0;
		_isBetter = viewer?.Inventory.IsBetterThanWorn(gear) == true;

		_unsubscribeSlot = this.SubscribeUntilExit(
			Slot,
			slot => slot.Changed += Update,
			slot => slot.Changed -= Update);

		Update();
	}

	// Tracked from the signals: the button only clears IsHovered() after MouseExited has fired.
	private void SetPointedAt(bool pointedAt)
	{
		_isPointedAt = pointedAt;
		UpdatePreviewAnimation();
	}

	private void OnFocusChanged()
	{
		Glow.Visible = Button.HasFocus();
		UpdatePreviewAnimation();
	}

	private void UpdatePreviewAnimation() => Icon.Preview.Animated = _isPointedAt || Button.HasFocus();

	/// <summary>
	/// Applies the inventory's targeting-mode visuals. Ineligible slots dim and disable
	/// their button so the eligibility signal is unambiguous at a glance; eligible slots
	/// (and no active targeting) look and behave normally.
	/// </summary>
	public void SetTargetingState(SlotTargetingState state)
	{
		_targeting = state;
		Button.Disabled = state == SlotTargetingState.Ineligible;
		ApplyModulate();
	}

	private void ApplyModulate() =>
		Modulate = _targeting == SlotTargetingState.Ineligible || Dimmed ? new Color(1f, 1f, 1f, 0.35f) : Colors.White;

	/// <summary>Follows the shown item's own <c>Changed</c>, so per-item reveals and in-place changes relabel the slot.</summary>
	private void ObserveItem(Item item)
	{
		if (item == _observedItem) { return; }
		_unsubscribeItem();
		_observedItem = item;
		_unsubscribeItem = this.SubscribeUntilExit(item, observed => observed.Changed += Update, observed => observed.Changed -= Update);
	}

	/// <summary>Draws the slot's item anew: a different one, or the same after it changed.</summary>
	protected virtual void Update()
	{
		ObserveItem(Slot?.Item);

		if (Slot != null && Slot.Item != null)
		{
			Icon.Filled = true;
			Icon.Preview.ShowItem(Slot.Item);
			Overlay.ShowItem(Slot.Item, Slot.Quantity);
			// The border says worn, the background says quality, so a worn rare item shows both.
			ThemeTypeVariation = IsEquipped ? WornLook : FilledLook;
			Mark.Texture = IsUnwearable ? UnwearableMark : IsEquipped ? EquippedMark : _isBetter ? BetterMark : null;
			Mark.Visible = Mark.Texture != null;
			Mark.SelfModulate = IsUnwearable ? GamePalette.Refusal : Colors.White;

			// The quality is never secret, so unidentified items tint too; only Magic and Rare stand out.
			Tint.Visible = Slot.Item is IQualityItem { Quality: >= ItemQuality.Magic };
			if (Tint.Visible)
			{
				Tint.SelfModulate = GamePalette.Quality(((IQualityItem)Slot.Item).Quality) with { A = QualityTintAlpha };
			}
		}
		else
		{
			Icon.Preview.ShowItem(null);
			Icon.Filled = false;
			Overlay.ShowItem(null, 0);
			ThemeTypeVariation = EmptyLook;
			Mark.Visible = false;
			Tint.Visible = false;
		}
	}
}