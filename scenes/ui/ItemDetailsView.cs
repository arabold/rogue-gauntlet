using Godot;
using System.Linq;

/// <summary>
/// Read-out of an item's display info: quality-colored name, quality, and one line per stat the item grants. The
/// run menu's Gear and Pack tabs show it under the selected item. Builds its labels in <see cref="SetItem"/>, so it
/// works whether or not it is already in the tree.
/// </summary>
public partial class ItemDetailsView : VBoxContainer
{
	private const int MinWidth = 220;
	/// <summary>Side of a bolt's effect icon, a little over two lines tall.</summary>
	private const int EffectIconSize = 48;

	/// <summary>Whether the first line names the item. Off where the name is shown separately, as in the run menu.</summary>
	[Export] public bool ShowName { get; set; } = true;
	/// <summary>Theme type variation of each line; unset, lines use the default label.</summary>
	[Export] public StringName LineVariation { get; set; } = "";

	/// <param name="viewer">The player the item is shown to, whose stats turn a spell weapon's spell into damage numbers.</param>
	/// <param name="holder">The wand or staff a shown crystal sits in, whose level and hit it reads at.</param>
	public void SetItem(Item item, Player viewer = null, MagicStaff holder = null)
	{
		// A floor on width so a short item's lines do not collapse to a sliver.
		CustomMinimumSize = CustomMinimumSize with { X = MinWidth };

		foreach (Node child in GetChildren())
		{
			RemoveChild(child);
			child.QueueFree();
		}

		PopulateDetails(item, viewer, holder);
		this.GetAncestorOrNull<AutoScrollViewport>()?.ResetScroll();
	}

	private void PopulateDetails(Item item, Player viewer, MagicStaff holder)
	{
		if (item == null)
		{
			return;
		}

		Color qualityColor = GamePalette.Quality(item);
		if (ShowName) { AddLine(ItemIdentity.ResolveDisplayName(item), qualityColor); }

		if (EffectIconDisplay.IconFor(item) != null)
		{
			var icon = new TextureRect
			{
				CustomMinimumSize = new Vector2(EffectIconSize, EffectIconSize),
				ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
				StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
				SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
			};
			icon.ShowEffectIcon(item);
			AddChild(icon);
		}

		if (item is CrossbowBolt bolt)
		{
			foreach (string line in bolt.Describe()) AddLine(line);
			if (ReferenceEquals(viewer?.Inventory?.LoadedBolts?.Item, bolt)) AddLine("Loaded");
			return;
		}

		if (item is SpellCrystal { Spell: not null } crystal)
		{
			DescribeCrystal(crystal, viewer, holder);
			return;
		}

		if (item is not EquipableItem equipable)
		{
			return;
		}

		// The quality is never secret; an unidentified type or item (an unworn ring, a Magic sword) hides only its stats.
		AddLine(equipable.Quality.ToString(), qualityColor);
		// The spell belongs to the crystal inside: known run-wide once learned, whether or not the weapon is identified.
		if (equipable is MagicStaff { BoundSpell: { } spell } staff)
		{
			if (ItemIdentity.IsSpellKnown(staff))
			{
				foreach (string line in spell.Describe(staff.SpellLevel, SpellHit(staff, viewer))) AddLine(line, GamePalette.ManaText);
			}
			else
			{
				AddLine(SpellCrystal.UnknownSpellLine(spell.Element), GamePalette.ManaText);
			}
		}

		if (ItemIdentity.AreStatsKnown(item))
		{
			AddModifierLines(equipable.AttributeModifiers);
		}
		else
		{
			AddLine("Unidentified");
		}

		AddCurseLines(equipable);
	}

	/// <summary>The curse status once known, with the penalty only after the curse itself is revealed.</summary>
	private void AddCurseLines(ICursable item)
	{
		if (!item.CurseStatusKnown) return;
		AddLine(item.IsCursed ? "Cursed" : "Uncursed", item.IsCursed ? GamePalette.CursedText : GamePalette.UncursedText);
		AddModifierLines(item.CurseModifiers, GamePalette.CursedText);
	}

	/// <summary>
	/// The hit a spell weapon's damage lines quote: the wielded weapon's actual hit, or for another the hit it would deal
	/// in its place from what the player knows of it. Null, leaving damage out, without a viewer or while its stats are
	/// unidentified, so the numbers never reveal hidden affixes or curses.
	/// </summary>
	private static AttackStats? SpellHit(MagicStaff staff, Player viewer)
	{
		if (viewer?.Stats == null) return null;
		if (ReferenceEquals(viewer.Inventory?.EquippedWeapon, staff)) return viewer.Stats.ResolveAttack(staff);
		if (!ItemIdentity.AreStatsKnown(staff)) return null;
		return viewer.Stats.PreviewAttack(staff, staff.CurseStatusKnown ? staff.StatModifiers : staff.AttributeModifiers);
	}

	/// <summary>
	/// What the crystal's spell does at the level and with the hit of <paramref name="holder"/>, else of the first wielded
	/// wand or staff that takes it, the weapon hand's first. Without one, the spell's name and what the crystal is for. A
	/// spell not yet learned reads only as its element; a known curse follows.
	/// </summary>
	private void DescribeCrystal(SpellCrystal crystal, Player viewer, MagicStaff holder)
	{
		SpellDefinition spell = crystal.Spell;
		MagicStaff focus = holder ?? new[] { viewer?.Inventory?.EquippedWeapon, viewer?.Inventory?.EquippedOffhandWeapon }
			.OfType<MagicStaff>().FirstOrDefault(staff => staff.Accepts(crystal));
		if (!ItemIdentity.IsSpellKnown(crystal))
		{
			AddLine(SpellCrystal.UnknownSpellLine(spell.Element), GamePalette.ManaText);
			AddLine("Socket it in a wielded wand or staff to learn it");
		}
		else if (focus == null)
		{
			AddLine(spell.DisplayName, GamePalette.ManaText);
			AddLine("Socket it in a wielded wand or staff to cast it");
		}
		else
		{
			foreach (string line in spell.Describe(focus.SpellLevel, SpellHit(focus, viewer))) AddLine(line, GamePalette.ManaText);
			AddLine($"In your {ItemIdentity.ResolveDisplayName(focus)}");
		}
		AddCurseLines(crystal);
	}

	private void AddModifierLines(System.Collections.Generic.IEnumerable<StatModifier> modifiers, Color? color = null)
	{
		foreach (StatModifier modifier in modifiers)
		{
			if (modifier.Value != 0f)
			{
				// The stat's name as words: "Max Health", not the enum's "MaxHealth".
				AddLine($"{modifier.FormatValue()} {modifier.Stat.ToString().Capitalize()}", color);
			}
		}
	}

	/// <summary>Adds a line in the theme's text color, or in <paramref name="color"/> when the color itself says something.</summary>
	private void AddLine(string text, Color? color = null)
	{
		// No autowrap: each entry is a single line, so the view's minimum size is its content (the longest line wide,
		// the lines tall).
		var label = new Label
		{
			Text = text,
			HorizontalAlignment = HorizontalAlignment.Center,
			ThemeTypeVariation = LineVariation,
		};
		if (color is { } shown)
		{
			label.AddThemeColorOverride("font_color", shown);
		}
		AddChild(label);
	}
}
