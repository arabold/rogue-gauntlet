namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>What a gatekeeper's entrance promises the hero: nobody is there early, nobody fights during it, and only a deliberate hold skips it.</summary>
[TestSuite, RequireGodotRuntime]
public class GatekeeperEntranceTest
{
	private static readonly StringName Attack = "primary_action";

	[AfterTest]
	public void ReleaseControls()
	{
		Input.ActionRelease(Attack);
		((SceneTree)Engine.GetMainLoop()).Paused = false;
	}

	/// <summary>Every realm's gatekeeper: untouchable and alone until the door shuts, then the game waits until all of them stand.</summary>
	[TestCase(5u)]
	[TestCase(10u)]
	[TestCase(15u)]
	[TestCase(20u)]
	[TestCase(23u)]
	[TestCase(25u)]
	public async Task TheFightStartsOnceEveryoneStands(uint depth)
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		var (boss, hero, tree) = Stage(level, depth);
		int company = level.Floor.GatekeeperCompany.Count;
		var early = Monsters(level);
		var stage = EntranceStage.Near(boss);
		float health = boss.HealthComponent.CurrentHealth;
		var fires = level.FindChildren("*", "", true, false).OfType<ArenaFire>().ToArray();
		AssertInt(fires.Length).OverrideFailureMessage("only the bull ring brings its own fire: its sand and six posts").IsEqual(depth == 10 ? 7 : 0);
		AssertBool(fires.Any(IsBurning)).OverrideFailureMessage("the arena burns before the fight").IsFalse();

		AssertInt(company).OverrideFailureMessage("this floor's gatekeeper has no company to bring").IsGreater(0);
		AssertBool(boss.IsHiddenFromHero && boss.HurtBoxComponent.Invulnerable && boss.CollisionLayer == 0)
			.OverrideFailureMessage("the gatekeeper is in play before its entrance").IsTrue();
		AssertBool(stage != null).OverrideFailureMessage("the gatekeeper does not know its own landmark").IsEqual(depth is 5 or 10 or 20 or 25);
		AssertInt(stage?.Chains.Length ?? 0).OverrideFailureMessage("the minotaur is not chained up").IsEqual(depth == 10 ? 2 : 0);
		AssertBool(stage?.Wall != null).OverrideFailureMessage("the golem has no wall to break out of").IsEqual(depth == 20);
		AssertBool(stage?.Chains.Any(chain => !chain.IsHolding) == true || stage?.Wall?.IsStanding == false)
			.OverrideFailureMessage("the landmark shows the entrance has happened").IsFalse();

		WalkIn(level, hero);
		await TestFactories.AwaitPhysicsUntil(runner, () => tree.Paused, 2);
		var stood = hero.GlobalPosition;
		await TestFactories.AwaitPhysicsUntil(runner, () => Monsters(level).Count == early.Count + company, 6);
		AssertBool(tree.Paused).OverrideFailureMessage("the game went on before the entrance ended").IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !tree.Paused, 10);

		AssertBool(fires.All(IsBurning)).OverrideFailureMessage("the arena is still dark in the fight").IsTrue();
		AssertVector(hero.GlobalPosition).IsEqualApprox(stood, Vector3.One * .05f);
		foreach (var monster in Monsters(level).Except(early).Append(boss))
		{
			AssertBool(monster.EnemyBehaviorComponent.CurrentAction == EnemyAction.Spawning).OverrideFailureMessage($"{monster.Name} is still arriving").IsFalse();
			AssertBool(monster.EnemyBehaviorComponent.AIEnabled && monster.CanProcess()).IsTrue();
		}
		AssertBool(boss.IsHiddenFromHero || boss.HurtBoxComponent.Invulnerable || boss.CollisionLayer == 0)
			.OverrideFailureMessage("the gatekeeper never joined the fight").IsFalse();
		AssertFloat(boss.HealthComponent.CurrentHealth).IsEqual(health);
		AssertFloat(boss.Pivot.GetNode<Node3D>("Model").GlobalPosition.DistanceTo(boss.GlobalPosition))
			.OverrideFailureMessage("the gatekeeper's body is not where it fights").IsLess(.1f);
		AssertLandmarkIsSpent(stage);
	}

	private static bool IsBurning(ArenaFire fire) => fire.Light?.Visible ?? fire.Flame.Emitting;

	/// <summary>Spawning a hidden boss is silent. The battle lasts from the sealing door through the entrance until death.</summary>
	[TestCase]
	public async Task BattleMusicFollowsTheSealedRoomAndEndsOnDeath()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		var (boss, hero, tree) = Stage(level, TestFactories.GarrisonGatekeeperDepth);
		var music = GameSession.Instance.GetNode<MusicController>("AudioController/MusicController");
		AssertString(music.CurrentContext).IsEqual("Exploration");
		float calmFill = level.Lighting.OverheadLight.LightEnergy;

		WalkIn(level, hero);
		await TestFactories.AwaitPhysicsUntil(runner, () => tree.Paused, 2);
		AssertString(music.CurrentContext).IsEqual("Boss");
		await TestFactories.AwaitPhysicsUntil(runner, () => !tree.Paused, 12);
		AssertString(music.CurrentContext).IsEqual("Boss");
		AssertFloat(level.Lighting.OverheadLight.LightEnergy).OverrideFailureMessage("the room did not darken during the entrance").IsLess(calmFill * .9f);

		boss.HealthComponent.TakeDamage(boss.HealthComponent.MaxHealth);
		AssertString(music.CurrentContext).IsEqual("Exploration");
		await TestFactories.AwaitPhysicsUntil(runner, () => Mathf.IsEqualApprox(level.Lighting.OverheadLight.LightEnergy, calmFill), 5);
		AssertFloat(level.Lighting.OverheadLight.LightEnergy).OverrideFailureMessage("the boss's death did not lift the mood").IsEqualApprox(calmFill, .0001f);

		// Back on the cleared floor, the room it died in seals nobody in and starts no battle.
		level.Generate();
		hero = level.GetTree().GetNodesInGroup("player").OfType<Player>().Single(player => !player.IsQueuedForDeletion());
		hero.InputController.SetPhysicsProcess(false);
		WalkIn(level, hero);
		await TestFactories.AwaitPhysicsSeconds(runner, 1);
		AssertBool(tree.Paused).IsFalse();
		AssertString(music.CurrentContext).IsEqual("Exploration");
	}

	/// <summary>A gatekeeper with a theme of its own fights to it, and one without, or with a broken one, to the shared battle track.</summary>
	[TestCase]
	public async Task EachGatekeeperFightsToItsOwnTheme()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		var music = GameSession.Instance.GetNode<MusicController>("AudioController/MusicController");
		var theme = new MusicProfile { Stream = (AudioStream)music.BossMusic.Stream.Duplicate() };
		foreach (var (own, expected) in new[]
			{ (theme, theme.Stream), (null, music.BossMusic.Stream), (new MusicProfile(), music.BossMusic.Stream) })
		{
			var (boss, hero, tree) = Stage(level, 5);
			boss.Definition = (MonsterDefinition)boss.Definition.Duplicate();
			boss.Definition.BossMusic = own;
			WalkIn(level, hero);
			await TestFactories.AwaitPhysicsUntil(runner, () => tree.Paused, 2);
			await TestFactories.AwaitPhysicsUntil(runner, () => Playing().SequenceEqual([expected]), music.TransitionSeconds + 1);
			AssertArray(Playing().ToArray()).ContainsExactly(expected);
			level.Encounters.Entrance.Free();
		}

		IEnumerable<AudioStream> Playing() => new[] { music.DeckA, music.DeckB }.Where(deck => deck.Playing).Select(deck => deck.Stream);
	}

	/// <summary>A button held since before the cutscene, or merely tapped, changes nothing; a hold skips to the end, company included.</summary>
	[TestCase(10u)]
	[TestCase(20u)]
	public async Task OnlyADeliberateHoldSkips(uint depth)
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		var (boss, hero, tree) = Stage(level, depth);
		var stage = EntranceStage.Near(boss);
		int all = Monsters(level).Count + level.Floor.GatekeeperCompany.Count;
		var entrance = level.Encounters.Entrance;

		WalkIn(level, hero);
		await TestFactories.AwaitPhysicsFrames(runner, 5);
		Input.ActionPress(Attack);
		await TestFactories.AwaitPhysicsUntil(runner, () => tree.Paused, 2);
		await TestFactories.AwaitPhysicsSeconds(runner, entrance.SkipPrompt.HoldSeconds + .3f);
		AssertBool(boss.IsOffstage && tree.Paused).OverrideFailureMessage("a button held since before the cutscene skipped it").IsTrue();
		Input.ActionRelease(Attack);
		await TestFactories.AwaitPhysicsFrames(runner, 3);

		Input.ActionPress(Attack);
		await TestFactories.AwaitPhysicsSeconds(runner, .2f);
		Input.ActionRelease(Attack);
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		AssertBool(boss.IsOffstage).OverrideFailureMessage("a tap skipped the cutscene").IsTrue();

		Input.ActionPress(Attack);
		await TestFactories.AwaitPhysicsUntil(runner, () => !tree.Paused, entrance.SkipPrompt.HoldSeconds + entrance.SkippedReturnSeconds + .2f);
		AssertBool(boss.IsOffstage).IsFalse();
		AssertString(GameSession.Instance.GetNode<MusicController>("AudioController/MusicController").CurrentContext)
			.OverrideFailureMessage("the skip ended the battle music").IsEqual("Boss");
		AssertInt(Monsters(level).Count).OverrideFailureMessage("the skip left the company out").IsEqual(all);
		AssertBool(Input.IsActionPressed(Attack)).OverrideFailureMessage("the hold that skipped would also swing").IsFalse();
		AssertLandmarkIsSpent(stage);
	}

	/// <summary>The HUD's touch buttons are gone while the game is paused, so any finger put down during the cutscene can skip it.</summary>
	[TestCase]
	public async Task AFingerHeldOnTheScreenSkips()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		var (boss, hero, tree) = Stage(level, 23);
		var entrance = level.Encounters.Entrance;
		void Touch(int finger, bool pressed) =>
			entrance.GetViewport().PushInput(new InputEventScreenTouch { Index = finger, Pressed = pressed, Position = new Vector2(300, 200) });

		WalkIn(level, hero);
		Touch(0, true);
		await TestFactories.AwaitPhysicsUntil(runner, () => tree.Paused, 2);
		await TestFactories.AwaitPhysicsSeconds(runner, entrance.SkipPrompt.HoldSeconds + .2f);
		AssertBool(boss.IsOffstage && tree.Paused).OverrideFailureMessage("a finger down since before the cutscene skipped it").IsTrue();

		Touch(1, true);
		await TestFactories.AwaitPhysicsUntil(runner, () => !tree.Paused, entrance.SkipPrompt.HoldSeconds + entrance.SkippedReturnSeconds + .2f);
		Touch(0, false);
		Touch(1, false);
		AssertBool(boss.IsOffstage).IsFalse();
	}

	/// <summary>Without a rest at the end, the cutscene still waits for everyone to arrive.</summary>
	[TestCase]
	public async Task AnEntranceWithoutARestStillBringsEveryone()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		var (_, hero, tree) = Stage(level, 23);
		int all = Monsters(level).Count + level.Floor.GatekeeperCompany.Count;
		level.Encounters.Entrance.RestSeconds = 0;

		WalkIn(level, hero);
		await TestFactories.AwaitPhysicsUntil(runner, () => tree.Paused, 2);
		await TestFactories.AwaitPhysicsUntil(runner, () => !tree.Paused, 12);

		AssertInt(Monsters(level).Count).OverrideFailureMessage("the game went on without the company").IsEqual(all);
	}

	/// <summary>At another gatekeeper's landmark, which lacks what its entrance needs, a gatekeeper arrives like any other monster.</summary>
	[TestCase]
	public async Task AnotherGatekeepersLandmarkIsNoStage()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		var (warden, _, _) = Stage(level, 5);
		foreach (string path in new[] { "res://scenes/enemies/golem/stone_golem.tscn", "res://scenes/enemies/minotaur/minotaur.tscn" })
		{
			var stranger = TestFactories.Load<PackedScene>(path).Instantiate<EnemyBase>();
			stranger.Position = warden.GlobalPosition;
			level.AddChild(stranger);
			AssertBool(stranger.EnemyBehaviorComponent.SpawnAnimation.IsAvailable).OverrideFailureMessage(path).IsFalse();
			await TestFactories.AwaitPhysicsUntil(runner, () => stranger.EnemyBehaviorComponent.CurrentAction != EnemyAction.Spawning, 5);
		}
	}

	/// <summary>Leaving in mid-entrance must not leave the game paused.</summary>
	[TestCase]
	public async Task ATornDownFloorResumesTheGame()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		var (_, hero, tree) = Stage(level, 23);
		WalkIn(level, hero);
		await TestFactories.AwaitPhysicsUntil(runner, () => tree.Paused, 2);

		level.Encounters.Entrance.Free();

		AssertBool(tree.Paused).IsFalse();
	}

	private static (EnemyBase Boss, Player Hero, SceneTree Tree) Stage(Level level, uint depth)
	{
		TestFactories.Regenerate(level, 11, depth);
		var hero = level.GetTree().GetNodesInGroup("player").OfType<Player>().Single();
		hero.InputController.SetPhysicsProcess(false);
		return (TestFactories.Gatekeeper(level), hero, level.GetTree());
	}

	private static List<EnemyBase> Monsters(Level level) => TestFactories.Monsters(level);

	/// <summary>Watched or skipped, no chain holds the minotaur in the fight and the golem's wall stays open.</summary>
	private static void AssertLandmarkIsSpent(EntranceStage stage)
	{
		AssertBool(stage?.Chains.Any(chain => chain.IsHolding) == true).OverrideFailureMessage("a chain still holds the gatekeeper").IsFalse();
		if (stage?.Wall is not { } wall) return;
		AssertBool(wall.IsStanding).OverrideFailureMessage("the wall outlived the entrance").IsFalse();
		AssertBool(wall.Hidden.All(node => node.IsVisibleInTree())).IsTrue();
	}

	private static void WalkIn(Level level, Player hero)
	{
		var room = level.Floor.GatekeeperRoom;
		var wayIn = room.Doors.First(door => door != room.WayOut);
		wayIn.Open();
		TestFactories.PlaceAt(hero, wayIn.GlobalPosition + wayIn.GlobalBasis.Z.Normalized() * 1.2f);
	}
}
