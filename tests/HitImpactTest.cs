namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>What a blow shows: the material it knocks out of the body, how hard it looks, and that nests answer blows and spells like monsters.</summary>
[TestSuite, RequireGodotRuntime]
public partial class HitImpactTest
{
	private static readonly string[] Nests = ["bone_nest", "bat_roost", "slime_vat"];

	[TestCase]
	public async Task OnlySolidBlowsSpillBlood()
	{
		var (runner, harness, orc) = await TestFactories.StageHarnessMonster("res://scenes/enemies/orc/orc_spearman.tscn", 3, ai: false);
		using var _ = runner;
		// Splats from an earlier suite may still be fading: only new ones count.
		var earlier = Splats(runner.Scene());
		int Left() => Splats(runner.Scene()).Except(earlier).Count();
		var strike = new DamageContext { Amount = 2, Faction = DamageSourceFlags.Player, OwnerNode = harness.Player, IncomingDirection = Vector3.Forward };

		orc.HurtBoxComponent.ResolveDamage(strike with { Element = DamageElement.Fire, DeliveryKind = DamageDeliveryKind.Projectile });
		orc.HurtBoxComponent.ResolveDamage(strike with { DeliveryKind = DamageDeliveryKind.Status });
		AssertInt(Left()).IsEqual(0);

		orc.HurtBoxComponent.ResolveDamage(strike with { DeliveryKind = DamageDeliveryKind.DirectMelee });
		AssertInt(Left()).IsEqual(1);
		// It fades on its own.
		await TestFactories.AwaitPhysicsUntil(runner, () => Left() == 0, 12);
	}

	[TestCase]
	public async Task AHeavierBlowLandsHarderOnTheSideItCameFrom()
	{
		var (runner, harness, orc) = await TestFactories.StageHarnessMonster("res://scenes/enemies/orc/orc_spearman.tscn", 3, ai: false);
		using var _ = runner;
		CombatContactFeedback last = default;
		void Record(in CombatContactFeedback feedback) => last = feedback;
		harness.SubscribeUntilExit(SignalBus.Instance, _ => SignalBus.CombatContactResolved += Record, _ => SignalBus.CombatContactResolved -= Record);
		Vector3 incoming = harness.Player.GlobalPosition.DirectionTo(orc.GlobalPosition).Horizontal().Normalized();
		var strike = new DamageContext { Faction = DamageSourceFlags.Player, OwnerNode = harness.Player, IncomingDirection = incoming,
			DeliveryKind = DamageDeliveryKind.DirectMelee };
		float health = orc.HealthComponent.MaxHealth;

		orc.HurtBoxComponent.ResolveDamage(strike with { Amount = health * .02f });
		float light = last.Weight;
		AssertFloat((last.Position - orc.GlobalPosition).Dot(incoming)).IsLess(-.1f);
		orc.HurtBoxComponent.ResolveDamage(strike with { Amount = health * .3f });
		AssertFloat(last.Weight).IsGreater(light);
		orc.HurtBoxComponent.ResolveDamage(strike with { Amount = health * 5 });
		AssertBool(last.Lethal).IsTrue();
		AssertFloat(last.Weight).IsGreater(light);
	}

	[TestCase]
	public async Task AnElementBurstsFromWhoeverItStrikes()
	{
		var (runner, harness, orc) = await TestFactories.StageHarnessMonster("res://scenes/enemies/orc/orc_spearman.tscn", 3, ai: false);
		using var _ = runner;
		int Bursts(string element) => runner.Scene().GetTree().Root.FindChildren("*", "", true, false).OfType<HitEffect>()
			.Count(effect => effect.IsVisibleInTree() && effect.SceneFilePath.EndsWith($"impact_{element}.tscn"));
		var shot = new DamageContext { Amount = 2, IncomingDirection = Vector3.Forward, DeliveryKind = DamageDeliveryKind.Projectile };
		var fromHero = shot with { Faction = DamageSourceFlags.Player, OwnerNode = harness.Player };
		int fire = Bursts("fire"), ice = Bursts("ice"), arcane = Bursts("arcane"), blood = Bursts("blood");

		orc.HurtBoxComponent.ResolveDamage(fromHero with { Element = DamageElement.Fire, DeliveryKind = DamageDeliveryKind.Status });
		AssertInt(Bursts("fire")).IsEqual(fire);
		orc.HurtBoxComponent.ResolveDamage(fromHero with { Element = DamageElement.Fire });
		AssertInt(Bursts("fire")).IsEqual(fire + 1);
		harness.Player.HurtBoxComponent.ResolveDamage(shot with { Faction = DamageSourceFlags.Enemy, OwnerNode = orc, Element = DamageElement.Water });
		AssertInt(Bursts("ice")).IsEqual(ice + 1);
		// A magic shot that deals plain damage still bursts instead of bleeding.
		orc.HurtBoxComponent.ResolveDamage(fromHero with { MagicLook = DamageElement.Arcane });
		AssertInt(Bursts("arcane")).IsEqual(arcane + 1);
		AssertInt(Bursts("blood")).IsEqual(blood);
	}

	[TestCase]
	public async Task AKillingBlowThrowsTheBodyAway()
	{
		var (runner, harness, orc) = await TestFactories.StageHarnessMonster("res://scenes/enemies/orc/orc_spearman.tscn", 3, ai: false);
		using var _ = runner;
		Vector3 incoming = harness.Player.GlobalPosition.DirectionTo(orc.GlobalPosition).Horizontal().Normalized();
		var body = orc.GetNode<CombatVisualMotionComponent>("CombatVisualMotion").VisualOffsetRoot;
		Vector3 stood = body.GlobalPosition;

		orc.HurtBoxComponent.ResolveDamage(new DamageContext { Amount = orc.HealthComponent.MaxHealth * 2, Faction = DamageSourceFlags.Player,
			OwnerNode = harness.Player, IncomingDirection = incoming, DeliveryKind = DamageDeliveryKind.DirectMelee });
		await TestFactories.AwaitPhysicsSeconds(runner, .6f);

		// It stays where it was thrown, back on the floor.
		Vector3 thrown = body.GlobalPosition - stood;
		AssertFloat(thrown.Dot(incoming)).IsGreater(.4f);
		AssertFloat(thrown.Y).IsEqualApprox(0, .02f);
	}

	[TestCase("Flash Freeze"), TestCase("Tremor"), TestCase("Chain Lightning")]
	public async Task AreaSpellsHitNests(string spell)
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		harness.Player.InputController.SetPhysicsProcess(false);
		harness.Player.MovementComponent.SetPhysicsProcess(false);
		harness.Player.GlobalPosition = Vector3.Zero;
		TestFactories.MovePracticeTargetAway(harness);
		Vector3 ahead = -harness.Player.GlobalBasis.Z;
		var nests = Nests.Select((name, i) =>
		{
			var nest = TestFactories.Load<PackedScene>($"res://scenes/levels/encounters/{name}.tscn").Instantiate<DestructibleNest>();
			nest.Position = ahead.Rotated(Vector3.Up, (i - 1) * 1.1f) * 3;
			runner.Scene().AddChild(nest);
			nest.SetProcess(false);
			return nest;
		}).ToList();
		await TestFactories.AwaitPhysicsFrames(runner, 3);

		AssertBool(TestFactories.CastSpell(harness, spell, 1)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => nests.All(nest => nest.HealthComponent.CurrentHealth < nest.HealthComponent.MaxHealth), 4);
	}

	private static System.Collections.Generic.List<FloorSplat> Splats(Node root) => root.GetTree().Root.FindChildren("*", "", true, false)
		.OfType<FloorSplat>().Where(splat => splat.IsVisibleInTree()).ToList();
}
