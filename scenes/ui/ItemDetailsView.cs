using Godot;
using System.Linq;

/// <summary>
/// Compact inventory and trade descriptions. Public handling and requirements stay visible
/// even when identification hides rolled attributes and penalties.
/// </summary>
public partial class ItemDetailsView : VBoxContainer
{
	private const int MinWidth = 220;
	/// <summary>Side of an item's effect icon, a little over two lines tall.</summary>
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
		if (ItemIdentity.ResolveBaseLine(item) is { } baseLine) AddLine(baseLine, qualityColor);

		var (texture, tint) = EffectIconDisplay.Resolve(item);
		if (texture != null)
		{
			var icon = new TextureRect { Texture = texture, SelfModulate = tint };
			icon.Material = GD.Load<ShaderMaterial>("res://scenes/ui/effect_icon.tres");
			icon.CustomMinimumSize = new Vector2(EffectIconSize, EffectIconSize);
			icon.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
			icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
			icon.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
			AddChild(icon);
		}

		if (item is Backpack pack)
		{
			AddLine($"{pack.Capacity} slots for the rest of this run");
			AddLine("Replaces your pack immediately, even when full.");
			return;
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

		// The item's own numbers lead; handling, requirement and spell are public; rolled bonuses follow.
		bool known = ItemIdentity.IsTypeKnown(item);
		if (!known) AddLine("Unidentified");
		else AddModifierLines(equipable.BaseModifiers, signed: equipable is IdentifiableEquipableItem);
		if (equipable is Weapon weapon)
		{
			AddLine($"{SpeedName(weapon.PerformDuration)} · {(weapon.IsTwoHanded ? "Two-handed" : "One-handed")}");
		}
		AddRequirementLines(equipable, viewer);
		// A known spell whose title is another phrase (Fire Rings for Ring of Fire) names it; an unknown one
		// shows nothing more than the name's "of Unknown Fire Magic".
		if (equipable is MagicStaff { BoundSpell: { } spell } staff && ItemIdentity.IsSpellKnown(staff)
			&& !ItemIdentity.ResolveDisplayName(item).Contains(spell.DisplayName))
		{
			AddLine(spell.DisplayName, GamePalette.ManaText);
		}
		if (known) AddAffixLines(equipable);
		AddCurseLines(equipable);
		if (known) AddFamiliarityLine(equipable);
	}

	/// <summary>
	/// The rolled bonuses as far as they are known: with numbers once known; otherwise each named property's stats with
	/// "?" for the number ("+? Strength"), and a Rare's unnamed ones as "Unknown property".
	/// </summary>
	private void AddAffixLines(EquipableItem item)
	{
		if (item.AttributesKnown)
		{
			AddModifierLines(item.AffixModifiers);
			return;
		}
		RolledAffix[] affixes = [.. (item.Affixes ?? []).Where(affix => affix?.Modifiers != null)];
		AddModifierLines(affixes.Where(item.IsNamed).SelectMany(affix => affix.Modifiers).Where(modifier => modifier != null), hideValues: true);
		foreach (RolledAffix _ in affixes.Where(affix => !item.IsNamed(affix))) AddLine("Unknown property");
	}

	/// <summary>How an item with hidden numbers teaches them, and how far wearing it has come.</summary>
	private void AddFamiliarityLine(EquipableItem item)
	{
		if (!item.HasHiddenNumbers) return;
		string how = item.LearnsBy switch
		{
			FamiliarityKind.Hits => "Land hits with it",
			FamiliarityKind.Blows => "Take blows wearing it",
			_ => "Wear it",
		};
		int progress = Mathf.FloorToInt(item.Familiarity * 100);
		AddLine(progress > 0 ? $"{how} to learn its numbers · {progress}%" : $"{how} to learn its numbers");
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

	/// <summary>
	/// One line per attribute the item asks for, in the refusal color when the viewer falls short of it, counted the way
	/// <see cref="PlayerStats.Shortfalls"/> counts: without the item's own bonuses.
	/// </summary>
	private void AddRequirementLines(EquipableItem item, Player viewer)
	{
		RequirementShortfall[] shortfalls = viewer?.Stats?.Shortfalls(item) ?? [];
		foreach (StatType attribute in EquipmentRequirements.Attributes)
		{
			int required = EquipmentRequirements.Required(item, attribute);
			if (required <= 0) continue;
			bool unmet = shortfalls.Any(shortfall => shortfall.Attribute == attribute);
			AddLine($"Requires {required} {AttributeAbbreviation(attribute)}", unmet ? GamePalette.Refusal : null);
		}
	}

	private static string AttributeAbbreviation(StatType attribute) => attribute switch
	{
		StatType.Strength => "STR",
		StatType.Dexterity => "DEX",
		_ => "INT",
	};

	/// <summary>
	/// The hit a spell weapon's damage lines quote, from what the player knows of the hero and the weapon
	/// (<see cref="PlayerStats.KnownView"/>): the wielded weapon's hit, or for another the hit it would deal in its place.
	/// Null, leaving damage out, without a viewer, so the numbers never reveal hidden affixes or curses.
	/// </summary>
	private static AttackStats? SpellHit(MagicStaff staff, Player viewer)
	{
		if (viewer?.Stats == null) return null;
		PlayerStats known = viewer.Inventory == null ? viewer.Stats : viewer.Stats.KnownView(viewer.Inventory.WornGear, out _);
		if (ReferenceEquals(viewer.Inventory?.EquippedWeapon, staff)) return known.ResolveAttack(staff);
		return known.PreviewAttack(staff, staff.KnownModifiers);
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

	/// <summary>
	/// One line per stat that shows, "Max Health" for MaxHealth, with a flat Min and Max Damage pair as one range. Bonuses
	/// and penalties carry their sign; <paramref name="signed"/> off reads a flat number as the item's own (a weapon's
	/// "5–9 Damage", armor's "12 Armor"), while fractions such as crit or speed keep theirs.
	/// </summary>
	private void AddModifierLines(System.Collections.Generic.IEnumerable<StatModifier> modifiers, Color? color = null, bool signed = true,
		bool hideValues = false)
	{
		StatModifier[] shown = [.. modifiers];
		for (int i = 0; i < shown.Length; i++)
		{
			StatModifier modifier = shown[i];
			bool own = !signed && !modifier.IsFraction;
			if (modifier is { Stat: StatType.MinDamage, Op: ModifierOp.Flat } && i + 1 < shown.Length
				&& shown[i + 1] is { Stat: StatType.MaxDamage, Op: ModifierOp.Flat } max)
			{
				i++;
				if (modifier.Round(modifier.Value) == 0 && max.Round(max.Value) == 0) continue;
				string range = hideValues ? HiddenValue(max) : AttackStats.FormatRange(modifier.Value, max.Value);
				AddLine($"{(own || modifier.Value < 0 || hideValues ? "" : "+")}{range} Damage", color);
			}
			else if (modifier.Round(modifier.Value) != 0)
			{
				string value = hideValues ? HiddenValue(modifier) : own ? $"{modifier.Round(modifier.Value):0}" : modifier.FormatValue();
				var element = ResistanceRules.Element(modifier.Stat) ?? ResistanceRules.DamageElementOf(modifier.Stat);
				AddLine($"{value} {modifier.Stat.ToString().Capitalize()}", color ?? (element is { } e ? GamePalette.Element(e) : null));
			}
		}
	}

	/// <summary>A number not yet known, as its sign and unit read: "+?", "−?" or "+?%".</summary>
	private static string HiddenValue(StatModifier modifier) => $"{(modifier.Value < 0 ? "−" : "+")}?{(modifier.IsFraction ? "%" : "")}";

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