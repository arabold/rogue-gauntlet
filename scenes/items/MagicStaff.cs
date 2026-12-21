using Godot;

/// <summary>
/// A wand or staff: a spell weapon. It fires the free magic missile of its bound spell's element as its primary and
/// casts that spell as its secondary, at the level its tier sets. The spell comes from the <see cref="SpellCrystal"/> it
/// holds: dungeon drops roll one from <see cref="Crystals"/> as the floor drops them, fixed creation keeps the authored
/// crystal, and the hero sockets another into a wielded one (<see cref="Inventory.Load"/>).
/// </summary>
[Tool]
[GlobalClass]
public partial class MagicStaff : RangedWeapon
{
	/// <summary>
	/// The crystal it holds, always a definition: the authored default, replaced by a rolled or socketed one; saved by
	/// path. A wand or staff is never empty: socketing swaps crystals.
	/// </summary>
	[Export] public SpellCrystal Crystal { get; set => SetValue(ref field, value); }
	/// <summary>Rarity of the socketed crystal (<see cref="ItemQuality.Normal"/> on fresh drops).</summary>
	[Export] public ItemQuality CrystalQuality { get; set => SetValue(ref field, value); } = ItemQuality.Normal;
	/// <summary>The crystals a random drop may hold, drawn as the floor drops them.</summary>
	[Export] public LootPool Crystals { get; protected set => SetValue(ref field, value); }
	/// <summary>The missile of each element.</summary>
	[Export] public MissileSet Missiles { get; protected set => SetValue(ref field, value); }

	/// <summary>A cast recovers faster than a martial secondary, so spells chain at the pace of the missiles.</summary>
	public MagicStaff()
	{
		SecondaryPerformDuration = .36f;
	}

	private static readonly float[] CrystalResistanceByTier = [0f, 0.05f, 0.10f, 0.15f, 0.20f];

	/// <summary>Spell power multiplier granted by the socketed crystal's rarity.</summary>
	public float CrystalPowerScale => SpellCrystal.PowerScale(CrystalQuality);
	public SpellDefinition BoundSpell => Crystal?.Spell;

	/// <summary>The bound spell's level: the base item's tier, so deeper weapons carry stronger spells.</summary>
	public int SpellLevel => Tier;

	/// <summary>Whether this weapon can cast <paramref name="spell"/>: the spell must support the weapon's tier.</summary>
	public bool CanBind(SpellDefinition spell) => spell?.IsValidLevel(SpellLevel) == true;

	/// <summary>A crystal whose spell it can cast.</summary>
	public override bool Accepts(Item load) => load is SpellCrystal crystal && CanBind(crystal.Spell);

	/// <summary>
	/// Casts <paramref name="crystal"/>'s spell from now on at <paramref name="crystal"/>'s quality. A cursed crystal's
	/// curse passes into the weapon, known at once, so the weapon can no longer be put down or take another crystal
	/// until the curse is lifted.
	/// </summary>
	public void Socket(SpellCrystal crystal)
	{
		Crystal = crystal.Definition;
		CrystalQuality = crystal.Quality;
		if (!crystal.IsCursed) return;
		CursePenalty = crystal.CursePenalty;
		RevealCurseStatus();
	}

	/// <summary>Creates a pack crystal matching the socketed spell and quality, marked uncursed once safely ejected.</summary>
	public SpellCrystal CreateEjectedCrystal()
	{
		var ejected = (SpellCrystal)ItemFactory.CopyDefinition(Crystal);
		ejected.Quality = CrystalQuality;
		ejected.CurseStatusKnown = true;
		return ejected;
	}

	public override string LoadName => "Crystal";

	public override Texture2D EffectIcon => BoundSpell?.Badge;
	public override Color EffectIconTint => GamePalette.Element(BoundSpell?.Element ?? DamageElement.None);
	/// <summary>A wand's or staff's element is its spell's: no elemental damage family.</summary>
	public override bool Admits(AffixFamily family, System.Collections.Generic.IReadOnlyCollection<RolledAffix> held) =>
		family.WeaponDamage == DamageElement.None;

	public override AttackDefinition PrimaryAttackDefinition => BoundSpell != null ? Missiles?.For(BoundSpell.Element) : null;

	/// <summary>
	/// Wielding a socketed elemental crystal passively resists its element by 0 / 5 / 10 / 15 / 20% across Tiers 1–5
	/// (matching the armor material rule).
	/// </summary>
	protected override System.Collections.Generic.IEnumerable<StatModifier> BuildIntrinsicModifiers()
	{
		foreach (StatModifier modifier in base.BuildIntrinsicModifiers())
			yield return modifier;
		if (BoundSpell != null && ResistanceRules.Stat(BoundSpell.Element) is { } stat)
		{
			float bonus = CrystalResistanceByTier[Mathf.Clamp(Tier - 1, 0, CrystalResistanceByTier.Length - 1)];
			if (bonus > 0f)
				yield return new StatModifier { Stat = stat, Op = ModifierOp.Flat, Value = bonus };
		}
	}

	/// <summary>The spell names the weapon at all times ("Wand of Fireball").</summary>
	protected override string IdentityTail(IdentificationService service) => BoundSpell?.ItemTitle;

	/// <summary>Draws a crystal it can cast among those that drop at <paramref name="place"/>, by their weights there.</summary>
	protected internal override void RollIntrinsic(FloorPlace place, RandomNumberGenerator rng)
	{
		if (Crystals?.Draw(place, 1, false, rng, Accepts) is [{ Item: SpellCrystal drawn }]) Crystal = drawn;
	}

	public override ICombatAttackAction CreateSecondaryAction() => new SpellCastAction(this);

	private static readonly StringName SweepStyle = "staff.sweep";

	/// <summary>A staff sweeps; a wand kicks.</summary>
	public override StringName ShoveStyle => IsTwoHanded ? SweepStyle : KickStyle;

	public override string NameKind => IsTwoHanded ? "staff" : "wand";

	public override void OnEquipped(Player player)
	{
		base.OnEquipped(player);
		player.SpellCaster?.Bind(BoundSpell, this);
	}

	/// <summary>
	/// A new crystal binds its spell. Any other change keeps the bound one, since rebinding releases the spell's effects,
	/// a ward among them.
	/// </summary>
	public override void OnChangedWhileWorn(Player player)
	{
		base.OnChangedWhileWorn(player);
		if (player.SpellCaster is { } caster && !caster.IsBoundTo(this, BoundSpell)) caster.Bind(BoundSpell, this);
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
		if (name == PropertyName.InnateElement || name == PropertyName.BaseElementalDamage
			|| name == PropertyName.CustomAttackDefinition || name == PropertyName.SecondaryCustomAttackDefinition
			|| name == PropertyName.SecondaryAttackStyle || name == PropertyName.SecondaryMeleeContact
			|| name == PropertyName.SecondaryDamageMultiplier || name == PropertyName.SecondaryCooldownDuration)
			property["usage"] = (int)(property["usage"].As<PropertyUsageFlags>() & ~PropertyUsageFlags.Editor);
	}
}