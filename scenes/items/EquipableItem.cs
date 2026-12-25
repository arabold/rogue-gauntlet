using Godot;
using Godot.Collections;
using System;
using System.Collections.Generic;
using System.Linq;


/// <summary>How a worn item becomes familiar enough to show its numbers (<see cref="EquipableItem.Familiarity"/>).</summary>
public enum FamiliarityKind
{
	/// <summary>Time worn: jewelry.</summary>
	Wear,
	/// <summary>Hits it lands: weapons.</summary>
	Hits,
	/// <summary>Blows the wearer takes: armor and shields.</summary>
	Blows,
}

/// <summary>
/// Flags for equipment slots.
/// </summary>
[Flags]
public enum ValidSlots
{
	Head = EquipmentSlot.Head,
	Chest = EquipmentSlot.Chest,
	Neck = EquipmentSlot.Neck,
	LeftRing = EquipmentSlot.LeftRing,
	RightRing = EquipmentSlot.RightRing,
	WeaponHand = EquipmentSlot.WeaponHand,
	ShieldHand = EquipmentSlot.ShieldHand,
}

[Tool]
[GlobalClass]
public partial class EquipableItem : BuffedItem, ICursable, IQualityItem
{
	/// <summary>
	/// Type of this item
	/// </summary>
	[Export] public GuardDefinition Guard { get; set => SetValue(ref field, value); }
	[Export] public ValidSlots ValidSlots { get; set => SetValue(ref field, value); } = 0;

	/// <summary>Words and affixes this kind of equipment can roll at creation (authored).</summary>
	[Export] public EquipmentRollTable RollTable { get; set => SetValue(ref field, value); }

	/// <summary>
	/// Quality rolled at creation (see <see cref="LootRoller"/>), always visible as color and quality word. Definitions and
	/// fixed creation stay <see cref="ItemQuality.Normal"/>, except a Unique, whose definition is authored so.
	/// </summary>
	[Export] public ItemQuality Quality { get; set => SetValue(ref field, value); } = ItemQuality.Normal;

	/// <summary>The Poor or Superior adjective picked from <see cref="RollTable"/> at creation, e.g. "cracked"; "" otherwise.</summary>
	[Export] public string QualityAdjective { get; set => SetValue(ref field, value); } = "";

	/// <summary>
	/// Multiplier on this instance's intrinsic values (weapon damage, armor points, jewelry bonuses), rolled inside its
	/// quality's band. Definitions and fixed creation keep exactly 1 so authored values show through.
	/// </summary>
	[Export] public float MagnitudeScale { get; set => SetValue(ref field, value); } = 1f;

	/// <summary>
	/// Whether this instance's affix numbers and every property are known. Magic and Rare items are created unknown: their
	/// named properties show at once, their numbers once the item is familiar (<see cref="Familiarity"/>), identified or
	/// enchanted. Definitions and every other quality stay known.
	/// </summary>
	[Export] public bool AttributesKnown { get; set => SetValue(ref field, value); } = true;

	/// <summary>
	/// How far wearing the item has taught its numbers, from 0 to 1 (see <see cref="Learn"/>): hits a weapon lands, blows
	/// armor takes, time jewelry is worn (<see cref="LearnsBy"/>). Kept on the item, so it is never lost.
	/// </summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float Familiarity { get; set => SetValue(ref field, Mathf.Clamp(value, 0f, 1f)); }

	/// <summary>Harmful types such as the Ring of Frailty are always created cursed (authored).</summary>
	[Export] public bool AlwaysCursed { get; protected set => SetValue(ref field, value); }

	/// <summary>
	/// The hidden penalty a cursed item applies while worn, rolled at creation; empty when uncursed. Definitions and
	/// fixed creation are never cursed.
	/// </summary>
	[Export] public StatModifier[] CursePenalty { get; set => SetValue(ref field, value); } = [];

	/// <summary>A cursed item cannot be removed once worn until the curse is lifted.</summary>
	public bool IsCursed => CursePenalty is { Length: > 0 };

	/// <summary>
	/// Whether the player knows if this item is cursed. Rolled items start unknown; wearing, Identify,
	/// Enchant, Remove Curse and Detect Magic reveal it.
	/// </summary>
	[Export] public bool CurseStatusKnown { get; set => SetValue(ref field, value); } = true;

	/// <summary>
	/// Whether Detect Magic has sensed this item's magic: every property then shows its name, a Rare's unknown ones too,
	/// still without numbers (<see cref="IsNamed"/>).
	/// </summary>
	[Export] public bool MagicSensed { get; set => SetValue(ref field, value); }

	/// <summary>
	/// A Rare's own two-word name ("Gloom Fang"), rolled with it from its kind's words (<see cref="RareNameProfile"/>);
	/// empty for every other item.
	/// </summary>
	[Export] public string RareName { get; set => SetValue(ref field, value ?? ""); } = "";

	/// <summary>The set a Unique belongs to ("Raven"), authored; a run holds one whole set (<see cref="UniqueSetProfile"/>).</summary>
	[Export] public string SetName { get; protected set => SetValue(ref field, value ?? ""); } = "";

	/// <summary>The kind a Rare name's noun is picked for (sword, wand, helmet, ring, ...); empty when none fits.</summary>
	public virtual string NameKind => "";

	/// <summary>Whether the item goes by a Rare's own name, which then takes the place of its affix name.</summary>
	public bool HasRareName => Quality == ItemQuality.Rare && !string.IsNullOrEmpty(RareName);

	/// <summary>How wearing this item makes it familiar: by time worn unless a kind of gear learns by fighting.</summary>
	public virtual FamiliarityKind LearnsBy => FamiliarityKind.Wear;

	/// <summary>Whether some of the item's numbers are still unknown, so wearing it can teach them.</summary>
	public bool HasHiddenNumbers => !AttributesKnown;

	/// <summary>
	/// The base item's ladder rung (1-5) for weapons and armor, independent of its rolled quality. Loot-table depth
	/// windows fence it (see docs/stats-and-itemization.md). Jewelry does not use it.
	/// </summary>
	[Export] public int Tier { get; protected set => SetValue(ref field, value); } = 1;

	// The attributes the hero needs to handle the item well, as whole points; 0 asks for nothing. The balance model writes
	// them (`simulate.py derive`) from the classes each kind of gear suits and the item's power, and the hero is checked
	// without the item's own bonuses (PlayerStats.MeetsRequirements). Missing one costs the item a share of its job
	// (EquipmentRequirements); quality and affixes leave them alone, and jewelry asks for none.
	[Export] public int RequiredStrength { get; set => SetValue(ref field, value); }
	[Export] public int RequiredDexterity { get; set => SetValue(ref field, value); }
	[Export] public int RequiredIntelligence { get; set => SetValue(ref field, value); }

	/// <summary>Whether the item asks for any attribute.</summary>
	public bool HasRequirements => RequiredStrength > 0 || RequiredDexterity > 0 || RequiredIntelligence > 0;

	/// <summary>
	/// Instance-level affixes rolled onto this item when it dropped. Empty on shared
	/// definitions; populated on the duplicated instance produced by <see cref="LootRoller"/>.
	/// </summary>
	[Export] public Array<RolledAffix> Affixes { get; set => SetValue(ref field, value); } = [];

	/// <summary>
	/// The lowercase quality word that leads unidentified names: the Poor or Superior adjective, "magic" or "rare"; "" for
	/// Normal.
	/// </summary>
	public string QualityWord => Quality.Word() ?? QualityAdjective;

	/// <summary>
	/// The stats the item grants once identified: its intrinsic stats, then its rolled affixes as it grants them
	/// (<see cref="OnBase"/>).
	/// </summary>
	public IEnumerable<StatModifier> AttributeModifiers => BaseModifiers.Concat(OnBase(AffixModifiers));

	/// <summary>The stats the item has before any affix: a weapon's damage and crit, armor's points, a ring's own bonus.</summary>
	public IEnumerable<StatModifier> BaseModifiers => BuildIntrinsicModifiers();

	/// <summary>The stats of the item's rolled affixes, as they read: a percent bonus stays a percentage.</summary>
	public IEnumerable<StatModifier> AffixModifiers => Affixes?.Where(affix => affix?.Modifiers != null)
		.SelectMany(affix => affix.Modifiers).Where(modifier => modifier != null) ?? [];

	/// <summary>
	/// Whole points this item's main number stands above its plain base's, negative below: a weapon's average hit, an
	/// armor's points. Quality's scale, rolled damage or armor bonuses and a revealed curse all count. Slots show it where a
	/// stack shows its count ("+2"), as roguelikes show upgrades. Null for gear without such a number and while the
	/// attributes are hidden, so it never gives an unidentified affix away.
	/// </summary>
	public virtual int? BonusOverBase => null;

	/// <summary>
	/// <see cref="BonusOverBase"/> of the mean of <paramref name="stats"/> over <paramref name="baseValue"/>: the item's
	/// own modifiers as it grants them (<see cref="OnBase"/>), and a curse only once it is known.
	/// </summary>
	protected int? BonusOver(float baseValue, params StatType[] stats)
	{
		if (!AttributesKnown) return null;
		var ledger = new StatModifierLedger();
		ledger.Register(this, CurseStatusKnown ? StatModifiers : AttributeModifiers);
		float mean = stats.Average(stat => ledger.Resolve(stat, 0));
		return (int)MathF.Round(mean - baseValue, MidpointRounding.AwayFromZero);
	}

	/// <summary>
	/// <paramref name="modifiers"/> as this item grants them. A percent bonus or penalty to a stat the item has base points
	/// for (<see cref="BaseModifiers"/>: a weapon's damage, a piece's armor) changes those points only, so it becomes that
	/// share of them as flat points: it adds to the item's flat bonuses instead of multiplying them, and never reaches the
	/// wearer's other gear. Other modifiers, such as a percent speed bonus, pass unchanged.
	/// </summary>
	public IEnumerable<StatModifier> OnBase(IEnumerable<StatModifier> modifiers)
	{
		var points = BaseModifiers.Where(modifier => modifier.Op == ModifierOp.Flat)
			.GroupBy(modifier => modifier.Stat).ToDictionary(group => group.Key, group => group.Sum(modifier => modifier.Value));
		return modifiers.Select(modifier => modifier.Op == ModifierOp.Percent && points.TryGetValue(modifier.Stat, out float own)
			? new StatModifier { Stat = modifier.Stat, Value = own * modifier.Value }
			: modifier);
	}

	/// <summary>The curse penalty's stats while cursed; hidden from the item's lines until the curse is revealed.</summary>
	public IEnumerable<StatModifier> CurseModifiers => CursePenalty?.Where(modifier => modifier != null) ?? [];

	/// <summary>Everything this item grants while equipped: its attributes and any curse penalty, as it grants them.</summary>
	public IEnumerable<StatModifier> StatModifiers => AttributeModifiers.Concat(OnBase(CurseModifiers));

	/// <summary>
	/// What the player knows the item grants: its base stats, its affix numbers once known and a curse penalty once known.
	/// The run menu's stat sheet counts only these (<see cref="PlayerStats.KnownView"/>), so it never gives a number away.
	/// </summary>
	public IEnumerable<StatModifier> KnownModifiers => BaseModifiers
		.Concat(AttributesKnown ? OnBase(AffixModifiers) : [])
		.Concat(CurseStatusKnown ? OnBase(CurseModifiers) : []);

	/// <summary>
	/// Whether <paramref name="affix"/> shows its name, and so the stats it raises: the first prefix and first suffix
	/// always, which the item's name carries; every other one, a Rare's unknown properties, once Detect Magic sensed the
	/// item or its numbers are known.
	/// </summary>
	public bool IsNamed(RolledAffix affix) => AttributesKnown || MagicSensed
		|| ReferenceEquals(affix, FirstAffix(AffixKind.Prefix)) || ReferenceEquals(affix, FirstAffix(AffixKind.Suffix));

	/// <summary>
	/// How close to 1 <see cref="Familiarity"/> counts as whole, so equal steps that add up to 1 (40 hits of 1/40) learn
	/// on the last step despite float rounding.
	/// </summary>
	private const float LearnedTolerance = 1e-4f;

	/// <summary>
	/// Adds <paramref name="progress"/> to <see cref="Familiarity"/>; reaching 1 reveals the item's numbers. True only for
	/// the progress that reveals them.
	/// </summary>
	public bool Learn(float progress)
	{
		if (AttributesKnown || !(progress > 0)) return false;
		Familiarity += progress;
		if (Familiarity < 1f - LearnedTolerance) return false;
		Familiarity = 1f;
		RevealAttributes();
		return true;
	}

	/// <summary>
	/// Wearing an item reveals whether it is cursed, a cursed one sticking at once; its numbers still need use
	/// (<see cref="Learn"/>) or the scroll of identify.
	/// </summary>
	public virtual void OnEquipped(Player player)
	{
		RevealCurseStatus();
		HoldEffects(player, true);
		RegisterStats(player.Stats);
	}

	/// <summary>
	/// The last step of a random roll (see <see cref="LootRoller.ApplyRoll"/>), for item-specific identity such as a spell
	/// weapon's spell, drawn among what drops at <paramref name="place"/>. Draws nothing by default, so other items roll the same
	/// for the same seed.
	/// </summary>
	protected internal virtual void RollIntrinsic(FloorPlace place, RandomNumberGenerator rng) { }

	/// <summary>Re-registers a worn item's stats after an in-place change such as enchanting or lifting a curse.</summary>
	public void RefreshStats(Player player) => player.Stats.ReplaceModifiers(this, () => RegisterStats(player.Stats));

	/// <summary>
	/// A worn item changed in place (<see cref="Inventory.ChangeItem"/>): re-registers its stats. Items whose change
	/// reaches further, such as a spell weapon's new crystal, extend it.
	/// </summary>
	public virtual void OnChangedWhileWorn(Player player) => RefreshStats(player);

	/// <summary>Registers everything this item grants while worn under the item instance.</summary>
	private void RegisterStats(PlayerStats stats) => Register(stats, StatModifiers);

	/// <summary>Registers what the player knows the item grants (<see cref="KnownModifiers"/>) on a scratch sheet.</summary>
	public void RegisterKnownStats(PlayerStats sheet) => Register(sheet, KnownModifiers);

	/// <summary>Registers <paramref name="modifiers"/> under the item instance; a weapon keeps its attack stats to itself.</summary>
	protected virtual void Register(PlayerStats stats, IEnumerable<StatModifier> modifiers) => stats.AddModifiers(this, modifiers);

	/// <summary>Reveals this item's attributes (affixes and rolled value); emits <c>Changed</c> only if they were hidden.</summary>
	public void RevealAttributes() => AttributesKnown = true;

	/// <summary>Reveals whether this item is cursed; emits <c>Changed</c> only if that was unknown.</summary>
	public void RevealCurseStatus() => CurseStatusKnown = true;

	/// <summary>Reveals everything the item hides: its attributes and whether it is cursed.</summary>
	public override void RevealOwnTraits() => RevealAll();

	public void RevealAll()
	{
		RevealAttributes();
		RevealCurseStatus();
	}

	/// <summary>
	/// Lifts any curse and leaves the status known as uncursed. The result is the same whether or not the item was
	/// cursed, so lifting never reveals a curse it removed.
	/// </summary>
	public void LiftCurse()
	{
		CursePenalty = [];
		RevealCurseStatus();
	}

	public virtual void OnUnequipped(Player player)
	{
		player.Stats.RemoveModifiersFrom(this);
		HoldEffects(player, false);
	}

	/// <summary>
	/// The item's own stats (damage, armor, jewelry bonuses) after quality scaling, all registered under the item
	/// instance so unequipping reverses exactly them.
	/// </summary>
	protected virtual IEnumerable<StatModifier> BuildIntrinsicModifiers() => [];

	/// <summary>Whether <paramref name="family"/> may join the affixes in <paramref name="held"/>; every family by default.</summary>
	public virtual bool Admits(AffixFamily family, IReadOnlyCollection<RolledAffix> held) => true;

	/// <summary>
	/// The display name: the lead word, the base name and the tail. Poor and Superior lead with their word ("Cracked
	/// Broadsword"); Magic wraps the base name in its first prefix and first suffix ("Vicious Broadsword of the Ox") from
	/// the moment it drops, its numbers hidden until known. A Rare goes by its own name instead ("Gloom Fang"), followed by
	/// a spell weapon's spell; <see cref="ComposeBaseLine"/> tells what it is. A Unique keeps its authored name.
	/// </summary>
	/// <param name="service">The run's knowledge of hidden types, such as a wand's spell; null reads every type as known.</param>
	public string ComposeName(string baseName, IdentificationService service = null) => HasRareName || Quality == ItemQuality.Unique
		? TextExtensions.JoinWords(HasRareName ? RareName : baseName, IdentityTail(service))
		: TextExtensions.JoinWords(LeadWord, baseName, NameTail(service));

	/// <summary>
	/// What the item is, as the line under a Rare's own name shows it: the base name with its identity ("Longsword",
	/// "Wand of Fireball", "Ring of Strength +3").
	/// </summary>
	public string ComposeBaseLine(string baseName, IdentificationService service = null) =>
		TextExtensions.JoinWords(baseName, BaseTail(service));

	/// <summary>The word before the base name: the first prefix for Magic and Rare, else the Poor or Superior adjective.</summary>
	protected string LeadWord => Quality >= ItemQuality.Magic ? FirstAffixName(AffixKind.Prefix) : QualityAdjective.UpperFirst();

	/// <summary>
	/// The words after the base name: the identity tail when the item has one, otherwise the first suffix for Magic and
	/// Rare.
	/// </summary>
	protected virtual string NameTail(IdentificationService service) =>
		BaseTail(service) ?? (Quality >= ItemQuality.Magic ? FirstAffixName(AffixKind.Suffix) : null);

	/// <summary>The words after the base name that tell what the item is: its identity tail, or jewelry's value.</summary>
	protected virtual string BaseTail(IdentificationService service) => IdentityTail(service);

	/// <summary>
	/// Words after the base name that belong to the item's base identity, such as a spell weapon's spell, as far as
	/// <paramref name="service"/> knows it. They show in every name, identified or not, and take the place of the first
	/// suffix's name.
	/// </summary>
	protected virtual string IdentityTail(IdentificationService service) => null;

	/// <summary>The name fragment of the first rolled affix of <paramref name="kind"/>, or null.</summary>
	protected string FirstAffixName(AffixKind kind) => FirstAffix(kind)?.NameFragment;

	/// <summary>The first rolled affix of <paramref name="kind"/> with a name, which the item's name carries; null if none.</summary>
	private RolledAffix FirstAffix(AffixKind kind) =>
		Affixes?.FirstOrDefault(affix => affix?.Kind == kind && !string.IsNullOrEmpty(affix.NameFragment));

	/// <summary>Scales an authored whole value, keeping a nonzero result at least 1 in magnitude.</summary>
	protected float ScaleWhole(float value) => Scale(value, 1f);

	/// <summary><paramref name="modifier"/> scaled by <see cref="MagnitudeScale"/>; the authored modifier itself at scale 1.</summary>
	protected StatModifier Scale(StatModifier modifier) => MagnitudeScale == 1f ? modifier : new()
	{
		Stat = modifier.Stat,
		Op = modifier.Op,
		Value = ScaledValue(modifier),
	};

	/// <summary>A modifier's value scaled by <see cref="MagnitudeScale"/> and rounded to its unit.</summary>
	protected float ScaledValue(StatModifier modifier) => Scale(modifier.Value, modifier.Unit);

	/// <summary>Rounds half away from zero to <paramref name="unit"/>, keeping a nonzero value at least one unit. Scale 1
	/// returns the authored value untouched.</summary>
	private float Scale(float value, float unit)
	{
		if (value == 0f || MagnitudeScale == 1f) { return value; }
		float steps = MathF.Round(value * MagnitudeScale / unit, MidpointRounding.AwayFromZero);
		return (steps == 0f ? MathF.Sign(value) : steps) * unit;
	}
}
