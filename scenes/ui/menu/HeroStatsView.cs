using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The Inventory's Effects view: every stat something acts on, with its sources beneath it, then statuses, costs and
/// conditional triggers that have no number of their own. Reads only the identification-filtered sheet
/// (<see cref="PlayerStats.KnownView"/>), so nothing here gives a hidden roll away. Signs say which way a value moved,
/// colors whether that helps: a higher mana cost is a red plus.
/// </summary>
internal sealed class HeroStatsView(Player hero, PlayerStats known, PlayerStats basis, HashSet<StatType> hidden, Color helpful, Color harmful)
{
	private readonly List<string> _lines = [];
	private readonly string _helpful = helpful.ToHtml(false), _harmful = harmful.ToHtml(false);
	private readonly Weapon _weapon = hero.Inventory.EquippedWeapon;
	private readonly Weapon _offhand = PlayerStats.IsEligibleMeleePair(hero.Inventory.EquippedWeapon, hero.Inventory.EquippedOffhandWeapon)
		? hero.Inventory.EquippedOffhandWeapon : null;

	private bool HealthHidden => hidden.Overlaps([StatType.MaxHealth, StatType.Vitality]);
	private bool RequirementsHidden => hidden.Overlaps(EquipmentRequirements.Attributes);

	private bool DamageHidden => hidden.Overlaps(DamageInputs(_weapon, _offhand))
		|| PlayerStats.HiddenAttackStats(_weapon).Concat(PlayerStats.HiddenAttackStats(_offhand)).Any(stat => stat is StatType.MinDamage or StatType.MaxDamage)
		// Both bargains switch on health thresholds, which an unknown maximum moves.
		|| HealthHidden && (known.Curses.LowHealthDamage > 0 || IsBloodBargain(_weapon) || IsBloodBargain(_offhand));

	private bool CritHidden => hidden.Overlaps([StatType.CritChance, StatType.Dexterity])
		|| PlayerStats.HiddenAttackStats(_weapon).Contains(StatType.CritChance);

	private AttackStats Attack => known.ResolveDirectAttack(_weapon, _offhand);

	private static bool IsBloodBargain(Weapon weapon) => weapon is { IsBargain: true, CurseStatusKnown: true, Curse.Family: CurseFamily.Bloodthirst };

	/// <summary>
	/// The hero-wide stats an attack's damage depends on (<see cref="PlayerStats.ResolveAttack"/>): the damage range, the
	/// attribute that scales it, and every attribute either attacking hand asks for, since missing one softens its hits.
	/// </summary>
	private static IEnumerable<StatType> DamageInputs(Weapon weapon, Weapon pairedOffhand)
	{
		yield return StatType.MinDamage;
		yield return StatType.MaxDamage;
		yield return weapon is MagicStaff ? StatType.Intelligence : StatType.Strength;
		foreach (Weapon hand in new[] { weapon, pairedOffhand })
			foreach (StatType attribute in EquipmentRequirements.Attributes)
				if (hand != null && EquipmentRequirements.Required(hand, attribute) > 0) yield return attribute;
	}

	/// <summary>The hero's damage range, with how far both ends moved from the unarmed hero's.</summary>
	internal string Damage => DamageText(false);

	private string DamageText(bool painted)
	{
		AttackStats attack = Attack;
		float low = AttackStats.Points(attack.MinDamage) - AttackStats.Points(basis.MinDamage);
		float high = AttackStats.Points(attack.MaxDamage) - AttackStats.Points(basis.MaxDamage);
		string delta = DamageHidden || low == high ? Delta(low, DamageHidden) : $" ({low:+0;−0;0}…{high:+0;−0;0})";
		return AttackStats.FormatRange(attack.MinDamage, attack.MaxDamage)
			+ (painted && delta != "" && !DamageHidden ? Paint(delta, low + high > 0) : delta);
	}

	internal string Armor => $"{known.Armor:0.##}{Delta(known.Armor - basis.Armor, hidden.Contains(StatType.Armor))}";

	internal string Crit => $"{Attack.CritChance * 100:0.##}%{Delta((Attack.CritChance - basis.CritChance) * 100, CritHidden, " pp")}";

	private static string Delta(float value, bool unknown = false, string unit = "") =>
		unknown ? " (+?)" : Mathf.Abs(value) < .005f ? "" : $" ({Signed(value, unit)})";

	private static string Signed(float value, string unit = "") => $"{value:+0.##;−0.##;0}{unit}";

	private static string Plain(string name) => name.Replace("[", "[lb]");

	private string Paint(string text, bool helps) => $"[color=#{(helps ? _helpful : _harmful)}]{text}[/color]";

	private string Piece(string name, float value, string unit = "", bool higherHelps = true) =>
		$"{Plain(name)} {Paint(Signed(value, unit), value > 0 == higherHelps)}";

	private static string Timed(ActiveBuff active) => active.IsPermanent ? "" : $" · {Mathf.CeilToInt((float)active.RemainingDuration)} s";

	/// <summary>The time left behind a source, which shares its line with others.</summary>
	private static string Left(ActiveBuff active) => active.IsPermanent ? "" : $" ({Mathf.CeilToInt((float)active.RemainingDuration)} s)";

	private static string Label(ActiveBuff active)
	{
		string name = active.Effect.DisplayName;
		return !string.IsNullOrEmpty(name) ? name : active.Effect is StateEffect state ? state.State.ToString().Capitalize() : "Effect";
	}

	private static string SourceName(object source) => source switch
	{
		EquipableItem item => ItemIdentity.ResolveDisplayName(item),
		ActiveBuff buff => Label(buff),
		_ => "Passive"
	};

	/// <summary>One stat's line, with its sources indented beneath it once anything but the base feeds it.</summary>
	private void Row(string label, string value, float change, bool unknown, string start, IEnumerable<string> sources,
		string unit = "", bool higherHelps = true, bool always = false)
	{
		string[] pieces = [.. sources];
		if (!always && pieces.Length == 0 && !unknown && Mathf.Abs(change) < .005f) return;
		string delta = Delta(change, unknown, unit);
		_lines.Add($"{label}  {value}{(delta == "" ? "" : unknown ? delta : Paint(delta, change > 0 == higherHelps))}");
		if (pieces.Length > 0) _lines.Add("[indent]" + string.Join(" · ", start == null ? pieces : pieces.Prepend(start)) + "[/indent]");
	}

	/// <summary>Everything registered for <paramref name="stat"/>, once per source; attack stats count only for the main hand.</summary>
	private IEnumerable<string> Registered(StatType stat, bool higherHelps = true) => known.ModifierEntries
		.Where(entry => entry.Modifier.Stat == stat && (!entry.HandLocal || ReferenceEquals(entry.Source, _weapon)))
		.GroupBy(entry => (entry.Source, entry.Modifier.Op))
		.Select(group => (group.Key.Source, Percent: group.First().Modifier.IsFraction, Value: group.Sum(entry => entry.Modifier.Value)))
		.Where(source => !Mathf.IsZeroApprox(source.Value))
		.Select(source => Piece(SourceName(source.Source), source.Percent ? source.Value * 100 : source.Value, source.Percent ? "%" : "", higherHelps)
			+ (source.Source is ActiveBuff buff ? Left(buff) : ""));

	/// <summary>
	/// A ledger stat: its base for the class and level, what the hero's own attributes or permanent gains (<paramref name="feeder"/>)
	/// add to that, then gear and effects, then <paramref name="more"/>.
	/// </summary>
	private void Stat(StatType stat, string label, float total, bool unknown, string feeder = null, IEnumerable<string> more = null,
		float scale = 1, string unit = "", string changeUnit = null, bool always = false)
	{
		float start = basis.DerivedBase(stat) * scale;
		float fed = known.DerivedBase(stat) * scale - start;
		var sources = Registered(stat).Concat(more ?? []);
		if (feeder != null && Mathf.Abs(fed) >= .005f) sources = sources.Prepend(Piece(feeder, fed, unit));
		Row(label, $"{total * scale:0.##}{unit}", total * scale - start, unknown, $"Base {start:0.##}{unit}", sources, changeUnit ?? unit, always: always);
	}

	/// <summary>The whole list as BBCode, one entry a line.</summary>
	internal string Render()
	{
		_lines.Clear();
		Attributes();
		Resources();
		Offense();
		Defense();
		Statuses();
		Curses();
		return string.Join("\n", _lines);
	}

	private void Attributes()
	{
		foreach (var (stat, own, total) in new[] {
			(StatType.Strength, basis.BaseStrength, known.Strength), (StatType.Dexterity, basis.BaseDexterity, known.Dexterity),
			(StatType.Vitality, basis.BaseVitality, known.Vitality), (StatType.Intelligence, basis.BaseIntelligence, known.Intelligence) })
		{
			float permanent = known.DerivedBase(stat) - own;
			var sources = Registered(stat);
			if (Mathf.Abs(permanent) >= .005f) sources = sources.Prepend(Piece("Permanent", permanent));
			// Whole points, as the readout beside it and every requirement count them.
			int whole = PlayerStats.WholeAttribute(total);
			Row(stat.ToString(), whole.ToString(), whole - PlayerStats.WholeAttribute(own), hidden.Contains(stat), $"Base {own:0.##}", sources);
		}
	}

	private void Resources()
	{
		Stat(StatType.MaxHealth, "Max HP", known.MaxHealth, HealthHidden, "Vitality", always: true);
		if (known.RecoveryLimit < 1)
			Row("Healing cap", $"{known.MaxHealth * known.RecoveryLimit:0.##}", known.MaxHealth * (known.RecoveryLimit - 1), HealthHidden, null,
				[Piece("Blight", -known.Curses.BlockedHealth * 100, "%")]);
		bool manaHidden = hidden.Overlaps([StatType.MaxMana, StatType.Intelligence]);
		Stat(StatType.MaxMana, "Max mana", known.MaxMana, manaHidden, "Intelligence", always: true);
		Row("Mana / s", $"{known.ManaRegenPerSecond:0.##}", known.ManaRegenPerSecond - basis.ManaRegenPerSecond, manaHidden, null, [], always: true);

		Stat(StatType.Speed, "Speed", known.Speed * hero.MovementComponent.StatusSpeedFactor,
			RequirementsHidden || hidden.Contains(StatType.Speed), more: Slowdowns(), always: true);
		Stat(StatType.DodgeDistance, "Dodge distance", known.DodgeDistanceScale, hidden.Contains(StatType.DodgeDistance), scale: 100, unit: "%");
		if (known.Curses.DodgeDelay is > 0 and var delay)
			Row("Dodge recovery", $"{(1 + delay) * 100:0.##}%", delay * 100, false, null, [Piece("Burden", delay * 100, "%", false)], "%", false);
	}

	private IEnumerable<string> Slowdowns()
	{
		foreach (var armor in hero.Inventory.WornGear.OfType<Armor>())
			if (!known.MeetsRequirements(armor)) yield return Piece($"{SourceName(armor)} requirements", -EquipmentRequirements.Penalty * 100, "%");
		if (hero.Stats.IsOverburdened) yield return Piece("Overburdened", -100, "%");
		if (hero.SlowStatus.IsRooted) yield return Piece("Rooted", -100, "%");
		else if (hero.SlowStatus.IsSlowed) yield return Piece("Slowed", (hero.SlowStatus.SpeedFactor - 1) * 100, "%");
	}

	private void Offense()
	{
		AttackStats attack = Attack;
		string[] sources = [.. DamageSources(attack)];
		if (sources.Length > 0 || DamageHidden)
		{
			_lines.Add($"Damage  {DamageText(true)}");
			string start = _weapon == null ? $"Unarmed {AttackStats.FormatRange(basis.BaseMinDamage, basis.BaseMaxDamage)}" : null;
			_lines.Add("[indent]" + string.Join(" · ", start == null ? sources : sources.Prepend(start)) + "[/indent]");
		}
		foreach (var element in ResistanceRules.Elements)
		{
			var stat = ResistanceRules.DamageStat(element).Value;
			float share = (attack.Bonuses.Main.Element == element ? attack.Bonuses.Main.Fraction : 0) * 100;
			Row($"{element} damage", $"{share:0.##}%", share, hidden.Contains(stat) || PlayerStats.HiddenAttackStats(_weapon).Contains(stat),
				null, Registered(stat), "%");
			if (_offhand == null) continue;
			share = (attack.Bonuses.Offhand.Element == element ? attack.Bonuses.Offhand.Fraction : 0) * 100;
			Row($"{element} damage · Off hand", $"{share:0.##}%", share, PlayerStats.HiddenAttackStats(_offhand).Contains(stat), null, [], "%");
		}
		Stat(StatType.CritChance, "Critical chance", attack.CritChance, CritHidden, "Dexterity", scale: 100, unit: "%", changeUnit: " pp");
		if (known.Curses.CriticalDamage is > 0 and var critical)
			Row("Critical damage", $"{(AttackStats.CriticalMultiplier + critical) * 100:0.##}%", critical * 100, false, null,
				[Piece("Darkness", critical * 100, "%")], "%");

		foreach (var gear in hero.Inventory.WornGear)
		{
			bool unmet = !known.MeetsRequirements(gear);
			if (gear is MagicStaff focus)
			{
				float scale = SpellCastAction.ManaScale(known, focus, focus);
				var costs = new List<string>();
				if (unmet) costs.Add(Piece("Requirements", EquipmentRequirements.Penalty * 100, "%", false));
				if (scale < known.ManaCostScale(focus)) costs.Add(Piece("Backlash", -focus.Curse.Benefit * 100, "%", false));
				Row($"Mana cost · {Plain(SourceName(focus))}", $"{scale * 100:0.##}%", (scale - 1) * 100,
					RequirementsHidden || HealthHidden && IsBacklashBargain(focus), null, costs, "%", false);
			}
			else if (gear is Weapon && unmet)
				Row($"Attack rate · {Plain(SourceName(gear))}", $"{(1 - EquipmentRequirements.Penalty) * 100:0.##}%", -EquipmentRequirements.Penalty * 100,
					RequirementsHidden, null, [Piece("Requirements", -EquipmentRequirements.Penalty * 100, "%")], "%");
		}
		if (hero.Curses.Restless is { IsBargain: true, CurseStatusKnown: true } restless)
			Row("Kill XP", $"{(1 + restless.Curse.Benefit) * 100:0.##}%", restless.Curse.Benefit * 100, false, null,
				[Piece(restless.Curse.DisplayName, restless.Curse.Benefit * 100, "%")], "%");
	}

	private static bool IsBacklashBargain(EquipableItem focus) => focus is { IsBargain: true, CurseStatusKnown: true, Curse.Family: CurseFamily.Backlash };

	private IEnumerable<string> DamageSources(AttackStats attack)
	{
		foreach (var source in known.ModifierEntries.Where(entry => entry.Modifier.Stat is StatType.MinDamage or StatType.MaxDamage
			&& (!entry.HandLocal || ReferenceEquals(entry.Source, _weapon))).GroupBy(entry => entry.Source))
		{
			float Sum(StatType stat, ModifierOp op) => source.Where(entry => entry.Modifier.Stat == stat && entry.Modifier.Op == op).Sum(entry => entry.Modifier.Value);
			string timed = source.Key is ActiveBuff buff ? Left(buff) : "";
			foreach (var (op, scale, unit) in new[] { (ModifierOp.Flat, 1f, ""), (ModifierOp.Percent, 100f, "%") })
			{
				float low = Sum(StatType.MinDamage, op) * scale, high = Sum(StatType.MaxDamage, op) * scale;
				if (Mathf.IsZeroApprox(low) && Mathf.IsZeroApprox(high)) continue;
				yield return (Mathf.IsEqualApprox(low, high) ? Piece(SourceName(source.Key), low, unit)
					: $"{Plain(SourceName(source.Key))} {Paint($"{Signed(low, unit)}…{Signed(high, unit)}", low + high > 0)}") + timed;
			}
		}
		float attribute = (known.DamageMultiplier(_weapon) - 1) * 100;
		if (Mathf.Abs(attribute) >= .005f) yield return Piece(_weapon is MagicStaff ? "Intelligence" : "Strength", attribute, "%");
		if (_weapon != null && !known.MeetsRequirements(_weapon)) yield return Piece("Requirements", -EquipmentRequirements.Penalty * 100, "%");
		bool funded = known.CanPayBlood(_weapon, _offhand);
		if (funded && IsBloodBargain(_weapon)) yield return Piece("Bloodthirst", _weapon.Curse.Benefit * 100, "%");
		if (attack.OffhandMax > 0)
			yield return $"Off hand {Plain(SourceName(_offhand))} {Paint($"+{AttackStats.FormatRange(attack.OffhandMin, attack.OffhandMax)}", true)}"
				+ (funded && IsBloodBargain(_offhand) ? $" ({Piece("Bloodthirst", _offhand.Curse.Benefit * 100, "%")})" : "");
		if (known.IsBlightBonusActive) yield return Piece("Blight", known.Curses.LowHealthDamage * 100, "%");
	}

	private void Defense()
	{
		Stat(StatType.Armor, "Armor", known.Armor, hidden.Contains(StatType.Armor), more: ArmorCurses());
		foreach (var element in ResistanceRules.Elements)
		{
			var stat = ResistanceRules.Stat(element).Value;
			Stat(stat, $"{element} Resistance", known.Resistance(element), hidden.Contains(stat), scale: 100, unit: "%");
		}
		if (hero.HurtBoxComponent.IsVulnerable)
			Row("Damage taken", $"{StateEffect.VulnerableDamageScale * 100:0.##}%", (StateEffect.VulnerableDamageScale - 1) * 100, false, null,
				hero.BuffController.ActiveBuffs.Where(active => !active.IsExpired
					&& active.Effect is StateEffect { State: ActorState.Vulnerable or ActorState.Stunned }).Select(active => Plain(Label(active)) + Left(active)),
				"%", false);
	}

	private IEnumerable<string> ArmorCurses()
	{
		var worn = known.Curses;
		if (worn.Armor > 0) yield return Piece("Burden", worn.Armor * 100, "%");
		if (worn.BrittleBonus > 0) yield return Piece("Brittleness", worn.BrittleBonus * 100, "%");
		if (worn.ArmorLoss > 0)
			yield return Piece("Cracked", -worn.ArmorLoss * 100, "%") + $" ({hero.Curses.Cracks}/{hero.Curses.Brittle.Curse.Count}, {hero.Curses.Recovery:0.#} s)";
	}

	/// <summary>Statuses that change no stat above; a slow or a stat change is already among its stat's sources.</summary>
	private void Statuses()
	{
		foreach (var active in hero.BuffController.ActiveBuffs)
		{
			if (active.IsExpired) continue;
			var effect = active.Effect;
			string label = Plain(Label(active));
			bool helps = !(effect.Look?.Harmful ?? effect is StateEffect { State: not (ActorState.Invisible or ActorState.MindVision or ActorState.Steadfast) });
			string line = effect switch
			{
				StatChange or StateEffect { State: ActorState.Vulnerable or ActorState.Slowed } => null,
				WardEffect => HealthHidden ? $"{label} · Absorbs (+?)" : $"{label} · Absorbs {Paint($"{WardEffect.Remaining(active):0.##}", true)}",
				HealthOverTime rate => $"{label} · HP {Paint(Signed(-rate.LossPerSecond(active.Hit), "/s"), rate.LossPerSecond(active.Hit) < 0)}",
				_ => Paint($"{(helps ? "+" : "−")} {label}", helps),
			};
			if (effect.Look?.PreventsDash == true) line = (line ?? label) + " · " + Paint("− Dodge", false);
			if (line != null) _lines.Add(line + Timed(active));
		}
		if (hero.Stats.IsOverburdened) _lines.Add($"Overburdened · {Paint("− Dodge", false)}");
	}

	/// <summary>What a binding does now and then: costs, triggers and benefits waiting for their condition.</summary>
	private void Curses()
	{
		var shared = new HashSet<CurseFamily>();
		foreach (var gear in hero.Inventory.WornGear.OrderByDescending(item => item.IsBargain))
		{
			if (!gear.CurseStatusKnown || gear.Curse is not { } curse) continue;
			bool ownCost = curse.Family is CurseFamily.Bloodthirst or CurseFamily.Backlash or CurseFamily.Volatility;
			if (!ownCost && !shared.Add(curse.Family)) continue;
			void Trigger(string text, bool helps, string note = "") =>
				_lines.Add($"{curse.DisplayName} · {Paint($"{(helps ? "+" : "−")} {text}", helps)}{note} · {Plain(SourceName(gear))}");
			string percent = $"{curse.Benefit * 100:0.##}%";
			switch (curse.Family)
			{
				case CurseFamily.Bloodthirst:
					Trigger($"{curse.Drawback * 100:0.##}% HP per damaging attack", false);
					if (gear.IsBargain && !HealthHidden && !known.CanPayBlood(_weapon, _offhand)) Trigger($"{percent} weapon damage", true, " · Inactive, too little HP");
					break;
				case CurseFamily.Backlash:
					Trigger($"{curse.Drawback * 100:0.##}% HP per paid cast", false);
					if (gear.IsBargain && !HealthHidden && gear is MagicStaff focus && SpellCastAction.ManaScale(known, focus, focus) >= known.ManaCostScale(focus))
						Trigger($"{percent} cheaper casts", true, " · Inactive, too little HP");
					break;
				case CurseFamily.Blight:
					if (gear.IsBargain && (HealthHidden || !known.IsBlightBonusActive))
						Trigger($"{percent} damage below half HP", true, HealthHidden ? "" : " · Inactive");
					break;
				case CurseFamily.Brittleness:
					Trigger($"{curse.Drawback * 100:0.##}% armor per hit, up to {curse.Count} times", false);
					break;
				case CurseFamily.Darkness:
					Trigger("Visibility", false);
					break;
				case CurseFamily.Volatility:
					int left = curse.Count - ((Weapon)gear).VolatilityHits;
					Trigger($"Blast in {left} {(left == 1 ? "hit" : "hits")}", false);
					if (gear.IsBargain) Trigger("Blast hurts enemies", true);
					break;
				case CurseFamily.RestlessDead:
					Trigger($"{curse.Drawback * 100:0.##}% of kills rise again", false);
					break;
			}
		}
	}
}