using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// A spell in a crystal. A wand or staff holds one, its <see cref="MagicStaff.Crystal"/>: the weapon sets the spell's
/// level and base hit, the crystal which spell it casts and its rarity bonus (<see cref="Quality"/>). Socketing a
/// crystal into a wielded wand or staff swaps it for the one inside, which returns to the pack
/// (<see cref="Inventory.Load"/>), so crystals are kept, never spent, and a weapon is never empty; a cursed weapon
/// keeps its crystal. A dropped crystal may be cursed; socketing it passes the curse to the weapon, which then keeps it.
/// </summary>
[Tool]
[GlobalClass]
public partial class SpellCrystal : Item, ICursable, IQualityItem
{
	[Export] public SpellDefinition Spell { get; set => SetValue(ref field, value); }

	/// <summary>Crystal rarity (<see cref="ItemQuality.Normal"/>, <see cref="ItemQuality.Magic"/> or <see cref="ItemQuality.Rare"/>).</summary>
	[Export] public ItemQuality Quality { get; set => SetValue(ref field, value); } = ItemQuality.Normal;

	/// <summary>
	/// The hidden penalty a cursed crystal passes to the weapon it is socketed into, rolled at creation; empty when
	/// uncursed. Definitions and fixed creation are never cursed.
	/// </summary>
	[Export] public StatModifier[] CursePenalty { get; set => SetValue(ref field, value); } = [];

	/// <summary>Whether the player knows if it is cursed; rolled crystals start unknown.</summary>
	[Export] public bool CurseStatusKnown { get; set => SetValue(ref field, value); } = true;

	public static bool IsAllowedQuality(ItemQuality quality) =>
		quality is ItemQuality.Normal or ItemQuality.Magic or ItemQuality.Rare;

	/// <summary>Spell power multiplier granted by a crystal of <paramref name="quality"/>.</summary>
	public static float PowerScale(ItemQuality quality) => quality switch
	{
		ItemQuality.Magic => 1.15f,
		ItemQuality.Rare => 1.30f,
		_ => 1f,
	};

	public float SpellPowerScale => PowerScale(Quality);

	public bool IsCursed => CursePenalty is { Length: > 0 };
	public IEnumerable<StatModifier> CurseModifiers => CursePenalty?.Where(modifier => modifier != null) ?? [];
	public void RevealCurseStatus() => CurseStatusKnown = true;
	public override void RevealOwnTraits() => RevealCurseStatus();

	public void LiftCurse()
	{
		CursePenalty = [];
		RevealCurseStatus();
	}

	public override Texture2D EffectIcon => Spell?.Badge;
	public override Color EffectIconTint => GamePalette.Element(Spell?.Element ?? DamageElement.None);

	/// <summary>The crystals among <paramref name="pool"/>'s entries, in its order.</summary>
	public static IEnumerable<SpellCrystal> In(LootPool pool) => (pool?.Items ?? []).Select(entry => entry?.Item).OfType<SpellCrystal>();

	/// <summary>The crystal among <paramref name="pool"/>'s that holds the spell at <paramref name="spellPath"/>, or null.</summary>
	public static SpellCrystal Carrying(LootPool pool, string spellPath) => In(pool).FirstOrDefault(crystal => crystal.Spell?.ResourcePath == spellPath);

	/// <summary>The authored crystal this one is a copy of, which a wand or staff holds; itself when it is the definition.</summary>
	public SpellCrystal Definition => IsRuntimeInstance ? ResourceLoader.Load<SpellCrystal>(DefinitionPath) : this;
}