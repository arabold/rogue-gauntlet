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
/// rest, reach to the body's edge, scale secondary fan shots, and keep the Fireball collision scale constant.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class TargetedSpellTest
{
	/// <summary>
	/// A three-shot cast at a lone monster: the shots beyond it fly a fan centred on it, so close by it takes all three in
	/// full and far away one in full and the other two's splash. Chain Lightning's five hops relay back through the caster
	/// every other hop: it, the caster, it, the caster, it.
	/// </summary>
	[TestCase("Fireball", 3, 3f, 2f)]
	[TestCase("Fireball", 3, 10f, 1.5f)]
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

	/// <summary>Burn ticks and a slowing crater must leave the camera still after impact.</summary>
	[TestCase("Fireball")]
	[TestCase("Tremor")]
	public async Task OnlyTheImpactShakesTheCamera(string name)
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var target = await SpawnTarget(runner, new Vector3(0, 0, -2));
		target.HealthComponent.SetHealth(500, 500);
		var contacts = new System.Collections.Generic.List<CombatContactFeedback>();
		target.HurtBoxComponent.ContactResolved += (in CombatContactFeedback contact) =>
		{
			if (contact.Damage > 0) contacts.Add(contact);
		};
		AssertBool(TestFactories.CastSpell(harness, name, 1)).IsTrue();
		if (name == "Tremor")
		{
			await TestFactories.AwaitPhysicsSeconds(runner, 2f);
			AssertInt(contacts.Count).IsEqual(1);
		}
		else
		{
			await TestFactories.AwaitPhysicsUntil(runner, () => contacts.Count >= 3, 2f);
			AssertInt(contacts.Count).IsGreaterEqual(3);
		}
		AssertInt(contacts.Count(hit => hit.CameraImpulse > 0)).IsEqual(1);
		AssertBool(contacts.Any(hit => hit.CameraImpulse > 0 && hit.Context.DeliveryKind != DamageDeliveryKind.Status
			&& !hit.Context.IsLingering)).IsTrue();
	}

	[TestCase("Fireball")]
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
		float oneStrike = TestFactories.SpellAmount(spell.Definition.DamageScaleByLevel[2]);
		float primary = ((FanDelivery)spell.Definition.Delivery).SecondaryShotDamageScale;
		AssertFloat(targets[0].HealthComponent.CurrentHealth).IsEqualApprox(50 - oneStrike, .01);
		AssertFloat(targets[1].HealthComponent.CurrentHealth).IsEqualApprox(50 - oneStrike * primary, .01);
		AssertFloat(targets[2].HealthComponent.CurrentHealth).IsEqualApprox(50 - oneStrike * primary, .01);
	}

	/// <summary>
	/// The monster a shot strikes takes the full hit and the spell's stagger, if it has one; its neighbour takes only the
	/// splash share, which carries no effect. A spell without a stagger wears no poise, not even a weapon's default.
	/// </summary>
	[TestCase("Fireball")]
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

	/// <summary>A splash reaches to the body's edge: a big monster beside the strike is caught where a smaller one is not.</summary>
	[TestCase]
	public async Task ASplashReachesABigMonsterFartherOut()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var spell = TestFactories.GetSpell<TargetedSpell>(harness, "Fireball");
		await SpawnTarget(runner, new Vector3(0, 0, -4), "Primary");
		// Both stand 3.1 m beside the strike: past a standard body's reach of the 2.4 m splash, within a 1 m body's.
		var small = await SpawnTarget(runner, new Vector3(-3.1f, 0, -4), "Small");
		var big = await SpawnTarget(runner, new Vector3(3.1f, 0, -4), "Big");
		var body = (CapsuleShape3D)big.BodyShape.Shape.Duplicate();
		body.Radius = 1;
		big.BodyShape.Shape = body;

		AssertBool(TestFactories.CastSpell(harness, "Fireball", 1)).IsTrue();
		await TestFactories.AwaitTargetedSpellSettled(runner, spell);
		AssertFloat(small.HealthComponent.CurrentHealth).IsEqual(50);
		AssertFloat(big.HealthComponent.CurrentHealth).IsLess(50);
	}

	[TestCase]
	public async Task FireballKeepsUnitCollisionScaleAndRestoresItsFlamesOnReuse()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		TestFactories.MovePracticeTargetAway(harness);

		AssertBool(TestFactories.CastSpell(harness, "Fireball", 5)).IsTrue();
		var shots = runner.Scene().FindChildren("*", "", true, false).OfType<Projectile>().Where(shot => shot.IsPhysicsProcessing()).ToArray();
		AssertInt(shots.Length).IsEqual(3);
		foreach (FireballProjectile shot in shots)
		{
			AssertBool(shot.Scale.IsEqualApprox(Vector3.One)).IsTrue();
			var large = shot.Flames.Scale;
			shot.ConfigureSpellVisual(1);
			AssertFloat(shot.Flames.Scale.Length()).IsLess(large.Length());
			shot.ConfigureSpellVisual(5);
			AssertBool(shot.Flames.Scale.IsEqualApprox(large)).IsTrue();
		}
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

		using var sounds = new CueLog();
		AssertBool(TestFactories.CastSpell(harness, "Chain Lightning", 1)).IsTrue();
		await TestFactories.AwaitTargetedSpellSettled(runner, spell);
		AssertFloat(first.HealthComponent.CurrentHealth).IsLess(50);
		AssertFloat(second.HealthComponent.CurrentHealth).IsLess(50);
		AssertFloat(third.HealthComponent.CurrentHealth).IsLess(50);
		// One crack of thunder, however many it strikes.
		AssertInt(sounds.Count(TestFactories.Load<SoundCueProfile>("res://scenes/audio/sound_cue_profiles/lightning_strike.tres"))).IsEqual(1);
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

	[TestCase(2, 2)]
	[TestCase(5, 3)]
	public async Task FireballsWithoutATargetLaunchInSequenceAlongAFixedFan(int level, int count)
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		harness.Player.InputController.SetPhysicsProcess(false);
		harness.Player.MovementComponent.SetPhysicsProcess(false);
		TestFactories.MovePracticeTargetAway(harness);
		Vector3 ahead = (-harness.Player.GlobalBasis.Z with { Y = 0 }).Normalized();
		var spell = TestFactories.GetSpell<TargetedSpell>(harness, "Fireball");

		AssertBool(TestFactories.CastSpell(harness, "Fireball", level)).IsTrue();
		var shots = runner.Scene().FindChildren("*", "", true, false).OfType<Projectile>().Where(shot => shot.IsPhysicsProcessing()).ToArray();
		AssertInt(shots.Length).IsEqual(count);
		Vector3 origin = shots[0].GlobalPosition;
		AssertInt(shots.Count(shot => shot.Visible)).IsEqual(1);
		await TestFactories.AwaitPhysicsUntil(runner, () => shots.All(shot => shot.Visible));
		await TestFactories.AwaitPhysicsFrames(runner, 1);
		// Once the last shot is moving, each preceding shot should still have its head start.
		float previous = float.PositiveInfinity;
		foreach (var shot in shots)
		{
			float distance = shot.GlobalPosition.DistanceTo(origin);
			AssertFloat(distance).IsGreater(0);
			AssertFloat(distance).IsLess(previous);
			previous = distance;
		}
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

	[TestCase]
	public async Task FireballVolleyRespectsMaxPerCastPlacesAtImpactsAndBurnsLateWalkers()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		TestFactories.MovePracticeTargetAway(harness);

		var center = await SpawnTarget(runner, new Vector3(0, 0, -5), "CenterTarget");
		var left = await SpawnTarget(runner, new Vector3(-4, 0, -5), "LeftTarget");
		var right = await SpawnTarget(runner, new Vector3(4, 0, -5), "RightTarget");
		var lateWalker = await SpawnTarget(runner, new Vector3(-12, 0, -5), "LateWalker");

		var spell = TestFactories.GetSpell<TargetedSpell>(harness, "Fireball");
		var stagedDef = (TargetedSpellDefinition)spell.Definition.Duplicate();
		var stagedGround = (StandingGroundProfile)stagedDef.Ground.Duplicate();
		stagedGround.MaxPerCast = 1;
		stagedDef.Ground = stagedGround;
		spell.Definition = stagedDef;

		AssertBool(TestFactories.CastSpell(harness, "Fireball", 5)).IsTrue();
		await TestFactories.AwaitTargetedSpellSettled(runner, spell);

		AssertFloat(center.HealthComponent.CurrentHealth).IsLess(50);
		AssertFloat(left.HealthComponent.CurrentHealth).IsLess(50);
		AssertFloat(right.HealthComponent.CurrentHealth).IsLess(50);

		var fields = runner.Scene().GetTree().GetNodesInGroup(StandingGroundCap.GroupName)
			.OfType<LingeringAreaField>()
			.Where(f => !f.HasEnded && f.IsPlayerSide)
			.ToArray();
		AssertInt(fields.Length).IsEqual(1);
		AssertFloat(fields[0].Center.HorizontalDistanceTo(harness.Player.GlobalPosition)).IsGreater(2.5f);

		AssertFloat(lateWalker.HealthComponent.CurrentHealth).IsEqual(50);
		lateWalker.GlobalPosition = fields[0].Center + new Vector3(0.5f, 0, 0);
		lateWalker.ResetPhysicsInterpolation();
		await TestFactories.AwaitPhysicsUntil(runner, () => lateWalker.HealthComponent.CurrentHealth < 50, 2.5f);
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
