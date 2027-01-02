namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The rules of the one effect list on real monsters: health lands through the hurtbox past armor and Vulnerable
/// raises it, health over time heals by the tick, a burn ticks at its own fixed rate (harder on a held
/// monster), Slowed halves movement while it lasts, an attribute potion raises its attribute for good without healing,
/// every entry lands at its chance on a seeded stream, and an element's resistance scales its damage and its effects'
/// doses. Freezes
/// (<see cref="ActorFrozenStatusTest"/>), marks (<see cref="CombatPositioningTest"/>), pushes (<see cref="AreaDamageSpellTest"/>),
/// cures (<see cref="StatusConditionTest"/>) and stat changes (<see cref="ActiveBuffTest"/>) have their own suites.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class EffectRulesTest
{
	[TestCase]
	public async Task HealthSlowAndVulnerableActOnARealMonster()
	{
		using var runner = TestFactories.LoadCombatHarness();
		await TestFactories.SettleCombatHarness(runner, 5);
		var monster = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(3, 0, 0), "Target");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(monster);
		monster.HurtBoxComponent.Armor = 10;
		monster.HealthComponent.SetHealth(30, 50);
		var target = (IBuffTarget)monster;

		AssertBool(new HealthEffect { Points = .2f, OfMaxHealth = true }.TryApply(target, default)).IsTrue();
		AssertFloat(monster.HealthComponent.CurrentHealth).IsEqualApprox(40, .001);
		// A loss passes armor; a Vulnerable target takes it half again.
		new HealthEffect { Points = -4 }.TryApply(target, default);
		AssertFloat(monster.HealthComponent.CurrentHealth).IsEqualApprox(36, .001);
		new StateEffect { State = ActorState.Vulnerable, Seconds = 5 }.TryApply(target, default);
		new HealthEffect { Points = -4 }.TryApply(target, default);
		AssertFloat(monster.HealthComponent.CurrentHealth).IsEqualApprox(30, .001);

		// Two ticks of two points heal four, then it ends; a slow halves movement meanwhile, until it ends.
		var regeneration = new HealthOverTime { Points = 2, Seconds = 2 };
		regeneration.TryApply(target, default);
		AssertBool(new StateEffect { State = ActorState.Slowed, Seconds = 1 }.TryApply(target, default)).IsTrue();
		AssertFloat(monster.MovementComponent.StatusSpeedFactor).IsEqual(.5f);
		await TestFactories.AwaitPhysicsUntil(runner, () => !monster.BuffController.HasState(ActorState.Slowed), 2);
		AssertFloat(monster.MovementComponent.StatusSpeedFactor).IsEqual(1f);
		await TestFactories.AwaitPhysicsUntil(runner, () => !monster.BuffController.HasEquivalent(regeneration), 2);
		AssertFloat(monster.HealthComponent.CurrentHealth).IsEqualApprox(34, .001);
	}

	[TestCase]
	public async Task AnAttributePotionRaisesItsAttributeForGoodWithoutHealing()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var player = harness.Player;
		var health = player.HealthComponent;
		health.TakeDamage(10);
		float vitality = player.Stats.Vitality, maxHealth = health.MaxHealth, missing = maxHealth - health.CurrentHealth;

		TestFactories.Load<ConsumableItem>("res://scenes/items/potions/potion_vitality_large.tres").PerformAction(player);
		AssertFloat(player.Stats.Vitality).IsGreater(vitality);
		// Vitality raised the maximum; current health rose with it, so the damage taken stays.
		AssertFloat(health.MaxHealth).IsGreater(maxHealth);
		AssertFloat(health.MaxHealth - health.CurrentHealth).IsEqualApprox(missing, .001);
	}

	[TestCase]
	public async Task ABurnTicksAtItsOwnRateAndHarderOnAHeldMonster()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var free = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "Free");
		var held = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(-2, 0, 0), "Held");
		await TestFactories.AwaitPhysicsFrames(runner, 2); TestFactories.PrepareCombatMonster(free); TestFactories.PrepareCombatMonster(held);
		var burn = new HealthOverTime { Points = -1, Element = DamageElement.Fire, Ticks = 2, Seconds = 1,
			Look = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/burning.tres") };
		held.BuffController.ApplyBuff(new StateEffect { State = ActorState.Stunned, Seconds = 8 });
		foreach (var monster in new[] { free, held })
		{
			monster.BuffController.ApplyBuff(burn, new EffectContext(0, harness.Player, DamageSourceFlags.Player));
			monster.BuffController.ApplyBuff(burn, new EffectContext(0, harness.Player, DamageSourceFlags.Player));
		}
		await TestFactories.AwaitPhysicsUntil(runner, () => !free.Burning && !held.Burning);
		float burned = burn.LossPerSecond();
		AssertFloat(free.HealthComponent.CurrentHealth).IsEqualApprox(50 - burned, .01);
		AssertFloat(held.HealthComponent.CurrentHealth).IsEqualApprox(50 - burned * StateEffect.VulnerableDamageScale, .01);
	}

	[TestCase]
	public async Task AnElementsResistanceScalesItsDamageAndItsEffectsDose()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var resists = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(3, 0, 0), "Resists");
		var plain = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(0, 0, 3), "Plain");
		var weak = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(-3, 0, 0), "Weak");
		var monsters = new[] { resists, plain, weak };
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var emphasis = new System.Collections.Generic.Dictionary<EnemyBase, DamageEmphasis>();
		foreach (var monster in monsters)
		{
			TestFactories.PrepareCombatMonster(monster);
			monster.HurtBoxComponent.DamageResolved += (_, _, flags) => emphasis[monster] = (DamageEmphasis)flags;
		}
		resists.HurtBoxComponent.SetResistance(DamageElement.Fire, .5f);
		weak.HurtBoxComponent.SetResistance(DamageElement.Fire, -.5f);

		// A fire blast carrying a burn, a chill and a poison: the poison is its own element, so no fire resistance shortens it.
		var burn = new HealthOverTime { Points = -2.5f, Element = DamageElement.Fire, Seconds = 2 };
		var chill = new StateEffect { State = ActorState.Slowed, Seconds = 2 };
		var poison = new HealthOverTime { Points = -1, Element = DamageElement.Poison, Seconds = 2 };
		var blast = new DamageContext { Amount = 10, Element = DamageElement.Fire, Faction = DamageSourceFlags.Player,
			OwnerNode = harness.Player, DeliveryKind = DamageDeliveryKind.AreaImpact, Payload = new ContactPayload([burn, chill, poison]) };
		double Seconds(EnemyBase monster, LastingEffect effect) =>
			monster.BuffController.ActiveBuffs.FirstOrDefault(active => active.Effect == effect)?.RemainingDuration ?? 0;

		// +50%: half the damage and half the fire's seconds; −50%: half again of both. The poison is untouched.
		AssertFloat(resists.HurtBoxComponent.ResolveDamage(in blast).Amount).IsEqualApprox(5, .001);
		AssertFloat(plain.HurtBoxComponent.ResolveDamage(in blast).Amount).IsEqualApprox(10, .001);
		AssertFloat(weak.HurtBoxComponent.ResolveDamage(in blast).Amount).IsEqualApprox(15, .001);
		AssertThat(emphasis[resists]).IsEqual(DamageEmphasis.Resisted);
		AssertThat(emphasis[plain]).IsEqual(DamageEmphasis.None);
		AssertThat(emphasis[weak]).IsEqual(DamageEmphasis.Weak);
		AssertThat(new[] { Seconds(resists, burn), Seconds(resists, chill), Seconds(resists, poison) }).IsEqual(new[] { 1d, 1d, 2d });
		AssertThat(new[] { Seconds(plain, burn), Seconds(plain, chill), Seconds(plain, poison) }).IsEqual(new[] { 2d, 2d, 2d });
		AssertThat(new[] { Seconds(weak, burn), Seconds(weak, chill), Seconds(weak, poison) }).IsEqual(new[] { 3d, 3d, 2d });

		// The burn's ticks take nothing more: its own 2.5 a second after every hit, for however long the dose lets it burn,
		// so a burn half as long deals half its damage.
		await TestFactories.AwaitPhysicsUntil(runner, () => monsters.All(monster => monster.BuffController.ActiveBuffs.Count == 0), 6);
		AssertFloat(resists.HealthComponent.CurrentHealth).IsEqualApprox(50 - 5 - 2.5 * 1 - 2, .01);
		AssertFloat(plain.HealthComponent.CurrentHealth).IsEqualApprox(50 - 10 - 2.5 * 2 - 2, .01);
		AssertFloat(weak.HealthComponent.CurrentHealth).IsEqualApprox(50 - 15 - 2.5 * 3 - 2, .01);

		// Poison resistance does to the poison what fire resistance does to the burn, and full resistance stops it.
		resists.HurtBoxComponent.SetResistance(DamageElement.Poison, .5f);
		weak.HurtBoxComponent.SetResistance(DamageElement.Poison, ResistanceRules.Immune);
		foreach (var monster in monsters) Effect.ApplyDosed(monster, monster.HurtBoxComponent, default, [poison], DamageElement.None);
		AssertThat(monsters.Select(monster => Seconds(monster, poison)).ToArray()).IsEqual(new[] { 1d, 2d, 0d });
		foreach (var monster in monsters) monster.BuffController.ClearBuffs();

		// A pool has no seconds to shorten, so its ticks take the resistance instead.
		foreach (var monster in monsters)
		{
			monster.HealthComponent.SetHealth(50, 50);
			monster.BuffController.Hold(poison, harness, true);
		}
		await TestFactories.AwaitPhysicsUntil(runner, () => plain.HealthComponent.CurrentHealth <= 48, 4);
		AssertFloat(resists.HealthComponent.CurrentHealth).IsEqualApprox(49, .01);
		AssertFloat(weak.HealthComponent.CurrentHealth).IsEqual(50);
		foreach (var monster in monsters) monster.BuffController.RemoveStatuses(harness);

		// 100% resists the element outright: no damage, nothing takes hold, and the hit reads as immunity.
		plain.HurtBoxComponent.SetResistance(DamageElement.Fire, ResistanceRules.Immune);
		float before = plain.HealthComponent.CurrentHealth;
		AssertThat(plain.HurtBoxComponent.ResolveDamage(in blast).Outcome).IsEqual(DamageOutcome.Invulnerable);
		AssertFloat(plain.HealthComponent.CurrentHealth).IsEqual(before);
		AssertInt(plain.BuffController.ActiveBuffs.Count).IsEqual(0);

		// Nothing resists arcane: a monster that resists every other element, and is told to resist arcane too, takes an
		// arcane blast whole and its chill for every second.
		foreach (var element in ResistanceRules.Elements) resists.HurtBoxComponent.SetResistance(element, ResistanceRules.Cap);
		resists.HurtBoxComponent.SetResistance(DamageElement.Arcane, ResistanceRules.Cap);
		var arcane = blast with { Element = DamageElement.Arcane, Payload = new ContactPayload([chill]) };
		AssertFloat(resists.HurtBoxComponent.ResolveDamage(in arcane).Amount).IsEqualApprox(10, .001);
		AssertThat(emphasis[resists]).IsEqual(DamageEmphasis.None);
		AssertThat(Seconds(resists, chill)).IsEqual(2d);

		// The hero's resistance comes from gear and stops at 75%, however much is worn.
		var player = harness.Player;
		var fireproof = new StatChange { Seconds = 30, Modifiers = [new StatModifier { Stat = StatType.FireResistance, Value = .5f }] };
		fireproof.TryApply(player, default);
		fireproof.TryApply(player, default);
		float health = player.HealthComponent.CurrentHealth;
		player.HurtBoxComponent.ResolveDamage(new DamageContext { Amount = 20, Element = DamageElement.Fire,
			Faction = DamageSourceFlags.Enemy, DeliveryKind = DamageDeliveryKind.AreaImpact });
		AssertFloat(health - player.HealthComponent.CurrentHealth).IsEqualApprox(20 * (1 - ResistanceRules.Cap), .001);

		// Poison is the one thing the hero can become immune to.
		var venomproof = new StatChange { Seconds = 30, Modifiers = [new StatModifier { Stat = StatType.PoisonResistance, Value = 1.2f }] };
		venomproof.TryApply(player, default);
		health = player.HealthComponent.CurrentHealth;
		player.HurtBoxComponent.ResolveDamage(new DamageContext { Amount = 20, Element = DamageElement.Poison,
			Faction = DamageSourceFlags.Enemy, DeliveryKind = DamageDeliveryKind.AreaImpact });
		AssertFloat(player.HealthComponent.CurrentHealth).IsEqual(health);

		// A monster immune to one state shrugs off that state alone; the hero takes every one.
		var slime = TestFactories.SpawnCombatMonster(harness, new Vector3(0, 0, 8), "Slime", "res://scenes/enemies/slime/acid_blob.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var confusion = new StateEffect { State = ActorState.Confused, Seconds = 5 };
		AssertBool(confusion.TryApply(slime, default)).IsFalse();
		AssertBool(new StateEffect { State = ActorState.Stunned, Seconds = 5 }.TryApply(slime, default)).IsTrue();
		AssertBool(confusion.TryApply(player, default)).IsTrue();
	}

	[TestCase]
	public void AnEntryLandsAtItsChanceAndASeedReplaysIt()
	{
		var controller = TestFactories.AddToSceneTree(new BuffController());
		// No look, so every landing stacks and counts.
		var venom = new StateEffect { State = ActorState.Slowed, Seconds = 60, Chance = .35f };
		int Landings(ulong seed)
		{
			controller.ClearBuffs();
			var random = new RandomNumberGenerator { Seed = seed };
			for (int roll = 0; roll < 400; roll++) venom.TryApply(controller.Target, new EffectContext(Random: random));
			return controller.ActiveBuffs.Count;
		}

		int landed = Landings(7);
		AssertInt(landed).IsBetween(110, 170);
		AssertInt(Landings(7)).IsEqual(landed);
		AssertString(Effect.DescribeAll([venom]).Single().Text).EndsWith("(35% chance)");
	}

	/// <summary>Armor applies only to steel, resistance only to its own element, and the defender reacts once.</summary>
	[TestCase]
	public async Task MixedDamageResolvesAsOneHitEvenAgainstAnImmuneTarget()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var _ = runner;
		var target = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(3, 0, 0), "Mixed");
		TestFactories.PrepareCombatMonster(target);
		var hurt = target.HurtBoxComponent;
		hurt.SetResistance(DamageElement.Fire, -.5f);
		hurt.SetResistance(DamageElement.Water, 1);
		hurt.Armor = 8;
		int contacts = 0;
		hurt.DamageResolved += (_, _, _) => contacts++;
		using var rng = new RandomNumberGenerator { Seed = 71 };
		var hit = new DamageContext
		{
			Amount = 10, OwnerNode = harness.Player, Faction = DamageSourceFlags.Player, Random = rng,
			Bonuses = new(new(DamageElement.Fire, .2f), new(DamageElement.Water, .4f)),
			DeliveryKind = DamageDeliveryKind.DirectMelee,
		};
		float physical = ArmorRules.Mitigate(10, hurt.Armor, hurt.MinimumDamage, rng);
		rng.Seed = 71;
		AssertFloat(hurt.ResolveDamage(in hit).Amount).IsEqualApprox(physical + 3, .001);
		AssertInt(contacts).IsEqual(1);
		// A frost bolt on a fiery crossbow can still hurt a water-immune target.
		var bolt = hit with { Element = DamageElement.Water, DeliveryKind = DamageDeliveryKind.Projectile };
		AssertFloat(hurt.ResolveDamage(in bolt).Amount).IsEqualApprox(3, .001);
		AssertInt(contacts).IsEqual(2);
	}

	[TestCase]
	public void HealthEffectDescribeScalesWithPowerOnlyWhenEnabled()
	{
		var scaled = new HealthEffect { Points = 10, ScalesWithPower = true };
		var fixedPoints = new HealthEffect { Points = 10, ScalesWithPower = false };
		AssertString(scaled.Describe(powerScale: 1.30f)).IsEqual("Heals 13");
		AssertString(fixedPoints.Describe(powerScale: 1.30f)).IsEqual("Heals 10");
	}

}