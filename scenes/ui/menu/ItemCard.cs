using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>A button of the <see cref="ItemCard"/>: what it says, the key that does the same, and whether it can be pressed now.</summary>
public readonly record struct CardAction(string Label, StringName Action, bool Enabled = true);

/// <summary>
/// The item box of the Inventory and of a trade: the chosen item's name, type, numbers and bonuses in a painted frame, and under it the
/// buttons for what can be done with it. Everything keeps its place from item to item, so the eye and the thumb find it
/// again: an item with less to say leaves the rest of the box empty, and a button that is not needed leaves its gap.
/// </summary>
public partial class ItemCard : Control
{
	/// <summary>A button was pressed: the action it stands for, as its key shows it.</summary>
	[Signal] public delegate void ActionPressedEventHandler(StringName action);

	[ExportGroup("Item")]
	[Export] public PanelContainer Frame { get; set; }
	[Export] public Control Body { get; set; }
	[Export] public Label NameLabel { get; set; }
	/// <summary>Turns between what the item does and how it looks.</summary>
	[Export] public ShortcutButton Eye { get; set; }
	[Export] public TextureRect EyeIcon { get; set; }
	[Export] public Control TypeRow { get; set; }
	[Export] public Label KindLabel { get; set; }
	[Export] public Label NeedLabel { get; set; }
	[Export] public Label LoreLabel { get; set; }
	[Export] public Control CurseRibbon { get; set; }

	[ExportGroup("Pages")]
	[Export] public Control Info { get; set; }
	[Export] public AutoScrollViewport Details { get; set; }
	[Export] public Container Measures { get; set; }
	[Export] public Control Divider { get; set; }
	[Export] public Container Bonuses { get; set; }
	[Export] public Control CurseBar { get; set; }
	[Export] public Label CurseLabel { get; set; }
	[Export] public ItemIcon Picture { get; set; }
	/// <summary>The four quick slots, in place of the details while the player picks one of them.</summary>
	[Export] public Container QuickRow { get; set; }

	[ExportGroup("Buttons")]
	[Export] public Container Actions { get; set; }
	[Export] public PlaqueButton FirstButton { get; set; }
	[Export] public PlaqueButton SecondButton { get; set; }
	[Export] public Container QuietActions { get; set; }
	[Export] public PlaqueButton DropButton { get; set; }
	[Export] public PlaqueButton DestroyButton { get; set; }

	private static readonly StringName Inspect = "menu_inspect", Gold = "GoldPlaque", Wood = "WoodPlaque", Quiet = "QuietPlaque",
		LabelLook = "PageLabel", ValueLook = "PageValueLabel", OldLook = "PageOldValueLabel", GainLook = "PageGainLabel",
		LossLook = "PageLossLabel", LoreLook = "PageStateLabel", HarmLook = "PageHarmLabel", NoGap = "GapNone";
	private const string Separator = " · ";
	/// <summary>The theme's gap between the parts of a row, for the widths worked out here.</summary>
	private int Gap => GetThemeConstant("separation", "HBoxContainer");
	/// <summary>The theme's margin beside the details.</summary>
	private int SideMargin => GetThemeConstant("margin_left", "PadSides");
	private const float CaptionWidth = 130, IconWidth = 38, FrameSide = 34, FrameTop = 20,
		NameHeight = 64, TypeHeight = 36, RibbonWidth = 176;
	/// <summary>The font size below which a name takes a second line instead.</summary>
	private const int SmallestName = 34;

	private float _rowHeight = 55;
	/// <summary>Where the type line and the details start, and how tall the details are, under a name and a type of one line each.</summary>
	private float _typeTop, _infoTop, _infoHeight;
	private Item _item;
	/// <summary>What the hero lacks for the item, as <see cref="ItemSummary.Need"/> says it.</summary>
	private string _need = "";

	public IEnumerable<GearSlotPanel> QuickSlots => QuickRow.GetChildren().OfType<GearSlotPanel>();
	/// <summary>The buttons on show, in reading order.</summary>
	public IEnumerable<PlaqueButton> Buttons =>
		new[] { FirstButton, SecondButton, DropButton, DestroyButton }.Where(button => button.Visible);

	/// <summary>Whether the box shows the item itself instead of its details. It stays as the player left it from item to item.</summary>
	public bool ShowsPicture
	{
		get;
		set
		{
			field = value;
			EyeIcon.SelfModulate = Colors.White with { A = value ? 1 : 0.6f };
			ShowPage();
		}
	}

	/// <summary>What the eye does now, for the tab to offer on its key.</summary>
	public MenuPrompt EyePrompt => new(ShowsPicture ? "Details" : "Picture", Inspect);

	/// <summary>Turns the box between details and picture if <paramref name="action"/> is the eye's.</summary>
	public bool TakesEye(StringName action)
	{
		if (action != Inspect) return false;
		ShowsPicture = !ShowsPicture;
		return true;
	}

	/// <summary>Whether the player is picking a quick slot for the item.</summary>
	public bool PicksQuickSlot { get; set { field = value; ShowPage(); } }

	public override void _Ready()
	{
		foreach (PlaqueButton button in new[] { FirstButton, SecondButton, DropButton, DestroyButton })
			button.Pressed += () => EmitSignalActionPressed(button.Hint.ActionBinding);
		Eye.Pressed += () => EmitSignalActionPressed(Eye.Hint.ActionBinding);
		DropButton.Look(Quiet);
		DestroyButton.Look(Quiet);
		SecondButton.Look(Wood);
		ShowsPicture = false;
	}

	/// <summary>
	/// Sizes the box for a page between a phone's (<paramref name="room"/> 0) and a desktop's (1). The buttons always
	/// start at the same height, below the tallest item.
	/// </summary>
	public void Arrange(float room)
	{
		float width = Size.X, side = Mathf.Lerp(14, 18, room), top = Mathf.Lerp(12, 20, room);
		float type = 64 + Mathf.Lerp(4, 10, room);
		float info = Mathf.Lerp(296, 392, room), infoTop = top + type + 36 + Mathf.Lerp(18, 34, room);
		float frame = infoTop + info + Mathf.Lerp(22, 26, room);
		_rowHeight = Mathf.Lerp(45, 56, room);
		Frame.Place(-FrameSide, -FrameTop, width + FrameSide * 2, frame + FrameTop);
		Body.Place(side, top, width - side * 2, frame - top);
		Eye.Place(width - side * 2 - Eye.CustomMinimumSize.X, 0, Eye.CustomMinimumSize.X, 64);
		(_typeTop, _infoTop, _infoHeight) = (type, infoTop - top, info);
		float buttons = frame + Mathf.Lerp(8, 9, room), tall = Mathf.Lerp(74, 92, room), low = Mathf.Lerp(68, 76, room);
		Actions.Place(0, buttons, width, tall);
		QuietActions.Place(0, buttons + tall + 7, width, low);
		foreach (GearSlotPanel slot in QuickSlots) slot.CustomMinimumSize = Vector2.One * Mathf.Min(110, (width - side * 2 - 60) / 4);
		FitHead();
	}

	/// <summary>Shows <paramref name="item"/> as <paramref name="viewer"/> knows it; without one the box is gone, frame and all.</summary>
	public void ShowItem(Item item, Player viewer)
	{
		bool isNew = item != _item;
		_item = item;
		Frame.Visible = Body.Visible = item != null;
		ShowPage();
		if (item == null) return;
		ItemSummary summary = ItemSummary.Of(item, viewer);
		NameLabel.Text = summary.Name;
		// The quality's color, light enough to read as letters.
		NameLabel.SelfModulate = item is IQualityItem { Quality: >= ItemQuality.Magic } ? GamePalette.Quality(item).Lightened(0.45f) : Colors.White;
		KindLabel.Text = summary.Kind;
		_need = summary.Need;
		CurseRibbon.Visible = summary.Lore == ItemLore.Cursed;
		LoreLabel.Text = summary.Lore is ItemLore.Identified or ItemLore.Unidentified ? summary.Lore.ToString() : "";
		LoreLabel.ThemeTypeVariation = summary.Lore == ItemLore.Identified ? LabelLook : LoreLook;
		FitHead();
		Tell(summary);
		// The same item told anew, such as after a press on Destroy, stays where the player scrolled it.
		if (isNew) Details.ResetScroll();
	}

	private void ShowPage()
	{
		QuickRow.Visible = PicksQuickSlot;
		Picture.Visible = ShowsPicture && !PicksQuickSlot;
		// The large model is loaded and renders only while it is looked at.
		Picture.Preview.ShowItem(Picture.Visible ? _item : null);
		Picture.Preview.Animated = Picture.Visible && _item != null;
		Details.Visible = !ShowsPicture && !PicksQuickSlot;
	}

	private void Tell(ItemSummary summary)
	{
		Clear(Measures);
		Clear(Bonuses);
		foreach (ItemMeasure measure in summary.Measures) Measures.AddChild(MeasureRow(measure));
		foreach (DescriptionLine line in summary.Lines) Measures.AddChild(TextRow(line.Text, LabelLook, StatIcons.Of(line)));

		// The bar takes its width from the rows when they are taller than the box.
		float half = (Details.Size.X - Details.GetVScrollBar().GetCombinedMinimumSize().X) / 2 - SideMargin;
		HBoxContainer open = null;
		foreach (ItemBonus bonus in summary.Bonuses)
		{
			bool isShort = WidthOf(bonus) <= half;
			HBoxContainer row = isShort && open != null ? open : Row(NoGap);
			if (row != open) Bonuses.AddChild(row);
			row.AddChild(BonusCell(bonus));
			open = isShort && row != open ? row : null;
		}
		// A last bonus on its own keeps to its column.
		if (open != null) open.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1, MouseFilter = MouseFilterEnum.Ignore });
		if (summary.Promise.Length > 0) Bonuses.AddChild(TextRow(summary.Promise, LoreLook));
		if (summary.Lesson.Length > 0) Bonuses.AddChild(TextRow(summary.Lesson, LabelLook));
		CurseBar.Visible = summary.Curse.Length > 0;
		CurseLabel.Text = summary.Curse;
		Divider.Visible = Measures.GetChildCount() > 0 && (Bonuses.GetChildCount() > 0 || CurseBar.Visible);
		Divider.CustomMinimumSize = new Vector2(0, _rowHeight);
	}

	private HBoxContainer MeasureRow(ItemMeasure measure)
	{
		HBoxContainer row = IconRow(measure.Icon);
		Label caption = Text(measure.Caption, LabelLook);
		caption.CustomMinimumSize = new Vector2(CaptionWidth - Gap, 0);
		row.AddChild(caption);
		StringName look = measure.Change > 0 ? GainLook : measure.Change < 0 ? LossLook : ValueLook;
		// In a narrow box the new value goes below the old one, with its arrow.
		var values = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
		HBoxContainer now = Row();
		if (measure.Worn.Length > 0)
		{
			values.AddChild(Text(measure.Worn, OldLook));
			now.AddChild(Text("→", look));
		}
		now.AddChild(Text(measure.Value, look));
		values.AddChild(now);
		row.AddChild(values);
		return row;
	}

	/// <summary>The width of a bonus's line; only two that fit their halves of the box share a row.</summary>
	private float WidthOf(ItemBonus bonus) => IconWidth + 2 * Gap + WidthOf(bonus.Value, ValueLook) + WidthOf(bonus.Words, LabelLook);

	private float WidthOf(string text, StringName look) =>
		GetThemeFont("font", look).GetStringSize(text, fontSize: GetThemeFontSize("font_size", look)).X;

	private float AscentOf(StringName look) => GetThemeFont("font", look).GetAscent(GetThemeFontSize("font_size", look));

	private static HBoxContainer BonusCell(ItemBonus bonus)
	{
		HBoxContainer cell = IconRow(StatIcons.Of(new DescriptionLine("", bonus.Stat, bonus.Look)));
		cell.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		Label value = Text(bonus.Value, bonus.Value.StartsWith('-') || bonus.Value.StartsWith('−') ? LossLook : ValueLook);
		if (bonus.Element != DamageElement.None && value.ThemeTypeVariation != LossLook) value.SelfModulate = GamePalette.Element(bonus.Element).Lightened(0.4f);
		cell.AddChild(value);
		Label words = Text(bonus.Words, LabelLook, wraps: true);
		words.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		cell.AddChild(words);
		return cell;
	}

	private static HBoxContainer TextRow(string text, StringName look, LineIcon icon = default)
	{
		HBoxContainer row = IconRow(icon);
		Label label = Text(text, look, wraps: true);
		label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		row.AddChild(label);
		return row;
	}

	/// <summary>A row that starts with <paramref name="icon"/>, or with its empty place, so that all words line up.</summary>
	private static HBoxContainer IconRow(LineIcon icon)
	{
		HBoxContainer row = Row();
		row.AddChild(new TextureRect
		{
			Texture = icon.Texture,
			SelfModulate = icon.Tint,
			CustomMinimumSize = new Vector2(IconWidth, 0),
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
			MouseFilter = MouseFilterEnum.Ignore,
		});
		return row;
	}

	private static HBoxContainer Row(StringName look = null) => new() { MouseFilter = MouseFilterEnum.Ignore, ThemeTypeVariation = look ?? "" };

	private static Label Text(string text, StringName look, bool wraps = false) => new()
	{
		Text = text,
		ThemeTypeVariation = look,
		SizeFlagsVertical = SizeFlags.Fill,
		VerticalAlignment = VerticalAlignment.Center,
		AutowrapMode = wraps ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off,
	};

	/// <summary>Empties <paramref name="container"/> and spaces the rows it gets next for the page's size.</summary>
	private void Clear(Container container)
	{
		container.ClearChildren();
		container.AddThemeConstantOverride("separation", Mathf.RoundToInt(_rowHeight - 41));
	}

	/// <summary>
	/// Places the name, the type and the details below each other. A name or type that takes a second line takes its room
	/// from the details, which scroll, so the frame and the buttons stay.
	/// </summary>
	private void FitHead()
	{
		float width = Body.Size.X;
		if (width <= 0) return;
		float down = FitName(width - Eye.CustomMinimumSize.X), top = _typeTop + down;
		float line = GetThemeFont("font", LabelLook).GetHeight(GetThemeFontSize("font_size", LabelLook));
		// The ribbon's band is 42 tall, its fold below it 6: the band is centered on the line it ends.
		CurseRibbon.Place(width + FrameSide + 8 + (Size.X - width) / 2 - RibbonWidth, top + (line - 42) / 2, RibbonWidth, 48);
		down += FitType(width, top);
		Info.Place(-SideMargin, _infoTop + down, width + 2 * SideMargin, _infoHeight - down);
	}

	/// <summary>
	/// A long name shrinks until it fits its line, and one that would get too small to read takes two. Returns the height
	/// it needs beyond its line.
	/// </summary>
	private float FitName(float width)
	{
		NameLabel.RemoveThemeFontSizeOverride("font_size");
		Font font = NameLabel.GetThemeFont("font");
		int size = NameLabel.GetThemeFontSize("font_size");
		float line = font.GetStringSize(NameLabel.Text, fontSize: size).X;
		if (line > width) size = Mathf.FloorToInt(size * width / line);
		bool wraps = size < SmallestName;
		float height = NameHeight;
		if (wraps)
		{
			for (size = SmallestName; size > 1 && font.GetMultilineStringSize(NameLabel.Text, width: width, fontSize: size).Y > font.GetHeight(size) * 2.5f; size--) { }
			height = Mathf.Max(NameHeight, TallOf(size));
		}
		NameLabel.AddThemeFontSizeOverride("font_size", size);
		NameLabel.AutowrapMode = wraps ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
		NameLabel.Place(0, 0, width, height);
		return height - NameHeight;

		float TallOf(int size) => HeightOf(NameLabel, font, size, width);
	}

	/// <summary>
	/// What the hero lacks follows the type on its line where both fit beside the item's state, else it stands below.
	/// Returns the height the text needs beyond one line.
	/// </summary>
	private float FitType(float width, float top)
	{
		float lore = LoreLabel.Text.Length > 0 ? WidthOf(LoreLabel.Text, LoreLabel.ThemeTypeVariation) + 2 : 0;
		float beside = CurseRibbon.Visible ? CurseRibbon.Position.X - Gap : lore > 0 ? width - lore - 2 * Gap : width;
		float kind = WidthOf(KindLabel.Text, LabelLook), need = WidthOf(Separator + _need, HarmLook) + 2;
		// Two fonts in one line: they share the baseline, not the top.
		LoreLabel.Place(width - lore, AscentOf(LabelLook) - AscentOf(LoreLabel.ThemeTypeVariation), lore, 0);
		float height = KindLabel.Text.Length > 0 ? PlaceText(KindLabel, 0, 0, beside) : 0;
		bool follows = height > 0 && kind + need <= beside;
		NeedLabel.Text = follows && _need.Length > 0 ? Separator + _need : _need;
		if (_need.Length > 0)
		{
			if (follows) PlaceText(NeedLabel, kind, 0, need);
			else height += PlaceText(NeedLabel, 0, height, height > 0 && !CurseRibbon.Visible ? width : beside);
		}
		height = Mathf.Max(TypeHeight, height);
		TypeRow.Place(0, top, width, height);
		return height - TypeHeight;
	}

	/// <summary>The height <paramref name="label"/> needs for all its lines, the space after each included: it leaves out a line that does not fit whole.</summary>
	private static float HeightOf(Label label, Font font, int size, float width)
	{
		float text = font.GetMultilineStringSize(label.Text, width: width, fontSize: size).Y;
		return Mathf.Ceil(text + Mathf.Round(text / font.GetHeight(size)) * Mathf.Max(0, label.GetThemeConstant("line_spacing")));
	}

	/// <summary>Places a wrapping label and returns the height of its lines.</summary>
	private float PlaceText(Label label, float x, float y, float width)
	{
		StringName look = label.ThemeTypeVariation;
		float height = HeightOf(label, GetThemeFont("font", look), GetThemeFontSize("font_size", look), width);
		label.Place(x, y, width, height);
		return height;
	}

	/// <summary>
	/// Shows up to two buttons for the item and, below them, the quiet pair that gets rid of it. A single button takes
	/// both places; <paramref name="gold"/> is off while the accept key rests.
	/// </summary>
	public void ShowActions(IReadOnlyList<CardAction> actions, IReadOnlyList<CardAction> quiet, bool gold = true)
	{
		Eye.ShowShortcut(Inspect);
		FirstButton.Look(gold ? Gold : Wood);
		Offer(FirstButton, actions, 0);
		Offer(SecondButton, actions, 1);
		Offer(DropButton, quiet, 0);
		Offer(DestroyButton, quiet, 1);
	}

	private static void Offer(PlaqueButton button, IReadOnlyList<CardAction> actions, int index)
	{
		button.Visible = index < actions.Count;
		if (button.Visible) button.Offer(actions[index].Label, actions[index].Action, actions[index].Enabled);
	}
}