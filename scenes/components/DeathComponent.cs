using Godot;

/// <summary>
/// Takes a monster out of the floor for good: it dies (<see cref="HealthComponent.Died"/>), paying its experience and
/// loot, or it leaves without dying (<see cref="Leave"/>). Either way a reloaded floor does not bring it back.
/// </summary>
[GlobalClass]
public partial class DeathComponent : Node
{
	/// <summary>The death animation is over and, where the body comes apart, so is that.</summary>
	[Signal] public delegate void PlayedOutEventHandler();

	[Export] public HealthComponent HealthComponent { get; set; }
	[Export] public LootTableComponent LootTableComponent { get; set; }

	[Export] public int Xp { get; set; } = 100;
	/// <summary>Practice instances suppress both reward outputs while retaining their authored dependencies.</summary>
	[Export] public bool RewardsEnabled { get; set; } = true;
	[Export] public float Delay { get; set; } = 2.0f;

	/// <summary>
	/// Seconds spent fading the corpse out after the death animation, so it eases away
	/// instead of popping. Set to 0 to despawn instantly.
	/// </summary>
	[Export] public float FadeDuration { get; set; } = 0.6f;

	/// <summary>Optional one-shot effect played where the actor dies, such as a mimic's splinters and teeth.</summary>
	[Export] public PackedScene DeathEffect { get; set; }
	/// <summary>Height above the actor's feet at which <see cref="DeathEffect"/> plays.</summary>
	[Export] public float DeathEffectHeight { get; set; } = 0.5f;
	/// <summary>Optional end of the body that replaces the wait and the fade: it takes the body apart where it died.</summary>
	[Export] public DisintegrationComponent Disintegration { get; set; }
	private static readonly StringName PersistentIdMeta = "persistent_id";
	private Level _level;
	/// <summary>The scene a fresh instance of this monster rises from; null for one that never rises (<see cref="AllowReturn"/>).</summary>
	internal PackedScene ReturnScene { get; set; }
	internal bool IsEcho { get; set; }
	/// <summary>The body lies there past its time because it is about to rise again.</summary>
	internal bool IsHeld { get; private set; }
	private bool _playedOut;

	public override void _EnterTree() => _level = this.GetAncestorOrNull<Level>();

	public override void _Ready()
	{
		this.SubscribeUntilExit(
			HealthComponent,
			healthComponent => healthComponent.Died += OnDied,
			healthComponent => healthComponent.Died -= OnDied);
	}

	private void OnDied()
	{
		var owner = GetOwner<CharacterBody3D>();
		if (!IsEcho) MarkCleared(owner);
		int reward = RewardsEnabled ? Xp : 0;
		var hero = HealthComponent.LethalHit.OwnerNode as Player;
		if (!IsInstanceValid(hero) || hero.IsDead) hero = null;
		if (owner is EnemyBase) hero?.BuffController.ExtendOnKill();
		if (RewardsEnabled && ReturnScene != null && _level != null && owner is EnemyBase original && hero != null
			&& hero.Curses?.Restless is { } binding && owner.HasMeta(PersistentIdMeta))
			reward = RestlessDead.OnKill(_level, hero, original, binding, owner.GetMeta(PersistentIdMeta).AsString(), reward);
		if (owner is EnemyBase fallen) RaiseFallenSpell.Offer(fallen);

		var definition = (owner as EnemyBase)?.Definition;
		definition?.DeathCue?.EmitFrom(owner);
		CombatTrace.Write(owner, "actor.died", ("monster", definition?.DebugName ?? owner.Name.ToString()),
			("threat", definition?.ThreatLevel), ("xp", reward));
		GD.Print($"{owner.Name} died!");
		// Disable collision detection for character
		owner.CollisionLayer = 0;
		owner.CollisionMask = 1; // only collide with the floor
		owner.SetPhysicsProcess(false);
		DisableHurtBox(owner);
		if (DeathEffect != null && IsInsideTree())
		{
			var effect = ScenePool.Spawn<Node3D>(DeathEffect, GetTree().CurrentScene ?? GetTree().Root);
			effect.GlobalPosition = owner.GlobalPosition + Vector3.Up * DeathEffectHeight;
			if (effect is LingeringAreaField cloud) cloud.HoldCredit = DamageCredit.Of(owner);
			effect.ResetPhysicsInterpolation();
		}

		if (!IsEcho && definition != null) SignalBus.EmitMonsterDefeated(definition.DisplayName);
		// Drop loot and announce rewards without depending on a specific player lookup.
		if (RewardsEnabled)
		{
			LootTableComponent?.DropLoot();
			SignalBus.EmitXpRewarded(reward);
		}

		if (Disintegration != null)
		{
			Disintegration.Dissolved += EmitSignalPlayedOut;
			Disintegration.Finished += owner.QueueFree;
			Disintegration.Begin();
			return;
		}

		// Wait for the death animation, then ease the corpse out instead of popping it.
		GetTree().CreateTimer(Delay).Connect("timeout", Callable.From(() =>
		{
			if (!GodotObject.IsInstanceValid(owner))
			{
				return;
			}

			GD.Print($"{owner.Name} is destroyed!");
			_playedOut = true;
			EmitSignalPlayedOut();
			if (!IsHeld) RemoveBody();
		}));
	}

	/// <summary>
	/// Lets <paramref name="enemy"/>, spawned from <paramref name="scene"/>, rise after its death, by Restless Dead or a
	/// caster that raises the fallen. Bosses, thieves and monsters that call others never do.
	/// </summary>
	internal static void AllowReturn(EnemyBase enemy, PackedScene scene)
	{
		if (enemy is { TheftComponent: null, Definition: { CanRise: true, Archetype: not MonsterArchetype.Boss } }) enemy.DeathComponent.ReturnScene = scene;
	}

	private void RemoveBody()
	{
		var owner = GetOwner<Node3D>();
		if (FadeDuration > 0f) FadeOutComponent.FadeOutAndFree(owner, FadeDuration);
		else owner.QueueFree();
	}

	/// <summary>Keeps the body lying where it fell until it rises or <see cref="ReleaseBody"/> lets it go.</summary>
	internal void HoldBody() => IsHeld = true;

	/// <summary>The body stays dead after all and goes the ordinary way.</summary>
	internal void ReleaseBody()
	{
		IsHeld = false;
		if (_playedOut) RemoveBody();
	}

	/// <summary>
	/// Removes the monster without killing it: no death, experience or loot. It stops acting, thinking, moving and taking
	/// hits at once, then fades through <paramref name="effect"/> on its effect host and is removed when that ends; without
	/// one it fades out over <paramref name="fade"/> seconds. A thief escaping with its loot leaves this way.
	/// </summary>
	public void Leave(WorldEffectDefinition effect, float fade = 0)
	{
		var owner = GetOwner<EnemyBase>();
		MarkCleared(owner);
		owner.StopActing();
		owner.EnemyBehaviorComponent.AIEnabled = false;
		owner.MovementComponent.Stop();
		owner.CollisionLayer = 0;
		owner.HurtBoxComponent.Invulnerable = true;
		DisableHurtBox(owner);
		var host = owner.WorldEffects;
		var result = effect != null && host != null
			? host.PlayBurstConfigured(effect, (uint)owner.GetInstanceId(), instance =>
			{
				instance.Finished += Remove;
				return true;
			})
			: WorldEffectResult.Rejected;
		if (result != WorldEffectResult.Started) Remove();

		void Remove()
		{
			if (!GodotObject.IsInstanceValid(owner)) return;
			if (fade > 0) FadeOutComponent.FadeOutAndFree(owner, fade);
			else owner.QueueFree();
		}
	}

	/// <summary>Takes the dead or departing actor's hurtbox out of physics queries without blocking inside contact signals.</summary>
	private static void DisableHurtBox(Node owner)
	{
		HurtBoxComponent hurtBox = owner is EnemyBase enemy
			? enemy.HurtBoxComponent
			: owner?.GetNodeOrNull<HurtBoxComponent>("HurtBoxComponent");
		if (!GodotObject.IsInstanceValid(hurtBox)) return;
		hurtBox.SetDeferred(CollisionObject3D.PropertyName.CollisionLayer, 0u);
		hurtBox.SetDeferred(Area3D.PropertyName.Monitorable, false);
	}

	/// <summary>Records the monster's spawn as cleared, so a reloaded floor does not respawn it; unsaved spawns have no id.</summary>
	private void MarkCleared(Node owner)
	{
		string persistentId = owner.GetMeta(PersistentIdMeta, "").AsString();
		if (!string.IsNullOrEmpty(persistentId)) _level?.Run.MarkCleared(persistentId);
	}
}