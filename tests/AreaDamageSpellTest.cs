namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The contact rules every area spell shares through <see cref="AreaCastLifecycle"/>: which actors a cast hits,
/// when its visual's front reaches them, where a delayed contact lands, and how cancellation stops it. Gust, Flash Freeze and the lingering fields use the
/// same lifecycle, so their suites cover only what they add on top.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class AreaDamageSpellTest
{
	[TestCase]
	public async Task EachVisibleHostileInRangeIsHitOnce()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await SettleAtOrigin(runner);
		var root = runner.Scene();
		var hit = TestFactories.SpawnCombatMonster(root, new Vector3(2, 0, 0), "Hit");
		var blocked = TestFactories.SpawnCombatMonster(root, new Vector3(-2, 0, 0), "Blocked");
		var distant = TestFactories.SpawnCombatMonster(root, new Vector3(12, 0, 0), "Distant");
		AddWall(root, new Vector3(-1, 1, 0));
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		foreach (var actor in new[] { hit, blocked, distant }) TestFactories.PrepareCombatMonster(actor);
		float playerHealth = harness.Player.HealthComponent.CurrentHealth;
		var spell = TestFactories.GetSpell<AreaDamageSpell>(harness, "Flash Freeze");

		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 1)).IsTrue();
		await AwaitContact(runner, spell);

		AssertFloat(hit.HealthComponent.CurrentHealth).IsEqual(50 - TestFactories.SpellAmount(spell.Definition.DamageScaleByLevel[0]));
		AssertFloat(blocked.HealthComponent.CurrentHealth).IsEqual(50);
		AssertFloat(distant.HealthComponent.CurrentHealth).IsEqual(50);
		AssertFloat(harness.Player.HealthComponent.CurrentHealth).IsEqual(playerHealth);
		// Only the monster the nova hit is exposed for the direct hits that follow.
		AssertBool(TestFactories.IsMarked(hit)).IsTrue();
		AssertBool(TestFactories.IsMarked(blocked) || TestFactories.IsMarked(distant)).IsFalse();
	}

	[TestCase]
	public async Task AnExpandingRingHitsAndStaggersEachActorAsItArrives()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await SettleAtOrigin(runner);
		// Rings reach to the body's edge, so the near monster stands clear of the ring's start.
		var near = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "Near");
		var far = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(-4.5f, 0, 0), "Far");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(near); TestFactories.PrepareCombatMonster(far);
		var spell = TestFactories.GetSpell<AreaDamageSpell>(harness, "Tremor");
		float hit = TestFactories.SpellAmount(spell.Definition.DamageScaleByLevel[1]);
		int impulses = 0;
		void CountImpulse(in CameraImpulseRequest request) => impulses++;
		harness.SubscribeUntilExit(SignalBus.Instance, _ => SignalBus.CameraImpulseRequested += CountImpulse,
			_ => SignalBus.CameraImpulseRequested -= CountImpulse);
		// Tremor's level-two dose unlocks poise stagger and breaks a minion's poise in one contact.
		AssertFloat(spell.Definition.PayloadAt(2).Carry(default).PoiseDamage).IsGreaterEqual(near.HurtBoxComponent.Poise.Maximum);

		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 2)).IsTrue();
		AssertFloat(near.HealthComponent.CurrentHealth).IsEqual(50);
		// Wait for the seismic wave to hit and stagger Near.
		await TestFactories.AwaitPhysicsUntil(runner, () => near.ActionGate.IsStaggered);
		AssertFloat(far.HealthComponent.CurrentHealth).IsEqual(50);
		AssertBool(near.ActionGate.IsStaggered).IsTrue();
		AssertBool(far.ActionGate.IsStaggered).IsFalse();
		await AwaitContact(runner, spell);
		AssertFloat(near.HealthComponent.CurrentHealth).IsEqual(50 - hit);
		AssertFloat(far.HealthComponent.CurrentHealth).IsEqual(50 - hit);
		AssertBool(far.ActionGate.IsStaggered).IsTrue();
		AssertBool(near.BuffController.HasState(ActorState.Slowed)).IsTrue();
		AssertBool(far.BuffController.HasState(ActorState.Slowed)).IsFalse();

		// Cross the rim after the wave, then stay for several former tick intervals.
		far.GlobalPosition = new Vector3(-2, 0, 0);
		far.ResetPhysicsInterpolation();
		await TestFactories.AwaitPhysicsSeconds(runner, 1.5f);
		AssertBool(far.BuffController.HasState(ActorState.Slowed)).IsTrue();
		AssertBool(far.ActionGate.IsStaggered).IsFalse();
		AssertFloat(near.HealthComponent.CurrentHealth).IsEqual(50 - hit);
		AssertFloat(far.HealthComponent.CurrentHealth).IsEqual(50 - hit);
		far.GlobalPosition = new Vector3(-6, 0, 0);
		far.ResetPhysicsInterpolation();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(far.BuffController.HasState(ActorState.Slowed)).IsFalse();
		AssertBool(near.BuffController.HasState(ActorState.Slowed)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !near.BuffController.HasState(ActorState.Slowed), 5);
		AssertFloat(near.HealthComponent.CurrentHealth).IsEqual(50 - hit);
		AssertInt(impulses).IsEqual(1);
	}

	[TestCase]
	public async Task ADelayedContactHitsWhoeverIsInTheCastAreaWhenItLands()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await SettleAtOrigin(runner);
		var leaving = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "Leaving");
		var entering = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(-10, 0, 0), "Entering");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(leaving); TestFactories.PrepareCombatMonster(entering);
		var spell = TestFactories.GetSpell<AreaDamageSpell>(harness, "Flash Freeze");
		var staged = (AreaDamageDefinition)spell.Definition.Duplicate();
		staged.ContactDelay = 0.1f;
		spell.Definition = staged;
		AssertFloat(spell.Definition.ContactDelay).IsGreater(0);

		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 1)).IsTrue();
		leaving.GlobalPosition = new Vector3(12, 0, 0);
		entering.GlobalPosition = new Vector3(-2, 0, 0);
		harness.Player.GlobalPosition = new Vector3(0, 0, 15); // The area stays where it was cast.
		await AwaitContact(runner, spell);
		AssertFloat(leaving.HealthComponent.CurrentHealth).IsEqual(50);
		AssertFloat(entering.HealthComponent.CurrentHealth).IsEqual(50 - TestFactories.SpellAmount(spell.Definition.DamageScaleByLevel[0]));

		float health = entering.HealthComponent.CurrentHealth;
		harness.Player.GlobalPosition = Vector3.Zero;
		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 1)).IsTrue();
		spell.Cancel();
		await AwaitContact(runner, spell);
		AssertFloat(entering.HealthComponent.CurrentHealth).IsEqual(health);
	}

	[TestCase]
	public async Task CancelingDuringAContactStopsTheRemainingContacts()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await SettleAtOrigin(runner);
		// Contacts resolve in node-path order, so the first actor is hit before the second.
		var first = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "AFirst");
		var second = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(0, 0, 2), "BSecond");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(first); TestFactories.PrepareCombatMonster(second);
		var spell = TestFactories.GetSpell<AreaDamageSpell>(harness, "Flash Freeze");
		first.HurtBoxComponent.DamageResolved += (_, _, _) => spell.Cancel();

		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 1)).IsTrue();
		await AwaitContact(runner, spell);

		AssertFloat(first.HealthComponent.CurrentHealth).IsEqual(50 - TestFactories.SpellAmount(spell.Definition.DamageScaleByLevel[0]));
		AssertFloat(second.HealthComponent.CurrentHealth).IsEqual(50);
	}

	[TestCase]
	public async Task TremorRunsOnUnderColumnsButStopsAtWallsAndShutDoors()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await SettleAtOrigin(runner);
		var root = runner.Scene();
		root.AddChild(TestFactories.Box(new Vector3(1.5f, 1, 0), new Vector3(.8f, 2, .8f), CollisionOutlines.PropsLayer));
		AddWall(root, new Vector3(-1.5f, 1, 0));
		var door = TestFactories.Load<PackedScene>("res://scenes/props/door.tscn").Instantiate<Door>();
		door.Position = new Vector3(0, 0, 2.5f);
		root.AddChild(door);
		var behindColumn = TestFactories.SpawnCombatMonster(root, new Vector3(3, 0, 0), "BehindColumn");
		var behindWall = TestFactories.SpawnCombatMonster(root, new Vector3(-3, 0, 0), "BehindWall");
		var behindDoor = TestFactories.SpawnCombatMonster(root, new Vector3(0, 0, 4.5f), "BehindDoor");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		foreach (var actor in new[] { behindColumn, behindWall, behindDoor }) TestFactories.PrepareCombatMonster(actor);
		var freeze = TestFactories.GetSpell<AreaDamageSpell>(harness, "Flash Freeze");
		var tremor = TestFactories.GetSpell<AreaDamageSpell>(harness, "Tremor");

		// Ice spreads over the floor, so the column shields the monster behind it.
		AssertBool(TestFactories.CastSpell(harness, freeze.DisplayName, 1)).IsTrue();
		await AwaitContact(runner, freeze);
		AssertFloat(behindColumn.HealthComponent.CurrentHealth).IsEqual(50);

		AssertBool(TestFactories.CastSpell(harness, tremor.DisplayName, 1)).IsTrue();
		await AwaitContact(runner, tremor);
		AssertFloat(behindColumn.HealthComponent.CurrentHealth).IsLess(50);
		AssertFloat(behindWall.HealthComponent.CurrentHealth).IsEqual(50);
		AssertFloat(behindDoor.HealthComponent.CurrentHealth).IsEqual(50);
	}

	[TestCase]
	public async Task TremorStopsAtPartitionsARoomPlacesButNotAtItsPillars()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await SettleAtOrigin(runner);
		var root = runner.Scene();
		// Both pieces are props to the room assembler, on the same collision layer; only the partition closes a room off.
		var room = new Room();
		var type = TestFactories.Load<RoomType>("res://scenes/levels/rooms/room_types/storage.tres");
		var floor = new bool[5, 5];
		for (int i = 0; i < floor.Length; i++) floor[i / 5, i % 5] = true;
		var blueprint = new RoomBlueprint(room, type, new RoomFootprint(floor), [], 1, RoomAssembler.ActorRadius);
		var plan = new PlacementPlan();
		plan.Add(TestFactories.Load<Prop>("res://scenes/levels/rooms/props/structure/partition_wall.tres"), 0,
			new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2), new Vector3(5, 0, 8)), optional: false);
		plan.Add(TestFactories.Load<Prop>("res://scenes/levels/rooms/props/structure/pillar.tres"), 0,
			new Transform3D(Basis.Identity, new Vector3(11, 0, 8)), optional: false);
		AssertBool(blueprint.TryPlace(plan, Transform3D.Identity)).IsTrue();
		blueprint.EmitProps();
		var props = room.GetNode<Node3D>("Props");
		room.RemoveChild(props);
		room.Free();
		props.Position = new Vector3(-8, 0, -8);
		root.AddChild(props);
		var behindPartition = TestFactories.SpawnCombatMonster(root, new Vector3(-5, 0, 0), "BehindPartition");
		var behindPillar = TestFactories.SpawnCombatMonster(root, new Vector3(5, 0, 0), "BehindPillar");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(behindPartition); TestFactories.PrepareCombatMonster(behindPillar);
		// The pillar does stand in the way: ordinary sight to the monster behind it is blocked.
		AssertBool(AreaSpellTargets.IsVisible(behindPillar, harness.Player.GetWorld3D(), Vector3.Zero)).IsFalse();
		var tremor = TestFactories.GetSpell<AreaDamageSpell>(harness, "Tremor");

		AssertBool(TestFactories.CastSpell(harness, tremor.DisplayName, 1)).IsTrue();
		await AwaitContact(runner, tremor);
		AssertFloat(behindPillar.HealthComponent.CurrentHealth).IsLess(50);
		AssertFloat(behindPartition.HealthComponent.CurrentHealth).IsEqual(50);
	}

	[TestCase]
	public async Task TremorShakesDustDownTheWallsItsWaveReachesButNotProps()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await SettleAtOrigin(runner);
		var root = runner.Scene();
		AddWall(root, new Vector3(3, 1, 0));
		var crate = new StaticBody3D { Position = new Vector3(-3, 1, 0), CollisionLayer = 16 };
		crate.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(.8f, 2, .8f) } });
		root.AddChild(crate);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var spell = TestFactories.GetSpell<AreaDamageSpell>(harness, "Tremor");
		AssertArray(Falling(root)).IsEmpty(); // The wave has not reached the wall yet.
		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 1)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => Falling(root).Length > 0);

		foreach (var dust in Falling(root))
		{
			// In front of the wall's face (x = 2.9), facing away from it, never at the crate.
			AssertFloat(dust.GlobalPosition.X).IsBetween(2.3f, 2.9f);
			AssertFloat(dust.GlobalBasis.X.X).IsEqualApprox(-1, .01f);
		}

		static WallDust[] Falling(Node root) => root.FindChildren("*", "GPUParticles3D", true, false)
			.OfType<WallDust>().Where(dust => dust.Emitting && dust.IsVisibleInTree()).ToArray();
	}

	[TestCase]
	public async Task TremorsWaveThrowsTheBodiesItHitsOffTheirFeetAndSetsThemDown()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await SettleAtOrigin(runner);
		var target = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(4, 0, 0), "Target");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(target);
		Vector3 rests = target.Pivot.Position;
		float stands = target.GlobalPosition.X;

		AssertBool(TestFactories.CastSpell(harness, "Tremor", 1)).IsTrue();
		// Up off its feet and away from where the staff struck.
		await TestFactories.AwaitPhysicsUntil(runner, () => target.Pivot.Position.Y > rests.Y + .1f, 1);
		AssertFloat(target.Pivot.GlobalPosition.X).IsGreater(stands);
		// Then down again where it stood.
		await TestFactories.AwaitPhysicsUntil(runner, () => target.Pivot.Position.IsEqualApprox(rests), 1);
	}

	[TestCase]
	public async Task LevelOneTremorPushesWithoutPoiseStaggerWhileLevelTwoStaggers()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await SettleAtOrigin(runner);
		var pushed = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2.5f, 0, 0), "Pushed");
		var anchoring = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(0, 0, 2.5f), "Anchoring");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(pushed);
		TestFactories.PrepareCombatMonster(anchoring);
		pushed.MovementComponent.SetPhysicsProcess(true);
		anchoring.MovementComponent.SetPhysicsProcess(true);
		anchoring.MovementComponent.ResistsKnockback = true;
		var stagger = TestFactories.GetSpell<AreaDamageSpell>(harness, "Tremor").Definition.Effects.OfType<StaggerEffect>().Single();
		AssertBool(stagger.ActsAt(1)).IsFalse();
		AssertBool(stagger.ActsAt(2)).IsTrue();

		AssertBool(TestFactories.CastSpell(harness, "Tremor", 1)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => pushed.GlobalPosition.X > 3.2f, 1);
		AssertFloat(anchoring.GlobalPosition.Z).IsEqualApprox(2.5f, .05f);
		AssertFloat(pushed.HurtBoxComponent.Poise.Current).IsEqual(pushed.HurtBoxComponent.Poise.Maximum);
	}

	[TestCase("Flash Freeze")]
	public async Task WaveSpellsSweepOuterTargetsWithinTravelWindow(string name)
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await SettleAtOrigin(runner);
		var target = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(5.5f, 0, 0), "Outer");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(target);

		AssertBool(TestFactories.CastSpell(harness, name, 1)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => target.HealthComponent.CurrentHealth < 50, .35f);
		AssertFloat(target.HealthComponent.CurrentHealth).IsLess(50);
	}

	[TestCase]
	public async Task EachWaveOfANovaHitsOnce()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await SettleAtOrigin(runner);
		var target = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(9.5f, 0, 0), "EdgeTarget");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(target);
		target.HealthComponent.SetHealth(200, 200);
		var spell = TestFactories.GetSpell<AreaDamageSpell>(harness, "Flash Freeze");
		// Three waves at level 5 on a private copy, whatever the shipped counts are.
		var staged = (AreaDamageDefinition)spell.Definition.Duplicate();
		int[] waves = [.. staged.WavesByLevel];
		waves[4] = 3;
		staged.WavesByLevel = waves;
		spell.Definition = staged;
		// A target without effects counts the waves alone: no burn ticks, and no mark raising the later waves.
		target.HurtBoxComponent.Buffs = null;
		int hits = 0;
		target.HurtBoxComponent.DamageResolved += (_, _, _) => hits++;

		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 5)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !spell.IsPhysicsProcessing(), 1.2f);
		AssertInt(hits).IsEqual(3);
		AssertFloat(target.HealthComponent.CurrentHealth).IsEqualApprox(200 - 3 * TestFactories.SpellAmount(spell.Definition.DamageScaleByLevel[4]), .01f);
	}

	private static async Task<CombatHarness> SettleAtOrigin(ISceneRunner runner)
	{
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		harness.Player.InputController.SetPhysicsProcess(false);
		harness.Player.MovementComponent.SetPhysicsProcess(false);
		harness.Player.GlobalPosition = Vector3.Zero;
		return harness;
	}

	private static void AddWall(Node root, Vector3 position)
	{
		var wall = new StaticBody3D { Position = position, CollisionLayer = 1 };
		wall.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(.2f, 2, 2) } });
		root.AddChild(wall);
	}

	/// <summary>Waits until a level-one cast of <paramref name="spell"/> has swept its whole area.</summary>
	private static Task AwaitContact(ISceneRunner runner, AreaDamageSpell spell) =>
		TestFactories.AwaitAreaContact(runner, spell.VisualScene, spell.Definition.RadiusByLevel[0], spell.Definition.ContactDelay);
}
