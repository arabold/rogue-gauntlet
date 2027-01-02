using Godot;
using System.Collections.Generic;
using System.Linq;

[GlobalClass]
public partial class PlayerStats : ObservableResource, IStatModifierTarget
{
	// Active stat modifiers contributed by buffs and equipped items, keyed by the object
	// that registered them so each source can be reversed cleanly without float drift.
	// Hand-local entries are a weapon's attack stats, which count only for attacks made with that weapon.
	private readonly StatModifierLedger _modifiers = new();
	internal IReadOnlyList<StatModifierLedger.Entry> ModifierEntries => _modifiers.Entries;

	/// <summary>Same class and level before permanent gains, equipment and active effects.</summary>
	internal PlayerStats Baseline(CharacterClass heroClass)
	{
		var baseline = CreateRuntimeCopy();
		baseline.Curses = default;
		if (heroClass != null)
		{
			baseline.XpLevel = 1;
			heroClass.ApplyToStats(baseline);
			baseline.Grow(XpLevel - 1);
		}
		return baseline;
	}
	private bool _suppressChanged;

	public override void SetValue<T>(ref T field, T value)
	{
		if (!EqualityComparer<T>.Default.Equals(field, value))
		{
			field = value;
			if (!_suppressChanged) EmitChanged();
		}
	}

	/// <summary>Registers a single modifier under <paramref name="source"/>.</summary>
	public void AddModifier(object source, StatModifier modifier)
	{
		if (modifier == null)
		{
			return;
		}

		_modifiers.Register(source, [modifier]);
		if (!_suppressChanged) EmitChanged();
	}

	/// <summary>Registers all non-null modifiers under <paramref name="source"/>.</summary>
	public bool AddModifiers(object source, IEnumerable<StatModifier> modifiers)
	{
		if (!SupportsModifiers(modifiers)) return false;
		Register(source, modifiers, false);
		return true;
	}

	/// <summary>
	/// Registers a worn weapon's modifiers. Its attack stats (damage range and crit chance) stay out of the character's
	/// stats and count only for attacks made with it (<see cref="ResolveAttack"/>), so two weapons never add their
	/// damage together. Its other modifiers, such as attributes, apply character-wide.
	/// </summary>
	public void AddWeaponModifiers(Weapon weapon, IEnumerable<StatModifier> modifiers) => Register(weapon, modifiers, true);

	private void Register(object source, IEnumerable<StatModifier> modifiers, bool isWeapon)
	{
		if (modifiers == null)
		{
			return;
		}

		if (_modifiers.Register(source, modifiers, isWeapon) > 0 && !_suppressChanged)
		{
			EmitChanged();
		}
	}

	public bool SupportsModifiers(IEnumerable<StatModifier> modifiers)
	{
		if (modifiers == null) return false;
		foreach (var modifier in modifiers)
			if (modifier?.IsValid != true) return false;
		return true;
	}


	/// <summary>Removes every modifier registered under <paramref name="source"/>.</summary>
	public void RemoveModifiersFrom(object source)
	{
		int removed = _modifiers.Remove(source);
		if (removed > 0 && !_suppressChanged)
		{
			EmitChanged();
		}
	}

	/// <summary>
	/// Swaps every modifier under <paramref name="source"/> for those <paramref name="register"/> adds, as one change.
	/// Listeners never see the source half gone, whose passing lower maximum would clamp current health and mana.
	/// </summary>
	public void ReplaceModifiers(object source, System.Action register)
	{
		bool wasSuppressed = _suppressChanged;
		_suppressChanged = true;
		try
		{
			_modifiers.Remove(source);
			register();
		}
		finally
		{
			_suppressChanged = wasSuppressed;
		}
		if (!_suppressChanged) EmitChanged();
	}

	/// <summary>
	/// Folds the active modifiers for one stat into a base value, additive before
	/// multiplicative: (base + Σflat) * (1 + Σpercent). Hand-local modifiers count only
	/// when they belong to <paramref name="weapon"/>.
	/// </summary>
	private float ResolveStat(StatType stat, float baseValue, Weapon weapon = null)
	{
		return _modifiers.Resolve(stat, baseValue, weapon);
	}

	/// <summary>Raised once per level gained, after the attributes and max health grew.</summary>
	[Signal] public delegate void LeveledUpEventHandler(int level);

	// Rules that turn primary attributes into secondary stats. Null = no derivation.
	[Export] public StatProfile Profile { get; set => SetValue(ref field, value); }
	/// <summary>The XP ladder and the health each level adds. Null = experience never raises the level.</summary>
	[Export] public LevelingProfile Leveling { get; set => SetValue(ref field, value); }

	// Player's stats
	public float Health { get; set => SetValue(ref field, value); } = 500;
	// Current mana. Like Health, the start value is clamped to the derived maximum once the player spawns,
	// and a new run's class refills it.
	public float Mana { get; set => SetValue(ref field, value); } = 100;
	public int Xp { get; set => SetValue(ref field, value); } = 0;
	public int XpLevel { get; set => SetValue(ref field, value); } = 1;
	public int Gold { get; set => SetValue(ref field, value); } = 0;

	// Primary attribute base values. The basis for character builds; persisted and
	// mutable at runtime (leveling, gear), with the secondary stats derived from them.
	// Exported so the authored stat sheet sets them; classes then overwrite the attributes.
	[ExportGroup("Base attributes")]
	[Export] public float BaseStrength { get; set => SetValue(ref field, value); } = 10;
	[Export] public float BaseDexterity { get; set => SetValue(ref field, value); } = 10;
	[Export] public float BaseVitality { get; set => SetValue(ref field, value); } = 10;
	[Export] public float BaseIntelligence { get; set => SetValue(ref field, value); } = 10;

	[ExportGroup("Base stats")]
	// Base secondary stats, before attribute derivation or modifiers. BaseMaxHealth is the level-1 health at
	// baseline Vitality; levels add to it and Vitality scales the sum.
	[Export] public float BaseSpeed { get; set => SetValue(ref field, value); } = 7.5f;
	[Export] public float BaseMaxHealth { get; set => SetValue(ref field, value); } = 250;
	// Intelligence supplies most of the pool (Mage 16 * 5 = +80 -> 100).
	[Export] public float BaseMaxMana { get; set => SetValue(ref field, value); } = 20;
	// Fraction of MaxMana regenerated per second, so a deeper pool also refills faster.
	[Export(PropertyHint.Range, "0,1,0.005")] public float ManaRegenRate { get; set => SetValue(ref field, value); } = 0.04f;

	// Attack and defense base stats (without any derivation or modifiers applied)
	[Export] public float BaseMinDamage { get; set => SetValue(ref field, value); } = 0;
	[Export] public float BaseMaxDamage { get; set => SetValue(ref field, value); } = 10;
	[Export] public float BaseCritChance { get; set => SetValue(ref field, value); } = 0;
	[Export] public float BaseArmor { get; set => SetValue(ref field, value); } = 0;

	// Economy multipliers (not part of the stat pipeline)
	public float XpModifier { get; set => SetValue(ref field, value); } = 1.0f;
	public float GoldModifier { get; set => SetValue(ref field, value); } = 1.0f;

	// Resolved primary attributes: base attribute with its modifiers folded in.
	public float Strength => ResolveStat(StatType.Strength, BaseStrength);
	public float Dexterity => ResolveStat(StatType.Dexterity, BaseDexterity);
	public float Vitality => ResolveStat(StatType.Vitality, BaseVitality);
	public float Intelligence => ResolveStat(StatType.Intelligence, BaseIntelligence);

	/// <summary>
	/// Whole points of an attribute, rounded down with a small float tolerance so accumulated fractional growth never
	/// falls just short of a whole point. Shared by <see cref="RequirementPoints"/> and UI readouts, so both count alike.
	/// </summary>
	public static int WholeAttribute(float value) => Mathf.FloorToInt(value + 1e-4f);

	/// <summary>
	/// The whole points of <paramref name="attribute"/> that count toward <paramref name="item"/>'s requirements: the
	/// hero's own (levels, attribute potions) and those of the other gear it carries (<see cref="CarriedGear"/>), less
	/// <paramref name="displaced"/>. Effects that pass, such as Weakness, neither carry gear nor cost it.
	/// </summary>
	public int RequirementPoints(StatType attribute, EquipableItem item = null, IReadOnlyCollection<EquipableItem> displaced = null) =>
		PointsWith(attribute, CarriedGear(item, displaced));

	private int PointsWith(StatType attribute, HashSet<EquipableItem> gear) =>
		WholeAttribute(_modifiers.ResolveGear(attribute, BaseAttribute(attribute), gear));

	/// <summary>
	/// The working gear the hero carries without <paramref name="item"/> and <paramref name="displaced"/>, built up from
	/// its own attributes: each piece needs only pieces already carried. Two items can so never hold each other up, and the
	/// answer depends on what is worn, not on the order it was put on or loaded in.
	/// </summary>
	private HashSet<EquipableItem> CarriedGear(EquipableItem item, IReadOnlyCollection<EquipableItem> displaced)
	{
		var waiting = _modifiers.Entries.Select(entry => entry.Source).OfType<EquipableItem>()
			.Where(gear => gear != item && displaced?.Contains(gear) != true).ToHashSet();
		var carried = new HashSet<EquipableItem>();
		while (waiting.RemoveWhere(gear => ShortfallsWith(gear, carried).Length == 0 && carried.Add(gear)) > 0) { }
		return carried;
	}

	private float BaseAttribute(StatType attribute) => attribute switch
	{
		StatType.Strength => BaseStrength,
		StatType.Dexterity => BaseDexterity,
		StatType.Vitality => BaseVitality,
		StatType.Intelligence => BaseIntelligence,
		_ => 0,
	};

	/// <summary>
	/// Whether the hero has every attribute <paramref name="item"/> asks for (<see cref="RequirementPoints"/>), so an axe
	/// "of the Ox" cannot carry itself while a ring of Strength can.
	/// </summary>
	public bool MeetsRequirements(EquipableItem item) => Shortfalls(item).Length == 0;

	/// <summary>
	/// The attributes <paramref name="item"/> asks more of than the hero has (<see cref="MeetsRequirements"/>), or would
	/// have once <paramref name="displaced"/> made room for it.
	/// </summary>
	public RequirementShortfall[] Shortfalls(EquipableItem item, IReadOnlyCollection<EquipableItem> displaced = null)
	{
		if (item == null || !item.HasRequirements) return [];
		// Runs on every stat change. No gear lowers an attribute, so a hero who suffices alone needs no look at its gear.
		return ShortfallsWith(item, []).Length == 0 ? [] : ShortfallsWith(item, CarriedGear(item, displaced));
	}

	private RequirementShortfall[] ShortfallsWith(EquipableItem item, HashSet<EquipableItem> gear)
	{
		if (!item.HasRequirements) return [];
		List<RequirementShortfall> shortfalls = null;
		foreach (StatType attribute in EquipmentRequirements.Attributes)
		{
			int required = EquipmentRequirements.Required(item, attribute);
			int have = required > 0 ? PointsWith(attribute, gear) : 0;
			if (have < required) (shortfalls ??= []).Add(new RequirementShortfall(attribute, required, have));
		}
		return shortfalls?.ToArray() ?? [];
	}

	// Resolved secondary stats: base + attribute derivation + active modifiers.
	public float Speed => ResolveStat(StatType.Speed, BaseSpeed);
	/// <summary>Share of the dodge's full distance the hero covers: medium body armor cuts it by a third, heavy halves it.</summary>
	public float DodgeDistanceScale => Mathf.Max(0.1f, ResolveStat(StatType.DodgeDistance, 1f));
	internal WornCurses Curses { get; set => SetValue(ref field, value); }
	public float RecoveryLimit => 1 - Curses.BlockedHealth;

	/// <summary>Only direct attacks receive the low-health and critical bonuses. Ward capacity stays unchanged.</summary>
	public AttackStats ResolveDirectAttack(Weapon weapon, Weapon offhand = null)
	{
		var hit = ResolveAttack(weapon, offhand) with { CriticalBonus = Curses.CriticalDamage };
		return IsBlightBonusActive ? hit.Scaled(1 + Curses.LowHealthDamage) : hit;
	}

	/// <summary>Only committed martial actions need a receipt. Previews never spend HP.</summary>
	public AttackStats WeaponStrike(Weapon weapon, Weapon offhand)
	{
		var hit = ResolveDirectAttack(weapon, offhand);
		if (!IsEligibleMeleePair(weapon, offhand)) offhand = null;
		static bool Participates(Weapon hand) => hand?.Curse?.Family is CurseFamily.Bloodthirst or CurseFamily.Volatility;
		if (!Participates(weapon) && !Participates(offhand)) return hit;
		float second = (hit.OffhandMin + hit.OffhandMax) / 2;
		return hit with { Payment = new WeaponCurseReceipt(weapon, offhand, MaxHealth, hit.Average - second, second) };
	}

	public float MaxHealth => ResolveStat(StatType.MaxHealth, DerivedBase(StatType.MaxHealth));
	public float MaxMana => ResolveStat(StatType.MaxMana, DerivedBase(StatType.MaxMana));
	public float ManaRegenPerSecond => MaxMana * ManaRegenRate;

	// Attack stats of the character alone, as for an unarmed attack; ResolveAttack adds one weapon's own stats.
	public float MinDamage => ResolveAttack(null).MinDamage;
	public float MaxDamage => ResolveAttack(null).MaxDamage;
	public float CritChance => ResolveAttack(null).CritChance;

	/// <summary>Checks whether main and off-hand weapons form an eligible melee pair for dual-wield attacks.</summary>
	public static bool IsEligibleMeleePair(Weapon main, Weapon offhand)
	{
		return main != null && !main.IsTwoHanded && main is not RangedWeapon
			&& offhand != null && !offhand.IsTwoHanded && offhand is not RangedWeapon
			&& offhand.OffhandDamageScale > 0f;
	}

	/// <summary>
	/// Resolves the min/max damage an off-hand weapon adds in a single pass: its own modifiers and every character-wide
	/// percentage (rage), but no character-wide flat bonus, which the main hand's hit already holds.
	/// </summary>
	private void ResolveWeaponDamageContribution(Weapon weapon, out float min, out float max)
	{
		if (weapon == null)
		{
			min = 0f;
			max = 0f;
			return;
		}
		float minFlat = 0f, minPercent = 0f;
		float maxFlat = 0f, maxPercent = 0f;
		foreach (var entry in _modifiers.Entries)
		{
			var modifier = entry.Modifier;
			if (!ReferenceEquals(entry.Source, weapon) && (entry.HandLocal || modifier.Op != ModifierOp.Percent)) continue;
			if (modifier.Stat == StatType.MinDamage)
			{
				if (modifier.Op == ModifierOp.Percent) minPercent += modifier.Value;
				else minFlat += modifier.Value;
			}
			else if (modifier.Stat == StatType.MaxDamage)
			{
				if (modifier.Op == ModifierOp.Percent) maxPercent += modifier.Value;
				else maxFlat += modifier.Value;
			}
		}
		min = minFlat * (1f + minPercent);
		max = maxFlat * (1f + maxPercent);
	}

	/// <summary>
	/// Damage range and crit chance for an attack made with <paramref name="weapon"/> (and optional paired
	/// <paramref name="offhand"/> weapon), or unarmed when null: the weapon's attack stats folded into the character's,
	/// then scaled by the attribute the weapon uses (<see cref="DamageMultiplier"/>). The base damage is the bare hands'
	/// hit, so a weapon replaces it.
	/// </summary>
	public AttackStats ResolveAttack(Weapon weapon, Weapon offhand = null)
	{
		bool paired = IsEligibleMeleePair(weapon, offhand);
		var main = weapon?.Curse?.Family == CurseFamily.Bloodthirst ? weapon.Curse : null;
		var second = paired && offhand.Curse?.Family == CurseFamily.Bloodthirst ? offhand.Curse : null;
		bool funded = CanPayBlood(weapon, paired ? offhand : null);
		float rate = funded && main != null && weapon.IsBargain && weapon.CurseStatusKnown ? 1 + main.Benefit : 1;
		float min = ResolveStat(StatType.MinDamage, weapon == null ? BaseMinDamage : 0, weapon) * rate;
		float max = ResolveStat(StatType.MaxDamage, weapon == null ? BaseMaxDamage : 0, weapon) * rate;
		float crit = ResolveStat(StatType.CritChance, DerivedBase(StatType.CritChance), weapon);

		float offMin = 0, offMax = 0;
		WeaponElement secondary = default;
		if (paired)
		{
			float scale = offhand.OffhandDamageScale;
			if (funded && second != null && offhand.IsBargain && offhand.CurseStatusKnown) scale *= 1 + second.Benefit;
			ResolveWeaponDamageContribution(offhand, out offMin, out offMax);
			offMin *= scale;
			offMax *= scale;
			secondary = ResolveElementalDamage(offhand);
		}

		return new AttackStats(min + offMin, max + offMax, crit)
		{
			Bonuses = new(ResolveElementalDamage(weapon), secondary),
			OffhandMin = offMin,
			OffhandMax = offMax,
		}.Scaled(DamageMultiplier(weapon));
	}

	/// <summary>
	/// The extra elemental damage of <paramref name="weapon"/>'s hits: its own element stat, hand-local like its damage
	/// (<see cref="StatModifierLedger.IsAttackStat"/>), and any the hero's other gear or buffs add. A weapon holds one
	/// element (<see cref="Weapon.Admits"/>).
	/// </summary>
	private WeaponElement ResolveElementalDamage(Weapon weapon)
	{
		foreach (var element in ResistanceRules.Elements)
		{
			if (ResistanceRules.DamageStat(element) is not { } stat) continue;
			float fraction = ResolveStat(stat, 0, weapon);
			if (fraction > 0) return new(element, fraction);
		}
		return default;
	}

	/// <summary>
	/// Factor the attributes apply to an attack with <paramref name="weapon"/>: Intelligence for a wand's or staff's
	/// missiles and spells, Strength for everything else, each by a share per point above the baseline.
	/// </summary>
	public float DamageMultiplier(Weapon weapon) => Mathf.Max(0, 1 + (weapon is MagicStaff
		? Coefficient(p => p.MagicDamagePercentPerIntelligence) * (Intelligence - StatProfile.AttributeBaseline)
		: Coefficient(p => p.PhysicalDamagePercentPerStrength) * (Strength - StatProfile.AttributeBaseline)));

	/// <summary>A scratch copy of this sheet without modifiers from <paramref name="excluded"/>, for evaluating gear replacements.</summary>
	public PlayerStats CopyWithoutModifiers(IReadOnlySet<object> excluded)
	{
		var copy = CreateRuntimeCopy();
		_modifiers.CopyTo(copy._modifiers, entry => !excluded.Contains(entry.Source));
		return copy;
	}

	/// <summary>
	/// The sheet as the player knows it: worn gear whose numbers are still hidden counts only what is known of it
	/// (<see cref="EquipableItem.KnownModifiers"/>), so a stat display never gives a hidden number away. This sheet itself
	/// when nothing worn hides a number. <paramref name="hidden"/> names the hero-wide stats hidden numbers would change;
	/// a weapon's own attack stats count only for its hand (<see cref="HiddenAttackStats"/>).
	/// </summary>
	public PlayerStats KnownView(IEnumerable<EquipableItem> worn, out HashSet<StatType> hidden)
	{
		EquipableItem[] unfamiliar = [.. worn.Where(item => item is { HasHiddenNumbers: true })];
		hidden = [.. unfamiliar.SelectMany(item => item.OnBase(item.AffixModifiers)
			.Where(modifier => item is not Weapon || !StatModifierLedger.IsAttackStat(modifier.Stat)))
			.Select(modifier => modifier.Stat)];
		if (unfamiliar.Length == 0) return this;
		PlayerStats view = CopyWithoutModifiers(unfamiliar.ToHashSet<object>());
		foreach (EquipableItem item in unfamiliar) item.RegisterKnownStats(view);
		return view;
	}

	/// <summary>
	/// The attack stats <paramref name="weapon"/> still hides. They stay in its own hand
	/// (<see cref="StatModifierLedger.IsAttackStat"/>), so they matter only where that hand's attack is shown.
	/// </summary>
	public static IEnumerable<StatType> HiddenAttackStats(Weapon weapon) => weapon is { HasHiddenNumbers: true }
		? weapon.OnBase(weapon.AffixModifiers).Select(modifier => modifier.Stat).Where(StatModifierLedger.IsAttackStat)
		: [];

	// Defense Stats
	public float Armor => ResolveStat(StatType.Armor, BaseArmor) * (1 + Curses.Armor) * (1 + Curses.BrittleBonus) * (1 - Curses.ArmorLoss);

	/// <summary>The resistance to <paramref name="element"/> the hero's gear grants, capped at <see cref="ResistanceRules.Cap"/>.</summary>
	public float Resistance(DamageElement element) =>
		ResistanceRules.Stat(element) is { } stat ? ResistanceRules.Clamp(ResolveStat(stat, 0), ResistanceRules.Cap) : 0;

	/// <summary>Reads a derivation coefficient from the profile, or 0 when none is set.</summary>
	/// <summary>
	/// What <paramref name="stat"/> starts from before gear and effects touch it: the hero's own value, with the attribute
	/// it derives from folded in. The Inventory's breakdown reads the same base the stat resolves from.
	/// </summary>
	internal float DerivedBase(StatType stat) => stat switch
	{
		StatType.MaxHealth => (BaseMaxHealth + (Leveling?.HealthPerLevel ?? 0) * (XpLevel - 1))
			* Mathf.Max(0, 1 + Coefficient(p => p.HealthPercentPerVitality) * (Vitality - StatProfile.AttributeBaseline)),
		StatType.MaxMana => BaseMaxMana + Intelligence * Coefficient(p => p.ManaPerIntelligence),
		StatType.CritChance => BaseCritChance + Dexterity * Coefficient(p => p.CritChancePerDexterity),
		StatType.Speed => BaseSpeed,
		StatType.Armor => BaseArmor,
		StatType.DodgeDistance => 1,
		_ => BaseAttribute(stat),
	};

	/// <summary>Whether a worn Blight bargain strengthens attacks right now.</summary>
	internal bool IsBlightBonusActive => Curses.LowHealthDamage > 0 && Health < MaxHealth * 0.5f;

	/// <summary>Whether a Bloodthirst weapon attacks and the hero can pay for every such hand and live; a bargain gives nothing otherwise.</summary>
	internal bool CanPayBlood(Weapon weapon, Weapon offhand)
	{
		static float Price(Weapon hand) => hand?.Curse is { Family: CurseFamily.Bloodthirst } curse ? curse.Drawback : 0;
		float price = Price(weapon) + Price(offhand);
		return price > 0 && Health - 1 >= MaxHealth * price;
	}

	private float Coefficient(System.Func<StatProfile, float> selector) => Profile != null ? selector(Profile) : 0f;

	/// <summary>An instance-owned copy of this definition, so runtime changes never write back into the authored sheet.</summary>
	public PlayerStats CreateRuntimeCopy()
	{
		var copy = new PlayerStats { Profile = Profile, Leveling = Leveling, Curses = Curses };
		copy.ApplySaveData(CreateSaveData());
		return copy;
	}

	/// <summary>The persisted values: progress and base stats. Modifiers are rebuilt from equipment and buffs.</summary>
	public PlayerStatsSaveData CreateSaveData() => new()
	{
		Health = Health,
		Mana = Mana,
		Xp = Xp,
		XpLevel = XpLevel,
		Gold = Gold,
		BaseStrength = BaseStrength,
		BaseDexterity = BaseDexterity,
		BaseVitality = BaseVitality,
		BaseIntelligence = BaseIntelligence,
		BaseSpeed = BaseSpeed,
		BaseMaxHealth = BaseMaxHealth,
		BaseMaxMana = BaseMaxMana,
		ManaRegenRate = ManaRegenRate,
		BaseMinDamage = BaseMinDamage,
		BaseMaxDamage = BaseMaxDamage,
		BaseCritChance = BaseCritChance,
		BaseArmor = BaseArmor,
		XpModifier = XpModifier,
		GoldModifier = GoldModifier,
	};

	/// <summary>The inverse of <see cref="CreateSaveData"/>.</summary>
	public void ApplySaveData(PlayerStatsSaveData data)
	{
		bool wasSuppressed = _suppressChanged;
		_suppressChanged = true;
		try
		{
			Xp = data.Xp;
			XpLevel = data.XpLevel;
			Gold = data.Gold;
			BaseStrength = data.BaseStrength;
			BaseDexterity = data.BaseDexterity;
			BaseVitality = data.BaseVitality;
			BaseIntelligence = data.BaseIntelligence;
			BaseSpeed = data.BaseSpeed;
			BaseMaxHealth = data.BaseMaxHealth;
			BaseMaxMana = data.BaseMaxMana;
			ManaRegenRate = data.ManaRegenRate;
			BaseMinDamage = data.BaseMinDamage;
			BaseMaxDamage = data.BaseMaxDamage;
			BaseCritChance = data.BaseCritChance;
			BaseArmor = data.BaseArmor;
			XpModifier = data.XpModifier;
			GoldModifier = data.GoldModifier;
			Health = data.Health;
			Mana = data.Mana;
		}
		finally
		{
			_suppressChanged = wasSuppressed;
		}
		if (!_suppressChanged) EmitChanged();
	}

	/// <summary>XP gained toward the next level, and what that level takes in all (0 at the cap or without a ladder).</summary>
	public (int Gained, int Needed) LevelProgress => Leveling == null || XpLevel >= Leveling.LevelCap ? (0, 0)
		: (Xp - Leveling.XpToReach(XpLevel), Leveling.XpToNextLevel[XpLevel - 1]);

	/// <summary>Adds experience and takes every level it reaches on the <see cref="Leveling"/> ladder.</summary>
	public void AddXp(int xp)
	{
		if (xp <= 0)
		{
			return;
		}
		Xp += xp;
		while (Leveling != null && XpLevel < Leveling.LevelCap && Xp >= Leveling.XpToReach(XpLevel + 1))
		{
			LevelUp();
		}
		EmitChanged();
	}

	/// <summary>
	/// Advances one level: the class's attribute growth applies and max health rises, and current health rises by the
	/// same amount, so a level-up never heals the damage already taken.
	/// </summary>
	public void LevelUp()
	{
		Grow(1);
		EmitChanged();
		EmitSignalLeveledUp(XpLevel);
	}

	/// <summary>
	/// Moves the hero to <paramref name="level"/> at once, within the <see cref="Leveling"/> ladder, with the class's
	/// attribute growth for every level between and the experience that level takes. No level-up is announced: this stages
	/// a hero for testing (the Hero debug tool's Upgrade to match floor), it is not progress made in play.
	/// </summary>
	public void SetLevel(int level)
	{
		level = Mathf.Clamp(level, 1, Leveling?.LevelCap ?? level);
		Grow(level - XpLevel);
		if (Leveling != null) Xp = Leveling.XpToReach(level);
		EmitChanged();
	}

	/// <summary>
	/// Adds <paramref name="levels"/> levels, or takes them away when negative, with their attribute growth. Current health
	/// rises with its maximum, so a level never heals damage taken, and a lost level only caps it at the new maximum.
	/// </summary>
	private void Grow(int levels)
	{
		bool wasSuppressed = _suppressChanged;
		_suppressChanged = true;
		try
		{
			float maxHealth = MaxHealth;
			XpLevel += levels;
			if (Profile != null)
			{
				BaseStrength += Profile.StrengthPerLevel * levels;
				BaseDexterity += Profile.DexterityPerLevel * levels;
				BaseVitality += Profile.VitalityPerLevel * levels;
				BaseIntelligence += Profile.IntelligencePerLevel * levels;
			}
			FollowMaxHealth(maxHealth);
		}
		finally
		{
			_suppressChanged = wasSuppressed;
		}
	}

	/// <summary>
	/// Raises the base of a primary <paramref name="attribute"/> for good, as a level does, and current health by as much
	/// as its maximum grew, so the gain never heals damage taken. False for any other stat.
	/// </summary>
	public bool RaiseAttribute(StatType attribute, float points)
	{
		float maxHealth = MaxHealth;
		switch (attribute)
		{
			case StatType.Strength: BaseStrength += points; break;
			case StatType.Dexterity: BaseDexterity += points; break;
			case StatType.Vitality: BaseVitality += points; break;
			case StatType.Intelligence: BaseIntelligence += points; break;
			default: return false;
		}
		FollowMaxHealth(maxHealth);
		EmitChanged();
		return true;
	}

	/// <summary>
	/// Raises current health by as much as the maximum grew since <paramref name="previousMaximum"/>, or caps it at a lower
	/// one. A dead hero's health stays where it is, since growth must never bring them back.
	/// </summary>
	private void FollowMaxHealth(float previousMaximum)
	{
		if (Health <= 0) return;
		float maximum = MaxHealth;
		Health = maximum >= previousMaximum ? Health + maximum - previousMaximum : Mathf.Min(Health, maximum);
	}

	/// <summary><paramref name="amount"/> gold came in or went out, as <paramref name="reason"/> tells. Restoring a save stays silent.</summary>
	[Signal] public delegate void GoldChangedEventHandler(int amount, GoldReason reason);

	public void AddGold(int gold, GoldReason reason)
	{
		if (gold <= 0)
		{
			return;
		}
		Gold += gold;
		GD.Print($"Gold Updated: {Gold}");
		EmitSignalGoldChanged(gold, reason);
		EmitChanged();
	}

	public void PayGold(int gold, GoldReason reason)
	{
		if (gold <= 0)
		{
			return;
		}
		Gold -= gold;
		GD.Print($"Gold Updated: {Gold}");
		EmitSignalGoldChanged(gold, reason);
		EmitChanged();
	}
}