using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>Something acting on the hero for a while: an effect or a worn curse. <see cref="Gear"/> is the piece it comes from, if any.</summary>
internal readonly record struct HeroEffect(string Name, IReadOnlyList<string> Lines, string Harm = "", LastingEffect Effect = null, InventoryItemSlot Gear = null);

/// <summary>
/// The hero in the numbers of the run menu's Hero page. Reads only the identification-filtered sheet
/// (<see cref="PlayerStats.KnownView"/>), so nothing here gives a hidden roll away: a number that worn gear with
/// unknown properties adds to has "(+?)" behind it. Dispose it with the view it was read from.
/// </summary>
internal sealed class HeroStatsView : System.IDisposable
{
	private const string Unknown = " (+?)";

	private readonly Player _hero;
	private readonly PlayerStats _known, _basis;
	private readonly HashSet<StatType> _hidden;
	private readonly Weapon _weapon, _offhand;

	internal HeroStatsView(Player hero)
	{
		_hero = hero;
		_known = hero.Stats.KnownView(hero.Inventory.WorkingGear, out _hidden);
		_basis = _known.Baseline(hero.Class);
		_weapon = hero.Inventory.EquippedWeapon;
		_offhand = PlayerStats.IsEligibleMeleePair(_weapon, hero.Inventory.EquippedOffhandWeapon) ? hero.Inventory.EquippedOffhandWeapon : null;
	}

	public void Dispose()
	{
		_basis.Dispose();
		if (_known != _hero.Stats) _known.Dispose();
	}

	private bool HealthHidden => _hidden.Overlaps([StatType.MaxHealth, StatType.Vitality]);

	private bool DamageHidden => _hidden.Overlaps([StatType.MinDamage, StatType.MaxDamage, _weapon is MagicStaff ? StatType.Intelligence : StatType.Strength])
		|| PlayerStats.HiddenAttackStats(_weapon).Concat(PlayerStats.HiddenAttackStats(_offhand)).Any(stat => stat is StatType.MinDamage or StatType.MaxDamage)
		// Both bargains switch on health thresholds, which an unknown maximum moves.
		|| HealthHidden && (_known.Curses.LowHealthDamage > 0 || IsBloodBargain(_weapon) || IsBloodBargain(_offhand));

	private bool CritHidden => _hidden.Overlaps([StatType.CritChance, StatType.Dexterity])
		|| PlayerStats.HiddenAttackStats(_weapon).Contains(StatType.CritChance);

	private AttackStats Attack => _known.ResolveDirectAttack(_weapon, _offhand);

	private static bool IsBloodBargain(Weapon weapon) => weapon is { IsBargain: true, CurseStatusKnown: true, Curse.Family: CurseFamily.Bloodthirst };

	/// <summary>
	/// The hero's whole points in <paramref name="attribute"/>, as every requirement counts them, and what gear, effects
	/// and permanent gains add to the class's own: "+2", or "+?" while that is hidden.
	/// </summary>
	internal (string Value, string Bonus) Attribute(StatType attribute)
	{
		(float own, float total) = attribute switch
		{
			StatType.Strength => (_basis.BaseStrength, _known.Strength),
			StatType.Dexterity => (_basis.BaseDexterity, _known.Dexterity),
			StatType.Vitality => (_basis.BaseVitality, _known.Vitality),
			_ => (_basis.BaseIntelligence, _known.Intelligence),
		};
		int whole = PlayerStats.WholeAttribute(total), bonus = whole - PlayerStats.WholeAttribute(own);
		return (whole.ToString(), _hidden.Contains(attribute) ? "+?" : bonus == 0 ? "" : bonus.ToString("+0;−0"));
	}

	/// <summary>The damage of the hero's plain attack, both weapons of a pair together.</summary>
	internal string Damage => AttackStats.FormatRange(Attack.MinDamage, Attack.MaxDamage) + (DamageHidden ? Unknown : "");
	internal string Crit => $"{Attack.CritChance * 100:0.#}%{(CritHidden ? Unknown : "")}";
	internal string Armor => $"{_known.Armor:0}{(_hidden.Contains(StatType.Armor) ? Unknown : "")}";
	/// <summary>How fast the hero walks right now, against the class's own pace.</summary>
	internal string Movement =>
		$"{_known.Speed * _hero.MovementComponent.StatusSpeedFactor / _basis.Speed:0%}{(_hidden.Contains(StatType.Speed) ? Unknown : "")}";

	/// <summary>The share of <paramref name="element"/>'s damage the hero resists, and whether it is less than none.</summary>
	internal (string Text, bool Weak) Resistance(DamageElement element)
	{
		float points = _known.Resistance(element) * 100;
		bool hidden = ResistanceRules.Stat(element) is { } stat && _hidden.Contains(stat);
		return ($"{points:0.#;−0.#;0}%{(hidden ? Unknown : "")}", points < 0);
	}

	/// <summary>What acts on the hero now: passing effects, the curses of worn gear, and worn gear that does not work.</summary>
	internal IEnumerable<HeroEffect> Effects()
	{
		foreach (ActiveBuff active in _hero.BuffController.ActiveBuffs.Where(active => !active.IsExpired)) yield return Told(active);
		foreach (InventoryItemSlot entry in _hero.Inventory.EquippedItems.Values.Where(entry => entry != null).Distinct())
		{
			var gear = (EquipableItem)entry.Item;
			if (_hero.Inventory.IsDisabled(gear))
			{
				yield return new(ItemIdentity.ResolveDisplayName(gear), [], "No effect, " + ItemSummary.NeedOf(_hero.Stats.Shortfalls(gear)), Gear: entry);
			}
			else if (gear is { CurseStatusKnown: true, Curse: { } curse })
			{
				yield return new(curse.DisplayName, _hero.Curses.PaysBargain(gear) && !string.IsNullOrEmpty(curse.BenefitText) ? [curse.BenefitText] : [],
					curse.DrawbackText ?? "", Gear: entry);
			}
		}
	}

	private HeroEffect Told(ActiveBuff active)
	{
		var good = new List<string>();
		var bad = new List<string>();
		switch (active.Effect)
		{
			case StatChange change:
				foreach (StatModifier modifier in change.Modifiers)
				{
					// Every damage effect raises both ends of the range alike.
					if (modifier.Stat == StatType.MinDamage && change.Modifiers.Any(other => other.Stat == StatType.MaxDamage)) continue;
					(modifier.Value > 0 ? good : bad).Add($"{modifier.FormatValue().Replace('-', '−')} {ItemSummary.WordsOf(modifier.Stat)}");
				}
				break;
			case WardEffect:
				good.Add(HealthHidden ? "Absorbs damage" : $"Absorbs {WardEffect.Remaining(active):0} damage");
				break;
			case HealthOverTime rate:
				float gain = -rate.LossPerSecond(active.Level);
				(gain > 0 ? good : bad).Add($"{gain:+0.#;−0.#} health a second");
				break;
			case StateEffect { State: ActorState.Vulnerable }:
				bad.Add($"+{StateEffect.VulnerableDamageScale - 1:0%} damage taken");
				break;
			case StateEffect { State: ActorState.Slowed }:
				bad.Add("Half speed");
				break;
		}
		if (active.Effect.Look?.PreventsDash == true) bad.Add("No dodging");
		// An amount lasts as long as the entry behind it; a waiting weaker one keeps only the look going.
		double left = active.Effect is StatChange or WardEffect or HealthOverTime ? active.ActingDuration : active.RemainingDuration;
		if (!active.IsPermanent) good.Add($"{Mathf.CeilToInt((float)left)} s left");
		string name = active.Effect.DisplayName;
		return new(name.Length > 0 ? name : active.Effect is StateEffect state ? state.State.ToString().Capitalize() : "Effect", good, string.Join("\n", bad), active.Effect);
	}
}