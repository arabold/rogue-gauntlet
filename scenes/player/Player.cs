using Godot;

/// <summary>
/// The main player character.
/// </summary>
public partial class Player : CharacterBody3D, IDamageable, ICombatDamageable, IStaggerable, IAttackSlotHost, IStatusActor, IShieldOwner, IBuffTarget, IFloorContact, IManaOwner
{
	HealthComponent IBuffTarget.Health => HealthComponent;
	ManaComponent IManaOwner.Mana => ManaComponent;
	BuffController IBuffTarget.Buffs => BuffController;
	HurtBoxComponent IBuffTarget.HurtBox => HurtBoxComponent;
	IStatModifierTarget IBuffTarget.Modifiers => Stats;
	HurtBoxComponent IShieldOwner.ShieldHurtBox => HurtBoxComponent;
	/// <summary>The hero going down.</summary>
	[Export] public SoundCueProfile DeathCue { get; set; }
	[Export] public WorldEffectHost WorldEffects { get; set; }
	[Export] public ItemUseWorldEffectDriver ItemUseEffects { get; set; }
	[Export] public CurseComponent Curses { get; set; }
	[Export] public PlayerLight Lighting { get; set; }
	[Export] public InvisibilityComponent Invisibility { get; set; }
	[Export] public FrozenStatusComponent FrozenStatus { get; set; }
	[Export] public SlowStatusComponent SlowStatus { get; set; }
	[Export] public StatusAppearanceComponent BurningStatus { get; set; }
	[Export] public StatusAppearanceComponent IronSkinStatus { get; set; }
	[Export] public StatusAppearanceComponent StoneSkinStatus { get; set; }
	/// <summary>Initial persistent conditions; each requires a wired actor component to produce behavior or visuals.</summary>
	private bool _initialInvisible, _initialFrozen, _initialIronSkin, _initialStoneSkin, _initialSlowed, _initialBurning;
	/// <summary>Inspector-authored initial state; at runtime the value reports all active sources.</summary>
	[Export] public bool Invisible { get => IsNodeReady() ? Invisibility?.IsInvisible == true : _initialInvisible; set { _initialInvisible = value; if (IsNodeReady()) Invisibility?.SetInvisible(value); } }
	[Export] public bool Frozen { get => IsNodeReady() ? FrozenStatus?.IsFrozen == true : _initialFrozen; set { _initialFrozen = value; if (IsNodeReady()) FrozenStatus?.SetFrozen(value); } }
	[Export] public bool Slowed { get => IsNodeReady() ? SlowStatus?.IsSlowed == true : _initialSlowed; set { _initialSlowed = value; if (IsNodeReady()) SlowStatus?.SetSlowed(value); } }
	[Export] public bool Burning { get => IsNodeReady() ? BurningStatus?.IsActive == true : _initialBurning; set { _initialBurning = value; if (IsNodeReady()) BurningStatus?.SetActive(value); } }
	[Export] public bool IronSkin { get => IsNodeReady() ? IronSkinStatus?.IsActive == true : _initialIronSkin; set { _initialIronSkin = value; if (IsNodeReady()) IronSkinStatus?.SetActive(value); } }
	[Export] public bool StoneSkin { get => IsNodeReady() ? StoneSkinStatus?.IsActive == true : _initialStoneSkin; set { _initialStoneSkin = value; if (IsNodeReady()) StoneSkinStatus?.SetActive(value); } }

	[Export] public PlayerStats Stats { get; protected set; }
	[Export] public Inventory Inventory { get; protected set; }
	[Export] public PackedScene LootableItemScene { get; protected set; }

	// The following states are used for animation
	public bool IsDead => HealthComponent != null && HealthComponent.CurrentHealth <= 0;
	public bool IsHit => MovementComponent?.IsPushed == true || ActionGate?.IsStaggered == true;
	/// <summary>Drives the tree's Hit state: a knockback outside a stagger, since a stagger poses its own reaction.</summary>
	public bool IsKnockedBack => MovementComponent?.IsKnockedBack == true;
	public bool IsMoving => MovementComponent != null && MovementComponent.IsMoving;
	public bool IsFalling => MovementComponent != null && MovementComponent.IsFalling;
	public bool IsPerformingAction => (ActionGate != null && ActionGate.IsBusy) || (ActionManager != null && ActionManager.IsBusy) || (AttackController != null && AttackController.IsAttacking);
	[Export] public ActorCapabilities Capabilities { get; set; }
	/// <summary>The player as an interaction actor: who acts, what they may do and what they carry.</summary>
	public ActorInteractionContext InteractionContext => new(this, Capabilities, Inventory);
	[Export] public ActorActionGateComponent ActionGate { get; protected set; }
	[Export] public PlayerQuickItemController QuickItemController { get; protected set; }
	[Export] public ActorInteractionComponent InteractionComponent { get; protected set; }
	/// <summary>Optional: without it the player cannot dodge.</summary>
	[Export] public DodgeComponent DodgeComponent { get; protected set; }
	/// <summary>The class's own move on L; without it L does nothing.</summary>
	[Export] public ClassActionComponent ClassAction { get; protected set; }
	/// <summary>Turn-taking for monsters attacking the player; unassigned lets every monster strike at once.</summary>
	[Export] public AttackSlotsComponent AttackSlots { get; protected set; }
	public bool TryStagger(float duration)
	{
		return ActionGate?.TryStagger(duration) ?? false;
	}
	/// <summary>A dodge carries the hero over the floor: what it passes over counts only where it ends.</summary>
	public bool TouchesFloor => DodgeComponent?.IsDodging != true;
	/// <summary>The non-combat action the animation tree plays: a quick-slot item, otherwise a channeled interaction's.</summary>
	public string CurrentActionId => ActionManager?.CurrentAnimationId ?? InteractionComponent?.CurrentAnimationId;

	[Export] public HealthComponent HealthComponent { get; protected set; }
	[Export] public ManaComponent ManaComponent { get; protected set; }
	[Export] public SpellCaster SpellCaster { get; protected set; }
	[Export] public HurtBoxComponent HurtBoxComponent { get; protected set; }
	[Export] public MovementComponent MovementComponent { get; protected set; }
	[Export] public InputComponent InputComponent { get; protected set; }
	[Export] public ActionManager ActionManager { get; protected set; }
	[Export] public BuffController BuffController { get; protected set; }
	[Export] public PlayerInteractionController InteractionController { get; protected set; }
	[Export] public PlayerStatsController StatsController { get; protected set; }
	[Export] public PlayerInventoryController InventoryController { get; protected set; }
	[Export] public PlayerInputController InputController { get; protected set; }
	[Export] public PlayerPointerController PointerController { get; protected set; }
	[Export] public PointerFeedbackComponent PointerFeedback { get; protected set; }
	[Export] public PlayerAttackController AttackController { get; protected set; }

	[Export] public InteractionArea InteractionArea { get; protected set; }

	[Export] private Node3D Pivot { get; set; }
	/// <summary>The current character model under <see cref="Pivot"/>; a class swaps it on spawn.</summary>
	[Export] private Node3D CharacterModelNode { get; set; }
	/// <summary>
	/// The class whose model and move the player has without a run's class (running <c>main.tscn</c> or a harness directly),
	/// keeping the scene's authored stats and gear; unassigned, the authored model stays.
	/// </summary>
	[Export] public CharacterClass DefaultClass { get; set; }
	/// <summary>The hero's class: the run's unless set before the hero enters the tree; null for the scene's authored hero.</summary>
	public CharacterClass Class { get; set; }
	[Export] private AnimationTree AnimationTree { get; set; }
	[Export] private BoneAttachmentManager AttachmentManager { get; set; }
	private AnimationNodeStateMachinePlayback _animationStateMachine;
	private bool _hasRuntimeState;
	private Level _level;

	public override void _EnterTree()
	{
		base._EnterTree();
		_level = this.GetAncestorOrNull<Level>();
		if (_hasRuntimeState)
		{
			return;
		}

		// Runtime mutations should not write back into authored scene/resource defaults.
		Stats = Stats.CreateRuntimeCopy();

		// When a run has a character class, it replaces the authored appearance, stats,
		// and starting gear. Without one (e.g. running main.tscn directly) the player
		// keeps the scene's authored stats and gear and wears the default class's model.
		Class ??= GameSession.Instance?.ActiveCharacterClass;
		if (Class != null)
		{
			Class.ApplyToStats(Stats);
			Inventory = Class.CreateStartingInventory(Inventory.Pack);
		}
		else
		{
			Inventory = Inventory.CreateRuntimeCopy();
		}
		if ((Class ?? DefaultClass) is { } appearance)
		{
			ApplyCharacterModel(appearance);
			if (ClassAction != null) ClassAction.Action = appearance.Action;
		}

		// The controllers act on this runtime copy, never on the authored inventory, so it is injected rather than wired.
		InventoryController.Inventory = Inventory;
		AttachmentManager.Inventory = Inventory;
		AttachmentManager.Effects = WorldEffects;
		if (ItemUseEffects != null)
		{ ItemUseEffects.Inventory = Inventory; ItemUseEffects.Identification = _level?.Run?.Identification; }
		QuickItemController.Inventory = Inventory;
		_hasRuntimeState = true;
	}

	/// <summary>
	/// Swaps the authored character visual for the active class's model. Runs in
	/// _EnterTree — before any child's _Ready — so the AnimationTree (rooted at
	/// "../Pivot/Character" with its AnimationPlayer) and the BoneAttachmentManager
	/// resolve against the new model without any retargeting; all class models share
	/// the same rig and animation names.
	/// </summary>
	private void ApplyCharacterModel(CharacterClass characterClass)
	{
		Node3D oldCharacter = CharacterModelNode;
		Node3D newCharacter = CharacterModel.Instantiate(characterClass);
		// The AnimationTree's root path names the model, so the replacement keeps its name.
		newCharacter.Name = oldCharacter.Name;
		newCharacter.Transform = oldCharacter.Transform;
		int childIndex = oldCharacter.GetIndex();
		Pivot.RemoveChild(oldCharacter);
		oldCharacter.QueueFree();
		Pivot.AddChild(newCharacter);
		Pivot.MoveChild(newCharacter, childIndex);
		CharacterModelNode = newCharacter;

		AttachmentManager.AttachmentNodes = CharacterModel.ResolveAttachments(newCharacter, characterClass);
	}

	public override void _Ready()
	{
		base._Ready();
		if (_initialInvisible) Invisibility?.SetInvisible(true, true);
		if (_initialFrozen) FrozenStatus?.SetFrozen(true);
		if (_initialSlowed) SlowStatus?.SetSlowed(true);
		if (_initialBurning) BurningStatus?.SetActive(true);
		if (_initialIronSkin) IronSkinStatus?.SetActive(true);
		if (_initialStoneSkin) StoneSkinStatus?.SetActive(true);

		_animationStateMachine = (AnimationNodeStateMachinePlayback)AnimationTree.Get("parameters/playback");
		_animationStateMachine.Start("Idle");

		// A player outside a level (previews, harnesses) plays the default run until its harness seeds it.
		ConfigureCombatRandom(_level?.Run?.RunSeed ?? RunState.DefaultSeed);
		HealthComponent.Died += () =>
		{
			ActionGate.Disable();
			if (DeathCue != null) SignalBus.EmitWorldSoundEmitted(DeathCue, this, GlobalPosition);
			// The session ends the run and the death screen reports it.
			SignalBus.EmitPlayerDeath(this);
		};
		HurtBoxComponent?.RegisterDefenseEvaluator(DodgeComponent);

		// A blow interrupts eating, drinking and channeled interactions. A tick of poison or burning sets off no hit
		// reaction, so it does not: food poisoning would otherwise cancel every bite that overlaps a tick. Nor does a blow
		// while Steadfast (rage), which only shows on the hero.
		if (HurtBoxComponent != null)
		{
			HurtBoxComponent.HitReacted += _ =>
			{
				if (ActionGate is { IsSteadfast: false, CurrentKind: ActorActionKind.ItemUse or ActorActionKind.WorldInteraction })
					ActionGate.CancelCurrent(ActionInterruptReason.Damage);
			};
		}

		InventoryController.AutoEquipItems();

		// Configure Player's HurtBox to only take damage from Enemies, Bosses, Traps, and environmental hazards
		if (HurtBoxComponent != null)
		{
			HurtBoxComponent.DamageFilter = DamageSourceFlags.Enemy | DamageSourceFlags.Boss | DamageSourceFlags.Environment | DamageSourceFlags.Trap;
		}
	}

	/// <summary>Seeds the hero's independent combat streams from a run seed, so a run or a harness replays the same way.</summary>
	public void ConfigureCombatRandom(ulong runSeed)
	{
		AttackController.ConfigureRandom(GenerationRandom.DeriveSeed(runSeed, "combat.attack", "player"));
		SpellCaster.ConfigureRandom(GenerationRandom.DeriveSeed(runSeed, "combat.spell", "player"));
		BuffController.ConfigureRandom(GenerationRandom.DeriveSeed(runSeed, "combat.effects", "player"));
		Curses?.ConfigureRandom(GenerationRandom.DeriveSeed(runSeed, "combat.curse", "player"));
	}

	/// <summary>
	/// Public function that can be called when the player should pick
	/// up a new item, i.e. by the `LootableItem` when the trigger is activated.
	/// </summary>
	public bool PickupItem(Item item, int quantity = 1)
	{
		return InventoryController.PickupItem(item, quantity);
	}

	/// <summary>Preserve contact identity and defense eligibility when physics hits the body or one of its child colliders.</summary>
	public DamageResolution ResolveDamage(in DamageContext contact) => HurtBoxComponent.ResolveDamage(in contact);

	/// <summary>Forward untyped damage, such as a trap contact, through armor and health resolution.</summary>
	public void TakeDamage(float amount, Vector3 attackDirection, Node attacker = null, DamageSourceFlags attackerFaction = DamageSourceFlags.None)
	{
		// Forward the damage to the HurtBoxComponent which handles
		// the actual damage calculation
		HurtBoxComponent.TakeDamage(amount, attackDirection, attacker, attackerFaction);
	}

	/// <summary>
	/// Public function that can be called when the player should take damage
	/// without a specific attack direction. This is useful for poison or other
	/// damage-over-time effects.
	///
	/// Armor is not taken into account here.
	/// </summary>
	/// <param name="amount"></param>
	public void TakeDamage(float amount)
	{
		HealthComponent.TakeDamage(amount);
	}

	public void Heal(int amount)
	{
		HealthComponent.Heal(amount);
	}

	public void MeleeAttack()
	{
		AttackController.PerformMeleeAttack();
	}

	public void RangedAttack()
	{
		AttackController.PerformRangedAttack();
	}

	public void SpecialAttack()
	{
		AttackController.PerformSpecialAttack();
	}

}