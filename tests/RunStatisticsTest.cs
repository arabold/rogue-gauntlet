namespace RogueGauntlet.Tests;

using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// A run records what its hero does and suffers, in the gameplay scene and on the floor where it happened, and keeps it
/// through a save, a load and the hero's death.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class RunStatisticsTest
{
	private const string MainScene = "res://scenes/main/main.tscn";
	private const string Longsword = "res://scenes/items/weapons/longsword.tres";
	private const string Dagger = "res://scenes/items/weapons/dagger.tres";
	private const string Bloodthirst = "res://scenes/items/curse_profiles/bloodthirst.tres";
	private const string Rat = "rat";
	private const int Slot = 1;
	private const ulong Seed = 4242;

	/// <summary>A new run on its first floor, emptied of monsters, with a sturdy hero no input moves.</summary>
	private static async Task<(ISceneRunner Runner, Level Level, Player Hero)> BeginRun(string characterClass)
	{
		GameSession.Instance.BeginRun(Slot, characterClass, Seed);
		var runner = TestFactories.LoadScene(MainScene);
		await TestFactories.AwaitPhysicsFrames(runner, 5);
		var level = runner.Scene().GetNode<Level>("Level");
		TestFactories.RemoveFloorMonsters(level);
		var hero = (Player)level.GetTree().GetFirstNodeInGroup("player");
		hero.InputController.SetPhysicsProcess(false);
		await TestFactories.AwaitPhysicsUntil(runner, () => !hero.IsPerformingAction && LoadingScreen.Instance?.IsCovering != true, 5);
		await TestFactories.AwaitPhysicsSeconds(runner, 1.5f);
		hero.HealthComponent.SetHealth(400, 400);
		hero.HurtBoxComponent.Armor = 0;
		return (runner, level, hero);
	}

	/// <summary>A rat with 50 health that stands still <paramref name="distance"/> in front of the hero.</summary>
	private static async Task<EnemyBase> PlaceRat(ISceneRunner runner, Level level, Player hero, float distance = 1.3f)
	{
		var rat = TestFactories.SpawnCombatMonster(level, Vector3.Zero, "Rat", TestFactories.RatScene);
		Vector3 forward = hero.MovementComponent.LookAtDirection;
		rat.GlobalPosition = hero.GlobalPosition + forward * distance;
		rat.ResetPhysicsInterpolation();
		TestFactories.PrepareCombatMonster(rat);
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		return rat;
	}

	private static async Task Swing(ISceneRunner runner, Player hero)
	{
		hero.MeleeAttack();
		AssertBool(hero.AttackController.IsAttacking).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !hero.IsPerformingAction, 5);
	}

	/// <summary>A monster's hit of <paramref name="damage"/> on the hero, as part of <paramref name="attack"/> if given.</summary>
	private static void Hurt(Player hero, EnemyBase monster, float damage, AttackIdentity attack = default,
		DamageDeliveryKind kind = DamageDeliveryKind.DirectMelee, AttackDefenseTraits traits = AttackDefenseTraits.None) =>
		hero.HurtBoxComponent.ResolveDamage(new DamageContext
		{
			SourceNode = monster, OwnerNode = monster, Credit = DamageCredit.Of(monster), Faction = DamageSourceFlags.Enemy,
			ExecutionId = attack, Amount = damage, DeliveryKind = kind, BypassArmor = true, DefenseTraits = traits,
		});

	private static string Json(RunStatistics statistics) => JsonSerializer.Serialize(statistics);

	/// <summary>
	/// Each swing counts for the weapons that made it, whether or not it hits; a hit counts the health it really took; a
	/// curse's price is damage taken. Saving and loading keeps every number, and time and distance go on from there.
	/// </summary>
	[TestCase]
	public async Task AFightIsTalliedByWeaponMonsterAndCurseAndSurvivesALoad()
	{
		using var saves = new ScratchSaves();
		var (runner, level, hero) = await BeginRun("barbarian");
		using var scope = runner;
		var floor = level.Run.Statistics.Floor(1);
		foreach (var worn in new[] { EquipmentSlot.WeaponHand, EquipmentSlot.ShieldHand })
			if (hero.Inventory.EquippedItems[worn] != null) hero.Inventory.Unequip(worn);
		TestFactories.Equip(hero, TestFactories.Load<Item>(Longsword), EquipmentSlot.WeaponHand);
		var sword = hero.Inventory.EquippedWeapon;

		await Swing(runner, hero);
		AssertInt(floor.Attacks).IsEqual(1);
		AssertInt(floor.AttacksLanded).IsEqual(0);

		var rat = await PlaceRat(runner, level, hero);
		await Swing(runner, hero);
		float first = 50 - rat.HealthComponent.CurrentHealth;
		AssertFloat(first).IsGreater(0);

		TestFactories.Equip(hero, TestFactories.Load<Item>(Dagger), EquipmentSlot.ShieldHand);
		var dagger = hero.Inventory.EquippedOffhandWeapon;
		sword.Curse = TestFactories.Load<CurseProfile>(Bloodthirst);
		rat.HealthComponent.CurrentHealth = 1;
		float before = hero.HealthComponent.CurrentHealth;
		await Swing(runner, hero);
		AssertBool(rat.IsDead).IsTrue();

		var main = floor.Weapons[sword.InstanceId];
		AssertString(main.Definition).IsEqual(Longsword);
		AssertObject((main.Uses, main.Landed, main.Kills)).IsEqual((3, 2, 1));
		AssertFloat(main.Total).IsEqualApprox(first + 1, 0.01);
		AssertObject((floor.Weapons[dagger.InstanceId].Uses, floor.Weapons[dagger.InstanceId].Landed)).IsEqual((1, 1));
		AssertObject((floor.Attacks, floor.AttacksLanded)).IsEqual((3, 2));
		var dealt = floor.MonsterDealt[Rat];
		AssertObject((dealt.Hits, dealt.Kills)).IsEqual((2, 1));
		AssertFloat(dealt.Total).IsEqualApprox(first + 1, 0.01);
		AssertFloat(dealt.Max).IsEqualApprox(first, 0.01f);
		AssertFloat(floor.OtherTaken["bloodthirst"].Total).IsEqualApprox(before - hero.HealthComponent.CurrentHealth, 0.01);
		AssertBool(floor.SecondsInCombat > 0 && floor.SecondsInCombat < floor.Seconds).IsTrue();

		GameSession.Instance.Notification((int)Node.NotificationWMCloseRequest);
		var saved = SaveService.Load(Slot);
		AssertString(Json(saved.Statistics)).IsEqual(Json(level.Run.Statistics));
		AssertFloat(SaveService.ToMetadata(Slot, saved).Statistics.TotalSeconds()).IsEqualApprox(floor.Seconds, 0.001);
	}

	/// <summary>
	/// A dodge counts as threatened by an attack under way and as successful unless that attack hurts the hero; one with
	/// nothing about is only a dodge. Class moves and crystal spells are told apart from weapon attacks.
	/// </summary>
	[TestCase]
	public async Task DodgesAndClassMovesAreJudged()
	{
		using var saves = new ScratchSaves();
		var (runner, level, hero) = await BeginRun("mage");
		using var scope = runner;
		var floor = level.Run.Statistics.Floor(1);
		async Task Dodge()
		{
			AssertObject(hero.DodgeComponent.TryDodge(Vector3.Forward)).IsEqual(DefenseRequestResult.Success);
			await TestFactories.AwaitPhysicsUntil(runner, () => !hero.IsPerformingAction && !hero.DodgeComponent.IsDodging, 3);
			await TestFactories.AwaitPhysicsUntil(runner, () => hero.DodgeComponent.CooldownRemaining <= 0, 10);
		}

		await Dodge();
		AssertObject((floor.Dodges, floor.DodgesThreatened)).IsEqual((1, 0));

		var rat = await PlaceRat(runner, level, hero, 5);
		var bite = rat.Definition.Behavior.Combat.Actions.OfType<MonsterAttackAction>().First();
		AttackIdentity StartBite()
		{
			AssertBool(rat.AttackController.TryPrepareAttack(bite.Attack, bite.Style, 3, out var attack)
				&& rat.AttackController.StartAttack(attack, new AttackStats(5, 5, 0), 0)).IsTrue();
			return rat.AttackController.CurrentExecutionId;
		}
		StartBite();
		await Dodge();
		AssertObject((floor.DodgesThreatened, floor.DodgesSuccessful)).IsEqual((1, 1));
		await TestFactories.AwaitPhysicsUntil(runner, () => !rat.AttackController.IsAttacking, 5);
		var hit = StartBite();
		await Dodge();
		AssertInt(floor.DodgesSuccessful).IsEqual(2);
		Hurt(hero, rat, 5, hit);
		AssertObject((floor.Dodges, floor.DodgesThreatened, floor.DodgesSuccessful)).IsEqual((3, 2, 1));

		int attacks = floor.Attacks;
		TestFactories.PlaceAt(rat, hero.GlobalPosition + Vector3.Forward * 1.5f);
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		AssertBool(hero.ActionManager.TryPerformClassAction()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !hero.IsPerformingAction, 5);
		AssertObject((floor.ClassMoves[hero.ClassAction.Action.MeansId].Uses, floor.Attacks - attacks, floor.Spells.Count)).IsEqual((1, 0, 0));
	}

	/// <summary>
	/// The fallen run's record names the killer and already holds the lethal hit, without overkill. Ticks add to a total but
	/// are no hits. Damage further back than the last seconds is left out of the report.
	/// </summary>
	[TestCase]
	public async Task TheRecordOfAFallenRunHoldsTheLethalHitAndItsCauses()
	{
		using var saves = new ScratchSaves();
		var (runner, level, hero) = await BeginRun("knight");
		using var scope = runner;
		var rat = await PlaceRat(runner, level, hero, 6);

		Hurt(hero, rat, 40);
		await TestFactories.AwaitPhysicsSeconds(runner, 11);
		hero.HealthComponent.CurrentHealth = 60;
		Hurt(hero, rat, 20);
		Hurt(hero, rat, 5, kind: DamageDeliveryKind.Status);
		float left = hero.HealthComponent.CurrentHealth;
		Hurt(hero, rat, 500);
		AssertBool(hero.IsDead).IsTrue();

		var record = SaveService.Load(Slot);
		AssertObject(record.Outcome).IsEqual(RunOutcome.Died);
		var death = record.Statistics.Death;
		AssertObject((death.Cause, death.SourceId, death.Depth, death.ByLastingEffect)).IsEqual((DamageCause.Monster, Rat, 1u, false));
		AssertInt(death.Recent.Count).IsEqual(1);
		AssertFloat(death.Recent[0].Damage).IsEqualApprox(60, 0.01);
		AssertString(record.Statistics.MonsterNames[Rat]).IsEqual("Plague Rat");
		var taken = record.Statistics.Floors[1].MonsterTaken[Rat];
		AssertObject((taken.Hits, taken.Kills)).IsEqual((3, 1));
		AssertFloat(taken.Total).IsEqualApprox(100, 0.01);
		AssertFloat(taken.Max).IsEqualApprox(Mathf.Max(40, left), 0.01f);

		// What follows the death changes nothing.
		hero.Stats.AddGold(7, GoldReason.Found);
		hero.Stats.PayGold(7, GoldReason.Stolen);
		await TestFactories.AwaitPhysicsFrames(runner, 5);
		AssertString(Json(level.Run.CaptureStatistics())).IsEqual(Json(record.Statistics));
	}

	private sealed class BlockEverything : IDefenseEvaluator
	{
		public bool TryEvaluate(in DamageContext contact, out DefenseEvaluation evaluation)
		{
			evaluation = new DefenseEvaluation(DamageOutcome.Blocked, 0, false, true);
			return true;
		}
	}

	/// <summary>
	/// Danger survived is a close call, once until the hero recovers; the one they die in is not. A blocked hit, healing,
	/// time held, items, rooms and chests are counted, and an item dropped and taken back is not acquired twice.
	/// </summary>
	[TestCase]
	public async Task DefensesHealingItemsAndExplorationAreCounted()
	{
		using var saves = new ScratchSaves();
		var (runner, level, hero) = await BeginRun("knight");
		using var scope = runner;
		var floor = level.Run.Statistics.Floor(1);
		var rat = await PlaceRat(runner, level, hero, 6);

		var block = new BlockEverything();
		hero.HurtBoxComponent.RegisterDefenseEvaluator(block);
		Hurt(hero, rat, 5, traits: AttackDefenseTraits.Guardable);
		hero.HurtBoxComponent.UnregisterDefenseEvaluator(block);
		AssertInt(floor.HitsBlocked).IsEqual(1);

		hero.HealthComponent.CurrentHealth = 60;
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		hero.HealthComponent.CurrentHealth = 40;
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		AssertInt(floor.CloseCalls).IsEqual(1);
		AssertFloat(floor.LowestHealth).IsEqualApprox(40f / hero.HealthComponent.MaxHealth, 0.001f);

		var potion = ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/potions/potion_healing_small.tres"));
		int acquired = floor.ItemsAcquired;
		double restored = floor.HealthRestored;
		AssertBool(hero.InventoryController.PickupItem(potion)).IsTrue();
		AssertInt(floor.ItemsAcquired - acquired).IsEqual(1);
		hero.InventoryController.TryUse(hero.Inventory.Items.First(slot => slot?.Item?.DefinitionPath == potion.DefinitionPath));
		await TestFactories.AwaitPhysicsUntil(runner, () => floor.HealthRestored > restored, 8);
		AssertObject((floor.HealingItemsUsed, floor.ItemsUsed[potion.DefinitionPath])).IsEqual((1, 1));

		acquired = floor.ItemsAcquired;
		var dagger = ItemFactory.Create(TestFactories.Load<Item>(Dagger));
		SignalBus.EmitItemPickedUp(hero, dagger, 1);
		SignalBus.EmitItemDropped(hero, dagger, 1);
		SignalBus.EmitItemPickedUp(hero, dagger, 1);
		AssertInt(floor.ItemsAcquired - acquired).IsEqual(1);

		hero.HealthComponent.CurrentHealth = 300;
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		hero.BuffController.ApplyBuff(new StateEffect { State = ActorState.Stunned, Seconds = 1 });
		await TestFactories.AwaitPhysicsSeconds(runner, 1.5f);
		AssertFloat(floor.SecondsHeld).IsBetween(0.8, 1.2);

		int entered = floor.RoomsEntered;
		AssertInt(entered).IsGreater(0);
		var room = level.Floor.Rooms.First(candidate => !floor.EnteredRoomIds.Contains(candidate.Id));
		Vector3 home = hero.GlobalPosition;
		foreach (var spot in new[] { level.Floor.Map.TileToWorld(room.Tiles.First()), home })
		{
			TestFactories.PlaceAt(hero, spot);
			await TestFactories.AwaitPhysicsFrames(runner, 2);
		}
		AssertInt(floor.RoomsEntered).IsEqual(entered + 1);
		var chest = level.FindChildren("*", "", true, false).OfType<Chest>().First(candidate => !candidate.IsOpen);
		level.Run.CaptureStatistics();
		int opened = floor.ChestsOpened;
		chest.IsOpen = true;
		level.Run.CaptureStatistics();
		AssertInt(floor.ChestsOpened).IsEqual(opened + 1);
		AssertInt(floor.Chests).IsGreaterEqual(floor.ChestsOpened);
		AssertObject((floor.LevelOnArrival, floor.LevelOnDeparture)).IsEqual((1, hero.Stats.XpLevel));

		hero.HealthComponent.CurrentHealth = 30;
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		AssertInt(floor.CloseCalls).IsEqual(2);
		Hurt(hero, rat, 500);
		var fallen = SaveService.Load(Slot).Statistics.Floors[1];
		AssertObject((fallen.CloseCalls, fallen.LowestHealth)).IsEqual((1, 0f));
	}

	/// <summary>
	/// A won run takes nothing more in, whatever happens while the Anchor breaks. A debug action marks the run, and the debug menu's
	/// page tells so.
	/// </summary>
	[TestCase]
	public async Task RecordingEndsWithVictoryAndDebugActionsMarkTheRun()
	{
		using var saves = new ScratchSaves();
		var (runner, level, hero) = await BeginRun("knight");
		using var scope = runner;
		var page = TestFactories.Tool<StatisticsTool>(runner.Scene());
		AssertBool(page.Rows().Any(row => row.Run == "yes") || level.Run.Statistics.DebugChanged).IsFalse();
		TestFactories.Tool<HeroTool>(runner.Scene()).Reset();
		AssertBool(level.Run.Statistics.DebugChanged).IsTrue();
		AssertBool(page.Rows().Any(row => row.Run == "yes")).IsTrue();

		var rat = await PlaceRat(runner, level, hero, 6);
		SignalBus.EmitRunVictory(hero);
		string won = Json(level.Run.Statistics);
		Hurt(hero, rat, 5);
		hero.HealthComponent.Heal(3);
		hero.Stats.AddGold(7, GoldReason.Found);
		await Swing(runner, hero);
		await TestFactories.AwaitPhysicsFrames(runner, 5);
		AssertString(Json(level.Run.CaptureStatistics())).IsEqual(won);
	}

	/// <summary>
	/// A reload forgets neither what the hero dropped or lost to a thief nor the danger they are in: taking an item back
	/// acquires nothing, and a death takes the close call off the floor where the danger began.
	/// </summary>
	[TestCase]
	public async Task LostItemsAndDangerAreRememberedAcrossAReload()
	{
		using var saves = new ScratchSaves();
		var dropped = ItemFactory.Create(TestFactories.Load<Item>(Dagger));
		var stolen = ItemFactory.Create(TestFactories.Load<Item>(Longsword));
		var (first, _, thrower) = await BeginRun("knight");
		using (first)
		{
			SignalBus.EmitItemDropped(thrower, dropped, 1);
			SignalBus.EmitItemStolen(thrower, stolen, 1, "Nymph");
			thrower.HealthComponent.SetHealth(5, 400);
			await TestFactories.AwaitPhysicsFrames(first, 3);
			GameSession.Instance.Notification((int)Node.NotificationWMCloseRequest);
		}
		GameSession.Instance.SceneChangeOverride = _ => { };
		GameSession.Instance.LoadGame(Slot);
		using var runner = TestFactories.LoadScene(MainScene);
		await TestFactories.AwaitPhysicsFrames(runner, 5);
		var level = runner.Scene().GetNode<Level>("Level");
		var hero = (Player)level.GetTree().GetFirstNodeInGroup("player");
		var statistics = level.Run.Statistics;
		var floor = statistics.Floor(1);
		int acquired = floor.ItemsAcquired;
		SignalBus.EmitItemPickedUp(hero, dropped, 1);
		SignalBus.EmitItemPickedUp(hero, stolen, 1);
		AssertInt(floor.ItemsAcquired).IsEqual(acquired);
		AssertObject((floor.CloseCalls, statistics.DangerDepth)).IsEqual((1, 1u));

		// As if the danger had begun on the floor below.
		statistics.Floor(2).CloseCalls = 1;
		statistics.DangerDepth = 2;
		hero.HealthComponent.TakeDamage(1000);
		AssertObject((floor.CloseCalls, statistics.Floor(2).CloseCalls)).IsEqual((1, 0));
	}

	/// <summary>A spotted secret counts as found, an opened one as opened even once it is shut; unsaved runs record too.</summary>
	[TestCase]
	public async Task SecretsAreFoundThenOpened()
	{
		using var saves = new ScratchSaves();
		GameSession.Instance.PrepareUnsavedFloor(Seed, 2, TestFactories.ProfileWithSecrets(1));
		using var runner = TestFactories.LoadScene(MainScene);
		await TestFactories.AwaitPhysicsFrames(runner, 5);
		var level = runner.Scene().GetNode<Level>("Level");
		TestFactories.RemoveFloorMonsters(level);
		(int Found, int Opened) Count()
		{
			var floor = level.Run.CaptureStatistics().Floors[2];
			AssertInt(floor.Secrets).IsGreater(1);
			return (floor.SecretsFound, floor.SecretsOpened);
		}
		var door = level.Floor.Doors.First(entry => entry.Door.Secret?.IsSecret == true && !entry.Door.IsDiscovered).Door;
		var before = Count();
		door.Secret.Restore(true);
		AssertObject(Count()).IsEqual((before.Found + 1, before.Opened));
		// Opened and shut between two counts, twice over.
		for (int i = 0; i < 2; i++)
		{
			door.Open();
			door.Shut();
		}
		AssertObject(Count()).IsEqual((before.Found + 1, before.Opened + 1));
	}
}
