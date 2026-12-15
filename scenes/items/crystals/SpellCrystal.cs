using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// A spell in a crystal. A wand or staff holds one, its <see cref="MagicStaff.Crystal"/>: the weapon sets the spell's
/// level and hit, the crystal which spell it casts. Socketing a crystal into a wielded wand or staff swaps it for the one
/// inside, which returns to the pack (<see cref="Inventory.Load"/>), so crystals are kept, never spent, and a weapon is
/// never empty; a cursed weapon keeps its crystal. Crystals have no tier: stronger spells drop only deeper (the crystal
/// pool's placements).
/// <para>
/// The spell is a hidden type, known run-wide once learned like a potion's: until then a crystal, and a wand or staff
/// holding it, read only its element ("Crystal of Unknown Fire Magic"), which its model and bolts show anyway. A dropped crystal
/// may be cursed; socketing it passes the curse to the weapon, which then keeps it.
/// </para>
/// </summary>
[Tool]
[GlobalClass]
public partial class SpellCrystal : Item, IIdentifiable, ICursable
{
	[Export] public SpellDefinition Spell
	{
		get;
		set
		{
			SetValue(ref field, value);
			_typeId = null;
		}
	}

	/// <summary>
	/// The hidden penalty a cursed crystal passes to the weapon it is socketed into, rolled at creation; empty when
	/// uncursed. Definitions and fixed creation are never cursed.
	/// </summary>
	[Export] public StatModifier[] CursePenalty { get; set => SetValue(ref field, value); } = [];

	/// <summary>Whether the player knows if it is cursed; rolled crystals start unknown.</summary>
	[Export] public bool CurseStatusKnown { get; set => SetValue(ref field, value); } = true;

	public bool IsCursed => CursePenalty is { Length: > 0 };
	public IEnumerable<StatModifier> CurseModifiers => CursePenalty?.Where(modifier => modifier != null) ?? [];
	public void RevealCurseStatus() => CurseStatusKnown = true;
	public override void RevealOwnTraits() => RevealCurseStatus();

	public void LiftCurse()
	{
		CursePenalty = [];
		RevealCurseStatus();
	}

	/// <summary>The spell's run-wide identity, named after its definition: "spell.fireball". A spell without a file has none.</summary>
	public string TypeId => _typeId ??= Spell?.ResourcePath is { Length: > 0 } path ? "spell." + path.GetFile().GetBaseName() : "";
	private string _typeId;
	public bool HasIdentity => TypeId.Length > 0;
	public string IdentityCategory => "crystal";
	public string TrueName => Name;
	public string UnidentifiedNameTemplate => "Crystal " + UnknownSpellTitle(Spell?.Element ?? DamageElement.None);
	public string AppearanceForm => "";

	/// <summary>The words an unknown spell of <paramref name="element"/> reads as after a crystal or weapon: "of Unknown Fire Magic".</summary>
	public static string UnknownSpellTitle(DamageElement element) => $"of Unknown {SpellDefinition.ShownElement(element)} Magic";

	/// <summary>The line a spell not yet learned this run shows: only its element, which the crystal's color shows anyway.</summary>
	public static string UnknownSpellLine(DamageElement element) =>
		$"Unknown {SpellDefinition.ShownElement(element).ToString().ToLowerInvariant()} spell";

	public override Texture2D EffectIcon => Spell?.Badge;
	public override Color EffectIconTint => GamePalette.Element(Spell?.Element ?? DamageElement.None);

	/// <summary>The crystals among <paramref name="pool"/>'s entries, in its order.</summary>
	public static IEnumerable<SpellCrystal> In(LootPool pool) => (pool?.Items ?? []).Select(entry => entry?.Item).OfType<SpellCrystal>();

	/// <summary>The crystal among <paramref name="pool"/>'s that holds the spell at <paramref name="spellPath"/>, or null.</summary>
	public static SpellCrystal Carrying(LootPool pool, string spellPath) => In(pool).FirstOrDefault(crystal => crystal.Spell?.ResourcePath == spellPath);

	/// <summary>The authored crystal this one is a copy of, which a wand or staff holds; itself when it is the definition.</summary>
	public SpellCrystal Definition => IsRuntimeInstance ? ResourceLoader.Load<SpellCrystal>(DefinitionPath) : this;
}