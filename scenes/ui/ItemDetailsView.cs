using Godot;
using System.Linq;

/// <summary>
/// Compact inventory and trade descriptions. Public handling and requirements stay visible
/// even when identification hides rolled attributes and penalties.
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

		bool known = ItemIdentity.AreStatsKnown(item);
		if (!known) AddLine("Unidentified");

		switch (equipable)
		{
			case Weapon weapon:
				if (known)
				{
					float min = weapon.ScaledDamageMin, max = weapon.ScaledDamageMax;
					AddLine(min == max ? $"{min:0} Damage" : $"{min:0}–{max:0} Damage");
				}
				string hands = weapon.IsTwoHanded ? "Two-handed" : "One-handed";
				AddLine($"{SpeedName(weapon.PerformDuration)} · {hands}");
				Requirement(weapon.RequiredStrength, viewer);
				// A known spell whose title is another phrase (Fire Rings for Ring of Fire) names it; an unknown one
				// shows nothing more than the name's "of Unknown Fire Magic".
				if (weapon is MagicStaff { BoundSpell: { } spell } && ItemIdentity.IsSpellKnown(weapon)
					&& !ItemIdentity.ResolveDisplayName(item).Contains(spell.DisplayName))
					AddLine(spell.DisplayName, GamePalette.ManaText);
				if (known)
				{
					if (weapon.CritChance != 0) AddLine($"{StatModifier.FormatValue(weapon.CritChance, true)} Crit");
					AddModifierLines(weapon.AffixModifiers);
				}
				break;
			case Armor armor:
				if (known) AddLine($"{armor.ScaledArmorPoints} Armor");
				Requirement(armor.RequiredStrength, viewer);
				if (known) AddModifierLines(armor.AffixModifiers);
				break;
			default:
				if (known) AddModifierLines(equipable.AttributeModifiers);
				break;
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

	/// <summary>Group primary attack durations into readable bands around the default half-second swing.</summary>
	private static string SpeedName(float duration) => duration switch
	{
		< 0.4f => "Very fast",
		< 0.5f => "Fast",
		< 0.64f => "Normal",
		< 0.75f => "Slow",
		_ => "Very slow",
	};

	private void Requirement(int strength, Player viewer)
	{
		if (strength > 0) AddLine($"Requires {strength} STR", viewer?.Stats?.Strength < strength ? GamePalette.Refusal : null);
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

	/// <summary>Keep the equipment location above the scrolling item description.</summary>
	public void ShowEquipped(string location)
	{
		AddLine($"Equipped · {location}");
		MoveChild(GetChild(-1), 0);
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