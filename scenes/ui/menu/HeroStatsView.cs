using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>Inventory-only descriptions. All numeric sources come from the identification-filtered sheet.</summary>
internal static class HeroStatsView
{
	internal static string Delta(float value, bool hidden = false, string unit = "")
	{
		if (hidden) return " (+?)";
		return Mathf.Abs(value) < .005f ? "" : $" ({value:+0.##;−0.##}{unit})";
	}

	internal static string Range(AttackStats attack, PlayerStats baseline, bool hidden)
	{
		string total = AttackStats.FormatRange(attack.MinDamage, attack.MaxDamage);
		float low = Mathf.Round(attack.MinDamage) - Mathf.Round(baseline.MinDamage);
		float high = Mathf.Round(attack.MaxDamage) - Mathf.Round(baseline.MaxDamage);
		return total + (hidden || low == high ? Delta(low, hidden) : $" ({low:+0;−0;0}…{high:+0;−0;0})");
	}

	private static string Timed(ActiveBuff active) => active.IsPermanent ? "" : $" · {Mathf.CeilToInt((float)active.RemainingDuration)} s";

	internal static IEnumerable<string> Lines(Player hero, PlayerStats known, PlayerStats basis, HashSet<StatType> hidden)
	{
		bool hpHidden = hidden.Overlaps([StatType.MaxHealth, StatType.Vitality]);
		bool manaHidden = hidden.Overlaps([StatType.MaxMana, StatType.Intelligence]);
		bool requirementsHidden = hidden.Overlaps(EquipmentRequirements.Attributes);
		string Row(string label, float value, float start, bool unknown, string unit = "") =>
			$"{label}  {value:0.##}{unit}{Delta(value - start, unknown, unit)}";
		yield return Row("Max HP", known.MaxHealth, basis.MaxHealth, hpHidden);
		if (known.RecoveryLimit < 1)
			yield return Row("Healing cap", known.MaxHealth * known.RecoveryLimit, known.MaxHealth, hpHidden);
		yield return Row("Max mana", known.MaxMana, basis.MaxMana, manaHidden);
		yield return Row("Mana / s", known.ManaRegenPerSecond, basis.ManaRegenPerSecond, manaHidden);
		float speed = known.Speed * hero.MovementComponent.StatusSpeedFactor;
		yield return Row("Speed", speed, basis.Speed, requirementsHidden || hidden.Contains(StatType.Speed));
		if (known.IsOverburdened) yield return "− Movement and dodge · Overburdened";
		if (known.DodgeDistanceScale != 1 || hidden.Contains(StatType.DodgeDistance))
			yield return Row("Dodge distance", known.DodgeDistanceScale * 100, 100, hidden.Contains(StatType.DodgeDistance), "%");
		if (known.Curses.DodgeDelay > 0) yield return Row("Dodge recovery", (1 + known.Curses.DodgeDelay) * 100, 100, false, "%");
		if (known.Curses.CriticalDamage > 0) yield return Row("Critical damage", (AttackStats.CriticalMultiplier + known.Curses.CriticalDamage) * 100, AttackStats.CriticalMultiplier * 100, false, "%");
		foreach (var (name, gain) in new (string, float)[] {
			("Strength", known.BaseStrength - basis.BaseStrength), ("Dexterity", known.BaseDexterity - basis.BaseDexterity),
			("Vitality", known.BaseVitality - basis.BaseVitality), ("Intelligence", known.BaseIntelligence - basis.BaseIntelligence) })
			if (!Mathf.IsZeroApprox(gain)) yield return $"{name}{Delta(gain)} · Permanent";

		foreach (var active in hero.BuffController.ActiveBuffs)
		{
			if (active.IsExpired || active.Effect is StatChange) continue;
			var effect = active.Effect;
			string label = effect.DisplayName;
			if (string.IsNullOrEmpty(label)) label = effect is StateEffect state ? state.State.ToString() : "Effect";
			bool harmful = effect.Look?.Harmful ?? effect is StateEffect { State: not (ActorState.Invisible or ActorState.MindVision or ActorState.Steadfast) };
			string detail = effect switch
			{
				WardEffect => hpHidden ? "Ward (+?)" : $"Ward +{WardEffect.Remaining(active):0.##}",
				HealthOverTime rate => $"{label} · HP {(-rate.LossPerSecond(active.Hit)):+0.##;−0.##;0}/s",
				StateEffect { State: ActorState.Vulnerable } => $"Damage taken{Delta((StateEffect.VulnerableDamageScale - 1) * 100, false, "%")}",
				StateEffect { State: ActorState.Slowed } => $"Speed{Delta((hero.SlowStatus.SpeedFactor - 1) * 100, false, "%")} · {label}",
				_ => $"{(harmful ? "−" : "+")} {label}"
			};
			if (effect.Look?.PreventsDash == true) detail += " · − Dodge";
			yield return detail + Timed(active);
		}

		foreach (var entry in known.ModifierEntries)
		{
			if (Mathf.IsZeroApprox(entry.Modifier.Value)) continue;
			string source = entry.Source switch
			{
				EquipableItem item => ItemIdentity.ResolveDisplayName(item),
				ActiveBuff buff => buff.Effect.DisplayName + Timed(buff),
				_ => "Passive"
			};
			var mod = entry.Modifier;
			yield return $"{mod.Stat.ToString().Capitalize()} {mod.FormatValue()} · {source}";
		}

		var attack = known.ResolveDirectAttack(hero.Inventory.EquippedWeapon, hero.Inventory.EquippedOffhandWeapon);
		if (attack.OffhandMax > 0)
			yield return $"Off hand +{AttackStats.FormatRange(attack.OffhandMin, attack.OffhandMax)} damage";
		var shared = new HashSet<CurseFamily>();
		foreach (var gear in hero.Inventory.WornGear.OrderByDescending(g => g.IsBargain))
		{
			string source = ItemIdentity.ResolveDisplayName(gear);
			if (gear is MagicStaff focus)
				yield return Row($"Mana cost · {source}", SpellCastAction.ManaScale(known, focus, focus) * 100, 100, requirementsHidden || hpHidden, "%");
			else if (gear is Weapon weapon && !known.MeetsRequirements(weapon))
				yield return $"Attack rate and damage{Delta((known.AttackRate(weapon) - 1) * 100, requirementsHidden, "%")} · {source}";
			else if (gear is Armor && !known.MeetsRequirements(gear))
				yield return $"Speed{Delta(-EquipmentRequirements.Penalty * 100, requirementsHidden, "%")} · {source}";
			if (!gear.CurseStatusKnown || gear.Curse is not { } curse) continue;
			if (curse.Family is not (CurseFamily.Bloodthirst or CurseFamily.Backlash or CurseFamily.Volatility) && !shared.Add(curse.Family)) continue;
			string name = curse.DisplayName;
			string cost = curse.Family switch
			{
				CurseFamily.Blight => $"Healing cap −{curse.Drawback:P0}",
				CurseFamily.Burden => $"Dodge recovery +{curse.Drawback:P0}",
				CurseFamily.Bloodthirst => $"−{curse.Drawback * 100:0.##}% HP per hit",
				CurseFamily.Backlash => $"−{curse.Drawback * 100:0.##}% HP per cast",
				CurseFamily.Brittleness => hero.Curses.Cracks == 0 ? $"−{curse.Drawback:P0} armor per hit"
					: $"Armor −{known.Curses.ArmorLoss:P0} · {hero.Curses.Cracks}/{curse.Count} · {hero.Curses.Recovery:0.#} s",
				CurseFamily.Volatility => $"− Blast · {((Weapon)gear).VolatilityHits}/{curse.Count}",
				CurseFamily.RestlessDead => $"− Enemies may rise · {curse.Drawback:P0}",
				_ => "− Visibility"
			};
			yield return $"{name} · {cost} · {source}";
			if (!gear.IsBargain) continue;
			yield return curse.Family switch
			{
				CurseFamily.Blight => $"Damage +{curse.Benefit:P0} below half HP" + (!hpHidden && known.Health >= known.MaxHealth / 2 ? " · Inactive" : ""),
				CurseFamily.Brittleness or CurseFamily.Burden => $"Armor +{curse.Benefit:P0}",
				CurseFamily.Bloodthirst => $"Weapon damage +{curse.Benefit:P0} when affordable",
				CurseFamily.Darkness => $"Critical damage +{curse.Benefit:P0}",
				CurseFamily.Backlash => $"Mana cost −{curse.Benefit:P0} when affordable",
				CurseFamily.RestlessDead => $"Kill XP +{curse.Benefit:P0}",
				_ => "+ Blasts hit enemies"
			};
		}
	}
}