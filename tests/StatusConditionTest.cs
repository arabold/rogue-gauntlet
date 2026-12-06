namespace RogueGauntlet.Tests;

using System.Linq;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Tests <see cref="BuffController"/>'s activations: one per look, refreshes, holds, cures and change notifications,
/// and the authored identity of looks (<see cref="StatusCondition"/>). Needs the Godot runtime: the controller is a
/// Node and effects are Resources. Expiry is driven by calling the physics callbacks directly, as in
/// <see cref="ActiveBuffTest"/>.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public partial class StatusConditionTest
{
	/// <summary>A lasting effect that only counts its removals.</summary>
	private sealed partial class CountingEffect : LastingEffect
	{
		public int RemoveCount;

		public override void OnRemove(ActiveBuff activation) => RemoveCount++;
	}

	private static (BuffController Controller, System.Func<int> Changes) NewController()
	{
		var controller = AutoFree(new BuffController());
		int changes = 0;
		controller.BuffsChanged += () => changes++;
		return (controller, () => changes);
	}

	[TestCase]
	public void ALookShowsOnceAndARepeatTakesTheLongerSecondsAndTheStrongerEntry()
	{
		(BuffController controller, var changes) = NewController();
		var poisoned = new StatusCondition();
		var weak = new HealthOverTime { Name = "Rat Venom", Points = -1, Seconds = 6, Look = poisoned };
		var strong = new HealthOverTime { Name = "Spider Venom", Points = -3, Seconds = 2, Look = poisoned };

		AssertInt((int)controller.ApplyBuff(weak)).IsEqual((int)BuffApplication.Applied);
		AssertInt((int)controller.ApplyBuff(strong)).IsEqual((int)BuffApplication.Refreshed);
		AssertInt(controller.ActiveBuffs.Count).IsEqual(1);
		// The stronger venom takes over without cutting the weaker one's longer clock short.
		AssertObject(controller.ActiveBuffs[0].Effect).IsSame(strong);
		AssertFloat(controller.ActiveBuffs[0].RemainingDuration).IsEqualApprox(6, .001);

		controller.ActiveBuffs[0]._PhysicsProcess(5);
		controller.ApplyBuff(weak);
		// A weaker repeat extends the clock but never cools it.
		AssertObject(controller.ActiveBuffs[0].Effect).IsSame(strong);
		AssertFloat(controller.ActiveBuffs[0].RemainingDuration).IsEqualApprox(6, .001);

		controller.ClearBuffs();
		AssertBool(controller.HasCondition(poisoned)).IsFalse();
		AssertInt(changes()).IsEqual(4);
	}

	[TestCase]
	public void ALevelSetsTheSecondsOfOneApplication()
	{
		(BuffController controller, _) = NewController();
		var chill = new StateEffect { State = ActorState.Slowed, Seconds = 2, AmountByLevel = [1, 3], Look = new StatusCondition() };
		controller.ApplyBuff(chill, new EffectContext(Level: 2));
		AssertFloat(controller.ActiveBuffs[0].RemainingDuration).IsEqualApprox(3, .001);
		controller.ApplyBuff(chill, new EffectContext(Level: 1));
		AssertFloat(controller.ActiveBuffs[0].RemainingDuration).IsEqualApprox(3, .001);
		AssertBool(controller.HasState(ActorState.Slowed)).IsTrue();
		AssertBool(controller.HasState(ActorState.Stunned)).IsFalse();
	}

	[TestCase]
	public void EffectsWithoutALookStack()
	{
		(BuffController controller, _) = NewController();
		var haste = new CountingEffect { Name = "Haste", Seconds = 6 };
		controller.ApplyBuff(haste);
		controller.ApplyBuff(haste);
		AssertInt(controller.ActiveBuffs.Count).IsEqual(2);
	}

	[TestCase]
	public void ExpiryEndsTheConditionAfterTheEffectIsReversed()
	{
		(BuffController controller, var changes) = NewController();
		var poisoned = new StatusCondition();
		var effect = new CountingEffect { Name = "Poison", Seconds = 1, Look = poisoned };

		controller.ApplyBuff(effect);
		controller.ActiveBuffs[0]._PhysicsProcess(2.0); // expires and reverses itself
		controller._PhysicsProcess(0.0);                // the controller's sweep removes it

		AssertInt(effect.RemoveCount).IsEqual(1);
		AssertBool(controller.HasCondition(poisoned)).IsFalse();
		AssertInt(controller.ActiveBuffs.Count).IsEqual(0);
		AssertInt(changes()).IsEqual(2);
	}

	[TestCase]
	public void ClearBuffsReversesEveryActivationOnceWithOneNotification()
	{
		(BuffController controller, var changes) = NewController();
		var poisoned = new StatusCondition();
		var effects = new[]
		{
			new CountingEffect { Name = "Poison", Seconds = 6, Look = poisoned },
			new CountingEffect { Name = "Blindness", Seconds = 6, Look = new StatusCondition() },
			new CountingEffect { Name = "Haste", Seconds = 6 },
		};
		foreach (CountingEffect effect in effects)
		{
			controller.ApplyBuff(effect);
		}

		controller.ClearBuffs();

		AssertInt(controller.ActiveBuffs.Count).IsEqual(0);
		AssertArray(effects.Select(effect => effect.RemoveCount).ToArray()).ContainsExactly(1, 1, 1);
		AssertBool(controller.HasCondition(poisoned)).IsFalse();
		AssertInt(changes()).IsEqual(effects.Length + 1);
	}

	[TestCase]
	public void ACureEndsTimedAfflictionsButNotBoonsOrHolds()
	{
		(BuffController controller, var changes) = NewController();
		var blinded = new StatusCondition { Harmful = true };
		var confused = new StatusCondition { Harmful = true };
		var slowed = new StatusCondition { Harmful = true };
		var ironSkin = new StatusCondition();
		controller.ApplyBuff(new StateEffect { State = ActorState.Blinded, Seconds = 5, Look = blinded });
		controller.ApplyBuff(new StateEffect { State = ActorState.Confused, Seconds = 5, Look = confused });
		controller.ApplyBuff(new CountingEffect { Name = "Iron Skin", Seconds = 5, Look = ironSkin });
		// A slowing field holds its slow for as long as the hero stands in it.
		controller.Hold(new StateEffect { State = ActorState.Slowed, Seconds = 0, Look = slowed }, new object(), true);
		AssertBool(controller.HasCurableAffliction).IsTrue();

		AssertBool(new CureEffect().TryApply(controller.Target, default)).IsTrue();

		AssertBool(controller.HasCondition(blinded)).IsFalse();
		AssertBool(controller.HasCondition(confused)).IsFalse();
		AssertBool(controller.HasCondition(ironSkin)).IsTrue();
		AssertBool(controller.HasCondition(slowed)).IsTrue();
		AssertBool(controller.HasCurableAffliction).IsFalse();
		AssertBool(new CureEffect().IsUsefulOn(controller.Target)).IsFalse();
		AssertInt(controller.ActiveBuffs.Count).IsEqual(2);
		AssertInt(changes()).IsEqual(5);
	}

	[TestCase]
	public void LookIdentitySurvivesItemCreation()
	{
		// ItemFactory deep-duplicates definitions, so each item gets its own copy of its embedded entries. The look is an
		// external resource and must stay the shared instance that status components compare against.
		var poisoned = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/poisoned.tres");
		var definition = TestFactories.Load<BuffedItem>("res://scenes/items/potions/potion_poison_small.tres");
		var potion = (BuffedItem)ItemFactory.Create(definition);
		var venom = potion.Effects.OfType<LastingEffect>().Single();
		AssertObject(venom).IsNotSame(definition.Effects.OfType<LastingEffect>().Single());
		AssertObject(venom.Look).IsSame(poisoned);

		var apple = (FoodItem)ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/food/food/food_apple_red.tres"));
		AssertObject(apple.Spoiled.OfType<LastingEffect>().Single().Look).IsSame(poisoned);
	}

	[TestCase]
	public void AHoldLastsUntilItsLastSourceLetsGoBesideTimedApplications()
	{
		(BuffController controller, _) = NewController();
		var look = new StatusCondition();
		var slow = new StateEffect { State = ActorState.Slowed, Seconds = 0, Look = look };
		object first = new(), second = new();
		AssertBool(controller.Hold(slow, first, true)).IsTrue();
		AssertBool(controller.Hold(slow, first, true)).IsTrue();
		AssertInt(controller.ActiveBuffs.Count).IsEqual(1);
		AssertBool(controller.Hold(slow, second, true)).IsTrue();
		// A timed application of the same look stays apart from the holds, so letting go ends only a hold.
		controller.ApplyBuff(new StateEffect { State = ActorState.Slowed, Seconds = 3, Look = look });
		AssertInt(controller.ActiveBuffs.Count).IsEqual(3);

		controller.RemoveStatuses(first);
		AssertInt(controller.ActiveBuffs.Count).IsEqual(2);
		controller.Hold(slow, second, false);
		AssertBool(controller.HasCondition(look)).IsTrue();
		controller.ActiveBuffs[0]._PhysicsProcess(4);
		controller._PhysicsProcess(0);
		AssertBool(controller.HasCondition(look)).IsFalse();
	}

	[TestCase]
	public void ReapplicationAfterExpiryCreatesALiveActivation()
	{
		(BuffController controller, _) = NewController();
		var effect = new CountingEffect { Seconds = 1, AmountByLevel = [5], Look = new StatusCondition() };
		controller.ApplyBuff(effect);
		controller.ActiveBuffs[0]._PhysicsProcess(2);
		AssertInt((int)controller.ApplyBuff(effect, new EffectContext(Level: 1))).IsEqual((int)BuffApplication.Applied);
		controller._PhysicsProcess(0);
		AssertInt(controller.ActiveBuffs.Count).IsEqual(1);
		AssertBool(controller.HasCondition(effect.Look)).IsTrue();
		controller.ActiveBuffs[0]._PhysicsProcess(6);
		controller._PhysicsProcess(0);
		AssertBool(controller.HasCondition(effect.Look)).IsFalse();
	}

	[TestCase]
	public void IdleStatusProcessingTracksTimedActivationsOnly()
	{
		var controller = TestFactories.AddToSceneTree(new BuffController());
		var look = new StatusCondition();
		controller.Hold(new CountingEffect { Seconds = 0, Look = look }, new object(), true);
		var hold = controller.ActiveBuffs[0];
		AssertBool(controller.IsPhysicsProcessing()).IsFalse();
		AssertBool(hold.IsPhysicsProcessing()).IsFalse();
		controller.ApplyBuff(new CountingEffect { Seconds = 1, Look = look });
		AssertBool(controller.IsPhysicsProcessing()).IsTrue();
		controller.ActiveBuffs[1]._PhysicsProcess(2);
		controller._PhysicsProcess(0);
		AssertInt(controller.ActiveBuffs.Count).IsEqual(1);
		AssertBool(controller.IsPhysicsProcessing()).IsFalse();
		AssertBool(hold.IsPhysicsProcessing()).IsFalse();
	}
}
