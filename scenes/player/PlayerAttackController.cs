using Godot;
using System.Linq;

/// <summary>
/// Controls player combat attacks by coordinating equipped weapons with the animation-synchronized AttackController.
/// </summary>
public partial class PlayerAttackController : AttackController
{
	[Export] public Player Player { get; set; }
	/// <summary>The bare hands' heavy attack contact (a <see cref="MartialTechniqueAction"/> without a weapon); weapons bring their own.</summary>
	[Export] public MeleeAttackProfile SpecialMeleeContact { get; set; }
	/// <summary>The bare hands' heavy attack: the one-handed weapons' leap and slam.</summary>
	public const string UnarmedTechniqueStyle = "unarmed.special";
	[ExportGroup("Combat feedback")]
	[Export] public CombatFeedbackProfile PrimaryFeedbackProfile { get; set; }
	[Export] public CombatFeedbackProfile SecondaryFeedbackProfile { get; set; }

	/// <summary>
	/// Impact of weapon attacks without a custom definition. Custom definitions author their own. A weapon's primary hit
	/// takes the weapon's <see cref="Weapon.PoiseDamage"/> and <see cref="Weapon.Knockback"/>.
	/// </summary>
	[ExportGroup("Default impact")]
	[Export] public float UnarmedPoiseDamage { get; set; } = AttackDefinition.DefaultPoiseDamage;
	[Export] public float PrimaryHitStop { get; set; } = 0.05f;
	/// <summary>The secondary's poise damage as a multiple of the primary's.</summary>
	[Export] public float SecondaryPoiseScale { get; set; } = 2.5f;
	[Export] public float SecondaryHitStop { get; set; } = 0.08f;
	/// <summary>Metres the default melee secondary (the heavy attack) pushes everything it hits, flinching or not,
	/// clearing room around the hero (a <see cref="PushEffect"/> entry on the heavy attack); ranged secondaries never push.</summary>
	[Export(PropertyHint.Range, "0,10,0.1,suffix:m")] public float SecondaryPush { get; set; } = 2.5f;
	/// <summary>Normalized hyper-armor window of the default secondary technique, so a heavy swing can trade through light hits.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float SecondaryHyperArmorStart { get; set; } = 0.1f;
	[Export(PropertyHint.Range, "0,1,0.01")] public float SecondaryHyperArmorEnd { get; set; } = 0.75f;
	/// <summary>The default melee secondary breaks a monster's unparried guard.</summary>
	[Export] public bool SecondaryBreaksGuard { get; set; } = true;

	/// <summary>
	/// The shove of an empty off hand (<see cref="ShoveAction"/> on L): a quick, weak blow over a wide arc that throws every
	/// monster it touches <see cref="ShovePush"/> metres back, so a caster or shooter regains its distance and anyone else
	/// clears room. Its motion comes from the main hand (<see cref="Weapon.ShoveStyle"/>, a kick when it is empty too);
	/// the balance model's SHOVE prices these values.
	/// </summary>
	[ExportGroup("Shove")]
	[Export] public MeleeAttackProfile ShoveContact { get; set; }
	[Export(PropertyHint.Range, "0,10,0.1,suffix:m")] public float ShovePush { get; set; } = 3f;
	/// <summary>Its hit as a share of the weapon's, landing as physical damage.</summary>
	[Export(PropertyHint.Range, "0,2,0.05")] public float ShoveDamageScale { get; set; } = 0.5f;
	[Export(PropertyHint.Range, "0.1,2,0.01,suffix:s")] public float ShoveDuration { get; set; } = 0.6f;
	[Export(PropertyHint.Range, "0,10,0.1,suffix:s")] public float ShoveCooldown { get; set; } = 4f;

	/// <summary>
	/// Seconds until the hero may shove again, kick, sweep, jab and bash alike. A shove spends it as it starts, for its own
	/// length plus <see cref="ShoveCooldown"/>, and it belongs to the hero rather than to the action slot, so neither cutting
	/// a shove short nor changing hands or weapons refunds it. Counts game time and stops while paused.
	/// </summary>
	public double ShoveRechargeRemaining { get; private set; }
	/// <summary>The full length of the last recharge spent, for the HUD's sweep.</summary>
	public double ShoveRechargeTotal { get; private set; }

	/// <summary>Spends the shove's recharge as a shove of <paramref name="duration"/> seconds starts.</summary>
	public void SpendShove(double duration)
	{
		ShoveRechargeTotal = ShoveRechargeRemaining = duration + ShoveCooldown;
		SetProcess(ShoveRechargeRemaining > 0);
	}

	/// <summary>Restores a saved recharge; the off-hand slot shows it once it resumes (<see cref="ActionSlot.ResumeRecharge"/>).</summary>
	public void RestoreShoveRecharge(double remaining, double total)
	{
		ShoveRechargeRemaining = System.Math.Max(0, remaining);
		ShoveRechargeTotal = System.Math.Max(ShoveRechargeRemaining, total);
		SetProcess(ShoveRechargeRemaining > 0);
	}

	public override void _Process(double delta)
	{
		ShoveRechargeRemaining = System.Math.Max(0, ShoveRechargeRemaining - delta);
		if (ShoveRechargeRemaining <= 0) SetProcess(false);
	}

	/// <summary>
	/// Target locked in at the start of the current attack for aim-assist facing, so the player turns
	/// to face the enemy they are swinging at instead of needing to line up manually. Null when no
	/// target was in range/cone; the input controller then falls back to the movement facing.
	/// </summary>
	private Node3D _aimAssistTarget;
	private Weapon _activeWeapon;
	public Weapon ActiveWeapon => _activeWeapon;
	private Weapon _activeOffhandWeapon;

	/// <summary>Index of the last started step of the current primary combo; -1 when no combo is in progress.</summary>
	public int ComboStep { get; private set; } = -1;
	private AttackCombo _combo;
	private Weapon _comboWeapon;
	// Seconds left in which the next step chains; the window opens when the current step's recovery starts.
	private double _chainRemaining;
	private bool _chainOpened;

	/// <summary>True while a primary press may cancel the current step's recovery into the next combo step.</summary>
	public bool CanChainPrimary => IsAttacking && Phase == ActorActionPhase.Recovery && HasNextComboStep;
	private bool HasNextComboStep => ComboStep >= 0 && _chainRemaining > 0 && ComboStep + 1 < _combo.Steps.Count;

	/// <summary>True when idle or when an active spell cast has released into recovery and a different wand is casting.</summary>
	public bool CanHandoffSpell(Weapon incomingFocus) =>
		!IsAttacking || (Phase == ActorActionPhase.Recovery && !ReferenceEquals(incomingFocus, _activeWeapon));

	public override void _Ready()
	{
		base._Ready();
		SetProcess(ShoveRechargeRemaining > 0);
		Player ??= GetParent<Player>();
		AttackFinished += OnAttackFinished;
		// Any other action (dodge, guard, technique, item, stagger) ends the combo.
		if (ActionGate != null) ActionGate.ActionAcquired += (kind, _) => { if ((ActorActionKind)kind != ActorActionKind.PrimaryAttack) ResetCombo(); };
	}

	/// <summary>
	/// Direction the player should face this frame for attack aim-assist, or <see cref="Vector3.Zero"/>
	/// when there is no locked target. Consumed by <see cref="PlayerInputController"/> while an action
	/// is playing.
	/// </summary>
	public Vector3 GetAimAssistFacing()
	{
		if (HasCommittedFacing && IsAttacking) return CommittedFacing;
		if (!IsAttacking || !AttackController.IsLivingTarget(_aimAssistTarget))
		{
			return Vector3.Zero;
		}

		Vector3 direction = _aimAssistTarget.GlobalPosition - Player.GlobalPosition;
		direction.Y = 0;
		return direction.LengthSquared() > 0.0001f ? direction.Normalized() : Vector3.Zero;
	}

	public void PerformMeleeAttack()
	{
		PerformWeaponAttack(isSpecial: false);
	}

	public void PerformSpecialAttack()
	{
		PerformWeaponAttack(isSpecial: true);
	}

	public void PerformRangedAttack()
	{
		PerformWeaponAttack(isSpecial: false);
	}

	private void PerformWeaponAttack(bool isSpecial)
	{
		Weapon weapon = Player.Inventory.EquippedWeapon;
		if (TryPrepareWeaponAttack(weapon, out var attack, isSpecial))
		{
			StartPreparedWeaponAttack(attack, weapon, isSpecial);
		}
	}

	/// <summary>The weapon's own primary or secondary definition, or the default this controller builds for it.</summary>
	public AttackDefinition WeaponDefinition(Weapon weapon, bool isSpecial) =>
		(!isSpecial ? weapon?.PrimaryAttackDefinition : weapon?.SecondaryCustomAttackDefinition) ?? CreateDefaultDefinition(weapon, isSpecial);

	/// <summary>
	/// Prepare without mutating resources or starting action cooldowns. A weapon with a primary combo prepares
	/// its next step: the following one while the chain window is open, otherwise the opener. A <paramref name="definition"/>
	/// replaces the weapon's own, as a crossbow bolt reshapes its shot.
	/// </summary>
	public bool TryPrepareWeaponAttack(Weapon weapon, out PreparedAttack attack, bool isSpecial = false, double duration = 0,
		AttackDefinition definition = null)
	{
		int comboStep = isSpecial ? -1 : NextComboStep(weapon);
		var step = comboStep >= 0 ? weapon.PrimaryCombo.Steps[comboStep] : null;
		definition ??= WeaponDefinition(weapon, isSpecial);
		var style = isSpecial ? (weapon?.GetEffectiveSecondaryStyle() ?? UnarmedTechniqueStyle) : (weapon?.AttackStyle ?? "unarmed.punch");
		if (!string.IsNullOrEmpty(step?.AttackStyle))
		{
			// A definition's own style wins over the weapon's, so the step's motion goes on a copy.
			definition = (AttackDefinition)definition.Duplicate();
			definition.AttackStyle = step.AttackStyle;
		}
		Weapon offhand = Player?.Inventory?.EquippedOffhandWeapon;
		if (PlayerStats.IsEligibleMeleePair(weapon, offhand))
		{
			StringName baseStyle = !string.IsNullOrEmpty(definition?.AttackStyle) ? definition.AttackStyle : style;
			if (AnimationComponent?.Profile == null
				|| !AnimationComponent.Profile.TryGetBinding(baseStyle, out var binding)
				|| string.IsNullOrEmpty(binding.DualWieldStyle)
				|| !AnimationComponent.Profile.TryGetBinding(binding.DualWieldStyle, out _))
			{
				attack = null;
				return false;
			}
			style = binding.DualWieldStyle;
			if (!string.IsNullOrEmpty(definition?.AttackStyle))
			{
				if (!ReferenceEquals(definition, weapon?.PrimaryAttackDefinition) && !ReferenceEquals(definition, weapon?.SecondaryCustomAttackDefinition))
				{
					definition.AttackStyle = style;
				}
				else
				{
					definition = (AttackDefinition)definition.Duplicate();
					definition.AttackStyle = style;
				}
			}
		}
		if (duration <= 0)
		{
			duration = isSpecial ? (weapon?.SecondaryPerformDuration ?? 0.9) : (weapon?.PerformDuration ?? 0.5);
		}
		duration *= step?.DurationScale ?? 1;
		// A weapon the hero cannot handle swings slower; the clip and its contact window stretch with the duration.
		duration /= Player?.Stats?.AttackRate(weapon) ?? 1;
		var contact = ResolveMeleeContact(weapon, isSpecial);
		if (!TryPrepareAttack(definition, style, duration, out attack, contact)) return false;
		if (weapon?.HitEffects is { Length: > 0 } weaponEffects)
		{
			if (!Effect.AreValid(weaponEffects)) return false;
			attack = attack with { Effects = [.. attack.Effects ?? [], .. weaponEffects] };
		}
		if (attack.Feedback == null)
		{
			var profile = isSpecial ? SecondaryFeedbackProfile : PrimaryFeedbackProfile;
			if (profile != null) attack = attack with { Feedback = profile.Capture() };
		}
		if (step == null) return true;
		attack.Definition.PoiseDamage *= step.PoiseDamageScale;
		attack.Definition.HitStopDuration *= step.HitStopScale;
		attack = attack with { ComboStep = comboStep, DamageScale = step.DamageScale };
		return true;
	}

	/// <summary>Resolves the melee contact profile for a primary or special weapon attack.</summary>
	public MeleeAttackProfile ResolveMeleeContact(Weapon weapon, bool isSpecial) =>
		isSpecial ? (weapon?.GetEffectiveSecondaryMeleeContact(SpecialMeleeContact) ?? SpecialMeleeContact) : weapon?.MeleeContact;

	/// <summary>Start the accepted snapshot with current actor stats and local aim assistance.</summary>
	public bool StartPreparedWeaponAttack(PreparedAttack attack, Weapon weapon = null, bool isSpecial = false, ActorActionLease lease = default)
	{
		if (Player.IsDead || Player.IsHit || IsAttacking) return false;
		Weapon offhand = Player?.Inventory?.EquippedOffhandWeapon;
		_activeWeapon = weapon;
		_activeOffhandWeapon = PlayerStats.IsEligibleMeleePair(weapon, offhand) ? offhand : null;
		_aimAssistTarget = FindMeleeAimAssistTarget();
		float multiplier = (isSpecial ? (weapon?.SecondaryDamageMultiplier ?? 2.5f) : 1.0f) * (attack?.DamageScale ?? 1);
		if (!StartAttack(attack, Player.Stats.ResolveAttack(weapon, _activeOffhandWeapon).Scaled(multiplier), 24, lease)) return false;
		ResetCombo();
		if (attack.ComboStep >= 0)
		{
			ComboStep = attack.ComboStep;
			_combo = weapon.PrimaryCombo;
			_comboWeapon = weapon;
			if (CombatTrace.Enabled) CombatTrace.Write(this, "attack.combo_step", ("execution", CurrentExecutionId.Sequence), ("step", ComboStep));
		}
		return true;
	}

	/// <summary>
	/// Prepares the shove beside the main hand's <paramref name="weapon"/> (null when it is empty): <see cref="ShoveContact"/>
	/// in the given <paramref name="style"/> (<see cref="ShoveAction.Style"/>), pushing <see cref="ShovePush"/> metres,
	/// slower from a weapon the hero cannot handle. Mutates nothing.
	/// </summary>
	public bool TryPrepareShove(Weapon weapon, StringName style, out PreparedAttack attack)
	{
		attack = null;
		if (ShoveContact == null || ShoveRechargeRemaining > 0) return false;
		var definition = new AttackDefinition
		{
			AttackStyle = style,
			PoiseDamage = UnarmedPoiseDamage,
			HitStopDuration = PrimaryHitStop,
			Effects = ShovePush != 0 ? [new PushEffect { Metres = ShovePush }] : [],
		};
		double duration = ShoveDuration / (Player?.Stats?.AttackRate(weapon) ?? 1);
		if (!TryPrepareAttack(definition, definition.AttackStyle, duration, out attack, ShoveContact)) return false;
		// Started as a plain weapon attack (StartPreparedWeaponAttack), dealing this share of the main hand's hit.
		attack = attack with { DamageScale = ShoveDamageScale };
		if (SecondaryFeedbackProfile != null) attack = attack with { Feedback = SecondaryFeedbackProfile.Capture() };
		return true;
	}

	/// <summary>
	/// Start an accepted spell cast. Its focus must stay in the weapon hand until the spell releases, so swapping weapons
	/// during the wind-up cancels the cast.
	/// </summary>
	public bool StartPreparedSpellCast(PreparedAttack attack, Weapon focus, ActorActionLease lease = default)
	{
		if (Player.IsDead || Player.IsHit || attack?.Spell == null) return false;
		if (IsAttacking)
		{
			if (!CanHandoffSpell(focus)) return false;
			CancelAttack();
		}
		_activeWeapon = focus;
		_activeOffhandWeapon = null;
		_aimAssistTarget = null;
		if (!StartAttack(attack, attack.Spell.Context.Power.Hit, 24, lease)) return false;
		ResetCombo();
		return true;
	}

	public override void _PhysicsProcess(double delta)
	{
		if (IsAttacking)
		{
			var offhand = Player.Inventory?.EquippedOffhandWeapon;
			bool mainEquipped = _activeWeapon == null
				|| ReferenceEquals(Player.Inventory?.EquippedWeapon, _activeWeapon)
				|| ReferenceEquals(offhand, _activeWeapon);
			if (!mainEquipped)
			{
				CancelAttack();
			}
			else if (_activeOffhandWeapon != null && !ReferenceEquals(offhand, _activeOffhandWeapon))
			{
				CancelAttack();
			}
		}
		if (IsAttacking) base._PhysicsProcess(delta);
		UpdateChainWindow(delta);
		// The chain window outlives the attack, so keep ticking until it closes.
		SetPhysicsProcess(IsAttacking || _chainRemaining > 0);
	}

	/// <summary>The opener unless the window is open on the same weapon and combo with a step left to chain.</summary>
	private int NextComboStep(Weapon weapon)
	{
		var combo = weapon?.PrimaryCombo;
		if (combo?.IsValid != true || weapon is RangedWeapon) return -1;
		return ReferenceEquals(combo, _combo) && ReferenceEquals(weapon, _comboWeapon) && HasNextComboStep ? ComboStep + 1 : 0;
	}

	private void UpdateChainWindow(double delta)
	{
		if (ComboStep < 0) return;
		if (!_chainOpened)
		{
			if (IsAttacking && Phase == ActorActionPhase.Recovery) OpenChainWindow();
			return;
		}
		_chainRemaining -= delta;
		if (_chainRemaining <= 0) ResetCombo();
	}

	private void OnAttackFinished(AttackIdentity execution, bool interrupted)
	{
		_activeWeapon = null;
		_activeOffhandWeapon = null;
		if (ComboStep < 0) return;
		// A chain also interrupts the previous step; the new step was already prepared and restarts tracking.
		if (interrupted || ComboStep + 1 >= _combo.Steps.Count) { ResetCombo(); return; }
		// A step whose recovery passed within one frame opens its window as it ends.
		if (!_chainOpened) OpenChainWindow();
	}

	private void OpenChainWindow()
	{
		_chainOpened = true;
		_chainRemaining = _combo.ChainWindow;
	}

	private void ResetCombo()
	{
		ComboStep = -1;
		_combo = null;
		_comboWeapon = null;
		_chainRemaining = 0;
		_chainOpened = false;
	}

	private AttackDefinition CreateDefaultDefinition(Weapon weapon, bool isSpecial)
	{
		float poise = weapon?.PoiseDamage ?? UnarmedPoiseDamage;
		var def = new AttackDefinition
		{
			PoiseDamage = isSpecial ? poise * SecondaryPoiseScale : poise,
			Knockback = isSpecial ? 0 : weapon?.Knockback ?? 0,
			HitStopDuration = isSpecial ? SecondaryHitStop : PrimaryHitStop,
			HyperArmorStart = isSpecial ? SecondaryHyperArmorStart : 0,
			HyperArmorEnd = isSpecial ? SecondaryHyperArmorEnd : 0
		};
		if (weapon != null)
		{
			def.AttackStyle = isSpecial ? weapon.GetEffectiveSecondaryStyle() : weapon.AttackStyle;
			float duration = (isSpecial ? weapon.SecondaryPerformDuration : weapon.PerformDuration) / (Player?.Stats?.AttackRate(weapon) ?? 1);
			def.HitWindowStart = (isSpecial ? 0.25f : 0.3f) * duration;
			def.HitWindowEnd = (isSpecial ? 0.75f : 0.7f) * duration;
			def.Range = weapon is RangedWeapon ranged ? ranged.Range : 20.0f;
			def.IsRanged = weapon is RangedWeapon;
			if (def.IsRanged) def.DefenseTraits = AttackDefenseTraits.Dodgeable | AttackDefenseTraits.Guardable;

			if (weapon is RangedWeapon rangedWeapon)
			{
				def.ProjectileSpeed = rangedWeapon.ProjectileSpeed * (isSpecial ? 1.25f : 1.0f);
				def.AimingAngle = rangedWeapon.AimingAngle;
			}
		}
		else
		{
			def.AttackStyle = isSpecial ? UnarmedTechniqueStyle : "unarmed.punch";
			def.HitWindowStart = 0.2f;
			def.HitWindowEnd = 0.6f;
		}
		// Every melee heavy attack, the bare hands' included, breaks guards and clears room.
		if (isSpecial && !def.IsRanged && SecondaryBreaksGuard) def.DefenseTraits |= AttackDefenseTraits.BreaksGuard;
		if (isSpecial && !def.IsRanged && SecondaryPush != 0) def.Effects = [new PushEffect { Metres = SecondaryPush }];

		return def;
	}
}