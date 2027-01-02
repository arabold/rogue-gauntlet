using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

[Tool]
[GlobalClass]
public partial class Weapon : EquipableItem, ICombatAttackAction
{
	[Export] public SoundCueProfile PrimaryReleaseCue { get; set => SetValue(ref field, value); }
	[Export] public SoundCueProfile SecondaryReleaseCue { get; set => SetValue(ref field, value); }

	public int VolatilityHits { get; internal set; }

	/// <summary>The potion on this weapon's blade or bolts; null without one.</summary>
	public ConsumableItem Coating { get; private set; }
	/// <summary>What the <see cref="Coating"/> adds to this weapon's hits; null without one.</summary>
	public LastingEffect CoatingEffect { get; private set; }
	/// <summary>Hits the <see cref="Coating"/> still takes hold on.</summary>
	public int CoatingHits { get; private set; }
	/// <summary>Whether a potion can go on it: anything that cuts, crushes or shoots bolts, but no wand or staff.</summary>
	public virtual bool TakesCoating => true;

	/// <summary>Coats it with <paramref name="potion"/> for <paramref name="hits"/>, in place of any coating it had.</summary>
	internal void Coat(ConsumableItem potion, int hits) =>
		(Coating, CoatingEffect, CoatingHits) = (potion, potion?.Coating.EffectOn(this), hits);

	/// <summary>One hit used up; the last takes the coating with it.</summary>
	internal void SpendCoating()
	{
		if (--CoatingHits <= 0) Coat(null, 0);
	}

	/// <summary>Element built into the base weapon. An affix can reinforce it but cannot change it.</summary>
	[Export] public DamageElement InnateElement { get; set => SetValue(ref field, value); }
	[Export(PropertyHint.Range, "0,1,0.01")] public float BaseElementalDamage { get; set => SetValue(ref field, value); }

	/// <summary>
	/// The base and the one possible elemental affix together (<see cref="Admits"/> keeps a weapon to one element),
	/// independent of the wielder's other hand. Combat reads the same modifiers from the wielder's sheet.
	/// </summary>
	public WeaponElement ElementalDamage
	{
		get
		{
			WeaponElement total = default;
			foreach (var modifier in StatModifiers)
				if (ResistanceRules.DamageElementOf(modifier.Stat) is { } element)
					total = new(element, total.Fraction + modifier.Value);
			return total;
		}
	}

	/// <summary>Share of an attack's duration after which the next one starts when the hero keeps attacking.</summary>
	public virtual float SustainedShare => 1;

	/// <summary>
	/// Damage per second of its primary attack swung without pause, before the wielder's attributes: the average hit with
	/// its element and critical hits, over a whole combo. A wand or staff counts its missiles, all of them landing, and
	/// not its spell. A single hit would rank a slow hammer above a fast dagger that deals more.
	/// </summary>
	public override float? KnownRating
	{
		get
		{
			var known = KnownLedger();
			float hit = (known.Resolve(StatType.MinDamage, 0) + known.Resolve(StatType.MaxDamage, 0)) / 2;
			float element = ResistanceRules.Elements.Sum(kind => ResistanceRules.DamageStat(kind) is { } stat ? known.Resolve(stat, 0) : 0);
			float critical = Mathf.Clamp(known.Resolve(StatType.CritChance, 0), 0, 1) * (AttackStats.CriticalMultiplier - 1);
			float volley = PrimaryAttackDefinition is { IsRanged: true } shot ? shot.ProjectileCount * shot.ProjectileDamageScale : 1;
			float damage = 1, duration = 1;
			if (PrimaryCombo is { IsValid: true } combo)
			{
				damage = combo.Steps.Average(step => step.DamageScale);
				duration = combo.Steps.Average(step => step.DurationScale);
			}
			return hit * (1 + element) * (1 + critical) * volley * damage / (Mathf.Max(0.05f, PerformDuration * SustainedShare) * duration);
		}
	}

	/// <summary>
	/// The element its hits carry as far as the player knows it: the base's own, or an elemental affix once named
	/// (<see cref="EquipableItem.IsNamed"/>), since "Flaming" already says fire.
	/// </summary>
	public DamageElement KnownElement => BaseModifiers.Concat(Affixes?.Where(affix => affix != null && IsNamed(affix))
			.SelectMany(affix => affix.Modifiers ?? []) ?? [])
		.Select(modifier => modifier == null ? null : ResistanceRules.DamageElementOf(modifier.Stat))
		.FirstOrDefault(element => element != null) ?? DamageElement.None;

	/// <summary>The coating's badge while it lasts, else the bolt badge of <see cref="KnownElement"/>.</summary>
	public override Texture2D EffectIcon => Coating?.Badge ?? ElementBadges.Of(KnownElement);
	public override Color EffectIconTint => Coating != null ? Colors.White : GamePalette.Element(KnownElement);

	/// <summary>A weapon learns its numbers by the hits it lands.</summary>
	public override FamiliarityKind LearnsBy => FamiliarityKind.Hits;

	/// <summary>The weapon's kind, the first word of its attack style (sword, axe, blunt, dagger, spear, crossbow).</summary>
	public override string NameKind => AttackStyle?.ToString().Split('.')[0] ?? "";

	/// <summary>One elemental damage family at most, and only the innate element's on a base that has one.</summary>
	public override bool Admits(AffixFamily family, IReadOnlyCollection<RolledAffix> held) =>
		family.WeaponDamage == DamageElement.None
		|| ((InnateElement == DamageElement.None || InnateElement == family.WeaponDamage)
			&& !held.Any(affix => affix.Modifiers.Any(modifier => ResistanceRules.DamageElementOf(modifier.Stat) != null)));

	/// <summary>
	/// Authored minimum damage bonus at quality scale 1. It adds to the wielder's damage only for attacks made with this
	/// weapon, never to another weapon's; the wielder gets <see cref="ScaledDamageMin"/>.
	/// </summary>
	[Export] public float DamageMin { get; set => SetValue(ref field, value); } = 0f;
	/// <summary>
	/// Authored maximum damage bonus at quality scale 1; the wielder gets <see cref="ScaledDamageMax"/>.
	/// </summary>
	[Export] public float DamageMax { get; set => SetValue(ref field, value); } = 0f;
	/// <summary>Minimum damage after quality scaling, rounded to whole points.</summary>
	public float ScaledDamageMin => ScaleWhole(DamageMin);
	/// <summary>Maximum damage after quality scaling, never below <see cref="ScaledDamageMin"/>.</summary>
	public float ScaledDamageMax => Mathf.Max(ScaledDamageMin, ScaleWhole(DamageMax));
	/// <summary>
	/// Critical hit chance added to the wielder's for attacks made with this weapon. Quality does not scale it.
	/// </summary>
	[Export] public float CritChance { get; protected set => SetValue(ref field, value); } = 0f;
	/// <summary>
	/// Whether this weapon is two-handed
	/// </summary>
	[Export] public bool IsTwoHanded { get; protected set => SetValue(ref field, value); } = false;

	/// <summary>Semantic motion requested from the wielder's animation profile.</summary>
	[Export] public StringName AttackStyle { get; set => SetValue(ref field, value); } = "";
	/// <summary>Rig adapter independent of handedness and the character's built-in prop meshes.</summary>
	[Export] public WeaponGrip Grip { get; set => SetValue(ref field, value); }
	/// <summary>Rig adapter when equipped in the off hand (ShieldHand).</summary>
	[Export] public WeaponGrip OffhandGrip { get; set => SetValue(ref field, value); }
	/// <summary>Fraction of this weapon's damage contributed to main-hand attacks when dual-wielded in the off hand.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float OffhandDamageScale { get; set => SetValue(ref field, value); } = 0.5f;
	[Export] public MeleeAttackProfile MeleeContact { get; set => SetValue(ref field, value); }
	/// <summary>What the weapon's hits do besides damage, applied once they land; wearing it does nothing by itself.</summary>
	[Export] public Effect[] HitEffects { get; set => SetValue(ref field, value ?? []); } = [];
	/// <summary>Primary combo shared by the weapon family; null keeps a single repeated primary attack.</summary>
	[Export] public AttackCombo PrimaryCombo { get; set => SetValue(ref field, value); }

	[Export] public AttackDefinition CustomAttackDefinition { get; protected set => SetValue(ref field, value); }
	/// <summary>The primary attack; null uses the attack controller's default for the weapon.</summary>
	public virtual AttackDefinition PrimaryAttackDefinition => CustomAttackDefinition;

	[Export] public float Delay { get; set => SetValue(ref field, value); } = 0f;
	[Export] public float PerformDuration { get; set => SetValue(ref field, value); } = 0.5f;
	public float CooldownDuration => 0;
	/// <summary>
	/// Poise each primary hit removes: heavier weapons stagger sooner. The default attack and its secondary scale from it;
	/// <c>simulate.py derive</c> writes it from the balance model's weapon kind.
	/// </summary>
	[Export] public float PoiseDamage { get; set => SetValue(ref field, value); } = 10f;
	/// <summary>Metres a primary hit that interrupts or staggers pushes its target; zero for all but heavy weapons (from the
	/// model's weapon kind).</summary>
	[Export(PropertyHint.Range, "0,10,0.1,suffix:m")] public float Knockback { get; set => SetValue(ref field, value); }

	// Secondary Attack Configuration. A melee weapon's secondary is its heavy attack: a slower blow on everything around
	// the wielder, on a cooldown, harder than any primary combo step. The balance model's HEAVY prices these defaults
	// and derives each melee weapon's SecondaryPerformDuration from its swing, so every kind gives up the same swings.
	[Export] public StringName SecondaryAttackStyle { get; set => SetValue(ref field, value); } = "";
	[Export] public MeleeAttackProfile SecondaryMeleeContact { get; set => SetValue(ref field, value); }
	[Export] public AttackDefinition SecondaryCustomAttackDefinition { get; set => SetValue(ref field, value); }
	[Export] public float SecondaryDelay { get; set => SetValue(ref field, value); } = 0.1f;
	[Export] public float SecondaryPerformDuration { get; set => SetValue(ref field, value); } = 0.9f;
	[Export] public float SecondaryCooldownDuration { get; set => SetValue(ref field, value); } = 4.0f;
	[Export] public float SecondaryDamageMultiplier { get; set => SetValue(ref field, value); } = 2.5f;

	/// <summary>The secondary action this weapon assigns while held: its martial technique unless a subclass casts.</summary>
	public virtual ICombatAttackAction CreateSecondaryAction() => new MartialTechniqueAction(this);

	/// <summary>
	/// Whether <paramref name="load"/> can feed this weapon's special, the load the run menu shows above its hand (see
	/// <see cref="Inventory.Load"/>): bolts for a crossbow, a crystal for a wand or staff. Martial weapons take none.
	/// </summary>
	public virtual bool Accepts(Item load) => false;

	/// <summary>What its special draws on, as the run menu names the slot above its hand ("Bolts"); null when it takes no load.</summary>
	public virtual string LoadName => null;

	public virtual StringName GetEffectiveSecondaryStyle()
	{
		if (!string.IsNullOrEmpty(SecondaryAttackStyle)) return SecondaryAttackStyle;
		string primary = AttackStyle?.ToString() ?? "";
		return primary switch
		{
			"sword.1h.slash" => "sword.1h.special",
			"sword.2h.slash" => "sword.2h.special",
			"axe.1h.chop" => "axe.1h.special",
			"axe.2h.chop" => "axe.2h.special",
			"spear.2h.thrust" => "spear.2h.special",
			"dagger.1h.thrust" => "dagger.1h.special",
			"blunt.1h.chop" => "blunt.1h.special",
			"blunt.2h.chop" => "blunt.2h.special",
			"crossbow.shoot" => "crossbow.shoot.special",
			"bow.shoot" => "bow.shoot.special",
			"staff.cast" => "staff.cast",
			_ => !string.IsNullOrEmpty(primary) ? (StringName)$"{primary}.special" : "unarmed.special"
		};
	}

	private static MeleeAttackProfile _defaultSpinProfile;
	private static MeleeAttackProfile _defaultSlamProfile;

	/// <summary>
	/// The heavy attack's contact: all around the wielder, a two-handed weapon's spin reaching farther than a one-handed
	/// weapon's leaping slam.
	/// </summary>
	public virtual MeleeAttackProfile GetEffectiveSecondaryMeleeContact(MeleeAttackProfile fallback = null)
	{
		if (SecondaryMeleeContact != null) return SecondaryMeleeContact;
		return (IsTwoHanded
			? _defaultSpinProfile ??= GD.Load<MeleeAttackProfile>("res://scenes/attacks/melee_profiles/spin.tres")
			: _defaultSlamProfile ??= GD.Load<MeleeAttackProfile>("res://scenes/attacks/melee_profiles/slam.tres")) ?? fallback;
	}

	protected override System.Collections.Generic.IEnumerable<StatModifier> BuildIntrinsicModifiers()
	{
		yield return new StatModifier { Stat = StatType.MinDamage, Op = ModifierOp.Flat, Value = ScaledDamageMin };
		yield return new StatModifier { Stat = StatType.MaxDamage, Op = ModifierOp.Flat, Value = ScaledDamageMax };
		yield return new StatModifier { Stat = StatType.CritChance, Op = ModifierOp.Flat, Value = CritChance };
		if (BaseElementalDamage > 0 && ResistanceRules.DamageStat(InnateElement) is { } stat)
			yield return new StatModifier { Stat = stat, Value = BaseElementalDamage };
	}

	/// <summary>Damage and crit modifiers, including rolled affixes, apply only to this weapon's attacks.</summary>
	protected override void Register(PlayerStats stats, IEnumerable<StatModifier> modifiers) => stats.AddWeaponModifiers(this, modifiers);

	public virtual void PerformAction(Player player)
	{
		GD.Print($"{player.Name} is performing a melee attack with {Name}");
		player.MeleeAttack();
	}

	public bool TryPrepare(Player player, out PreparedAttack attack)
	{
		return player.AttackController.TryPrepareWeaponAttack(this, out attack, isSpecial: false);
	}

	public bool StartPrepared(Player player, PreparedAttack attack, ActorActionLease lease = default)
	{
		return player.AttackController.StartPreparedWeaponAttack(attack, this, lease: lease);
	}

	public string CooldownKey => !string.IsNullOrEmpty(AttackStyle) ? AttackStyle.ToString() : (DefinitionPath ?? Name);
}