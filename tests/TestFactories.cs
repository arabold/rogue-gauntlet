namespace RogueGauntlet.Tests;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;

/// <summary>
/// Shared factory, scene-runner, and scene-tree setups for tests.
/// </summary>
public static partial class TestFactories
{
	/// <summary>The looks rooms are built in. Tags compare by ID, so a tag made here equals the authored one.</summary>
	public static readonly WorldTag[] Looks = [Look("garrison"), Look("sewer"), Look("jungle"), Look("cathedral")];

	public static WorldTag Look(string id) => new() { Id = id, Kind = WorldTagKind.Look };
	public static WorldTag Motif(string id) => new() { Id = id, Kind = WorldTagKind.Motif };
	public static WorldTag RoomTag(string id) => new() { Id = id, Kind = WorldTagKind.Room };
	public static WorldTag RealmTag(string id) => new() { Id = id, Kind = WorldTagKind.Realm };
	/// <summary>A bare realm for synthetic atlases: its tag, a look and its floors.</summary>
	public static Realm Realm(string id, string look = "garrison", int floors = 5) =>
		new() { Id = id, Tag = RealmTag(id), Look = Look(look), FloorCount = floors };

	/// <summary>
	/// Load a scene for a runtime test; the caller owns (and may dispose) the runner. Suites share one engine and
	/// reload the same scenes back to back, so this first settles collected resources (see <see cref="ResourceCacheGuard"/>).
	/// </summary>
#pragma warning disable RS0030 // These wrappers are the only raw loads tests/BannedSymbols.txt allows.
	public static ISceneRunner LoadScene(string path) => ResourceCacheGuard.LoadProtected(() => ISceneRunner.Load(path, true));

	/// <summary>
	/// Load a resource after settling collected resources (see <see cref="ResourceCacheGuard"/>). Runtime tests load every
	/// resource through here, never <c>GD.Load</c> or <c>ResourceLoader.Load</c> directly (tests/BannedSymbols.txt
	/// enforces it): test cases reload by path what an earlier case just dropped, and a load that lands between the GC
	/// collecting that wrapper and its finalizer reads null, after which the finalizer aborts the engine and the run hangs.
	/// </summary>
	public static T Load<T>(string path, ResourceLoader.CacheMode cacheMode = ResourceLoader.CacheMode.Reuse) where T : class =>
		ResourceCacheGuard.LoadProtected(() => ResourceLoader.Load<T>(path, cacheMode: cacheMode));
#pragma warning restore RS0030

	public const string LevelScenePath = "res://scenes/levels/level.tscn";

	/// <summary>
	/// The authored level scene, settled and not generated yet: configure it, then <see cref="Regenerate"/> it (or call
	/// <see cref="Level.Generate"/> after setting the generator up by hand).
	/// </summary>
	public static async Task<(ISceneRunner Runner, Level Level)> LoadLevelScene()
	{
		ISceneRunner runner = LoadScene(LevelScenePath);
		await runner.SimulateFrames(2);
		return (runner, (Level)runner.Scene());
	}

	/// <summary>Generates <paramref name="level"/> in place as run <paramref name="seed"/>'s real floor at <paramref name="depth"/>.</summary>
	public static void Regenerate(Level level, ulong seed, uint depth, FloorProfile profileOverride = null)
	{
		GameSession.Instance.ResetLevelDebugState(depth);
		level.ConfigureGeneration(new RunState(seed), depth, null, null, profileOverride);
		level.Generate();
	}

	/// <summary>Every monster on <paramref name="level"/>'s floor right now.</summary>
	public static List<EnemyBase> Monsters(Level level) =>
		[.. level.GetTree().GetNodesInGroup(CombatAllegiance.EnemyGroup).OfType<EnemyBase>().Where(level.IsAncestorOf)];

	/// <summary>The gatekeeper of <paramref name="level"/>'s floor.</summary>
	public static EnemyBase Gatekeeper(Level level) =>
		Monsters(level).Single(enemy => enemy.GetMeta("persistent_id", "").AsString() == level.Encounters.GatekeeperId);

	/// <summary>Frees the generated floor's own monsters, which would wander into whatever the test stages.</summary>
	public static void RemoveFloorMonsters(Level level)
	{
		foreach (var enemy in Monsters(level)) enemy.QueueFree();
	}

	public const string LitTorch = "res://scenes/props/torch_mounted.tscn";
	public const string UnlitTorch = "res://scenes/props/furnishings/wall_torch_unlit.tscn";
	public const string RoomPoolPath = "res://scenes/levels/rooms/room_pool.tres";
	/// <summary>The plate trap profiles the level places in its trap slots.</summary>
	private static readonly string[] TriggeredTrapPaths =
	[
		"res://scenes/props/traps/triggered/dart_plate.tres",
		"res://scenes/props/traps/triggered/fire_plate.tres",
		"res://scenes/props/traps/triggered/dart_plate_hold.tres",
	];
	/// <summary>The profile the level prices encounters with, for tests that call a realm factory without a level.</summary>
	public const string ThreatProfilePath = "res://scenes/levels/encounters/threat_profile.tres";
	/// <summary>Every monster pack the level draws from.</summary>
	public const string EncounterCatalogPath = "res://scenes/levels/encounters/encounter_catalog.tres";

	/// <summary>Instance a wall torch fixture, placed and turned for the test's layout; the caller adds it to a tree.</summary>
	public static Node3D Torch(string path = LitTorch, Vector3 position = default, float yaw = 0)
	{
		var torch = Load<PackedScene>(path).Instantiate<Node3D>();
		torch.Position = position;
		torch.RotateY(yaw);
		return torch;
	}

	/// <summary>Assert a torch fixture's flame and light are both shown, or both hidden, in the tree.</summary>
	public static void AssertTorchEffects(Node torch, bool visible)
	{
		var flame = torch.FindChild("Flame", true, false) ?? torch.FindChild("Fire", true, false);
		var light = torch.FindChild("FlickeringLight", true, false);
		Assertions.AssertBool(flame is Node3D { } fire && fire.IsVisibleInTree()).IsEqual(visible);
		Assertions.AssertBool(light is OmniLight3D { } omni && omni.IsVisibleInTree()).IsEqual(visible);
	}

	/// <summary>A hostile cast by <paramref name="caster"/> at <paramref name="power"/>, as an offensive spell source prepares it.</summary>
	public static SpellCastContext CastContext(Node3D caster, SpellPower power) => new(caster, null, SpellTargetIntent.Hostile, power);

	/// <summary>
	/// Give <paramref name="actor"/> private copies of its definition, behavior and combat profile, so a test can change
	/// them without touching the cached Resources every suite shares. Call before the actor enters the tree.
	/// </summary>
	public static EnemyCombatProfile UsePrivateCombatProfile(EnemyBase actor)
	{
		actor.Definition = (MonsterDefinition)actor.Definition.Duplicate();
		actor.Definition.Behavior = (EnemyBehaviorProfile)actor.Definition.Behavior.Duplicate();
		actor.Definition.Behavior.Combat = (EnemyCombatProfile)actor.Definition.Behavior.Combat.Duplicate();
		return actor.Definition.Behavior.Combat;
	}

	/// <summary>
	/// The monster of <paramref name="scenePath"/> alone with the standing hero in the combat harness, <paramref name="distance"/>
	/// away and facing it, AI off, with a private combat profile holding only the action named <paramref name="action"/>, so
	/// an attack request can only start that one.
	/// </summary>
	public static async Task<(CombatHarness Harness, EnemyBase Monster)> StageMonsterWithAction(ISceneRunner runner, string scenePath, string action, float distance)
	{
		var harness = await SettleCombatHarness(runner);
		MovePracticeTargetAway(harness);
		var hero = harness.Player;
		hero.InputController.SetPhysicsProcess(false);
		var monster = Load<PackedScene>(scenePath).Instantiate<EnemyBase>();
		var combat = UsePrivateCombatProfile(monster);
		combat.Actions = [.. combat.Actions.Where(candidate => candidate.ResourceName == action)];
		monster.Definition.Behavior.InitialAction = EnemyAction.None;
		monster.EnemyBehaviorComponent.AIEnabled = false;
		monster.Position = hero.Position + Vector3.Back * distance;
		runner.Scene().AddChild(monster);
		monster.DeathComponent.RewardsEnabled = false;
		// Snap the facing: a large actor would take two seconds to turn round.
		monster.MovementComponent.SetLookAtDirection(hero.GlobalPosition - monster.GlobalPosition);
		monster.EnemyBehaviorComponent.SetTarget(hero);
		await AwaitPhysicsFrames(runner, 2);
		Assertions.AssertBool(monster.DefinitionValid).OverrideFailureMessage($"{scenePath} must pass monster validation").IsTrue();
		return (harness, monster);
	}

	/// <summary>Load the combat harness scene; tests opt out of its interactive Invulnerable/UnlimitedMana defaults unless <paramref name="keepHeroDebugDefaults"/> is true.</summary>
	public static ISceneRunner LoadCombatHarness(bool keepHeroDebugDefaults = false)
	{
		var runner = LoadScene("res://scenes/debug/combat/combat_harness.tscn");
		if (!keepHeroDebugDefaults)
		{
			var hero = Tool<HeroTool>(runner.Scene());
			hero.Invulnerable = false;
			hero.UnlimitedMana = false;
		}
		return runner;
	}

	/// <summary>Let a loaded combat harness finish its first frames and return its controller.</summary>
	public static async Task<CombatHarness> SettleCombatHarness(ISceneRunner runner, uint frames = 3)
	{
		await runner.SimulateFrames(frames);
		return runner.Scene().GetNode<CombatHarness>("Instructions");
	}

	/// <summary>The combat harness with the hero standing still (input off) and the practice target out of the way.</summary>
	public static async Task<(ISceneRunner Runner, CombatHarness Harness)> LoadQuietHarness()
	{
		var runner = LoadCombatHarness();
		var harness = await SettleCombatHarness(runner, 4);
		harness.Player.InputController.SetPhysicsProcess(false);
		MovePracticeTargetAway(harness);
		return (runner, harness);
	}

	public const string MinionScene = "res://scenes/enemies/skeleton/skeleton_minion.tscn";
	public const string WarriorScene = "res://scenes/enemies/skeleton/skeleton_warrior.tscn";
	public const string CrossbowScene = "res://scenes/enemies/skeleton/skeleton_crossbow.tscn";
	public const string MageScene = "res://scenes/enemies/skeleton/skeleton_mage.tscn";
	public const string WardenScene = "res://scenes/enemies/forsaken_warden/forsaken_warden.tscn";
	public const string RatScene = "res://scenes/enemies/rat/rat.tscn";

	/// <summary>
	/// Spawn one authored monster through the harness's spawn command (AI off, facing the hero), then place it
	/// <paramref name="distance"/> metres in front of the hero on that same line. The command names the scene by path, so
	/// adding a monster never changes which monster a test fights.
	/// </summary>
	public static EnemyBase SpawnHarnessMonster(CombatHarness harness, string scenePath, float distance = 2)
	{
		if (!harness.ExecuteCommand("spawn", scenePath)) throw new InvalidOperationException($"The combat harness could not spawn {scenePath}.");
		var monster = harness.Monster;
		monster.Position = harness.Player.Position + Vector3.Forward * distance;
		monster.ResetPhysicsInterpolation();
		return monster;
	}

	/// <summary>
	/// The combat harness with the hero standing still (input off) and one monster <paramref name="distance"/> ahead
	/// (<see cref="SpawnHarnessMonster"/>), deciding for itself unless <paramref name="ai"/> is off.
	/// </summary>
	public static async Task<(ISceneRunner Runner, CombatHarness Harness, EnemyBase Monster)> StageHarnessMonster(string scenePath,
		float distance, bool ai = true)
	{
		var runner = LoadCombatHarness();
		var harness = await SettleCombatHarness(runner, 4);
		harness.Player.InputController.SetPhysicsProcess(false);
		var monster = SpawnHarnessMonster(harness, scenePath, distance);
		if (ai) harness.ExecuteCommand("automation", value: 1);
		await AwaitPhysicsFrames(runner, 2);
		return (runner, harness, monster);
	}

	/// <summary>The hero's own instance of a crystal's spell, found by its authored name; the debug menu casts the same one.</summary>
	public static T GetSpell<T>(CombatHarness harness, string name) where T : class, ICombatSpell
	{
		var spells = Tool<SpellCastTool>(harness.Arena);
		return (T)spells.Resolve(spells.Spells.Single(spell => spell.DisplayName == name));
	}

	/// <summary>The debug tool of type <typeparamref name="T"/> in the debug menu under <paramref name="scene"/>.</summary>
	public static T Tool<T>(Node scene) where T : DebugTool =>
		scene.FindChildren("*", nameof(HBoxContainer), true, false).OfType<DebugMenu>().Single().GetTool<T>();

	/// <summary>Presses the single entry of <paramref name="menu"/> that <paramref name="matches"/>, as a click on it would.</summary>
	public static void Press(PopupMenu menu, Func<int, bool> matches)
	{
		int index = Enumerable.Range(0, menu.ItemCount).Single(matches);
		menu.EmitSignal(PopupMenu.SignalName.IdPressed, menu.GetItemId(index));
	}

	/// <summary>Presses the entry of <paramref name="menu"/> labelled <paramref name="text"/>.</summary>
	public static void Press(PopupMenu menu, string text) => Press(menu, index => menu.GetItemText(index) == text);

	/// <summary>The hit test casts use: a steady 8 that never rolls a critical, so amounts are exact.</summary>
	public static readonly AttackStats SpellHit = new(8, 8, 0);

	/// <summary>A cast at <paramref name="level"/> with <see cref="SpellHit"/>.</summary>
	public static SpellPower SpellPower(int level) => new(level, SpellHit);

	/// <summary>Moves the arena's practice target out of spell range, so a test's own monsters are the only spell targets.</summary>
	public static void MovePracticeTargetAway(CombatHarness harness) => harness.PracticeTarget.Position = new Vector3(0, 0, -60);

	/// <summary>
	/// Puts a fresh copy of <paramref name="definition"/> in the hero's pack and equips it in <paramref name="hand"/>, light
	/// enough for any hero to carry: requirements have their own tests.
	/// </summary>
	public static void Equip(Player player, Item definition, EquipmentSlot hand)
	{
		var item = ItemFactory.Create(definition);
		if (item is EquipableItem gear) gear.RequiredStrength = gear.RequiredDexterity = gear.RequiredIntelligence = 0;
		EquipItem(player, item, hand);
	}

	/// <summary>Puts this very <paramref name="item"/> in the hero's pack and equips it in <paramref name="hand"/>.</summary>
	public static void EquipItem(Player player, Item item, EquipmentSlot hand)
	{
		Assertions.AssertBool(player.Inventory.TryAdd(item).Success).IsTrue();
		player.Inventory.Equip(player.Inventory.Items.First(entry => ReferenceEquals(entry.Item, item)), hand);
	}

	/// <summary>The amount a definition scale yields with <see cref="SpellHit"/>.</summary>
	public static float SpellAmount(float scale) => scale * SpellHit.MaxDamage;

	/// <summary>Casts a pooled spell as the player with <see cref="SpellHit"/> and a fixed seed.</summary>
	public static bool CastSpell(CombatHarness harness, string name, int level, ulong seed = 1) =>
		GetSpell<ICombatSpell>(harness, name).Cast(TestFactories.CastContext(harness.Player, SpellPower(level)), new RandomNumberGenerator { Seed = seed });

	/// <summary>
	/// Waits until a level-one area cast has swept its whole area: its delay plus the time its visual's front takes
	/// to cross the radius.
	/// </summary>
	public static Task AwaitAreaContact(ISceneRunner runner, PackedScene visualScene, float radius, float contactDelay = 0)
	{
		var visual = visualScene.Instantiate();
		var front = visual switch
		{
			IAreaSpellVisual area when area.ConfigureArea(1, radius) => area.Front,
			VisualEffectInstance effect => effect.Front,
			_ => AreaFront.Instant
		};
		visual.Free();
		return AwaitPhysicsSeconds(runner, contactDelay + front.Delay + front.Seconds);
	}

	/// <summary>
	/// Waits on physics ticks for <paramref name="seconds"/> of gameplay time, plus two ticks so the last one has run.
	/// For timed behavior (contacts, statuses, fades); settling a frame or two is <see cref="AwaitPhysicsFrames"/>.
	/// </summary>
	public static async Task AwaitPhysicsSeconds(ISceneRunner runner, float seconds)
	{
		var tree = runner.Scene().GetTree();
		ulong end = Engine.GetPhysicsFrames() + (ulong)Mathf.CeilToInt(seconds * Engine.PhysicsTicksPerSecond) + 2;
		while (Engine.GetPhysicsFrames() < end) await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
	}

	/// <summary>
	/// Waits <paramref name="count"/> physics ticks: settles a scene for a frame or two, lets bodies a test just moved or
	/// added register with the physics space before a contact query reads it, and steps per-tick loops.
	/// </summary>
	public static Task AwaitPhysicsFrames(ISceneRunner runner, int count = 2) => AwaitPhysicsFrames(runner.Scene(), count);

	public static async Task AwaitPhysicsFrames(Node scene, int count = 2)
	{
		var tree = scene.GetTree();
		for (int i = 0; i < count; i++) await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
	}

	/// <summary>Waits on physics ticks until <paramref name="condition"/> holds, or fails after <paramref name="timeout"/> seconds.</summary>
	public static Task AwaitPhysicsUntil(ISceneRunner runner, Func<bool> condition, float timeout = 5) =>
		AwaitPhysicsUntil(runner.Scene(), condition, timeout);

	public static async Task AwaitPhysicsUntil(Node scene, Func<bool> condition, float timeout = 5)
	{
		var tree = scene.GetTree();
		ulong end = Engine.GetPhysicsFrames() + (ulong)Mathf.CeilToInt(timeout * Engine.PhysicsTicksPerSecond);
		while (!condition())
		{
			if (Engine.GetPhysicsFrames() >= end) throw new TimeoutException($"Condition not met within {timeout} s of physics time.");
			await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
		}
	}

	/// <summary>Waits out the one-second lock after a stair arrival, until the hero may take the stairs down.</summary>
	public static Task AwaitStairsUnlocked(ISceneRunner runner) =>
		AwaitPhysicsUntil(runner, () => GameSession.Instance.CanUseTransition(GameSession.LevelTravelDirection.Down), 1.5f);

	/// <summary>The ID of the pack a floor spawned <paramref name="monster"/> with.</summary>
	public static string PackOf(EnemyBase monster) => PackOf(monster.GetMeta("persistent_id").AsString());

	/// <summary>The ID of the pack <paramref name="spawn"/> places a member of.</summary>
	public static string PackOf(SpawnPoint spawn) => PackOf(spawn.PersistentId);

	/// <summary>The spawn points of the escort around <paramref name="generator"/>'s gatekeeper.</summary>
	public static SpawnPoint[] GatekeeperEscort(MapGenerator generator) =>
		[.. generator.EnemySpawnPoints.Where(spawn => PackOf(spawn) == generator.Floor.Encounter.GatekeeperId + ":escort")];

	private static string PackOf(string memberId) => memberId[..memberId.LastIndexOf(':')];

	/// <summary>Stands <paramref name="body"/> at <paramref name="point"/>'s spot on the ground, keeping its own height.</summary>
	public static void PlaceAt(Node3D body, Vector3 point)
	{
		body.GlobalPosition = point with { Y = body.GlobalPosition.Y };
		body.ResetPhysicsInterpolation();
	}

	/// <summary>A static box fixture on the selected collision layer.</summary>
	public static StaticBody3D Box(Vector3 position, Vector3 size, uint layer)
	{
		var body = new StaticBody3D { Position = position, CollisionLayer = layer, CollisionMask = 0 };
		body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
		return body;
	}

	/// <summary>The authored player's capsule and collision layers without input or gameplay components.</summary>
	public static CharacterBody3D CreatePlayerBody(PackedScene scene, Vector3 position)
	{
		var player = scene.Instantiate<CharacterBody3D>();
		var body = new CharacterBody3D { Position = position, CollisionLayer = player.CollisionLayer, CollisionMask = player.CollisionMask };
		body.AddChild(player.GetNode<CollisionShape3D>("CollisionShape3D").Duplicate());
		player.Free();
		return body;
	}

	/// <summary>Every damage outcome <paramref name="hero"/>'s hurtbox resolves from now on, in order.</summary>
	public static List<DamageOutcome> RecordOutcomes(Player hero) => RecordOutcomes(hero.HurtBoxComponent);

	/// <summary>Every damage outcome <paramref name="hurtBox"/> resolves from now on, in order.</summary>
	public static List<DamageOutcome> RecordOutcomes(HurtBoxComponent hurtBox)
	{
		var outcomes = new List<DamageOutcome>();
		hurtBox.DamageResolved += (outcome, _, _) => outcomes.Add((DamageOutcome)outcome);
		return outcomes;
	}

	/// <summary>AI context wired with <paramref name="actor"/>'s authored movement, perception, navigation, and behavior.</summary>
	public static EnemyContext EnemyContextFor(EnemyBase actor, Node3D target = null) =>
		new(actor, actor.MovementComponent, actor.EnemyBehaviorComponent.GetNode<PerceptionComponent>("Perception"),
			actor.EnemyBehaviorComponent.Navigation, actor.Definition.Behavior, _ => { }) { Target = target };

	/// <summary>Create an inert real monster for area-contact tests.</summary>
	public static EnemyBase SpawnCombatMonster(Node root, Vector3 position, string name,
		string scene = "res://scenes/enemies/skeleton/skeleton_minion.tscn")
	{
		var actor = Load<PackedScene>(scene).Instantiate<EnemyBase>();
		actor.Name = name; actor.Position = position; actor.EnemyBehaviorComponent.AIEnabled = false;
		root.AddChild(actor); actor.DeathComponent.LootTableComponent = null; actor.DeathComponent.Xp = 0;
		return actor;
	}

	/// <summary>Whether a mark (the Vulnerable state) is on <paramref name="actor"/>.</summary>
	public static bool IsMarked(EnemyBase actor) => actor.BuffController.HasState(ActorState.Vulnerable);

	/// <summary>Give a contact fixture stable health, no armor or resistances, and prevent movement during assertions.</summary>
	public static void PrepareCombatMonster(EnemyBase actor)
	{
		// Without awareness it is never unaware, so its first hit is no sneak attack, which would land half again.
		actor.HealthComponent.SetHealth(50, 50); actor.HurtBoxComponent.Armor = 0; actor.HurtBoxComponent.Awareness = null;
		foreach (var element in ResistanceRules.Elements) actor.HurtBoxComponent.SetResistance(element, 0);
		actor.MovementComponent.SetPhysicsProcess(false);
	}

	/// <summary>
	/// Adds a node to the running scene tree so its own <c>_Ready</c> runs, and registers it
	/// with GdUnit4's auto-free so it leaves the tree after the test. Never call <c>_Ready()</c>
	/// on a detached node instead: <see cref="NodeSubscriptionExtensions.SubscribeUntilExit"/>
	/// unhooks <see cref="SignalBus"/> handlers on tree exit, which a never-attached node never
	/// gets, so freeing it leaves dead handlers on the shared autoload. The bus dispatches each
	/// signal as one multicast delegate, so a dead handler throws on every later emit and stops
	/// every subscriber after it from running in all following tests.
	/// </summary>
	public static T AddToSceneTree<T>(T node) where T : Node
	{
		((SceneTree)Engine.GetMainLoop()).Root.AddChild(Assertions.AutoFree(node));
		return node;
	}

	/// <summary>
	/// The run menu, closed, in the scene tree: under <paramref name="parent"/>, which frees it with itself, or else at
	/// the root, freed after the test.
	/// </summary>
	public static RunMenu AddRunMenu(Node parent = null)
	{
		var menu = Load<PackedScene>("res://scenes/ui/menu/run_menu.tscn").Instantiate<RunMenu>();
		if (parent == null) return AddToSceneTree(menu);
		parent.AddChild(menu);
		return menu;
	}

	/// <summary>A pickup of <paramref name="itemPath"/>'s item, ready to add to a scene.</summary>
	public static LootableItem Pickup(string itemPath, int quantity = 1)
	{
		var pickup = Load<PackedScene>("res://scenes/items/lootable_item.tscn").Instantiate<LootableItem>();
		pickup.Item = ItemFactory.Create(Load<Item>(itemPath));
		pickup.Quantity = quantity;
		return pickup;
	}

	/// <summary>A bare node in the player group, standing in for the player in proximity checks.</summary>
	public static Node3D AddStandInPlayer()
	{
		var player = new Node3D();
		player.AddToGroup("player");
		return AddToSceneTree(player);
	}

	/// <summary>The production room pool: every realm's room types, entrances and exits; a realm narrows it down.</summary>
	public static RoomPool RoomPool() => Load<RoomPool>(RoomPoolPath);

	/// <summary>Builds a temporary <see cref="FloorProfile"/> without duplicating shared room definitions.</summary>
	public static FloorProfile CreateFloorProfile(
		RoomLayoutStrategy layout = null,
		CorridorConnectorStrategy connector = null,
		FloorAccessProfile access = null) => new()
	{
		Layout = layout ?? new PackedRoomLayout(),
		Connector = connector ?? new AStarCorridorConnector(),
		Access = access,
	};

	/// <summary>Floor profile overriding every room doorway to place doors at <paramref name="doorChance"/>.</summary>
	public static FloorProfile ProfileWithDoors(float doorChance = .75f)
	{
		var profile = CreateFloorProfile();
		profile.DoorChanceOverride = doorChance;
		return profile;
	}

	/// <summary>Floor profile enabling secret doors on non-progression rooms.</summary>
	public static FloorProfile ProfileWithSecrets(float chance = .15f)
	{
		var profile = CreateFloorProfile();
		profile.SecretDoorChanceOverride = chance;
		profile.SecretDetectionOverride = Load<SecretDetectionProfile>("res://scenes/levels/access/proximity_detection.tres");
		return profile;
	}

	/// <summary>
	/// Loads the map generator scene wired with the given profile/pool (defaulting to <see cref="RoomPool"/>), ready to
	/// call GenerateMap on. The pool loads before the scene to avoid the resource cache finalizer race.
	/// </summary>
	public static async Task<(ISceneRunner Runner, MapGenerator Generator)> LoadGenerator(
		FloorProfile profile, RoomPool pool = null)
	{
		pool ??= RoomPool();
		ISceneRunner runner = LoadScene("res://scenes/levels/generators/map_generator.tscn");
		await runner.SimulateFrames(2); // let MapGenerator._Ready cache the child GridMaps

		var mapGenerator = (MapGenerator)runner.Scene();
		Configure(mapGenerator, profile, pool);
		return (runner, mapGenerator);
	}

	public static Task<(ISceneRunner Runner, MapGenerator Generator)> LoadGenerator(
		RoomLayoutStrategy layout, RoomPool pool = null) =>
		LoadGenerator(CreateFloorProfile(layout), pool);

	/// <summary>
	/// The authored level scene with its generator configured like <see cref="LoadGenerator"/>, for tests that need the
	/// floor's runtime services: discovery and exploration saves. Regenerate with <see cref="Level.Generate"/>.
	/// </summary>
	public static async Task<(ISceneRunner Runner, Level Level)> LoadLevel(FloorProfile profile, RoomPool pool = null)
	{
		pool ??= RoomPool();
		var (runner, level) = await LoadLevelScene();
		var map = level.MapGenerator;
		Configure(map, profile, pool);
		map.ChestScene = map.TrapScene = map.LooseItemScene = map.LockedRewardScene = map.SecretRewardScene = null;
		map.LooseItems = map.GoldPiles = null;
		GameSession.Instance.ResetLevelDebugState(level.Depth);
		return (runner, level);
	}

	public static Task<(ISceneRunner Runner, Level Level)> LoadLevel(RoomLayoutStrategy layout, RoomPool pool = null) =>
		LoadLevel(CreateFloorProfile(layout), pool);

	/// <summary>
	/// The authored level generated like a real floor for <paramref name="seed"/> and <paramref name="depth"/>, without
	/// the floor's own monsters (<see cref="RemoveFloorMonsters"/>). <paramref name="configure"/> may adjust the level,
	/// such as its mob factory, before it generates.
	/// </summary>
	public static async Task<(ISceneRunner Runner, Level Level)> GenerateLevel(ulong seed, uint depth, Action<Level> configure = null)
	{
		var (runner, level) = await LoadLevelScene();
		configure?.Invoke(level);
		Regenerate(level, seed, depth);
		RemoveFloorMonsters(level);
		await runner.SimulateFrames(2);
		return (runner, level);
	}

	private static void Configure(MapGenerator mapGenerator, FloorProfile profile, RoomPool pool)
	{
		// A pinned profile builds every floor, gatekeeper floors included.
		mapGenerator.Profile = profile;
		// Tests pin their rooms: the Garrison's, at every depth.
		mapGenerator.Rooms = pool;
		mapGenerator.Atlas = new WorldAtlas
		{
			Realms = [new Realm { Id = "garrison", Look = Look("garrison"), FloorCount = 100, Corridors = Load<DungeonTileFactory>("res://scenes/levels/realms/garrison_corridors.tres") }],
		};
		mapGenerator.MobFactory = Load<MobFactory>("res://scenes/levels/dungeon/dungeon_mob_factory.tres");
	}

	/// <summary>
	/// Wires the real chest/trap/loose-item scenes and loose-item profile onto a generator loaded
	/// via <see cref="LoadGenerator"/> -- <c>map_generator.tscn</c> itself doesn't set these
	/// (only <c>level.tscn</c> does), so tests that exercise loot placement need this
	/// explicitly.
	/// </summary>
	public static void WireLootScenes(MapGenerator mapGenerator)
	{
		mapGenerator.ChestScene = Load<PackedScene>("res://scenes/props/chest.tscn");
		mapGenerator.TrapScene = Load<PackedScene>("res://scenes/props/traps/pressure_plate_spikes.tscn");
		mapGenerator.TriggeredTraps = [.. TriggeredTrapPaths.Select(path => Load<TriggeredTrapProfile>(path))];
		mapGenerator.LooseItemScene = Load<PackedScene>("res://scenes/items/lootable_item.tscn");
		mapGenerator.LooseItems = Load<LootDropProfile>("res://scenes/items/loot/drops/loose_items.tres");
		mapGenerator.LockedRewardScene = Load<PackedScene>("res://scenes/props/chest_gold.tscn");
		mapGenerator.SecretRewardScene = Load<PackedScene>("res://scenes/props/chest_secret.tscn");
	}

	/// <summary>
	/// An ungenerated level with its map generator and discovery attached, for exploration tests. Attach
	/// content first, then add the level with <see cref="AddToSceneTree{T}"/>.
	/// </summary>
	public static (Level Level, MapGenerator Map) UngeneratedLevel()
	{
		var map = Load<PackedScene>("res://scenes/levels/generators/map_generator.tscn").Instantiate<MapGenerator>();
		var discovery = Load<PackedScene>("res://scenes/levels/floor_discovery.tscn").Instantiate<FloorDiscovery>();
		var lighting = Load<PackedScene>("res://scenes/levels/lighting/world_lighting.tscn").Instantiate<WorldLighting>();
		var level = new Level { MapGenerator = map, Discovery = discovery, Lighting = lighting };
		level.AddChild(map);
		level.AddChild(discovery);
		level.AddChild(lighting);
		return (level, map);
	}

	/// <summary>Starts the level's discovery on an empty floor of the given size, as if generation had just finished.</summary>
	public static GeneratedFloor StartEmptyFloor(Level level, MapGenerator map, int size = 20)
	{
		var floor = new GeneratedFloor(new MapData(size, size), map, map.DecorationGridMap);
		level.Discovery.Initialize(floor);
		return floor;
	}

	/// <summary>Marks only the tile under <paramref name="point"/> explored, as a save restore would.</summary>
	public static void RevealTileAt(FloorDiscovery discovery, MapData map, Vector3 point)
	{
		discovery.RevealTiles([map.WorldToTile(point)]);
	}

	public sealed partial class TestConsumableItem : ConsumableItem
	{
		public TestConsumableItem(string typeId, string name, string animationId = "")
		{
			TypeId = typeId;
			Name = name;
			AnimationId = animationId;
		}
	}

	public sealed partial class TestScroll : Scroll
	{
		public TestScroll(string name)
		{
			Name = name;
		}
	}

	public sealed partial class TestEquipableItem : EquipableItem
	{
		public TestEquipableItem(string name, ValidSlots validSlots = default)
		{
			Name = name;
			ValidSlots = validSlots;
		}
	}

	public sealed partial class TestGold : Gold
	{
		public TestGold(string name = "Gold")
		{
			Name = name;
		}
	}

	public sealed partial class TestItem : Item
	{
		public TestItem(string name)
		{
			Name = name;
		}
	}

	/// <summary>Everything the menu's item box says about <paramref name="item"/>, a line each: name, kind, numbers, effects, bonuses.</summary>
	public static List<string> ItemLines(Item item, Player viewer = null)
	{
		ItemSummary summary = ItemSummary.Of(item, viewer);
		return [.. new[] { summary.Name, summary.Kind }
			.Concat(summary.Measures.Select(measure => $"{measure.Caption} {measure.Value}"))
			.Concat(summary.Lines.Select(line => line.Text))
			.Concat(summary.Bonuses.Select(bonus => $"{bonus.Value} {bonus.Words}"))
			.Concat([summary.Promise, summary.Curse, summary.Lesson]).Where(line => line.Length > 0)];
	}
}