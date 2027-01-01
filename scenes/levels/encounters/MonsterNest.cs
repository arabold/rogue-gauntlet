using Godot;

/// <summary>
/// Something damageable that monsters come out of: the shared body of a nest. It takes hits like a monster does, and
/// releases <see cref="MinionScene"/> onto its floor; when and how many is up to each kind of nest.
/// </summary>
public abstract partial class MonsterNest : StaticBody3D, IDamageable, ICombatDamageable, ICombatTarget
{
	/// <summary>Seconds between two monsters of one group: they pour out together, not in a single frame.</summary>
	protected const float GroupSpacing = .1f;
	private static readonly StringName PersistentIdMeta = "persistent_id";
	[Export] public HealthComponent HealthComponent { get; set; }
	[Export] public HurtBoxComponent HurtBoxComponent { get; set; }
	[Export] public PackedScene MinionScene { get; set; }
	/// <summary>How wide the nest is for spells and blows that measure to a body's edge.</summary>
	[Export] public float BodyRadius { get; set; } = .8f;
	/// <summary>How close a hero wakes it, once nothing but furniture stands between them.</summary>
	[Export(PropertyHint.Range, "0.5,30,0.1,suffix:m")] public float WakeRadius { get; set; } = 6;
	/// <summary>The nest breaking apart when it is destroyed.</summary>
	[Export] public SoundCueProfile DestroyedCue { get; set; }
	/// <summary>Its throes, from the killing blow until it breaks.</summary>
	[Export] public SoundCueProfile DyingCue { get; set; }
	/// <summary>How it goes when it is destroyed.</summary>
	[Export] public NestDeath Death { get; set; }

	/// <summary>
	/// A <see cref="SpawnAnimationComponent"/> its minions come out with, starting at the <see cref="Mouth"/>. Without one
	/// they arrive beside the nest the way they do anywhere.
	/// </summary>
	[Export] public PackedScene BirthScene { get; set; }
	/// <summary>Where its minions come out of it.</summary>
	[Export] public Node3D Mouth { get; set; }

	[ExportGroup("Release")]
	/// <summary>How long it swells before each release, so the next one never comes as a surprise.</summary>
	[Export(PropertyHint.Range, "0.1,5,0.1,suffix:s")] public float SwellTime { get; set; } = 1.4f;
	/// <summary>Its brood stirring inside, as it begins to swell.</summary>
	[Export] public SoundCueProfile StirCue { get; set; }
	/// <summary>It bursts open and lets monsters out, once for all that come together.</summary>
	[Export] public SoundCueProfile ReleaseCue { get; set; }
	/// <summary>What shows that it swells.</summary>
	[Export] public BroodPulse Pulse { get; set; }

	/// <summary>Where its minions go: a generated <see cref="Level"/>, or a harness arena, which remembers nothing.</summary>
	protected IDebugWorld World { get; private set; }
	protected Level Level => World as Level;

	/// <summary>The stable ID generation gave this nest; empty for one that no floor remembers.</summary>
	public string SourceId
	{
		get => GetMeta(PersistentIdMeta, "").AsString();
		internal set => SetMeta(PersistentIdMeta, value);
	}

	public virtual bool IsConcealed => false;
	/// <summary>Shots and swings go to the monsters, which fight back, before the nest.</summary>
	public bool IsLastResort => true;

	/// <summary>A hero has come close or hurt it.</summary>
	public bool IsAwake { get; private set; }
	/// <summary>Seconds until it lets the next monsters out, once it is awake.</summary>
	protected double Remaining { get; set; }

	private readonly WakeTrigger _trigger = new();
	private ExplorationVisibility _exploration;
	private bool _isStirring;

	public override void _EnterTree() => World = this.GetAncestorOrNull<IDebugWorld>();

	public override void _Ready()
	{
		if (HealthComponent == null || HurtBoxComponent == null || Death == null)
		{
			GD.PushError($"{Name}: assign the nest's HealthComponent, HurtBoxComponent and Death.");
			SetPhysicsProcess(false);
			return;
		}
		_exploration = new ExplorationVisibility(this);
		HealthComponent.Died += OnDestroyed;
		Death.Broke += OnBroke;
		// Rooms are built, IDs included, before the level announces itself; a spawn point places its nest during that, too
		// late to hear it.
		if (Level?.Floor != null) Callable.From(Restore).CallDeferred();
		else this.SubscribeUntilExit(SignalBus.Instance, bus => bus.LevelLoaded += OnLevelLoaded, bus => bus.LevelLoaded -= OnLevelLoaded);
	}

	private void OnLevelLoaded(Level level)
	{
		if (level == Level) Restore();
	}

	/// <summary>Whether a hero has stayed within <see cref="WakeRadius"/> for <paramref name="delay"/> seconds, with nothing on <paramref name="sight"/> between them.</summary>
	protected bool NoticesHero(double delta, float delay, uint sight) => _trigger.Tick(delta, this, WakeRadius, delay, sight) != null;

	/// <summary>Watches for a hero while it sleeps. True once it was awake before this tick.</summary>
	protected bool WatchForHero(double delta)
	{
		if (IsAwake) return true;
		if (NoticesHero(delta, 0, WorldSight.Walls) && _exploration.IsRevealed(GlobalPosition)) Wake();
		return false;
	}

	/// <summary>Begins to swell for its first release.</summary>
	protected void Wake()
	{
		if (IsAwake || HealthComponent.IsDead) return;
		IsAwake = true;
		Remaining = SwellTime;
	}

	/// <summary>Picks up where an earlier visit to the floor left this nest.</summary>
	protected virtual void Restore() { }

	/// <summary>Its health is gone.</summary>
	protected abstract void OnDestroyed();

	/// <summary>Its <see cref="Death"/> tears it apart, at once or after its throes.</summary>
	protected virtual void OnBroke() => DestroyedCue?.EmitFrom(this);

	/// <summary>
	/// Puts one minion on free floor near <paramref name="near"/>. <paramref name="id"/> seeds it; only a
	/// <paramref name="remembered"/> one carries it as its own, so the floor keeps track of its death. One without
	/// <paramref name="rewards"/> pays neither experience nor loot.
	/// </summary>
	protected EnemyBase Spawn(string id, Vector3 near, bool remembered, bool rewards, bool entrance = true)
	{
		var position = World.FindFreePositionNear(near);
		var minion = MinionScene.Instantiate<EnemyBase>();
		if (remembered) minion.SetMeta(PersistentIdMeta, id);
		if (!rewards) minion.DeathComponent.RewardsEnabled = false;
		bool born = entrance && BirthScene != null;
		// A monster that starts out spawning begins its entrance as it enters the tree.
		if (born)
		{
			var birth = BirthScene.Instantiate<BirthSpawnComponent>();
			birth.SummonerPosition = (Mouth ?? this).GlobalPosition;
			minion.EnemyBehaviorComponent.UseEntrance(birth);
		}
		World.AddWorldNode(minion, position);
		// Its name waits for it to land.
		if (born) minion.IsOffstage = true;
		if (WakeTrigger.ClosestPlayer(this) is { } hero)
			minion.MovementComponent.SnapLookAtDirection(hero.GlobalPosition - position);
		if (entrance) minion.EnemyBehaviorComponent.PlayEntrance();
		minion.ResetPhysicsInterpolation();
		return minion;
	}

	/// <summary>Shows how close the next release is, and lets its brood be heard as it starts.</summary>
	protected void SwellUp()
	{
		float excitement = Mathf.Clamp(1 - (float)Remaining / SwellTime, 0, 1);
		if (excitement > 0 && !_isStirring) StirCue?.EmitFrom(this);
		_isStirring = excitement > 0;
		if (Pulse != null) Pulse.Excitement = excitement;
	}

	/// <summary>The gameplay stream of one of its own decisions, the same on every visit.</summary>
	protected RandomNumberGenerator CreateRandom(string id) =>
		GenerationRandom.Create(Level?.Seed ?? World.RunSeed, GenerationRandom.Monsters, id);

	protected bool IsCleared(string id) => Level?.Run.IsCleared(id) == true;

	/// <summary>Plays its <see cref="Death"/>, which takes over from its pulse.</summary>
	protected void PlayDeath(bool throes = true)
	{
		Pulse?.Hold();
		if (throes) DyingCue?.EmitFrom(this);
		Death.Play(throes);
	}

	/// <summary>Turns what is left of the nest into scenery: nothing hits, targets or outlines it anymore.</summary>
	protected void BecomeScenery()
	{
		RemoveFromGroup(CombatAllegiance.EnemyGroup);
		HurtBoxComponent.Disable();
		SetPhysicsProcess(false);
	}

	public void TakeDamage(float amount, Vector3 direction, Node attacker = null,
		DamageSourceFlags faction = DamageSourceFlags.None) => HurtBoxComponent.TakeDamage(amount, direction, attacker, faction);

	public DamageResolution ResolveDamage(in DamageContext contact) => HurtBoxComponent.ResolveDamage(in contact);
}
