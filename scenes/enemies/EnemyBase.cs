using Godot;

/// <summary>
/// Represents an enemy character in the game.
/// </summary>
public partial class EnemyBase : CharacterBody3D, IDamageable, ICombatDamageable, IStaggerable, IStatusActor, IShieldOwner, IBuffTarget, IHideable, ICombatTarget
{
	HealthComponent IBuffTarget.Health => HealthComponent;
	BuffController IBuffTarget.Buffs => BuffController;
	HurtBoxComponent IBuffTarget.HurtBox => HurtBoxComponent;
	IStatModifierTarget IBuffTarget.Modifiers => Stats;
	/// <summary>A boss is never stunned or confused: it is the fight, so it stays in it.</summary>
	bool IBuffTarget.ResistsIncapacitation => Definition?.Archetype == MonsterArchetype.Boss;
	bool IBuffTarget.ResistsFear => Definition?.Archetype is MonsterArchetype.Boss or MonsterArchetype.Brute;
	HurtBoxComponent IShieldOwner.ShieldHurtBox => HurtBoxComponent;
	public Node3D Pivot;
	/// <summary>The body's collision shape (a capsule, cylinder or sphere): its radius is the monster's size for navigation.</summary>
	[Export] public CollisionShape3D BodyShape { get; set; }

	/// <summary>Navigation size of an actor whose body shape gives none.</summary>
	public const float DefaultBodyRadius = .5f;

	/// <summary>Whether this enemy navigates in the air (<see cref="NavigationLayer.Air"/>) and skips ground-borne contacts.</summary>
	public bool IsFlying => EnemyBehaviorComponent?.Navigation?.ActiveLayer == NavigationLayer.Air;

	/// <summary>Horizontal radius of <see cref="BodyShape"/>, scale included; <see cref="DefaultBodyRadius"/> without one.</summary>
	public float BodyRadius => HorizontalRadius(BodyShape) is > 0 and var radius ? radius : DefaultBodyRadius;

	/// <summary>The horizontal radius of an upright capsule, cylinder or sphere body, its node's scale included; 0 for any other shape.</summary>
	public static float HorizontalRadius(CollisionShape3D body) => VisualHelper.HorizontalRadius(body);
	[Export] public WorldEffectHost WorldEffects { get; set; }
	[Export] public InvisibilityComponent Invisibility { get; set; }
	[Export] public BuffController BuffController { get; set; }
	[Export] public FrozenStatusComponent FrozenStatus { get; set; }
	[Export] public SlowStatusComponent SlowStatus { get; set; }
	[Export] public StatusAppearanceComponent BurningStatus { get; set; }
	/// <summary>The possessed look; the Possessed state itself turns the monster to the hero's side (<see cref="IsPossessed"/>).</summary>
	[Export] public StatusAppearanceComponent PossessedStatus { get; set; }
	[Export] public StatusAppearanceComponent IronSkinStatus { get; set; }
	[Export] public StatusAppearanceComponent StoneSkinStatus { get; set; }
	/// <summary>Initial persistent conditions; each requires a wired actor component to produce behavior or visuals.</summary>
	private bool _initialInvisible, _initialFrozen, _initialIronSkin, _initialStoneSkin, _initialSlowed, _initialBurning, _initialPossessed;
	/// <summary>Inspector-authored initial state; at runtime the value reports all active sources.</summary>
	[Export] public bool Invisible { get => IsNodeReady() ? Invisibility?.IsInvisible == true : _initialInvisible; set { _initialInvisible = value; if (IsNodeReady()) Invisibility?.SetInvisible(value); } }
	[Export] public bool Frozen { get => IsNodeReady() ? FrozenStatus?.IsFrozen == true : _initialFrozen; set { _initialFrozen = value; if (IsNodeReady()) FrozenStatus?.SetFrozen(value); } }
	[Export] public bool Slowed { get => IsNodeReady() ? SlowStatus?.IsSlowed == true : _initialSlowed; set { _initialSlowed = value; if (IsNodeReady()) SlowStatus?.SetSlowed(value); } }
	[Export] public bool Burning { get => IsNodeReady() ? BurningStatus?.IsActive == true : _initialBurning; set { _initialBurning = value; if (IsNodeReady()) BurningStatus?.SetActive(value); } }
	[Export] public bool Possessed { get => IsNodeReady() ? IsPossessed : _initialPossessed; set { _initialPossessed = value; if (IsNodeReady()) SetPossessed(value); } }
	[Export] public bool IronSkin { get => IsNodeReady() ? IronSkinStatus?.IsActive == true : _initialIronSkin; set { _initialIronSkin = value; if (IsNodeReady()) IronSkinStatus?.SetActive(value); } }
	[Export] public bool StoneSkin { get => IsNodeReady() ? StoneSkinStatus?.IsActive == true : _initialStoneSkin; set { _initialStoneSkin = value; if (IsNodeReady()) StoneSkinStatus?.SetActive(value); } }

	[Export] public EnemyBehaviorComponent EnemyBehaviorComponent;
	[Export] public MovementComponent MovementComponent;
	[Export] public HealthComponent HealthComponent;
	[Export] public HurtBoxComponent HurtBoxComponent;
	[Export] public DeathComponent DeathComponent;
	[Export] public LootTableComponent LootTableComponent;
	[Export] public ActorActionGateComponent ActionGate { get; set; }
	[Export] public GuardComponent GuardComponent { get; set; }
	[Export] public DodgeComponent DodgeComponent { get; set; }
	[Export] public EnemyDefenseController DefenseController { get; set; }
	[Export] public AttackController AttackController { get; set; }
	/// <summary>Dust and smear of a pursuit; without it the actor closes in without them.</summary>
	[Export] public MovementEffectsComponent MovementEffects { get; set; }
	[Export] public SpellCaster SpellCaster { get; set; }
	[Export] public ActorStatsComponent Stats { get; set; }
	/// <summary>Optional: committed displacement for dash actions (rushes, hop-backs).</summary>
	[Export] public DashComponent DashComponent { get; set; }
	/// <summary>Optional: steals from the hero on a landed touch and flees with the loot (the nymph).</summary>
	[Export] public TheftComponent TheftComponent { get; set; }
	/// <summary>Optional: waits disguised until the hero gives it away (the chest mimic).</summary>
	[Export] public AmbushComponent AmbushComponent { get; set; }
	/// <summary>Optional: health phases that actions can be gated and weighted by.</summary>
	[Export] public HealthPhaseComponent HealthPhases { get; set; }

	/// <summary>Optional: shows <see cref="MonsterDefinition.DisplayName"/> above the monster while the player is near.</summary>
	[Export] public Nameplate Nameplate { get; set; }
	[Export] public ContactShadowComponent ContactShadow { get; set; }
	[Export] public MonsterDefinition Definition { get; set; }
	public bool DefinitionValid { get; private set; } = true;
	private Level _level;
	// Scenes (with their shared definition) that already validated cleanly, so repeated spawns skip the
	// full check. Code that rewires an instance before it enters the tree must validate it itself.
	private static readonly System.Collections.Generic.HashSet<(string Scene, ulong Definition)> ValidatedScenes = [];

	/// <summary>Initialize authored defaults before child readiness; never mutate the definition.</summary>
	public override void _EnterTree()
	{
		if (Engine.IsEditorHint()) return;
		_level = this.GetAncestorOrNull<Level>();
		var key = (SceneFilePath, Definition?.GetInstanceId() ?? 0);
		var errors = !string.IsNullOrEmpty(SceneFilePath) && ValidatedScenes.Contains(key) ? [] : MonsterSceneValidator.Validate(this);
		DefinitionValid = errors.Length == 0;
		if (DefinitionValid && !string.IsNullOrEmpty(SceneFilePath)) ValidatedScenes.Add(key);
		if (!DefinitionValid)
		{
			foreach (var error in errors) GD.PushError($"{Name}: {error}");
			ProcessMode = ProcessModeEnum.Disabled;
			return;
		}
		Stats.Initialize(Definition);
		DeathComponent.Xp = _level?.ThreatProfile?.Xp(Definition) ?? 0;
		LootTableComponent.Profile = Definition.Loot;
		EnemyBehaviorComponent.Profile = Definition.Behavior;
		if (Nameplate != null)
		{
			Nameplate.NameLabel.Text = Definition.DisplayName;
			Nameplate.Subject = this;
		}
		if (ContactShadow != null)
		{
			ContactShadow.Subject = this;
		}
	}

	public bool IsDead => HealthComponent?.IsDead == true || EnemyBehaviorComponent?.IsDead == true;
	/// <summary>Whether <paramref name="enemy"/> is still there and standing: not null, freed, on its way out or dead.</summary>
	public static bool IsAlive(EnemyBase enemy) => IsInstanceValid(enemy) && !enemy.IsQueuedForDeletion() && !enemy.IsDead;

	/// <summary>
	/// Fights for the hero while the Possessed state lasts (<see cref="CombatAllegiance"/>): the hero's hits pass it by and
	/// the dungeon's monsters become its foes. Bosses shrug the state off (<see cref="StateEffect.Incapacitates"/>).
	/// </summary>
	public bool IsPossessed => HealthComponent?.IsDead != true && BuffController?.HasState(ActorState.Possessed) == true;
	/// <summary>Sees and hears no target while it lasts, and walks away from the one it had.</summary>
	public bool IsAmnesiac => HealthComponent?.IsDead != true && BuffController?.HasState(ActorState.Amnesiac) == true;
	private bool _possessed;
	private DamageSourceFlags _hostileDamageFilter;

	/// <summary>Turns the monster to the hero's side, or back, when the Possessed state starts or ends.</summary>
	private void OnBuffsChanged()
	{
		bool possessed = IsPossessed;
		if (possessed == _possessed) return;
		_possessed = possessed;
		if (HurtBoxComponent != null)
		{
			if (possessed) _hostileDamageFilter = HurtBoxComponent.DamageFilter;
			HurtBoxComponent.DamageFilter = possessed
				? (_hostileDamageFilter & ~DamageSourceFlags.Player) | DamageSourceFlags.Enemy | DamageSourceFlags.Boss
				: _hostileDamageFilter;
		}
		EnemyBehaviorComponent?.OnAllegianceChanged();
	}

	/// <summary>The debug toggle: holds the Possessed state, shown in its look, until switched off.</summary>
	private void SetPossessed(bool possessed) => BuffController?.HoldState(ActorState.Possessed, PossessedStatus?.Condition, this, possessed);

	/// <summary>
	/// Not in play yet: a gatekeeper before its entrance has ended. Nothing hits it, stands in its way or shows its name.
	/// </summary>
	public bool IsOffstage
	{
		get;
		set
		{
			if (field == value) return;
			field = value;
			HurtBoxComponent.Invulnerable = value;
			// Death takes the body out of play itself.
			if (value) (_bodyLayer, _hurtLayer) = (CollisionLayer, HurtBoxComponent.CollisionLayer);
			if (value || !IsDead) (CollisionLayer, HurtBoxComponent.CollisionLayer) = value ? (0, 0) : (_bodyLayer, _hurtLayer);
			HiddenChanged?.Invoke();
		}
	}
	private uint _bodyLayer, _hurtLayer;

	/// <summary>
	/// Lying in wait (<see cref="AmbushComponent"/>) or offstage: nothing gives it away. The hero's aim-assist and seeking spells pass
	/// it over (<see cref="AttackController.IsTargetable"/>) and it is hidden from the hero, but one in ambush is still an
	/// enemy that blasts and blows hit, which wakes it.
	/// </summary>
	public bool IsConcealed => IsOffstage || AmbushComponent is { State: AmbushState.Waiting };

	/// <summary>Invisible or concealed: its nameplate and x-ray stay off.</summary>
	public bool IsHiddenFromHero => Invisibility?.IsInvisible == true || IsConcealed;

	public event System.Action HiddenChanged;
	private void NotifyHiddenChanged() => HiddenChanged?.Invoke();

	/// <summary>The see-through-wall silhouette added when the enemy becomes ready; off while it is hidden from the hero.</summary>
	public OcclusionXrayComponent Xray { get; private set; }

	/// <summary>
	/// Ends whatever the monster is doing, even a blink mid-fade, and lets it start nothing more: when it dies, or when it
	/// leaves without dying (<see cref="DeathComponent.Leave"/>).
	/// </summary>
	public void StopActing()
	{
		ActionGate.Disable();
		SpellCaster?.CancelInnate();
	}

	public bool TryStagger(float duration)
	{
		return ActionGate?.TryStagger(duration) ?? false;
	}

	public override void _Ready()
	{
		if (Engine.IsEditorHint() || !DefinitionValid) return;
		if (_initialInvisible) Invisibility?.SetInvisible(true, true);
		if (_initialFrozen) FrozenStatus?.SetFrozen(true);
		if (_initialSlowed) SlowStatus?.SetSlowed(true);
		if (_initialBurning) BurningStatus?.SetActive(true);
		if (_initialIronSkin) IronSkinStatus?.SetActive(true);
		if (_initialStoneSkin) StoneSkinStatus?.SetActive(true);
		if (_initialPossessed) SetPossessed(true);
		if (BuffController != null) BuffController.BuffsChanged += OnBuffsChanged;
		Pivot = GetNode<Node3D>("Pivot");
		if (Invisibility != null) Invisibility.Changed += NotifyHiddenChanged;
		if (AmbushComponent != null)
		{
			AmbushComponent.Woke += NotifyHiddenChanged;
			AmbushComponent.Hid += NotifyHiddenChanged;
		}

		HealthComponent.Died += StopActing;
		foreach (var action in Definition.Behavior?.Combat?.Actions ?? [])
			if (action is MonsterSpellAction cast) cast.Prepare(SpellCaster);

		// An enemy outside a level (previews, harnesses) plays the default run; each still gets its own combat streams.
		ConfigureCombatRandom(_level?.Seed ?? RunState.DefaultSeed, GetMeta("persistent_id", GetPath().ToString()).AsString());

		// Hide the mesh until the animations are fully initialized to
		// prevent any flickering
		Visible = false;

		// Configure Enemy HurtBox awareness (default DamageFilter is already Player | Boss | Environment).
		HurtBoxComponent?.RegisterDefenseEvaluator(DodgeComponent);
		HurtBoxComponent?.RegisterDefenseEvaluator(GuardComponent);
		if (HurtBoxComponent != null) HurtBoxComponent.Awareness = EnemyBehaviorComponent;

		// See-through-wall silhouette so a hidden enemy reads from any camera angle. Properties
		// are set before AddChild so the component builds its silhouettes with them in place.
		Xray = new OcclusionXrayComponent
		{
			Name = "OcclusionXrayComponent",
			Category = XrayCategory.Monster,
			TargetRoot = "../Pivot",
			Subject = this,
			GroundAnchor = this,
		};
		AddChild(Xray);
	}

	/// <summary>Independent combat streams keyed by the spawn's stable source identity.</summary>
	public void ConfigureCombatRandom(ulong levelSeed, string sourceId)
	{
		AttackController?.ConfigureRandom(GenerationRandom.DeriveSeed(levelSeed, "combat.attack", sourceId));
		SpellCaster?.ConfigureRandom(GenerationRandom.DeriveSeed(levelSeed, "combat.spell", sourceId));
		DefenseController?.ConfigureRandom(GenerationRandom.DeriveSeed(levelSeed, "combat.defense", sourceId));
		BuffController?.ConfigureRandom(GenerationRandom.DeriveSeed(levelSeed, "combat.effects", sourceId));
		EnemyBehaviorComponent?.ConfigureActionRandom(GenerationRandom.DeriveSeed(levelSeed, "combat.action", sourceId));
	}

	public override void _PhysicsProcess(double delta)
	{
		if (Engine.IsEditorHint() || !DefinitionValid) return;
		Visible = true;
		SetPhysicsProcess(false);
	}

	/// <summary>Forward complete contacts through the authored hurtbox even when a child collider was hit first.</summary>
	public DamageResolution ResolveDamage(in DamageContext contact) => HurtBoxComponent != null
		? HurtBoxComponent.ResolveDamage(in contact) : new DamageResolution(DamageOutcome.Filtered, 0);

	public void TakeDamage(float amount, Vector3 attackDirection, Node attacker = null, DamageSourceFlags attackerFaction = DamageSourceFlags.None)
	{
		// Forward the damage to the hurtbox component which
		// does the actual damage calculations
		HurtBoxComponent?.TakeDamage(amount, attackDirection, attacker, attackerFaction);
	}
}