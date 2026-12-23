namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The giant spider webs a hero from a distance, holding them fast for a moment, then pounces and bites them with
/// venom while they are stuck.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class SpiderTest
{
	private const string Spider = "res://scenes/enemies/spider/giant_spider.tscn";
	private const string Webbed = "res://scenes/buffs/conditions/webbed.tres";
	private const string Poisoned = "res://scenes/buffs/conditions/poisoned.tres";

	/// <summary>She spins her web from the abdomen: it is curled up over her back as the silk leaves its tip, and lowered again after.</summary>
	[TestCase]
	public async Task SheRaisesHerAbdomenToShootHerWebFromItsTip()
	{
		var (runner, harness, spider) = await TestFactories.StageHarnessMonster(Spider, 6, ai: false);
		using var _ = runner;
		var skeleton = (Skeleton3D)spider.Pivot.FindChildren("*", nameof(Skeleton3D), owned: false)[0];
		int abdomen = skeleton.FindBone("Abdomen");
		Transform3D Bone() => skeleton.GlobalTransform * skeleton.GetBoneGlobalPose(abdomen);
		// The rear end of the abdomen, a hand's breadth above the floor behind her.
		var tipOnBone = Bone().AffineInverse() * (spider.GetNode<Node3D>("Pivot/Model").GlobalTransform * new Vector3(0, .14f, -.42f));
		float restingHeight = (Bone() * tipOnBone).Y;
		UnfurlingProjectile web = null;
		void OnAdded(Node node) => web ??= node as UnfurlingProjectile;
		harness.GetTree().NodeAdded += OnAdded;
		try
		{
			AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
			await TestFactories.AwaitPhysicsUntil(runner, () => web != null, 2);
			Vector3 tip = Bone() * tipOnBone;
			AssertFloat(tip.Y - restingHeight).IsGreater(.5f);
			AssertFloat(web.GlobalPosition.DistanceTo(tip)).IsLess(.5f);
			await TestFactories.AwaitPhysicsUntil(runner, () => !spider.AttackController.IsAttacking, 2);
			await TestFactories.AwaitPhysicsSeconds(runner, .3f);
			AssertFloat((Bone() * tipOnBone).Y).IsEqualApprox(restingHeight, .1f);
		}
		finally { harness.GetTree().NodeAdded -= OnAdded; }
	}

	/// <summary>A web that hits a wall becomes the one settling there, and the next shot from the pool shows again.</summary>
	[TestCase]
	public async Task AWebThatHitsAWallLeavesOnlyTheOneSettlingOnIt()
	{
		var scene = TestFactories.Load<PackedScene>("res://scenes/enemies/spider/web_shot.tscn");
		var root = TestFactories.AddToSceneTree(new Node3D { Position = new Vector3(0, 200, 0) });
		root.AddChild(TestFactories.Box(new Vector3(0, 0, -4), new Vector3(6, 6, 1), 2));
		await TestFactories.AwaitPhysicsFrames(root);
		UnfurlingProjectile Shoot()
		{
			var shot = ScenePool.Spawn<UnfurlingProjectile>(scene, root);
			shot.EffectRoot = root;
			shot.Initialize(root.GlobalPosition, Vector3.Forward, 16, 30, new AttackStats(1, 1, 0));
			return shot;
		}
		var web = Shoot();
		AssertBool(web.IsVisibleInTree()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(root, () => root.GetChildren().OfType<TetheredImpact>().Any(), 2);
		AssertBool(root.GetChildren().OfType<TetheredImpact>().Single().Tether.IsVisibleInTree()).IsTrue();
		AssertBool(web.IsVisibleInTree()).IsFalse();
		await TestFactories.AwaitPhysicsUntil(root, () => web.GetParent() != root, 2);
		var next = Shoot();
		AssertObject(next).IsSame(web);
		AssertBool(next.IsVisibleInTree()).IsTrue();
		ScenePool.Despawn(next);
	}

	/// <summary>The net starts to give before a timed hold ends and is gone as the hero can move, but stays whole while held.</summary>
	[TestCase]
	public async Task TheNetDissolvesBeforeTheHeroIsFree()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var statuses = harness.Player.BuffController;
		var webbed = TestFactories.Load<StatusCondition>(Webbed);
		AssertThat(statuses.ApplyBuff(new StateEffect { State = ActorState.Stunned, Look = webbed, Seconds = 2 })).IsEqual(BuffApplication.Applied);
		var net = harness.Player.WorldEffects.InstancesRoot.GetChildren().OfType<WorldEffectInstance>().Single(effect => effect.Definition.Id == "webbed");
		float Whole() => (float)((ShaderMaterial)net.Layers[0].MaterialOverride).GetShaderParameter("envelope");
		await TestFactories.AwaitPhysicsUntil(runner, () => statuses.SecondsLeft(webbed) < 1, 2);
		AssertFloat(Whole()).IsEqual(1);
		await TestFactories.AwaitPhysicsUntil(runner, () => statuses.SecondsLeft(webbed) < .1, 2);
		AssertBool(statuses.HasState(ActorState.Stunned)).IsTrue();
		AssertFloat(Whole()).IsLess(.2f);
	}

	[TestCase]
	public async Task SpiderWebsTheHeroFromAfarThenPouncesAndPoisonsThemWhileStuck()
	{
		var (runner, harness, spider) = await TestFactories.StageHarnessMonster(Spider, 7);
		using var _ = runner;
		var player = harness.Player;
		var webbed = TestFactories.Load<StatusCondition>(Webbed);
		var poisoned = TestFactories.Load<StatusCondition>(Poisoned);

		await TestFactories.AwaitPhysicsUntil(runner, () => player.BuffController.HasCondition(webbed), 6);
		AssertBool(player.BuffController.HasCondition(webbed)).OverrideFailureMessage("the spider never webbed the hero").IsTrue();
		// The web itself is harmless: only what follows hurts.
		AssertFloat(player.HealthComponent.CurrentHealth).IsEqual(player.HealthComponent.MaxHealth);
		// The web holds the hero completely, like a freeze.
		AssertBool(player.ActionGate.AllowsLocomotion).IsFalse();
		float distance = spider.GlobalPosition.DistanceTo(player.GlobalPosition);
		AssertFloat(distance).OverrideFailureMessage($"webbed from {distance:0.0} m").IsGreater(2.5f);

		// It closes in and bites before the hero breaks free.
		await TestFactories.AwaitPhysicsUntil(runner, () => player.BuffController.HasCondition(poisoned), 2.5f);
		AssertBool(player.BuffController.HasCondition(poisoned)).OverrideFailureMessage("the spider never bit the webbed hero").IsTrue();
		AssertBool(player.BuffController.HasCondition(webbed)).IsTrue();

		// The web lets go in the end.
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.BuffController.HasCondition(webbed), 4);
		AssertBool(player.BuffController.HasCondition(webbed)).IsFalse();
	}
}
