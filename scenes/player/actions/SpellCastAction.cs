using Godot;

/// <summary>
/// A spell weapon's secondary or off-hand action: casts its bound spell at the level its tier sets, paid from the caster's mana.
/// Preparation rejects without spending anything; once the cast animation starts, the mana is spent and stays spent
/// even if the cast is interrupted before it releases.
/// </summary>
public partial class SpellCastAction : RefCounted, ICombatAttackAction
{
	private readonly MagicStaff _focus;
	private readonly EquipmentSlot _hand;

	public SpellCastAction(MagicStaff focus, EquipmentSlot hand = EquipmentSlot.WeaponHand)
	{
		_focus = focus;
		_hand = hand;
	}

	public MagicStaff Focus => _focus;
	public EquipmentSlot Hand => _hand;
	private SpellDefinition Spell => _focus?.BoundSpell;
	public float Delay => 0;
	public float PerformDuration => _focus?.SecondaryPerformDuration ?? 0;
	/// <summary>Casting has no separate cooldown.</summary>
	public float CooldownDuration => 0;
	public string CooldownKey => "spell.cast";
	/// <summary>Mana per cast at the focus's level, or 0 when the focus cannot cast its spell.</summary>
	public float ManaCost => _focus?.CanBind(Spell) == true ? Spell.ManaCost(_focus.SpellLevel) : 0;

	/// <summary>What a cast costs <paramref name="stats"/>' hero: less from a focus whose Backlash bargain it can pay (<see cref="ManaScale"/>).</summary>
	public float ManaCostFor(PlayerStats stats) => Quote(stats).Mana;

	/// <summary>Use the incoming crystal for a socket preview and the bound focus for a real cast.</summary>
	public static float ManaScale(PlayerStats stats, ICursable source)
	{
		if (stats != null && source is { CurseStatusKnown: true, IsBargain: true, Curse: { Family: CurseFamily.Backlash } curse }
			&& stats.Health - 1 >= stats.MaxHealth * curse.Drawback)
			return 1 - curse.Benefit;
		return 1;
	}

	private (float Mana, CurseCost Health) Quote(PlayerStats stats)
	{
		if (stats == null || ManaCost <= 0) return (ManaCost, default);
		return (ManaCost * ManaScale(stats, _focus), CurseCost.Quote(_focus, CurseFamily.Backlash, stats.MaxHealth));
	}

	/// <summary>
	/// Validates its assigned hand, spell instance and mana, then captures the cast using the shared spell runtime.
	/// Mutates nothing; a mana shortfall is announced to the HUD's cue.
	/// </summary>
	public bool TryPrepare(Player player, out PreparedAttack attack)
	{
		attack = null;
		if (_focus == null || !_focus.CanBind(Spell)) return false;

		EquipableItem equipped = _hand == EquipmentSlot.WeaponHand
			? player.Inventory?.EquippedWeapon
			: player.Inventory?.EquippedOffhandWeapon;
		if (!ReferenceEquals(equipped, _focus)) return false;

		if (player.SpellCaster?.TryGetSpell(_focus, out var combatSpell) != true
			|| combatSpell.LevelCount < _focus.SpellLevel) return false;
		if (player.ManaComponent?.CheckCost(ManaCostFor(player.Stats)) != true || !player.AttackController.CanHandoffSpell(_focus)) return false;

		if (!player.AttackController.TryPrepareAttack(Spell.Cast, _focus.AttackStyle, 0, out attack)) return false;
		var power = new SpellPower(_focus.SpellLevel, player.Stats.ResolveDirectAttack(_focus).Scaled(_focus.CrystalPowerScale),
			EffectScale: _focus.CrystalPowerScale);
		var context = new SpellCastContext(player, null, SpellTargetIntent.Hostile, power);
		if (!player.SpellCaster.TryPrepare(Spell, _focus, in context, out var release))
		{
			attack = null;
			return false;
		}
		// The prepared definition is isolated, and this focus may be in either hand.
		attack.Definition.ReleaseCue ??= _focus.SecondaryReleaseCue;
		attack = attack with { Spell = release };
		return true;
	}

	/// <summary>Starts the captured cast and spends mana only after the attack controller accepts it.</summary>
	public bool StartPrepared(Player player, PreparedAttack attack, ActorActionLease lease = default)
	{
		if (attack?.Spell == null || player.SpellCaster?.TryGetSpell(_focus, out var combatSpell) != true
			|| !ReferenceEquals(combatSpell, attack.Spell.Spell)) return false;
		var quote = Quote(player.Stats);
		if (!player.ManaComponent.CheckCost(quote.Mana) || !player.AttackController.StartPreparedSpellCast(attack, _focus, lease)) return false;
		// Preparation checked the cost and nothing else spends mana, so this cannot fail.
		player.ManaComponent.TrySpend(quote.Mana);
		if (!player.ManaComponent.Unlimited) quote.Health.Pay(player, player.AttackController.CurrentExecutionId);
		return true;
	}

	/// <summary>Spell casts run through <see cref="StartPrepared"/>; the action slot never performs them directly.</summary>
	public void PerformAction(Player player) { }
}