using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>What the run menu says about how well an item is known, beside its type.</summary>
public enum ItemLore
{
	/// <summary>Nothing to say: plain gear, or a consumable whose kind is known.</summary>
	Plain,
	Identified,
	Unidentified,
	Cursed,
}

/// <summary>A number of the item, "Damage 15–24", against the one of the piece it would replace. <see cref="Change"/> is above
/// zero when the item's is better, below when worse.</summary>
public readonly record struct ItemMeasure(string Caption, string Value, LineIcon Icon = default, string Worn = "", int Change = 0);

/// <summary>
/// A bonus, its number apart from its words: "+2" and "Intelligence". It carries the icon of its <paramref name="Stat"/>,
/// or of the condition it causes, its <paramref name="Look"/>.
/// </summary>
public readonly record struct ItemBonus(string Value, string Words, StatType? Stat = null, StatusCondition Look = null)
{
	/// <summary>The element it wards against, adds or causes; none for any other bonus.</summary>
	public DamageElement Element => Look != null ? Look.Element : Stat is { } stat ? ResistanceRules.ElementOf(stat) ?? DamageElement.None : DamageElement.None;
}

/// <summary>
/// An item in the few words of the run menu's item box, as its viewer knows it: hidden numbers read "?", and what goes
/// without saying, such as a requirement the hero meets, is left out.
/// </summary>
public sealed class ItemSummary
{
	public string Name { get; private init; } = "";
	/// <summary>"Rare Wand", "Broadsword · two-handed".</summary>
	public string Kind { get; private init; } = "";
	/// <summary>What the hero lacks to use it, "needs 25 Strength"; empty when nothing stands in the way.</summary>
	public string Need { get; private init; } = "";
	public ItemLore Lore { get; private init; }
	public IReadOnlyList<ItemMeasure> Measures { get; private init; } = [];
	/// <summary>What it does, for things that are used rather than worn.</summary>
	public IReadOnlyList<DescriptionLine> Lines { get; private init; } = [];
	public IReadOnlyList<ItemBonus> Bonuses { get; private init; } = [];
	/// <summary>The other side of a bargain, or that the item may be cursed.</summary>
	public string Promise { get; private init; } = "";
	public string Curse { get; private init; } = "";
	/// <summary>How its hidden numbers are learned.</summary>
	public string Lesson { get; private init; } = "";

	/// <summary>Everything worth saying about <paramref name="item"/> to <paramref name="viewer"/>.</summary>
	public static ItemSummary Of(Item item, Player viewer)
	{
		var gear = item as EquipableItem;
		bool known = ItemIdentity.IsTypeKnown(item);
		return new ItemSummary
		{
			Name = ItemIdentity.ResolveDisplayName(item),
			Kind = KindOf(item),
			Need = NeedOf(item, viewer),
			Lore = LoreOf(item),
			Measures = item is Backpack pack ? [SlotsOf(pack, viewer?.Inventory)] : [.. MeasuresOf(gear, viewer?.Inventory)],
			Lines = [.. LinesOf(item, viewer).Where(line => line.Text.Length > 0)],
			Bonuses = gear != null && known ? [.. BonusesOf(gear)] : [],
			Promise = PromiseOf(item),
			Curse = item is ICursable { CurseStatusKnown: true, Curse: { } curse }
				? curse.DisplayName + (string.IsNullOrEmpty(curse.DrawbackText) ? "" : $" · {curse.DrawbackText}") : "",
			Lesson = known && gear is { HasHiddenNumbers: true } ? LessonOf(gear) : "",
		};
	}

	private static string KindOf(Item item)
	{
		string kind = item switch
		{
			EquipableItem gear when ItemIdentity.ResolveBaseLine(gear) is { } baseLine => baseLine,
			EquipableItem { NameKind.Length: > 0 } gear => gear.NameKind,
			PortableLightItem => "light",
			EquipableItem gear when Inventory.Fits(gear, EquipmentSlot.LeftRing) => "ring",
			EquipableItem gear when Inventory.Fits(gear, EquipmentSlot.Neck) => "amulet",
			Scroll => "scroll",
			FoodItem food => food.IsDrink ? "drink" : "food",
			ConsumableItem => "potion",
			CrossbowBolt => "crossbow bolts",
			SpellCrystal => "spell crystal",
			Backpack => "backpack",
			_ => "",
		};
		string quality = item is IQualityItem { Quality: >= ItemQuality.Magic } fine ? fine.Quality.Word() : "";
		string line = TextExtensions.JoinWords(quality, kind).Capitalize();
		return item is Weapon { IsTwoHanded: true } ? $"{line} · two-handed" : line;
	}

	private static string NeedOf(Item item, Player viewer)
	{
		if (viewer == null) return "";
		if (item is SpellCrystal) return viewer.Inventory.HandsTaking(item).Any() ? "" : "needs a wand";
		RequirementShortfall[] shortfalls = viewer.InventoryController.Shortfalls(item as EquipableItem);
		return shortfalls.Length == 0 ? "" : NeedOf(shortfalls);
	}

	/// <summary>"needs 25 Strength, 14 Dexterity".</summary>
	internal static string NeedOf(IEnumerable<RequirementShortfall> shortfalls) =>
		"needs " + string.Join(", ", shortfalls.Select(lack => $"{lack.Required} {lack.Attribute}"));

	private static ItemLore LoreOf(Item item) => item switch
	{
		ICursable { IsKnownCursed: true } => ItemLore.Cursed,
		_ when !ItemIdentity.IsFullyIdentified(item) => ItemLore.Unidentified,
		EquipableItem gear when gear is IdentifiableEquipableItem || gear.AffixModifiers.Any() => ItemLore.Identified,
		_ => ItemLore.Plain,
	};

	/// <summary>The item's own numbers, each beside that of the piece in its place while the item itself is not worn.</summary>
	private static IEnumerable<ItemMeasure> MeasuresOf(EquipableItem item, Inventory inventory)
	{
		EquipableItem worn = item == null || inventory == null || inventory.WornGear.Contains(item) || inventory.PreferredSlot(item) is not { } slot
			? null : inventory.EquippedItems[slot]?.Item as EquipableItem;
		if (item is Weapon weapon)
		{
			var rival = worn as Weapon;
			if (weapon.ScaledDamageMax > 0) yield return Measure("Damage", StatIcons.Of(StatType.MinDamage), DamageOf(weapon), rival is { ScaledDamageMax: > 0 } ? DamageOf(rival) : null,
				rival == null ? 0 : weapon.ScaledDamageMin + weapon.ScaledDamageMax - rival.ScaledDamageMin - rival.ScaledDamageMax);
			// The bands are what the player can tell apart, so two speeds of one band are the same speed.
			yield return Measure("Speed", StatIcons.AttackSpeed, SpeedName(weapon.PerformDuration), rival == null ? null : SpeedName(rival.PerformDuration),
				rival == null ? 0 : rival.PerformDuration - weapon.PerformDuration);
			if (weapon is MagicStaff { BoundSpell: { } spell } && !ItemIdentity.ResolveDisplayName(weapon).Contains(spell.DisplayName))
				yield return new("Spell", spell.DisplayName);
		}
		else if (item is Armor { ScaledArmorPoints: > 0 } armor)
		{
			var rival = worn as Armor;
			yield return Measure("Armor", StatIcons.Of(StatType.Armor), armor.ScaledArmorPoints.ToString(), rival?.ScaledArmorPoints.ToString(),
				armor.ScaledArmorPoints - rival?.ScaledArmorPoints ?? 0);
		}
	}

	/// <summary>A larger pack takes the hero's place at once, so it is told against what they carry now.</summary>
	private static ItemMeasure SlotsOf(Backpack pack, Inventory inventory) =>
		Measure("Slots", default, pack.Capacity.ToString(), inventory?.Capacity.ToString(), pack.Capacity - inventory?.Capacity ?? 0);

	private static ItemMeasure Measure(string caption, LineIcon icon, string value, string worn, float change) =>
		worn == null || worn == value ? new(caption, value, icon) : new(caption, value, icon, worn, Mathf.Sign(change));

	private static string DamageOf(Weapon weapon) => AttackStats.FormatRange(weapon.ScaledDamageMin, weapon.ScaledDamageMax);

	/// <summary>Group primary attack durations into readable bands around the default half-second swing.</summary>
	internal static string SpeedName(float duration) => duration switch
	{
		< 0.4f => "Very fast",
		< 0.5f => "Fast",
		< 0.64f => "Normal",
		< 0.75f => "Slow",
		_ => "Very slow",
	};

	private static IEnumerable<DescriptionLine> LinesOf(Item item, Player viewer) => item switch
	{
		CrossbowBolt bolt => bolt.Describe(viewer?.Inventory?.EquippedWeapon as RangedWeapon),
		SpellCrystal { Spell: not null } crystal => DescribeCrystal(crystal, viewer),
		FoodItem food => [new(food.Description, StatType.MaxHealth)],
		ConsumableItem { IsKnownCoating: true } coating => [.. Effect.DescribeAll(coating.Effects),
			coating.Coating.DescribePotion(coating.CoatingHits, viewer?.InventoryController?.CoatableWeapon)],
		ConsumableItem consumable when ItemIdentity.IsTypeKnown(item) => Effect.DescribeAll(consumable.Effects),
		_ => [],
	};

	/// <summary>The first wielded wand or staff that takes <paramref name="crystal"/>, the weapon hand's first.</summary>
	internal static MagicStaff FocusFor(SpellCrystal crystal, Player viewer) =>
		new[] { viewer?.Inventory?.EquippedWeapon, viewer?.Inventory?.EquippedOffhandWeapon }
			.OfType<MagicStaff>().FirstOrDefault(staff => staff.Accepts(crystal));

	/// <summary>
	/// What the crystal's spell does at the level and with the hit of the wielded wand or staff that takes it; without
	/// one, only the spell's name.
	/// </summary>
	internal static IEnumerable<DescriptionLine> DescribeCrystal(SpellCrystal crystal, Player viewer)
	{
		SpellDefinition spell = crystal.Spell;
		if (FocusFor(crystal, viewer) is not { } focus) return [spell.DisplayName];
		// A preview uses only revealed bonuses, including the incoming crystal's own bargain.
		var known = viewer.Stats?.KnownView(viewer.Inventory.WorkingGear, out _);
		float scale = SpellCrystal.PowerScale(crystal.Quality);
		return spell.Describe(focus.SpellLevel, known?.ResolveDirectAttack(focus).Scaled(scale), scale, SpellCastAction.ManaScale(known, crystal));
	}

	/// <summary>
	/// The bonuses as far as they are known, a coating before the item's own: with numbers once known, else each named
	/// property's with "?" for the number and one line for the rest.
	/// </summary>
	private static IEnumerable<ItemBonus> BonusesOf(EquipableItem item)
	{
		if (item is Weapon { Coating: { } potion } weapon) yield return potion.Coating.DescribeWeapon(weapon.CoatingHits, weapon);
		// Damage and armor lead the box as its measures.
		var own = item.BaseModifiers.Where(modifier => item is IdentifiableEquipableItem
			|| modifier.Stat is not (StatType.MinDamage or StatType.MaxDamage or StatType.Armor));
		RolledAffix[] affixes = [.. (item.Affixes ?? []).Where(affix => affix?.Modifiers != null)];
		var rolled = item.AttributesKnown ? item.AffixModifiers
			: affixes.Where(item.IsNamed).SelectMany(affix => affix.Modifiers).Where(modifier => modifier != null);
		foreach (ItemBonus bonus in Told(own, false).Concat(Told(rolled, !item.AttributesKnown))) yield return bonus;
		if (item is MagicStaff { CrystalQuality: > ItemQuality.Normal } staff)
			yield return new(StatModifier.FormatValue(staff.CrystalPowerScale - 1, true), "spell power");
		int unnamed = item.AttributesKnown ? 0 : affixes.Count(affix => !item.IsNamed(affix));
		if (unnamed > 0) yield return new("+?", unnamed == 1 ? "one more" : $"{unnamed} more");
	}

	private static IEnumerable<ItemBonus> Told(IEnumerable<StatModifier> modifiers, bool hidden)
	{
		StatModifier[] shown = [.. modifiers];
		for (int i = 0; i < shown.Length; i++)
		{
			StatModifier modifier = shown[i];
			string words = WordsOf(modifier.Stat);
			// The two ends of a damage range make one bonus.
			if (modifier.Stat == StatType.MinDamage && i + 1 < shown.Length && shown[i + 1] is { Stat: StatType.MaxDamage } max && max.Op == modifier.Op)
			{
				i++;
				if (modifier.Round(modifier.Value) == 0 && max.Round(max.Value) == 0) continue;
				yield return new(hidden ? HiddenValue(max) : max.IsFraction || modifier.Value == max.Value ? max.FormatValue()
					: (modifier.Value < 0 ? "" : "+") + AttackStats.FormatRange(modifier.Value, max.Value), words, modifier.Stat);
			}
			else if (modifier.Round(modifier.Value) != 0)
			{
				yield return new(hidden ? HiddenValue(modifier) : modifier.FormatValue(), words, modifier.Stat);
			}
		}
	}

	/// <summary>A number not yet known, as its sign and unit read: "+?", "−?" or "+?%".</summary>
	internal static string HiddenValue(StatModifier modifier) => $"{(modifier.Value < 0 ? "−" : "+")}?{(modifier.IsFraction ? "%" : "")}";

	/// <summary>A stat as a bonus names it: "+5% critical hits".</summary>
	internal static string WordsOf(StatType stat) => stat switch
	{
		StatType.Strength or StatType.Dexterity or StatType.Vitality or StatType.Intelligence => stat.ToString(),
		StatType.MaxHealth => "health",
		StatType.MaxMana => "mana",
		StatType.MinDamage or StatType.MaxDamage => "damage",
		StatType.CritChance => "critical hits",
		StatType.Speed => "movement",
		_ => stat.ToString().Capitalize().ToLowerInvariant(),
	};

	private static string PromiseOf(Item item) => item switch
	{
		ICursable { CurseStatusKnown: false } => "May be cursed",
		ICursable { IsBargain: true, Curse.BenefitText: { Length: > 0 } benefit } => benefit,
		_ => "",
	};

	private static string LessonOf(EquipableItem item)
	{
		string how = item.LearnsBy switch
		{
			FamiliarityKind.Hits => "Land hits to learn its numbers",
			FamiliarityKind.Blows => "Take blows to learn its numbers",
			_ => "Wear it to learn its numbers",
		};
		int progress = Mathf.FloorToInt(item.Familiarity * 100);
		return progress > 0 ? $"{how} · {progress}%" : how;
	}
}