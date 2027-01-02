using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The field guide, opened from the title and from a paused run; only the host owns Back, and the host's offsets reserve
/// its header and footer. The roster, and with it every portrait and monster definition, loads when the guide opens and
/// is let go when it closes, so neither the title nor play holds it.
/// </summary>
public partial class BestiaryTab : RunMenuTab
{
	/// <summary>Seconds a selection rests before its model loads, so quick navigation skips the load.</summary>
	private const double PreviewDelay = 0.2;
	/// <summary>Seconds a deliberate selection rests before its unread star clears.</summary>
	private const double ReadDelay = 1;

	/// <summary>The <see cref="BestiaryRoster"/>, by path, so that only an open guide loads it.</summary>
	[Export(PropertyHint.File, "*.tres")] public string Roster { get; set; } = "";
	[Export] public Texture2D Star { get; set; }
	[Export] public PackedScene SlotScene { get; set; }
	[Export] public Control Content { get; set; }
	[Export] public GridContainer Grid { get; set; }
	[Export] public Label Count { get; set; }
	[Export] public ScrollContainer Scroll { get; set; }
	[Export] public BestiaryPreview Preview { get; set; }
	/// <summary>The area monsters show and move in, around the arch.</summary>
	[Export] public Control Stage { get; set; }
	/// <summary>The point on the pedestal where they stand.</summary>
	[Export] public Control Ground { get; set; }
	[Export] public TextureRect Portrait { get; set; }
	/// <summary>Hides an undiscovered monster on the pedestal, as its niche does.</summary>
	[Export] public ShaderMaterial Fog { get; set; }
	/// <summary>Where that fog hangs in the preview's area: the same for every monster, so it does not give away a size.</summary>
	[Export] public Rect2 UnknownArea { get; set; } = new(218, 250, 364, 292);
	[Export] public Label Heading { get; set; }
	[Export] public HBoxContainer Matchups { get; set; }
	/// <summary>The states that never take hold of it, below the elements; hidden when there are none.</summary>
	[Export] public Label Immunities { get; set; }
	[Export] public Label Description { get; set; }

	/// <summary>What the guide calls the states a hero can put a monster in.</summary>
	private static readonly (ActorState State, string Name)[] StateNames =
	[
		(ActorState.Cowering, "fear"), (ActorState.Confused, "confusion"), (ActorState.Amnesiac, "amnesia"),
		(ActorState.Stunned, "stuns"), (ActorState.Slowed, "slowing"),
	];

	private BestiaryEntry[] _entries = [];
	private readonly List<BestiarySlot> _slots = [];
	private int _selected;
	private bool _placingFocus;
	/// <summary>A touch drag is scrolling the grid: its release is a swipe's end, not a tap.</summary>
	private bool _swiping;
	private Tween _dwell;

	/// <summary>The open guide's pages in grid order; empty while closed.</summary>
	public IReadOnlyList<BestiaryEntry> Entries => _entries;
	/// <summary>The star while any sighting waits to be read.</summary>
	public override Texture2D TabIcon => Journal.HasUnread ? Star : null;

	private static BestiaryProgress Journal => BestiaryProgress.Current;
	private BestiaryEntry Selected => _entries[_selected];
	private static bool Known(BestiaryEntry entry) => Journal.HasSeen(entry.Monster.Id);

	public override void _Ready()
	{
		Grid.SortChildren += RevealSelection;
		Scroll.ScrollStarted += () => _swiping = true;
		// Cleared after the release's own press, which arrives first.
		Scroll.ScrollEnded += () => Callable.From(() => _swiping = false).CallDeferred();
		Resized += Fit;
		Preview.Fill(Stage, Ground);
		Preview.Drawn += () => ShowPortrait(Preview.GetTexture(), new Rect2(Vector2.Zero, Preview.Area));
		Fit();
	}

	/// <summary>Scales the page to fit the area its host leaves, centered on both axes.</summary>
	private void Fit()
	{
		float scale = Mathf.Min(Size.X / Content.Size.X, Size.Y / Content.Size.Y);
		if (scale <= 0) return;
		Content.Scale = Vector2.One * scale;
		Content.Position = (Size - Content.Size * scale) / 2;
	}

	public override void Open(Player player)
	{
		base.Open(player);
		_entries = [.. ResourceCacheGuard.LoadProtected(() => GD.Load<BestiaryRoster>(Roster)).Entries];
		Journal.MarkMissingRead(_entries.Select(entry => entry.Monster.Id));
		foreach (var entry in _entries)
		{
			var slot = SlotScene.Instantiate<BestiarySlot>();
			Grid.AddChild(slot);
			slot.ShowStill(entry.Portrait, Known(entry));
			slot.Unread = Journal.IsUnread(entry.Monster.Id);
			int index = _slots.Count;
			// A finger or mouse focuses a niche on touch, maybe to swipe: only its tap or click, the keys or the D-pad read it.
			slot.Button.FocusEntered += () => { if (!_placingFocus) Select(index, !Input.IsMouseButtonPressed(MouseButton.Left)); };
			slot.Button.Pressed += () => { if (!_swiping) Select(index, true); };
			_slots.Add(slot);
		}
		Count.Text = $"{_entries.Count(Known)} / {_entries.Length} encountered";
		_selected = Math.Min(_selected, _entries.Length - 1);
		Select(_selected, false);
	}

	public override void Close()
	{
		_dwell?.Kill();
		Preview.Clear();
		Portrait.Texture = null;
		Portrait.Material = null;
		foreach (var slot in _slots)
		{
			Grid.RemoveChild(slot);
			slot.QueueFree();
		}
		_slots.Clear();
		_entries = [];
		base.Close();
	}

	public override void FocusDefault()
	{
		_placingFocus = true;
		_slots[_selected].Button.GrabFocus();
		_placingFocus = false;
	}

	/// <summary>Keep the glow inside the scroll clip, including when first layout establishes the scroll range.</summary>
	private void RevealSelection()
	{
		if (_slots.Count == 0 || !IsVisibleInTree()) return;
		var slot = _slots[_selected];
		float top = slot.Position.Y;
		float bottom = top + slot.Size.Y + 2 * Grid.Position.Y;
		Scroll.ScrollVertical = Mathf.RoundToInt(Mathf.Clamp(Scroll.ScrollVertical, bottom - Scroll.Size.Y, top));
	}

	private void Select(int index, bool intentional)
	{
		if (Preview.Active && index != _selected) Preview.Clear();
		_slots[_selected].Highlighted = false;
		_selected = index;
		_slots[index].Highlighted = true;
		RevealSelection();
		var entry = Selected;
		bool known = Known(entry);
		if (!Preview.Active) ShowPortrait(entry.Portrait, known ? Preview.StillArea(entry) : UnknownArea);
		Portrait.Material = known ? null : Fog;
		Heading.Text = known ? entry.Monster.DisplayName : "Unknown creature";
		Description.Text = known ? entry.Description : "You haven’t met this creature yet. A glimpse on any run will fill this page.";
		foreach (Node child in Matchups.GetChildren()) child.Free();
		if (known)
		{
			AddElements("Resists", value => value is > 0 and < ResistanceRules.Immune);
			AddElements("Immune to", value => value >= ResistanceRules.Immune);
			AddElements("Weak against", value => value < 0);
		}
		Matchups.Visible = Matchups.GetChildCount() > 0;
		string[] immunities = known ? [.. StateNames.Where(state => Selected.Monster.IsImmuneTo(state.State)).Select(state => state.Name)] : [];
		Immunities.Text = $"Unaffected by {string.Join(", ", immunities)}";
		Immunities.Visible = immunities.Length > 0;

		// Wait out quick navigation before loading a model or clearing an unread star.
		_dwell?.Kill();
		if (!known) return;
		_dwell = CreateTween();
		_dwell.TweenCallback(Callable.From(ShowPreview)).SetDelay(PreviewDelay);
		if (intentional && Journal.IsUnread(entry.Monster.Id))
			_dwell.TweenCallback(Callable.From(MarkRead)).SetDelay(ReadDelay - PreviewDelay);
	}

	private void ShowPortrait(Texture2D texture, Rect2 area)
	{
		Portrait.Texture = texture;
		Portrait.Position = area.Position;
		Portrait.Size = area.Size;
	}

	private void AddElements(string label, Predicate<float> matches)
	{
		var elements = ResistanceRules.Elements.Where(element => matches(Selected.Monster.Resistance(element))).ToList();
		if (elements.Count == 0) return;
		if (Matchups.GetChildCount() != 0) Matchups.AddChild(new Control { CustomMinimumSize = new(24, 0) });
		Matchups.AddChild(new Label { Text = label, ThemeTypeVariation = "AccentLabel" });
		foreach (var element in elements)
			Matchups.AddChild(new TextureRect
			{
				Texture = ElementBadges.Of(element), SelfModulate = GamePalette.Element(element),
				CustomMinimumSize = new(40, 40), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
				StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
			});
	}

	/// <summary>Runs as a tween step, after this frame's animations processed, so the first frame drawn is the idle's start,
	/// the still's own frame.</summary>
	private void ShowPreview()
	{
		if (!Preview.Active) Preview.Show(Selected);
	}

	private void MarkRead()
	{
		Journal.MarkRead(Selected.Monster.Id);
		_slots[_selected].Unread = false;
		EmitSignalIconChanged();
	}
}