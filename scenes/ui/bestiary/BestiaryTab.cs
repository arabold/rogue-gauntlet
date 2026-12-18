using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>The same field guide opens from the title and from a paused run. Only the host owns Back.</summary>
public partial class BestiaryTab : RunMenuTab
{
	[Export] public Godot.Collections.Array<MonsterDefinition> Roster { get; set; } = [];
	[Export] public Texture2D Star { get; set; }
	[Export] public ShaderMaterial Portrait { get; set; }
	[Export] public ShaderMaterial Silhouette { get; set; }
	[Export] public Control Content { get; set; }
	[Export] public GridContainer Grid { get; set; }
	[Export] public Label Count { get; set; }
	[Export] public ScrollContainer Scroll { get; set; }
	[Export] public BestiaryPreview Preview { get; set; }
	[Export] public ShaderMaterial Animated { get; set; }
	[Export] public Label Heading { get; set; }
	[Export] public HBoxContainer Matchups { get; set; }
	[Export] public Label Description { get; set; }

	[Signal] public delegate void UnreadChangedEventHandler();

	private bool _markRead;
	private int _selected;
	private double _reading;
	private bool _placingFocus;
	private readonly List<Slot> _slots = [];
	private sealed record Slot(Button Button, TextureRect Image, Panel Glow, TextureRect Star);

	private static BestiaryProgress Journal => BestiaryProgress.Current;
	public Texture2D UnreadIcon => Roster.Any(entry => Journal.IsUnread(entry.Id)) ? Star : null;

	public override void _Ready()
	{
		SetProcess(false);
		Grid.SortChildren += RevealSelection;
		Resized += Fit;
		Fit();
	}

	/// <summary>Reserve the pennant above and let the host reserve any space for its own footer.</summary>
	private void Fit()
	{
		float scale = Mathf.Min((Size.X - 128) / Content.Size.X, (Size.Y - 216) / Content.Size.Y);
		if (scale <= 0) return;
		Content.Scale = Vector2.One * scale;
		Content.Position = new Vector2((Size.X - Content.Size.X * scale) / 2, 184);
	}

	public override void Open(Player player)
	{
		base.Open(player);
		if (_slots.Count == 0)
			for (int i = 0; i < Roster.Count; i++) AddSlot(i);
		Count.Text = $"{Roster.Count(entry => Journal.HasSeen(entry.Id))} / {Roster.Count} encountered";
		for (int i = 0; i < _slots.Count; i++)
		{
			var slot = _slots[i];
			var entry = Roster[i];
			slot.Image.Texture = entry.BestiaryPortrait;
			slot.Image.Material = Journal.HasSeen(entry.Id) ? Portrait : Silhouette;
			slot.Star.Visible = Journal.IsUnread(entry.Id);
		}
		Select(_selected, false);
	}

	/// <summary>Keep the glow inside the scroll clip, including when first layout establishes the scroll range.</summary>
	private void RevealSelection()
	{
		if (_slots.Count == 0 || !IsVisibleInTree()) return;
		var button = _slots[_selected].Button;
		float top = button.Position.Y;
		float bottom = top + button.Size.Y + 2 * Grid.Position.Y;
		Scroll.ScrollVertical = Mathf.RoundToInt(Mathf.Clamp(Scroll.ScrollVertical, bottom - Scroll.Size.Y, top));
	}

	public override void Close()
	{
		SetProcess(false);
		Preview.Clear();
		base.Close();
	}

	public override void FocusDefault()
	{
		_placingFocus = true;
		_slots[_selected].Button.GrabFocus();
		_placingFocus = false;
	}

	private void AddSlot(int index)
	{
		var button = new Button { ThemeTypeVariation = "SlotButton", MouseFilter = MouseFilterEnum.Pass, CustomMinimumSize = new(176, 144) };
		Grid.AddChild(button);
		var image = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = MouseFilterEnum.Ignore };
		button.AddChild(image);
		image.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		var glow = new Panel { ThemeTypeVariation = "SlotGlowPanel", MouseFilter = MouseFilterEnum.Ignore };
		button.AddChild(glow);
		glow.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		var star = new TextureRect { Texture = Star, Position = new(138, 6), MouseFilter = MouseFilterEnum.Ignore };
		button.AddChild(star);
		_slots.Add(new(button, image, glow, star));
		button.FocusEntered += () => { if (!_placingFocus) Select(index, true); };
		button.Pressed += () => Select(index, true);
	}

	private MonsterDefinition Selected => Roster[_selected];

	private void Select(int index, bool intentional)
	{
		if (Preview.Active && index != _selected)
		{
			_slots[_selected].Image.Texture = Selected.BestiaryPortrait;
			_slots[_selected].Image.Material = Portrait;
			Preview.Clear();
		}
		_selected = index;
		RevealSelection();
		for (int i = 0; i < _slots.Count; i++) _slots[i].Glow.Visible = i == index;
		var entry = Selected;
		bool known = Journal.HasSeen(entry.Id);
		Heading.Text = known ? entry.DisplayName : "Unknown creature";
		Description.Text = known ? entry.BestiaryDescription : "You haven’t met this creature yet. A glimpse on any run will fill this page.";
		foreach (Node child in Matchups.GetChildren()) child.Free();
		if (known)
		{
			AddElements("Resists", value => value is > 0 and < ResistanceRules.Immune);
			AddElements("Immune to", value => value >= ResistanceRules.Immune);
			AddElements("Weak against", value => value < 0);
		}
		Matchups.Visible = Matchups.GetChildCount() > 0;
		_reading = 0;
		_markRead = intentional && Journal.IsUnread(entry.Id);
		SetProcess(known);
	}

	private void AddElements(string label, Predicate<float> matches)
	{
		bool first = true;
		foreach (var element in ResistanceRules.Elements)
		{
			if (!matches(Selected.Resistance(element))) continue;
			if (first)
			{
				if (Matchups.GetChildCount() != 0) Matchups.AddChild(new Control { CustomMinimumSize = new(24, 0) });
				Matchups.AddChild(new Label { Text = label, ThemeTypeVariation = "AccentLabel" });
				first = false;
			}
			Matchups.AddChild(new TextureRect
			{
				Texture = Weapon.DamageBadge(element), SelfModulate = GamePalette.Element(element),
				CustomMinimumSize = new(40, 40), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
				StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
			});
		}
	}

	/// <summary>Wait out quick navigation before loading a model or clearing an unread star.</summary>
	public override void _Process(double delta)
	{
		_reading += delta;
		var slot = _slots[_selected];
		if (!Preview.Active && _reading >= 0.2 && Preview.ShowMonster(Selected))
		{
			slot.Image.Material = Animated;
			slot.Image.Texture = Preview.GetTexture();
		}
		if (_markRead && _reading >= 1)
		{
			Journal.MarkRead(Selected.Id);
			slot.Star.Visible = false;
			EmitSignalUnreadChanged();
			_markRead = false;
		}
		if (!_markRead && _reading >= 0.2) SetProcess(false);
	}
}