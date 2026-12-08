namespace RogueGauntlet.Tests;

using Godot;
using GdUnit4;
using System.Linq;
using System.Threading.Tasks;
using static GdUnit4.Assertions;

/// <summary>Real actor/gear coverage, reversible material ownership, shadows and presentation gates.</summary>
[TestSuite, RequireGodotRuntime]
public class InvisibilityTest
{
	private const string Harness = "res://scenes/debug/effects/world_effect_harness.tscn";
	private static InvisibilityComponent Cloak(Node3D target, HealthComponent health = null)
	{
		var component = TestFactories.Load<PackedScene>("res://scenes/components/invisibility_component.tscn").Instantiate<InvisibilityComponent>();
		var surface = new SurfaceAppearanceController { Target = target }; target.AddChild(surface);

		var host = new WorldEffectHost { InstancesRoot = target, OriginAnchor = target, SurfaceController = surface, Health = health };
		var statuses = new BuffController { Health = health }; target.AddChild(statuses);
		component.Statuses = statuses; component.Host = host; target.AddChild(host); target.AddChild(component); return component;
	}
	[TestCase]
	public void MaterialsArePrivateAndRestoreExactlyWithoutChangingVisibilityOrCollision()
	{
		var root = TestFactories.AddToSceneTree(new Node3D());
		var authored = new StandardMaterial3D { AlbedoColor = Colors.Red };
		var overlay = new StandardMaterial3D { AlbedoColor = Colors.Blue };
		var mesh = new MeshInstance3D { Mesh = new BoxMesh { Material = authored }, MaterialOverlay = overlay,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.DoubleSided, Visible = false };
		root.AddChild(mesh);
		var other = new MeshInstance3D { Mesh = mesh.Mesh }; root.AddChild(other);
		var actor = new CharacterBody3D { CollisionLayer = 8, CollisionMask = 3 }; root.AddChild(actor);
		var cloak = Cloak(mesh); cloak.SetInvisible(true, true);
		AssertBool(cloak.IsInvisible).IsTrue(); AssertFloat(cloak.Amount).IsEqual(1);
		AssertBool(mesh.Visible).IsFalse(); AssertInt((int)actor.CollisionLayer).IsEqual(8);
		AssertBool(mesh.CastShadow == GeometryInstance3D.ShadowCastingSetting.Off).IsTrue();
		AssertObject(mesh.MaterialOverlay).IsNull(); AssertObject(other.GetActiveMaterial(0)).IsSame(authored);
		var shader = (ShaderMaterial)mesh.GetActiveMaterial(0);
		AssertFloat(shader.GetShaderParameter("amount").AsSingle()).IsEqual(1);
		AssertObject(mesh.Mesh.SurfaceGetMaterial(0)).IsSame(authored);
		cloak.SetInvisible(false, true);
		AssertObject(mesh.GetActiveMaterial(0)).IsSame(authored); AssertObject(mesh.MaterialOverlay).IsSame(overlay);
		AssertBool(mesh.CastShadow == GeometryInstance3D.ShadowCastingSetting.DoubleSided).IsTrue();
		AssertBool(mesh.Visible).IsFalse(); AssertBool(cloak.IsInvisible).IsFalse();
	}
	[TestCase]
	public async Task AddedEquipmentGetsTheCurrentCloakAndDeathRestoresBeforeCorpseFade()
	{
		using var runner = TestFactories.LoadScene(Harness); await TestFactories.AwaitPhysicsFrames(runner, 2);
		var root = TestFactories.AddToSceneTree(new Node3D());
		var body = new MeshInstance3D { Mesh = new BoxMesh() }; root.AddChild(body);
		var health = new HealthComponent(); root.AddChild(health); health.Owner = root;
		var cloak = Cloak(root, health); cloak.SetInvisible(true, true);
		var original = new StandardMaterial3D { AlbedoColor = Colors.Green };
		var gear = new MeshInstance3D { Mesh = new SphereMesh(), MaterialOverride = original }; root.AddChild(gear);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(gear.GetActiveMaterial(0) is ShaderMaterial).IsTrue();
		AssertFloat(((ShaderMaterial)gear.GetActiveMaterial(0)).GetShaderParameter("amount").AsSingle()).IsEqual(1);
		health.TakeDamage(100);
		AssertBool(cloak.IsInvisible).IsFalse(); AssertObject(gear.MaterialOverride).IsSame(original);
		AssertBool(gear.CastShadow == GeometryInstance3D.ShadowCastingSetting.On).IsTrue();
	}
	[TestCase]
	public async Task ReversingTheSharedCloakKeepsItsCurrentAmountAndOneInstance()
	{
		using var runner = TestFactories.LoadScene("res://scenes/debug/effects/actor_item_effect_preview.tscn"); await TestFactories.AwaitPhysicsFrames(runner, 2);
		var preview = (ActorItemEffectPreview)runner.Scene(); preview.ClearEffects(); var player = preview.Stage.GetChild<Player>(0);
		player.Invisibility.SetInvisible(true); await TestFactories.AwaitPhysicsSeconds(runner, .16f);
		player.Invisibility.SetInvisible(false); await TestFactories.AwaitPhysicsFrames(runner, 3);
		float amount = player.Invisibility.Amount;
		player.Invisibility.SetInvisible(true);
		AssertFloat(player.Invisibility.Amount).IsEqual(amount); AssertInt(preview.InstanceCount).IsEqual(1);
		await TestFactories.AwaitPhysicsSeconds(runner, .28f); AssertFloat(player.Invisibility.Amount).IsEqual(1);
		player.Invisibility.SetInvisible(false, true); AssertBool(player.Invisibility.IsInvisible).IsFalse();
	}
	[TestCase]
	public void ImmediateHostRequestsPreserveOtherOwnersAndCanFinishARetiringCloak()
	{
		var mesh = TestFactories.AddToSceneTree(new MeshInstance3D { Mesh = new BoxMesh() });
		var cloak = Cloak(mesh); var host = cloak.Host; var definition = cloak.Effect;
		var first = new object(); var second = new object();
		host.SetSustained(first, definition, true, 42, immediate: true);
		AssertFloat(cloak.Amount).IsEqual(1);
		host.SetSustained(second, definition, true, 42);
		host.SetSustained(first, definition, false, 42, immediate: true);
		AssertBool(host.SurfaceController.HasCloak).IsTrue(); AssertInt(host.LeaseCount).IsEqual(1);
		host.SetSustained(second, definition, false, 42);
		AssertBool(host.SurfaceController.HasCloak).IsTrue(); AssertInt(host.LeaseCount).IsEqual(0);
		host.SetSustained(second, definition, false, 42, immediate: true);
		AssertBool(host.SurfaceController.HasCloak).IsFalse(); AssertInt(host.ActiveInstanceCount).IsEqual(0);
	}
	[TestCase]
	public async Task MonstersLoseAnInvisibleHeroUntilItsOwnHitLands()
	{
		var (runner, harness, monster) = await TestFactories.StageHarnessMonster("res://scenes/enemies/skeleton/skeleton_minion.tscn", 3);
		using var _ = runner;
		var player = harness.Player;
		var behavior = monster.EnemyBehaviorComponent;
		await TestFactories.AwaitPhysicsUntil(runner, () => behavior.Target == player, 2);

		TestFactories.Load<Scroll>("res://scenes/items/scrolls/scroll_invisibility.tres").PerformAction(player);
		AssertBool(player.Invisibility.IsInvisible).IsTrue();
		// The chase breaks off into a search, and the hero standing right there is not found again.
		await TestFactories.AwaitPhysicsUntil(runner, () => behavior.CurrentBehavior != EnemyBehaviorState.Chasing, 1);
		await TestFactories.AwaitPhysicsSeconds(runner, 1);
		AssertObject(behavior.Target).IsNull();

		// The hero's own hit that lands reveals it, and the monster turns on it again.
		var strike = new DamageContext { Amount = 1, OwnerNode = player, Faction = DamageSourceFlags.Player,
			DeliveryKind = DamageDeliveryKind.DirectMelee, IncomingDirection = Vector3.Forward };
		monster.HurtBoxComponent.ResolveDamage(in strike);
		AssertBool(player.Invisibility.IsInvisible).IsFalse();
		await TestFactories.AwaitPhysicsUntil(runner, () => behavior.Target == player, 1);
	}

	// Every actor assembly's cloak wiring is checked with its other statuses in ActorStatusInspectorTest.
}
