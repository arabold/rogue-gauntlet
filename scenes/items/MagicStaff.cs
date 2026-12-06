using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// A wand or staff: a spell weapon. It fires the free magic missile of its bound spell's element as its primary and
/// casts that spell as its secondary, at the level its tier sets. The spell comes from the <see cref="SpellCrystal"/> it
/// holds: dungeon drops roll one from <see cref="Crystals"/> as the floor drops them, fixed creation keeps the authored
/// spell, and the hero swaps crystals in a wielded one.
/// </summary>
[Tool]
[GlobalClass]
public partial class MagicStaff : RangedWeapon
{
	/// <summary>The spell of the crystal it holds: the authored default, replaced by a rolled or swapped one; saved by path.</summary>
	[Export] public SpellDefinition BoundSpell { get; set => SetValue(ref field, value); }
	/// <summary>
	/// The crystals a random drop may hold, drawn as the floor drops them, and the crystal a swap returns to the pack; null
	/// keeps <see cref="BoundSpell"/> on a roll.
	/// </summary>
	[Export] public LootPool Crystals { get; protected set => SetValue(ref field, value); }
	/// <summary>The missile of each element.</summary>
	[Export] public MissileSet Missiles { get; protected set => SetValue(ref field, value); }

	/// <summary>A cast recovers faster than a martial secondary, so spells chain at the pace of the missiles.</summary>
	public MagicStaff()
	{
		SecondaryPerformDuration = .36f;
	}

	/// <summary>The bound spell's level: the base item's tier, so deeper weapons carry stronger spells.</summary>
	public int SpellLevel => Tier;

	/// <summary>Whether this weapon can cast <paramref name="spell"/>: the spell must support the weapon's tier.</summary>
	public bool CanBind(SpellDefinition spell) => spell?.IsValidLevel(SpellLevel) == true;

	/// <summary>Whether it holds <paramref name="spell"/>'s crystal; compared by path, the identity saves keep.</summary>
	public bool Holds(SpellDefinition spell) => spell != null && BoundSpell?.ResourcePath == spell.ResourcePath;

	/// <summary>The crystals of <see cref="Crystals"/>, every spell it could ever hold.</summary>
	public IEnumerable<SpellCrystal> CrystalDefinitions =>
		(Crystals?.Items ?? []).Select(entry => entry?.Item).OfType<SpellCrystal>();

	/// <summary>The crystal definition of the spell it holds, which a swap returns to the pack; null when the pool has none.</summary>
	public SpellCrystal HeldCrystal => CrystalDefinitions.FirstOrDefault(crystal => Holds(crystal.Spell));

	public override Texture2D EffectIcon => BoundSpell?.Badge;
	public override Color EffectIconTint => ElementPalette.Color(BoundSpell?.Element ?? DamageElement.None);

	public override AttackDefinition PrimaryAttackDefinition => BoundSpell != null ? Missiles?.For(BoundSpell.Element) : null;

	/// <summary>The spell names the item, visible even before identification: "Wand of Fireball".</summary>
	protected override string IdentityTail => BoundSpell?.ItemTitle;

	/// <summary>Draws a crystal it can cast among those that drop at <paramref name="place"/>, by their weights there.</summary>
	protected internal override void RollIntrinsic(FloorPlace place, RandomNumberGenerator rng)
	{
		if (Crystals?.Draw(place, 1, false, rng, item => item is SpellCrystal crystal && CanBind(crystal.Spell))
			is [{ Item: SpellCrystal drawn }]) BoundSpell = drawn.Spell;
	}

	public override ICombatAttackAction CreateSecondaryAction() => new SpellCastAction(this);

	public override void OnEquipped(Player player)
	{
		base.OnEquipped(player);
		player.SpellCaster?.Bind(BoundSpell, this);
	}

	/// <summary>Releasing the focus ends every effect its spell still has in the world.</summary>
	public override void OnUnequipped(Player player)
	{
		player.SpellCaster?.Release(this);
		base.OnUnequipped(player);
	}

	/// <summary>The attacks come from the missiles and the spell, so the inherited attack fields are hidden.</summary>
	public override void _ValidateProperty(Godot.Collections.Dictionary property)
	{
		StringName name = property["name"].AsStringName();
		if (name == PropertyName.CustomAttackDefinition || name == PropertyName.SecondaryCustomAttackDefinition
			|| name == PropertyName.SecondaryAttackStyle || name == PropertyName.SecondaryMeleeContact
			|| name == PropertyName.SecondaryDamageMultiplier || name == PropertyName.SecondaryCooldownDuration)
			property["usage"] = (int)(property["usage"].As<PropertyUsageFlags>() & ~PropertyUsageFlags.Editor);
	}
}