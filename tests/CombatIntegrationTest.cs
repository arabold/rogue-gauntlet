namespace RogueGauntlet.Tests;

using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Real scene tests for ownership, physics boundaries, persistence and machine diagnostics.</summary>
[TestSuite]
[RequireGodotRuntime]
public partial class CombatIntegrationTest
{
	private static async Task<(ISceneRunner, CombatHarness)> Load()
	{
		var runner = TestFactories.LoadCombatHarness();
		await PhysicsFrames(runner, 4);
		return (runner, runner.Scene().GetNode<CombatHarness>("Instructions"));
	}

	private static Task PhysicsFrames(ISceneRunner runner, int count) => PhysicsFrames(runner.Scene(), count);

	private static async Task PhysicsFrames(Node scene, int count)
	{
		var tree = scene.GetTree();
		for (int i = 0; i < count; i++)
			await scene.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
		await scene.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
	}

	/// <summary>
	/// The arena's authored display settings apply before any interaction, even when component defaults disagree, and
	/// reach monsters spawned later; changing a setting updates the hero and the monster at once.
	/// </summary>
	[TestCase(true)]
	[TestCase(false)]
	public async Task AuthoredDisplaySettingsApplyOnStartupAndToSpawnedMonsters(bool enabled)
	{
		double originalTimeScale = Engine.TimeScale;
		var scene = TestFactories.Load<PackedScene>("res://scenes/debug/combat/combat_harness.tscn").Instantiate();
		var harness = scene.GetNode<CombatHarness>("Instructions");
		var display = scene.GetNode<CombatDisplayTool>("UI/HUD/DebugMenu/CombatDisplayTool");
		display.DebugMeshesEnabled = display.HurtboxesEnabled = display.EffectsEnabled = display.SlowMotionEnabled = enabled;
		scene.GetNode<AttackController>("Player/PlayerAttackController").DebugDrawEnabled = !enabled;
		scene.GetNode<AttackController>("Player/PlayerAttackController").EffectsEnabled = !enabled;
		// SceneRunner overrides Engine.TimeScale when loading; attach directly to test authored slow motion.
		try
		{
			((SceneTree)Engine.GetMainLoop()).Root.AddChild(scene);
			await PhysicsFrames(scene, 4);
			AssertBool(harness.Player.AttackController.DebugDrawEnabled).IsEqual(enabled);
			AssertBool(harness.Player.AttackController.EffectsEnabled).IsEqual(enabled);
			AssertFloat(Engine.TimeScale).IsEqualApprox(enabled ? .25 : originalTimeScale, .001);
			AssertBool(harness.Player.HurtBoxComponent.HasNode("CollisionShape3D/HurtboxDebugMesh")).IsEqual(enabled);
			var monster = TestFactories.SpawnHarnessMonster(harness, TestFactories.WarriorScene);
			await PhysicsFrames(scene, 2);
			AssertBool(monster.AttackController.DebugDrawEnabled).IsEqual(enabled);
			AssertBool(monster.AttackController.EffectsEnabled).IsEqual(enabled);
			AssertBool(monster.HurtBoxComponent.HasNode("CollisionShape3D/HurtboxDebugMesh")).IsEqual(enabled);
			display.DebugMeshesEnabled = display.EffectsEnabled = display.SlowMotionEnabled = !enabled;
			AssertBool(harness.Player.AttackController.DebugDrawEnabled).IsEqual(!enabled);
			AssertBool(harness.Player.AttackController.EffectsEnabled).IsEqual(!enabled);
			AssertBool(monster.AttackController.DebugDrawEnabled).IsEqual(!enabled);
			AssertBool(monster.AttackController.EffectsEnabled).IsEqual(!enabled);
			AssertFloat(Engine.TimeScale).IsEqualApprox(enabled ? originalTimeScale : .25, .001);
		}
		finally { scene.Free(); }
		AssertFloat(Engine.TimeScale).IsEqualApprox(originalTimeScale, .001);
	}

	/// <summary>Neither faction can reject confirmed contact through a passive stat roll.</summary>
	[TestCase]
	public async Task ConfirmedContactsAlwaysDamageBothFactionsWithoutAnActiveDefense()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		TestFactories.SpawnHarnessMonster(harness, TestFactories.WarriorScene);
		await runner.SimulateFrames(3);
		// High Dexterity must not confer any hidden chance to discard confirmed contact.
		harness.Player.Stats.BaseDexterity = 1000;
		harness.Player.Stats.BaseMaxHealth = 2000;
		harness.Player.Stats.Health = 1000;
		harness.Player.Stats.BaseArmor -= harness.Player.Stats.Armor;
		foreach (var hurtbox in new[] { harness.Player.HurtBoxComponent, harness.Monster.HurtBoxComponent })
		{
			hurtbox.HealthComponent.SetHealth(1000, 1000);
			hurtbox.Armor = 0;
			using var random = new RandomNumberGenerator { Seed = 123 };
			for (int i = 0; i < 100; i++)
			{
				var result = hurtbox.ResolveDamage(new DamageContext
				{
					Amount = 1, Random = random,
					Faction = hurtbox == harness.Player.HurtBoxComponent ? DamageSourceFlags.Enemy : DamageSourceFlags.Player,
					DefenseTraits = AttackDefenseTraits.Dodgeable | AttackDefenseTraits.Guardable | AttackDefenseTraits.Parryable,
					DeliveryKind = i % 2 == 0 ? DamageDeliveryKind.DirectMelee : DamageDeliveryKind.Projectile,
					IncomingDirection = Vector3.Forward
				});
				AssertObject(result.Outcome).IsEqual(DamageOutcome.Damaged);
				AssertFloat(result.Amount).IsEqual(1);
			}
			AssertFloat(hurtbox.HealthComponent.CurrentHealth).IsEqual(900);
		}
	}

	/// <summary>
	/// Exercise the arena's debug menu and harness buttons so a disconnected arena cannot pass command-only tests: the
	/// menu equips a listed weapon, body armor and helmet and spawns a discovered monster passive, target invulnerability and defense modes stay
	/// independent, and the overlay, guard, reset and attack controls drive the hero.
	/// </summary>
	[TestCase]
	public async Task ArenaMenusAndHarnessButtonsDriveCombatAndOverlays()
	{
		var (runner, harness) = await Load();
		using (runner)
		{
			const string axePath = "res://scenes/items/weapons/axe.tres";
			var weapons = harness.Items.Popup.GetNode<PopupMenu>("SpawnWeaponsMenu");
			TestFactories.Press(weapons, i => weapons.GetItemTooltip(i) == axePath);
			AssertString(harness.Player.Inventory.EquippedWeapon?.Name).IsEqual(TestFactories.Load<Weapon>(axePath).Name);
			// Body armor and helmets have submenus of their own, beside the shields.
			foreach (var (menu, path, slot) in new[]
			{
				("SpawnBody armorMenu", "res://scenes/items/armor/body/captain_plate.tres", EquipmentSlot.Chest),
				("SpawnHelmetsMenu", "res://scenes/items/armor/helmet/knight_helmet.tres", EquipmentSlot.Head),
			})
			{
				var armor = harness.Items.Popup.GetNode<PopupMenu>(menu);
				TestFactories.Press(armor, i => armor.GetItemTooltip(i) == path);
				AssertString(harness.Player.Inventory.EquippedItems[slot]?.Item?.Name).IsEqual(TestFactories.Load<Item>(path).Name);
			}

			var monsters = harness.Monsters.Popup;
			TestFactories.Press(monsters, "Invulnerable");
			AssertBool(((CombatPracticeTarget)harness.PracticeTarget).HurtBox.Invulnerable).IsTrue();
			TestFactories.Press(monsters, "Clear spawned");
			var spawn = monsters.GetNode<PopupMenu>("SpawnMonsterMenu");
			spawn.EmitSignal(Window.SignalName.AboutToPopup);
			TestFactories.Press(spawn, i => spawn.GetItemTooltip(i) == TestFactories.WarriorScene);
			var monster = harness.Monster;
			AssertBool(GodotObject.IsInstanceValid(monster)).IsTrue();
			AssertString(monster.SceneFilePath).IsEqual(TestFactories.WarriorScene);
			AssertBool(monster.EnemyBehaviorComponent.AIEnabled || monster.DefenseController.RiposteEnabled).IsFalse();
			AssertBool(monster.HurtBoxComponent.Invulnerable).IsTrue();
			AssertObject(monster.DefenseController.Mode).IsEqual(EnemyDefenseMode.ProfileDefault);
			AssertBool(harness.ExecuteCommand("defense", value: 2)).IsTrue();
			AssertObject(monster.DefenseController.Mode).IsEqual(EnemyDefenseMode.Dodge);
			AssertBool(harness.ExecuteCommand("defense", value: 3)).IsTrue();
			AssertObject(monster.DefenseController.Mode).IsEqual(EnemyDefenseMode.GuardParry);
			AssertBool(monster.HurtBoxComponent.Invulnerable).IsTrue();
			TestFactories.Press(monsters, "Invulnerable");
			AssertBool(monster.HurtBoxComponent.Invulnerable).IsFalse();
			harness.ExecuteCommand("defense", value: 1); // Keep this UI smoke attack undefended so its hitbox remains observable.
			AssertObject(monster.DefenseController.Mode).IsEqual(EnemyDefenseMode.None);

			await PhysicsFrames(runner, 2); // Enemy presentation becomes visible after its first physics tick.
			var display = TestFactories.Tool<CombatDisplayTool>(harness.Arena).Popup;
			TestFactories.Press(display, "Hurtboxes");
			foreach (var hurtbox in new[] { harness.Player.HurtBoxComponent, monster.HurtBoxComponent })
				AssertBool(hurtbox.GetNode<MeshInstance3D>("CollisionShape3D/HurtboxDebugMesh").IsVisibleInTree()).IsTrue();
			TestFactories.Press(display, "Hurtboxes");
			await PhysicsFrames(runner, 2);
			AssertBool(harness.Player.HurtBoxComponent.HasNode("CollisionShape3D/HurtboxDebugMesh")).IsFalse();
			harness.GetNode<Button>("%Controls/HeroGuard").EmitSignal(BaseButton.SignalName.Pressed);
			await TestFactories.AwaitPhysicsUntil(runner, () => harness.Player.GuardComponent.IsGuarding, 1);
			AssertBool(harness.Player.GuardComponent.IsGuarding).IsTrue();
			harness.GetNode<Button>("%Controls/Reset").EmitSignal(BaseButton.SignalName.Pressed);
			AssertBool(harness.Player.GuardComponent.IsGuarding).IsFalse();
			AssertBool(harness.Player.AttackController.DebugDrawEnabled).IsFalse();
			TestFactories.Press(display, "Debug meshes");
			AssertBool(harness.Player.AttackController.DebugDrawEnabled).IsTrue();
			harness.GetNode<Button>("%Controls/Attack").EmitSignal(BaseButton.SignalName.Pressed);
			AssertBool(harness.Player.AttackController.IsAttacking).IsTrue();
			await TestFactories.AwaitPhysicsUntil(runner,
				() => harness.Player.GetChildren().OfType<MeshInstance3D>().Any(mesh => mesh.Visible && mesh.TopLevel), 1);
		}
	}

	/// <summary>
	/// A blocked or parried hit is answered on the next step by a counter that a hit cannot stop before contact; with the
	/// attacker out of reach by then, or every melee attack slot taken, the guard stays up instead.
	/// </summary>
	[TestCase(true, false, false)]
	[TestCase(false, false, false)]
	[TestCase(false, true, false)]
	[TestCase(false, false, true)]
	public async Task SkeletonCountersADefendedHitAtOnce(bool parry, bool retreat, bool slotsTaken)
	{
		var (runner, harness) = await Load();
		using (runner)
		{
			harness.Player.InputController.SetPhysicsProcess(false);
			var enemy = TestFactories.SpawnHarnessMonster(harness, TestFactories.WarriorScene);
			enemy.DefenseController.Mode = EnemyDefenseMode.GuardParry;
			enemy.DefenseController.RiposteEnabled = true; // The harness spawns monsters passive.
			var guard = enemy.GuardComponent;
			var definition = (GuardDefinition)guard.GuardDef.Duplicate(true);
			definition.CanParry = parry;
			guard.ApplyGuardDefinition(definition);
			int ripostes = 0;
			enemy.DefenseController.RiposteTriggered += () => ripostes++;
			var strangers = new[] { new Node3D(), new Node3D() };
			if (slotsTaken)
				foreach (var stranger in strangers)
					AssertBool(harness.Player.AttackSlots.TryReserve(TestFactories.AddToSceneTree(stranger), AttackSlotKind.Melee)).IsTrue();
			harness.Attack();
			string expected = parry ? "Parried" : "Blocked";
			for (int i = 0; i < 30 && harness.Player.AttackController.LastResult != expected; i++)
				await PhysicsFrames(runner, 1);
			AssertString(harness.Player.AttackController.LastResult).IsEqual(expected);
			AssertInt(ripostes).IsEqual(0);
			// The AI asking for its ordinary attack behind the raised guard is refused, and does not hold the counter back.
			AssertBool(enemy.EnemyBehaviorComponent.TryAttack()).IsFalse();
			if (retreat)
				harness.Player.Position = enemy.Position + Vector3.Back * (enemy.EnemyBehaviorComponent.Profile.Combat.PrimaryOffense.EffectiveMaximumRange + .2f);
			await PhysicsFrames(runner, 1);
			foreach (var stranger in strangers) stranger.Free();

			bool held = retreat || slotsTaken;
			AssertInt(ripostes).IsEqual(held ? 0 : 1);
			AssertBool(guard.IsGuarding).IsEqual(held);
			AssertBool(enemy.AttackController.IsAttacking).IsEqual(!held);
			using var trace = JsonDocument.Parse(harness.Recorder.RecentRecordsJson);
			var attempt = trace.RootElement.EnumerateArray().Single(record => record.GetProperty("event").GetString() == "defense.riposte");
			AssertString(attempt.GetProperty("data").GetProperty("reason").GetString())
				.IsEqual(retreat ? "out_of_reach" : slotsTaken ? "attack_unavailable" : "accepted");
			if (held) return;

			// Swinging back at once only makes the countering monster flinch.
			enemy.HurtBoxComponent.ResolveDamage(2, Vector3.Forward, null, DamageSourceFlags.Player);
			AssertBool(enemy.AttackController.IsAttacking).IsTrue();
			AssertBool(enemy.ActionGate.IsStaggered).IsFalse();
		}
	}

	[TestCase]
	public async Task EnemyCannotAttackWhileGuardingOrDuringFullStaggerDuration()
	{
		var (runner, harness) = await Load();
		using (runner)
		{
			var enemy = TestFactories.SpawnHarnessMonster(harness, TestFactories.WarriorScene);
			AssertInt((int)enemy.GuardComponent.TryBeginGuard(Vector3.Back)).IsEqual((int)DefenseRequestResult.Success);
			AssertBool(enemy.EnemyBehaviorComponent.TryAttack()).IsFalse();
			enemy.GuardComponent.EndGuard(true);
			AssertBool(enemy.TryStagger(.35f)).IsTrue();
			enemy.MovementComponent.SetInputDirection(Vector3.Right);
			await PhysicsFrames(runner, 7);
			AssertBool(enemy.ActionGate.IsStaggered).IsTrue();
			AssertBool(enemy.EnemyBehaviorComponent.TryAttack()).IsFalse();
			AssertFloat(new Vector2(enemy.Velocity.X, enemy.Velocity.Z).Length()).IsEqualApprox(0, .001);
			await PhysicsFrames(runner, 18);
			AssertBool(enemy.ActionGate.IsBusy).IsFalse();
			AssertBool(enemy.EnemyBehaviorComponent.TryAttack()).IsTrue();
		}
	}

	[TestCase]
	public async Task GuardCancelsRealAttackStartupAndRecoversWithoutCompetingPoseOwners()
	{
		var (runner, harness) = await Load();
		using (runner)
		{
			harness.Attack();
			AssertInt((int)harness.Player.ActionGate.CurrentPhase).IsEqual((int)ActorActionPhase.WindUp);
			AssertBool(harness.RequestHeroGuard(true)).IsTrue();
			AssertBool(harness.Player.AttackController.IsAttacking).IsFalse();
			await PhysicsFrames(runner, 4);
			AssertBool(harness.Player.GuardComponent.IsGuarding).IsTrue();
			harness.RequestHeroGuard(false);
			AssertBool(harness.Player.ActionGate.IsBusy).IsTrue();
			AssertBool(harness.RequestHeroGuard(true)).IsFalse();
			harness.RequestHeroGuard(false);
			await PhysicsFrames(runner, 14);
			AssertBool(harness.Player.ActionGate.IsBusy).IsFalse();
			AssertBool(harness.Player.GetNode<CombatAnimationComponent>("CombatAnimationComponent").IsPlaying).IsFalse();
		}
	}

	[TestCase]
	public async Task DodgeTravelsAuthoredDistanceAndDoesNotResumeStaleInputDuringRecovery()
	{
		var (runner, harness) = await Load();
		using (runner)
		{
			harness.Player.InputController.SetPhysicsProcess(false);
			harness.PracticeTarget.Position = new Vector3(5, 0, -5);
			await PhysicsFrames(runner, 2);
			harness.Player.MovementComponent.SetInputDirection(Vector3.Right);
			// Keep a measurable recovery window for this displacement/ownership regression.
			harness.Player.DodgeComponent.DodgeDef = (DodgeDefinition)harness.Player.DodgeComponent.DodgeDef.Duplicate(true);
			harness.Player.DodgeComponent.DodgeDef.RecoveryDuration = .1f;
			Vector3 start = harness.Player.GlobalPosition;
			AssertBool(harness.RequestHeroDodge(Vector3.Forward)).IsTrue();
			int framesIntoRecovery = Mathf.CeilToInt((harness.Player.DodgeComponent.DodgeDef.TravelDuration + .05f) * Engine.PhysicsTicksPerSecond);
			await PhysicsFrames(runner, framesIntoRecovery);
			AssertBool(harness.Player.DodgeComponent.IsDodging).IsTrue();
			AssertFloat(harness.Player.GlobalPosition.X).IsEqualApprox(start.X, .01);
			AssertFloat(start.Z - harness.Player.GlobalPosition.Z).IsEqualApprox(harness.Player.DodgeComponent.DodgeDef.Distance, .11);
			AssertFloat(new Vector2(harness.Player.Velocity.X, harness.Player.Velocity.Z).Length()).IsEqualApprox(0, .01);
		}
	}

	[TestCase]
	public async Task SwappingShieldsWithTheSameDefinitionStillCancelsHeldGuard()
	{
		var (runner, harness) = await Load();
		using (runner)
		{
			AssertBool(harness.RequestHeroGuard(true)).IsTrue();
			var replacement = ItemFactory.Create(TestFactories.Load<Armor>("res://scenes/items/armor/shield/shield_wooden.tres"));
			AssertBool(harness.Player.Inventory.TryAdd(replacement).Success).IsTrue();
			var slot = harness.Player.Inventory.Items.First(entry => ReferenceEquals(entry.Item, replacement));
			harness.Player.Inventory.Equip(slot, EquipmentSlot.ShieldHand);
			AssertBool(harness.Player.GuardComponent.IsGuarding).IsFalse();
			AssertBool(harness.Player.GuardComponent.ParryRearmRemaining > 0).IsTrue();
			AssertBool(harness.Player.ActionGate.IsBusy).IsFalse();
		}
	}

	[TestCase]
	public async Task DefinitionRemovalCancelsGuardAndRetainsRearm()
	{
		var (runner, harness) = await Load();
		using (runner)
		{
			AssertBool(harness.RequestHeroGuard(true)).IsTrue();
			float rearm = harness.Player.GuardComponent.ParryRearmRemaining;
			harness.Player.GuardComponent.ApplyGuardDefinition(null);
			await PhysicsFrames(runner, 2);
			AssertBool(harness.Player.GuardComponent.IsGuarding).IsFalse();
			AssertBool(harness.Player.ActionGate.IsBusy).IsFalse();
			AssertBool(harness.Player.GuardComponent.ParryRearmRemaining > 0).IsTrue();
			AssertBool(harness.Player.GuardComponent.ParryRearmRemaining <= rearm).IsTrue();
		}
	}

	[TestCase]
	public async Task SaveRoundTripRestoresActualNeutralLockoutWithoutDodgeImmunity()
	{
		var (runner, harness) = await Load();
		using (runner)
		{
			AssertBool(harness.RequestHeroDodge(Vector3.Forward)).IsTrue();
			await PhysicsFrames(runner, 4);
			var state = PlayerSaveCodec.CaptureActions(harness.Player);
			AssertFloat(state.RecoveryLockoutRemaining).IsEqualApprox(harness.Player.DodgeComponent.RecoveryRemaining, .001);
			var restored = JsonSerializer.Deserialize<PlayerActionSaveData>(JsonSerializer.Serialize(state));
			harness.Player.MovementComponent.Push(Vector3.Right, 3);
			PlayerSaveCodec.ApplyActions(harness.Player, restored);
			AssertBool(harness.Player.MovementComponent.IsPushed).IsFalse();
			AssertBool(harness.Player.DodgeComponent.IsDodging).IsFalse();
			AssertBool(harness.Player.ActionGate.IsStaggered).IsTrue();
			AssertFloat(harness.Player.ActionGate.StaggerRemaining).IsEqualApprox(state.RecoveryLockoutRemaining, .001);
			// The player's dodge spends one of two charges; the charge and its recharge survive the round trip.
			AssertInt(state.DodgeChargesRemaining).IsEqual(1);
			AssertInt(harness.Player.DodgeComponent.ChargesRemaining).IsEqual(1);
			AssertFloat(harness.Player.DodgeComponent.RechargeRemaining).IsEqualApprox(state.DodgeRechargeRemaining, .001);
			AssertFloat(harness.Player.DodgeComponent.IntervalRemaining).IsEqualApprox(state.DodgeIntervalRemaining, .001);
		}
	}

	[TestCase]
	public async Task TraceContainsCorrelatedCommandsDamageRollsAndOutcomes()
	{
		var (runner, harness) = await Load();
		using (runner)
		{
			AssertBool(harness.ExecuteCommand("attack")).IsTrue();
			await PhysicsFrames(runner, 35);
			using var json = JsonDocument.Parse(harness.Recorder.RecentRecordsJson);
			var events = json.RootElement.EnumerateArray().ToArray();
			AssertBool(events.Any(e => e.GetProperty("event").GetString() == "harness.command")).IsTrue();
			AssertBool(events.Any(e => e.GetProperty("event").GetString() == "actor.state")).IsTrue();
			var contact = events.First(e => e.GetProperty("event").GetString() == "attack.contact");
			var resolution = events.First(e => e.GetProperty("event").GetString() == "damage.resolved");
			AssertString(contact.GetProperty("data").GetProperty("execution").GetRawText())
				.IsEqual(resolution.GetProperty("data").GetProperty("execution").GetRawText());
			AssertBool(resolution.GetProperty("data").TryGetProperty("armor_reduction", out _)).IsTrue();
			AssertInt(resolution.GetProperty("schema").GetInt32()).IsEqual(1);
		}
	}

	[TestCase]
	public async Task AuthoredMovingGuardStrafesWithFixedFacingAndStopsDuringRelease()
	{
		var (runner, harness) = await Load();
		using (runner)
		{
			harness.Player.InputController.SetPhysicsProcess(false);
			var definition = (GuardDefinition)harness.Player.GuardComponent.GuardDef.Duplicate(true);
			definition.MovementSpeedMultiplier = .5f;
			harness.Player.GuardComponent.ApplyGuardDefinition(definition);
			AssertBool(harness.RequestHeroGuard(true)).IsTrue();
			Vector3 start = harness.Player.GlobalPosition;
			harness.Player.MovementComponent.SetInputDirection(Vector3.Right);
			await PhysicsFrames(runner, 5);
			AssertBool(harness.Player.GlobalPosition.X > start.X).IsTrue();
			AssertVector(harness.Player.MovementComponent.LookAtDirection).IsEqual(Vector3.Forward);
			harness.RequestHeroGuard(false);
			await PhysicsFrames(runner, 2);
			AssertFloat(harness.Player.Velocity.X).IsEqualApprox(0, .001);
		}
	}

	/// <summary>Armor absorbs physical hits only: an elemental missile lands in full however heavy the armor.</summary>
	[TestCase]
	public async Task ElementalProjectileIgnoresArmor()
	{
		var (runner, harness) = await Load();
		using (runner)
		{
			var enemy = TestFactories.SpawnHarnessMonster(harness, TestFactories.WarriorScene);
			enemy.HurtBoxComponent.Armor = 100;
			await PhysicsFrames(runner, 4);
			float before = enemy.HealthComponent.CurrentHealth;
			var projectile = TestFactories.Load<PackedScene>("res://scenes/attacks/projectile.tscn").Instantiate<Projectile>();
			runner.Scene().AddChild(projectile);
			projectile.Element = DamageElement.Fire;
			projectile.Initialize(Vector3.Up, Vector3.Forward, 10, 10, new AttackStats(5, 5, 0),
				harness.Player, AttackDefenseTraits.None);
			await PhysicsFrames(runner, 18);
			AssertFloat(enemy.HealthComponent.CurrentHealth).IsEqualApprox(before - 5, .001);
		}
	}

	[TestCase]
	public async Task UndefendableProjectileBypassesAnActiveGuard()
	{
		var (runner, harness) = await Load();
		using (runner)
		{
			var enemy = TestFactories.SpawnHarnessMonster(harness, TestFactories.WarriorScene);
			enemy.HurtBoxComponent.Armor = 0; // the guard is under test, not the armor roll
			AssertInt((int)enemy.GuardComponent.TryBeginGuard(Vector3.Back)).IsEqual((int)DefenseRequestResult.Success);
			await PhysicsFrames(runner, 4);
			float before = enemy.HealthComponent.CurrentHealth;
			var projectile = TestFactories.Load<PackedScene>("res://scenes/attacks/projectile.tscn").Instantiate<Projectile>();
			runner.Scene().AddChild(projectile);
			projectile.Initialize(Vector3.Up, Vector3.Forward, 10, 10, new AttackStats(5, 5, 0),
				harness.Player, AttackDefenseTraits.None);
			await PhysicsFrames(runner, 18);
			AssertFloat(enemy.HealthComponent.CurrentHealth).IsEqualApprox(before - 5, .001);
		}
	}

	[TestCase]
	public async Task GuardUsesAcceptedDefinitionSnapshotAndDoesNotMutateAnimationLooping()
	{
		var (runner, harness) = await Load();
		using (runner)
		{
			var guard = harness.Player.GuardComponent;
			var definition = (GuardDefinition)guard.GuardDef.Duplicate(true);
			float expectedDamage = 40 * definition.DamageMultiplier;
			guard.ApplyGuardDefinition(definition);
			var clip = harness.Player.GetNode<AnimationPlayer>("Pivot/Character/AnimationPlayer").GetAnimation(definition.AnimationProfile.GuardHoldClip);
			var loop = clip.LoopMode;
			AssertBool(harness.RequestHeroGuard(true)).IsTrue();
			definition.RaiseDuration = 100;
			definition.DamageMultiplier = .9f;
			await PhysicsFrames(runner, 4);
			harness.Player.HurtBoxComponent.Armor = 0;
			var resolution = harness.Player.HurtBoxComponent.ResolveDamage(new DamageContext
			{
				Amount = 40, IncomingDirection = Vector3.Back,
				Faction = DamageSourceFlags.Enemy, DefenseTraits = AttackDefenseTraits.Guardable,
			});
			AssertInt((int)resolution.Outcome).IsEqual((int)DamageOutcome.Blocked);
			AssertFloat(resolution.Amount).IsEqualApprox(expectedDamage, .001);
			AssertInt((int)clip.LoopMode).IsEqual((int)loop);
		}
	}

	[TestCase]
	public void TypedDamageRetainsExplicitRngAndStaleParryCannotInterruptANewerExecution()
	{
		using var actor = new Node3D();
		using var health = new HealthComponent();
		health.SetHealth(100, 100);
		using var hurtbox = new HurtBoxComponent { HealthComponent = health, Armor = 10, DamageFilter = DamageSourceFlags.All };
		using var first = new RandomNumberGenerator { Seed = 123 };
		using var second = new RandomNumberGenerator { Seed = 123 };
		float expectedArmor = second.RandfRange(0, 10);
		var context = new DamageContext { Amount = 20, Random = first, Faction = DamageSourceFlags.Player };
		AssertFloat(hurtbox.ResolveDamage(context).Amount).IsEqualApprox(20 - expectedArmor, .001);
		using var gate = new ActorActionGateComponent();
		actor.AddChild(gate);
		using var controller = new AttackController { ActionGate = gate };
		actor.AddChild(controller);
		gate.TryAcquire(ActorActionKind.ItemUse, ActorActionPhase.Channeling, null, out _);
		using var defender = new CharacterBody3D();
		using var defenderGate = new ActorActionGateComponent();
		using var definition = new GuardDefinition();
		using var guard = new GuardComponent { Actor = defender, ActionGate = defenderGate, GuardDef = definition };
		guard.TryBeginGuard(Vector3.Forward);
		guard._PhysicsProcess(.05);
		hurtbox.RegisterDefenseEvaluator(guard);
		hurtbox.ResolveDamage(context with { DefenseTraits = AttackDefenseTraits.Guardable | AttackDefenseTraits.Parryable,
			IncomingDirection = Vector3.Back, OwnerNode = actor, SourceNode = controller, ExecutionId = new AttackIdentity(1, 999) });
		AssertInt((int)gate.CurrentKind).IsEqual((int)ActorActionKind.ItemUse);
	}
}
