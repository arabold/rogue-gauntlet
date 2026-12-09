namespace RogueGauntlet.Tests;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Targeted deliveries preserve owner selection and delayed-hit cancellation, strike one monster directly and splash the
/// rest, and reach to the body's edge. Cases cover the delivery kinds whose code paths differ; Rockfall and Brimstone share
/// the strike path and differ only in their falling visual.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class TargetedSpellTest
{
	/// <summary>
	/// A three-shot cast at a lone monster: the shots beyond it fly a fan centred on it, so close by it takes all three in
	/// full and far away one in full and the other two's splash. Chain Lightning's five hops relay back through the caster
	/// every other hop: it, the caster, it, the caster, it.
	/// </summary>
	[TestCase("Fireball", 3, 3f, 3f)]
	[TestCase("Fireball", 3, 10f, 2f)]
	[TestCase("Lightning Orb", 3, 3f, 3f)]
	[TestCase("Lightning Orb", 3, 10f, 2f)]
	[TestCase("Chain Lightning", 5, 3f, 3f)]
	public async Task ALoneMonsterTakesTheFanByItsDistance(string name, int shots, float distance, float fullHits)
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var target = await SpawnTarget(runner, new Vector3(0, 0, -distance));
		target.HealthComponent.SetHealth(500, 500);
		var spell = WithShotsAtLevelThree(harness, name, shots);
		AssertBool(TestFactories.CastSpell(harness, name, 3)).IsTrue();
		await TestFactories.AwaitTargetedSpellSettled(runner, spell);
		AssertFloat(target.HealthComponent.CurrentHealth)
			.IsEqualApprox(500 - fullHits * TestFactories.SpellAmount(spell.Definition.DamageScaleByLevel[2]), .01);
	}

	[TestCase("Fireball")]
	[TestCase("Lightning Orb")]
	[TestCase("Brimstone")]
	public async Task MovingAwayOrCancelingPreventsDelayedHits(string name)
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var start = new Vector3(0, 0, -4);
		var target = await SpawnTarget(runner, start);
		var spell = TestFactories.GetSpell<TargetedSpell>(harness, name);

		ulong cast = Engine.GetPhysicsFrames();
		AssertBool(TestFactories.CastSpell(harness, name, 1)).IsTrue(); await TestFactories.AwaitPhysicsFrames(runner, 3);
		target.GlobalPosition = new Vector3(0, 0, -15);
		await TestFactories.AwaitTargetedSpellSettled(runner, spell);
		float flight = (Engine.GetPhysicsFrames() - cast) / (float)Engine.PhysicsTicksPerSecond;
		AssertFloat(target.HealthComponent.CurrentHealth).IsEqual(50);

		// A canceled cast at a target that stays put deals nothing over the time a strike took to land.
		target.GlobalPosition = start;
		AssertBool(TestFactories.CastSpell(harness, name, 1)).IsTrue(); await TestFactories.AwaitPhysicsFrames(runner, 3);
		spell.Cancel();
		await TestFactories.AwaitPhysicsSeconds(runner, flight);
		AssertFloat(target.HealthComponent.CurrentHealth).IsEqual(50);
	}

	[TestCase]
	public async Task ForwardTargetingPrefersFrontEnemy()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var targetFront = await SpawnTarget(runner, new Vector3(0, 0, -3), "FrontTarget");
		var targetSide = await SpawnTarget(runner, new Vector3(3, 0, -4), "SideTarget");

		AssertBool(TestFactories.CastSpell(harness, "Fireball", 1)).IsTrue();
		await TestFactories.AwaitTargetedSpellSettled(runner, TestFactories.GetSpell<TargetedSpell>(harness, "Fireball"));
		// Level 1 Fireball has 1 projectile and must target the front enemy.
		AssertFloat(targetFront.HealthComponent.CurrentHealth).IsLess(50);
		AssertFloat(targetSide.HealthComponent.CurrentHealth).IsEqual(50);
	}

	[TestCase]
	public async Task DistinctAvailableEnemiesEachReceiveOneStrike()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var targets = new[]
		{
			await SpawnTarget(runner, new Vector3(0, 0, -5), "TargetA"),
			await SpawnTarget(runner, new Vector3(4.5f, 0, -5), "TargetB"),
			await SpawnTarget(runner, new Vector3(-4.5f, 0, -5), "TargetC"),
		};
		var spell = WithShotsAtLevelThree(harness, "Fireball", targets.Length);

		AssertBool(TestFactories.CastSpell(harness, "Fireball", 3)).IsTrue();
		await TestFactories.AwaitTargetedSpellSettled(runner, spell);
		float oneStrike = 50 - TestFactories.SpellAmount(spell.Definition.DamageScaleByLevel[2]);
		foreach (var target in targets) AssertFloat(target.HealthComponent.CurrentHealth).IsEqualApprox(oneStrike, .01);
	}

	/// <summary>
	/// The monster a shot strikes takes the full hit and the spell's stagger, if it has one; its neighbour takes only the
	/// splash share, which carries no effect. A spell without a stagger wears no poise, not even a weapon's default.
	/// </summary>
	[TestCase("Fireball")]
	[TestCase("Ice Lance")]
	[TestCase("Lightning Orb")]
	public async Task TheMonsterStruckTakesTheHitAndTheEffectAndItsNeighbourTheSplash(string name)
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var primary = await SpawnTarget(runner, new Vector3(0, 0, -4), "Primary", poise: true);
		var bystander = await SpawnTarget(runner, new Vector3(1.2f, 0, -4), "Bystander", poise: true);
		var spell = TestFactories.GetSpell<TargetedSpell>(harness, name);
		float hit = TestFactories.SpellAmount(spell.Definition.DamageScaleByLevel[0]);

		AssertBool(TestFactories.CastSpell(harness, name, 1)).IsTrue();
		await TestFactories.AwaitTargetedSpellSettled(runner, spell);
		AssertFloat(primary.HealthComponent.CurrentHealth).IsEqualApprox(50 - hit, .01);
		AssertFloat(bystander.HealthComponent.CurrentHealth).IsEqualApprox(50 - hit * spell.Definition.SplashDamageScale, .01);
		float stagger = spell.Definition.PayloadAt(1).Carry(default).PoiseDamage;
		AssertFloat(primary.HurtBoxComponent.Poise.Current).IsEqual(primary.HurtBoxComponent.Poise.Maximum - stagger);
		AssertFloat(bystander.HurtBoxComponent.Poise.Current).IsEqual(bystander.HurtBoxComponent.Poise.Maximum);
	}

	/// <summary>
	/// Petrify turns the monster it strikes to stone for its seconds, under the petrified look and with its hit, and leaves
	/// the one beside it untouched: one target, no splash.
	/// </summary>
	[TestCase]
	public async Task PetrifyHoldsTheMonsterStruckForItsSecondsAndNoOneBesideIt()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var primary = await SpawnTarget(runner, new Vector3(0, 0, -4), "Primary");
		var bystander = await SpawnTarget(runner, new Vector3(1.2f, 0, -4), "Bystander");
		var spell = TestFactories.GetSpell<TargetedSpell>(harness, "Petrify");
		var petrify = spell.Definition.Effects.OfType<StateEffect>().Single();

		AssertBool(TestFactories.CastSpell(harness, "Petrify", 1)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => primary.Frozen);
		ulong petrified = Engine.GetPhysicsFrames();
		AssertFloat(primary.HealthComponent.CurrentHealth).IsEqualApprox(50 - TestFactories.SpellAmount(spell.Definition.DamageScaleByLevel[0]), .01);
		AssertBool(primary.BuffController.HasCondition(petrify.Look)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !primary.Frozen, petrify.AmountAt(1) + 1);
		AssertFloat((Engine.GetPhysicsFrames() - petrified) / (float)Engine.PhysicsTicksPerSecond).IsEqualApprox(petrify.AmountAt(1), .05);
		AssertFloat(bystander.HealthComponent.CurrentHealth).IsEqual(50);
		AssertBool(bystander.Frozen).IsFalse();
	}

	/// <summary>A splash reaches to the body's edge: a big monster beside the strike is caught where a smaller one is not.</summary>
	[TestCase]
	public async Task ASplashReachesABigMonsterFartherOut()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var spell = TestFactories.GetSpell<TargetedSpell>(harness, "Lightning Orb");
		await SpawnTarget(runner, new Vector3(0, 0, -4), "Primary");
		// Both stand 3 m beside the strike: past a standard body's reach of the 2.2 m splash, within a 1 m body's.
		var small = await SpawnTarget(runner, new Vector3(-3, 0, -4), "Small");
		var big = await SpawnTarget(runner, new Vector3(3, 0, -4), "Big");
		var body = (CapsuleShape3D)big.BodyShape.Shape.Duplicate();
		body.Radius = 1;
		big.BodyShape.Shape = body;

		AssertBool(TestFactories.CastSpell(harness, "Lightning Orb", 1)).IsTrue();
		await TestFactories.AwaitTargetedSpellSettled(runner, spell);
		AssertFloat(small.HealthComponent.CurrentHealth).IsEqual(50);
		AssertFloat(big.HealthComponent.CurrentHealth).IsLess(50);
	}

	[TestCase]
	public async Task ChainLightningChainsFromLevelOneOutsideInitialCone()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var first = await SpawnTarget(runner, new Vector3(0, 0, -3), "First");
		var second = await SpawnTarget(runner, new Vector3(2.5f, 0, 1.5f), "Second");
		var third = await SpawnTarget(runner, new Vector3(4.5f, 0, 2.5f), "Third");
		var spell = TestFactories.GetSpell<TargetedSpell>(harness, "Chain Lightning");

		AssertBool(TestFactories.CastSpell(harness, "Chain Lightning", 1)).IsTrue();
		await TestFactories.AwaitTargetedSpellSettled(runner, spell);
		AssertFloat(first.HealthComponent.CurrentHealth).IsLess(50);
		AssertFloat(second.HealthComponent.CurrentHealth).IsLess(50);
		AssertFloat(third.HealthComponent.CurrentHealth).IsLess(50);
	}

	[TestCase("Rockfall")]
	[TestCase("Brimstone")]
	public async Task FallingStrikesAimOnceAtATargetAndDamageWhenTheyLand(string name)
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var target = await SpawnTarget(runner, new Vector3(2, 0, 0));
		var spell = TestFactories.GetSpell<TargetedSpell>(harness, name);
		var hits = new List<(ulong Frame, ulong Tick)>();
		var impacts = new List<(ulong Frame, ulong Tick)>();
		target.HurtBoxComponent.DamageResolved += (_, _, _) => hits.Add(Now());

		AssertBool(TestFactories.CastSpell(harness, name, 1)).IsTrue();
		// Strikes are the non-cosmetic falls; debris never deals damage.
		var strikes = runner.Scene().FindChildren("*", "", true, false).Select(node => node switch
		{
			EarthSpellVisual { Cosmetic: false, Fall: { } fall } earth => (Visual: (Node3D)earth, Fall: fall),
			FireSpellVisual { Cosmetic: false, Meteor.Fall: { } fall } fire => (fire, fall),
			_ => default,
		}).Where(strike => strike.Visual != null).ToArray();
		int expectedWaves = ((FallingStrikeDelivery)spell.Definition.Delivery).WavesAt(1);
		AssertInt(strikes.Length).IsEqual(spell.Definition.TargetsByLevel[0] * expectedWaves);
		// Exactly one strike per wave is aimed at the target; the excess strikes drop at random.
		AssertInt(strikes.Count(strike => strike.Visual.GlobalPosition.DistanceTo(target.GlobalPosition) < .1f)).IsEqual(expectedWaves);

		// Damage is scheduled on the physics clock from the visual's authored delay and flight time; the visual lands
		// on its own timeline.
		foreach (var (_, fall) in strikes) fall.Impact += () => impacts.Add(Now());
		await TestFactories.AwaitPhysicsUntil(runner, () => impacts.Count == strikes.Length && !spell.IsPhysicsProcessing());

		AssertInt(hits.Count).IsGreater(0);
		// Strike 0 targeted the monster and lands directly on it.
		bool inSync = hits[0].Frame == impacts[0].Frame || Math.Abs((long)hits[0].Tick - (long)impacts[0].Tick) <= 1;
		AssertBool(inSync).OverrideFailureMessage($"strike 0 hit at {hits[0]} but landed at {impacts[0]} (frame, tick)").IsTrue();
	}

	[TestCase]
	public async Task MovingMonsterWithinAoETakesDamage()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var target = await SpawnTarget(runner, new Vector3(0, 0, -3));
		AssertBool(TestFactories.CastSpell(harness, "Brimstone", 1)).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		// Monster moves 1.5m sideways while the meteor is in flight; still within the 2.5m impact blast.
		target.GlobalPosition = new Vector3(1.5f, 0, -3);
		await TestFactories.AwaitPhysicsUntil(runner, () => target.HealthComponent.CurrentHealth < 50);
	}

	[TestCase]
	public async Task SpellsTargetThePracticeTarget()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var health = harness.PracticeTarget.GetNode<HealthComponent>("HealthComponent");
		float before = health.CurrentHealth;

		AssertBool(TestFactories.CastSpell(harness, "Fireball", 1)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => health.CurrentHealth < before);
	}

	[TestCase]
	public async Task ShotsWithoutATargetFlyAFixedFanAhead()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		harness.Player.InputController.SetPhysicsProcess(false);
		harness.Player.MovementComponent.SetPhysicsProcess(false);
		TestFactories.MovePracticeTargetAway(harness);
		Vector3 ahead = (-harness.Player.GlobalBasis.Z with { Y = 0 }).Normalized();
		var spell = WithShotsAtLevelThree(harness, "Fireball", 3);

		AssertBool(TestFactories.CastSpell(harness, "Fireball", 3)).IsTrue();
		var shots = runner.Scene().FindChildren("*", "", true, false).OfType<Projectile>().Where(shot => shot.IsPhysicsProcessing()).ToArray();
		AssertInt(shots.Length).IsEqual(3);
		// The first flies straight ahead so directional casting works with no targets; the rest fan out a spacing apart
		// on alternate sides.
		float spacing = ((FanDelivery)spell.Definition.Delivery).ScatterSpacing;
		float[] expected = [0, spacing, -spacing];
		for (int i = 0; i < shots.Length; i++)
			AssertFloat(Mathf.RadToDeg(ahead.SignedAngleTo(shots[i].Direction with { Y = 0 }, Vector3.Up))).IsEqualApprox(expected[i], .1f);
	}

	/// <summary>
	/// The arena's <paramref name="name"/> on a private copy of its definition that fires <paramref name="shots"/> at
	/// level 3, so a case counts strikes whatever the shipped counts are.
	/// </summary>
	private static TargetedSpell WithShotsAtLevelThree(CombatHarness harness, string name, int shots)
	{
		var spell = TestFactories.GetSpell<TargetedSpell>(harness, name);
		var staged = (TargetedSpellDefinition)spell.Definition.Duplicate();
		int[] targets = [.. staged.TargetsByLevel];
		targets[2] = shots;
		staged.TargetsByLevel = targets;
		spell.Definition = staged;
		return spell;
	}

	[TestCase]
	public async Task DeadEnemiesOnScreenAreIgnoredByFireballAndDoNotBlockShots()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var dead = await SpawnTarget(runner, new Vector3(0, 0, -3), "DeadTarget");
		var living = await SpawnTarget(runner, new Vector3(0, 0, -6), "LivingTarget");

		dead.HealthComponent.TakeDamage(dead.HealthComponent.MaxHealth * 2);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(dead.IsDead && dead.IsInsideTree()).IsTrue();

		var spell = TestFactories.GetSpell<TargetedSpell>(harness, "Fireball");
		AssertBool(TestFactories.CastSpell(harness, "Fireball", 1)).IsTrue();
		await TestFactories.AwaitTargetedSpellSettled(runner, spell);

		AssertFloat(living.HealthComponent.CurrentHealth).IsLess(50);
	}

	private static (ulong Frame, ulong Tick) Now() => (Engine.GetProcessFrames(), Engine.GetPhysicsFrames());

	/// <summary>Spawns the case's target; the arena's practice target moves out of range so it takes no strikes.</summary>
	/// <summary>A still minion; a case that reads poise keeps it (<paramref name="poise"/>), as one dose never breaks it.</summary>
	private static async Task<EnemyBase> SpawnTarget(ISceneRunner runner, Vector3 position, string name = "Target", bool poise = false)
	{
		TestFactories.MovePracticeTargetAway(runner.Scene().GetNode<CombatHarness>("Instructions"));
		var target = TestFactories.SpawnCombatMonster(runner.Scene(), position, name);
		await TestFactories.AwaitPhysicsFrames(runner, 2); TestFactories.PrepareCombatMonster(target);
		// Rear and staggered bonuses would scale direct hits; these cases count strikes only.
		target.HurtBoxComponent.Vulnerability = null;
		if (!poise) target.HurtBoxComponent.Poise = null;
		return target;
	}
}
