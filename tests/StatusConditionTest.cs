namespace RogueGauntlet.Tests;

using System.Linq;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Tests <see cref="BuffController"/>'s status conditions, cures and change notifications, and the authored
/// identity of <see cref="StatusCondition"/>s. Needs the Godot runtime: the controller is a Node and
/// buffs/conditions are Resources. Expiry is driven by calling the physics callbacks directly, as in
/// <see cref="ActiveBuffTest"/>.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public partial class StatusConditionTest
{
	/// <summary>A buff that only counts its removals; ignores the (null) player.</summary>
	private sealed partial class CountingBuff : Buff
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
	public void OverlappingBuffsReadAsOneContinuousCondition()
	{
		(BuffController controller, var changes) = NewController();
		var poisoned = new StatusCondition();
		var food = new CountingBuff { Name = "Food poisoning", Duration = 6f, Condition = poisoned };
		var potion = new CountingBuff { Name = "Poison", Duration = 6f, Condition = poisoned };

		controller.ApplyBuff(food);
		controller.ApplyBuff(potion);
		AssertBool(controller.HasCondition(poisoned)).IsTrue();

		controller.RemoveBuff(food);
		AssertBool(controller.HasCondition(poisoned)).IsTrue();

		controller.RemoveBuff(potion);
		AssertBool(controller.HasCondition(poisoned)).IsFalse();
		AssertInt(changes()).IsEqual(4);
	}

	[TestCase]
	public void ExpiryEndsTheConditionAfterTheBuffIsReversed()
	{
		(BuffController controller, var changes) = NewController();
		var poisoned = new StatusCondition();
		var buff = new CountingBuff { Name = "Poison", Duration = 1f, Condition = poisoned };

		controller.ApplyBuff(buff);
		controller.ActiveBuffs[0]._PhysicsProcess(2.0); // expires and reverses itself
		controller._PhysicsProcess(0.0);                // the controller's sweep removes it

		AssertInt(buff.RemoveCount).IsEqual(1);
		AssertBool(controller.HasCondition(poisoned)).IsFalse();
		AssertInt(controller.ActiveBuffs.Count).IsEqual(0);
		AssertInt(changes()).IsEqual(2);
	}

	[TestCase]
	public void ClearBuffsReversesEveryBuffOnceWithOneNotification()
	{
		(BuffController controller, var changes) = NewController();
		var poisoned = new StatusCondition();
		var buffs = new[]
		{
			new CountingBuff { Name = "Poison", Duration = 6f, Condition = poisoned },
			new CountingBuff { Name = "Blindness", Duration = 0f, Condition = new StatusCondition() },
			new CountingBuff { Name = "Haste", Duration = 6f },
		};
		foreach (CountingBuff buff in buffs)
		{
			controller.ApplyBuff(buff);
		}

		controller.ClearBuffs();

		AssertInt(controller.ActiveBuffs.Count).IsEqual(0);
		AssertArray(buffs.Select(buff => buff.RemoveCount).ToArray()).ContainsExactly(1, 1, 1);
		AssertBool(controller.HasCondition(poisoned)).IsFalse();
		AssertInt(changes()).IsEqual(buffs.Length + 1);
	}

	[TestCase]
	public void HealingEndsTimedAfflictionsButNotBoonsOrHolds()
	{
		(BuffController controller, var changes) = NewController();
		var blinded = new StatusCondition { Harmful = true };
		var confused = new StatusCondition { Harmful = true };
		var slowed = new StatusCondition { Harmful = true };
		var ironSkin = new StatusCondition();
		var blindness = new CountingBuff { Name = "Blindness", Duration = 5f, Condition = blinded };
		controller.ApplyBuff(blindness);
		controller.ApplyBuff(new CountingBuff { Name = "Blindness", Duration = 9f, Condition = blinded });
		controller.ApplyBuff(new CountingBuff { Name = "Confusion", Duration = 5f, Condition = confused });
		controller.ApplyBuff(new CountingBuff { Name = "Iron Skin", Duration = 5f, Condition = ironSkin });
		// A slowing field holds its slow for as long as the hero stands in it.
		controller.SetPersistentStatus(slowed, new object(), true);
		AssertBool(controller.HasCurableAffliction).IsTrue();

		controller.ApplyBuff(new CountingBuff { Name = "Healing", Duration = 3f, CuresAfflictions = true });

		AssertBool(controller.HasCondition(blinded)).IsFalse();
		AssertBool(controller.HasCondition(confused)).IsFalse();
		AssertBool(controller.HasCondition(ironSkin)).IsTrue();
		AssertBool(controller.HasCondition(slowed)).IsTrue();
		AssertBool(controller.HasCurableAffliction).IsFalse();
		AssertInt(blindness.RemoveCount).IsEqual(1);
		AssertInt(controller.ActiveBuffs.Count).IsEqual(3);
		AssertInt(changes()).IsEqual(6);
	}

	[TestCase]
	public void AHealingPotionCuresConfusion()
	{
		(BuffController controller, _) = NewController();
		var confused = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/confused.tres");
		var confusion = TestFactories.Load<BuffedItem>("res://scenes/items/potions/potion_confusion_small.tres");
		var healing = TestFactories.Load<Buff>("res://scenes/buffs/healing_potion_small.tres");
		controller.ApplyBuff(confusion.Buff);
		AssertBool(controller.HasCondition(confused)).IsTrue();

		controller.ApplyBuff(healing);

		AssertBool(controller.HasCondition(confused)).IsFalse();
	}

	[TestCase]
	public void AnEscalatingBuffDeepensOneStepPerApplicationAndStartsOverAfterItsPeak()
	{
		(BuffController controller, _) = NewController();
		StatusCondition[] steps = [new() { Harmful = true }, new() { Harmful = true }, new() { Harmful = true }];
		var peak = new Buff { Name = "Freeze", Duration = 1.5f, Condition = steps[2] };
		var chill = new Buff { Name = "Chill", Duration = 4f, Condition = steps[0],
			EscalatesTo = new Buff { Name = "Deep chill", Duration = 4f, Condition = steps[1], EscalatesTo = peak } };
		int Deepest() => System.Array.FindLastIndex(steps, controller.HasCondition);

		for (int step = 0; step < steps.Length; step++)
		{
			AssertInt((int)controller.ApplyBuff(chill)).IsEqual((int)BuffApplication.Applied);
			// Each deeper step replaces the one it grew from.
			AssertInt(Deepest()).IsEqual(step);
			AssertInt(controller.ActiveBuffs.Count).IsEqual(1);
		}
		// At the peak another application neither stacks nor holds it on, and once it ends the chain starts over.
		controller.ActiveBuffs[0]._PhysicsProcess(1.0);
		AssertInt((int)controller.ApplyBuff(chill)).IsEqual((int)BuffApplication.Rejected);
		controller.ActiveBuffs[0]._PhysicsProcess(1.0);
		controller._PhysicsProcess(0.0);
		AssertInt(Deepest()).IsEqual(-1);
		controller.ApplyBuff(chill);
		AssertInt(Deepest()).IsEqual(0);

		// A chain that loops back never ends, so it is not a valid buff.
		var loop = new Buff { Name = "Loop", Duration = 1f };
		loop.EscalatesTo = new Buff { Name = "Back", Duration = 1f, EscalatesTo = loop };
		AssertBool(loop.IsValid).IsFalse();
	}

	[TestCase]
	public void ConditionIdentitySurvivesItemCreation()
	{
		// ItemFactory deep-duplicates definitions, so each item gets its own copy of an embedded buff. The
		// condition is an external resource and must stay the shared instance that drivers compare against.
		var poisoned = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/poisoned.tres");
		var definition = TestFactories.Load<BuffedItem>("res://scenes/items/potions/potion_poison_small.tres");
		var potion = (BuffedItem)ItemFactory.Create(definition);
		AssertObject(potion.Buff).IsNotSame(definition.Buff);
		AssertObject(potion.Buff.Condition).IsSame(poisoned);

		var apple = (FoodItem)ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/food/food/food_apple_red.tres"));
		AssertObject(apple.PoisonEffect.Condition).IsSame(poisoned);
	}

	[TestCase]
	public void AStatusLastsUntilItsLastSourceReleasesIt()
	{
		(BuffController controller, _) = NewController();
		var condition = new StatusCondition();
		object first = new(), second = new();
		AssertBool(controller.ApplyStatus(condition, first, 5)).IsTrue();
		AssertBool(controller.ApplyStatus(condition, first, 8)).IsTrue();
		AssertInt(controller.ActiveBuffs.Count).IsEqual(1);
		AssertFloat(controller.ActiveBuffs[0].RemainingDuration).IsEqual(8);
		AssertBool(controller.ApplyStatus(condition, second, 3)).IsTrue();
		AssertInt(controller.ActiveBuffs.Count).IsEqual(2);

		controller.RemoveStatuses(first);
		AssertBool(controller.HasStatusFrom(first)).IsFalse();
		AssertBool(controller.HasCondition(condition)).IsTrue();
		controller.RemoveStatuses(second);
		AssertBool(controller.HasCondition(condition)).IsFalse();
	}

	[TestCase]
	public void ReapplicationAfterExpiryCreatesALiveActivation()
	{
		(BuffController controller, _) = NewController();
		var condition = new StatusCondition();
		var source = new object();
		AssertBool(controller.ApplyStatus(condition, source, 1)).IsTrue();
		controller.ActiveBuffs[0]._PhysicsProcess(2);
		AssertBool(controller.ApplyStatus(condition, source, 5)).IsTrue();
		controller._PhysicsProcess(0);
		AssertInt(controller.ActiveBuffs.Count).IsEqual(1);
		AssertBool(controller.HasCondition(condition)).IsTrue();
		controller.ActiveBuffs[0]._PhysicsProcess(6);
		controller._PhysicsProcess(0);
		AssertBool(controller.HasCondition(condition)).IsFalse();
	}

	[TestCase]
	public void ASourceCanSwitchBetweenTimedAndPersistentStatus()
	{
		(BuffController controller, _) = NewController();
		var condition = new StatusCondition(); var source = new object();
		AssertBool(controller.ApplyStatus(condition, source, 1)).IsTrue();
		AssertBool(controller.SetPersistentStatus(condition, source, true)).IsTrue();
		AssertBool(controller.ActiveBuffs[0].IsPermanent).IsTrue();
		controller.ActiveBuffs[0]._PhysicsProcess(2);
		AssertBool(controller.HasCondition(condition)).IsTrue();
		AssertBool(controller.ApplyStatus(condition, source, 1)).IsTrue();
		AssertBool(controller.ActiveBuffs[0].IsPermanent).IsFalse();
		controller.ActiveBuffs[0]._PhysicsProcess(2); controller._PhysicsProcess(0);
		AssertBool(controller.HasCondition(condition)).IsFalse();
	}

	[TestCase]
	public void IdleStatusProcessingTracksTimedAndPersistentActivations()
	{
		var controller = TestFactories.AddToSceneTree(new BuffController());
		var condition = new StatusCondition(); var source = new object();
		AssertBool(controller.IsPhysicsProcessing()).IsFalse();
		controller.SetPersistentStatus(condition, source, true);
		var active = controller.ActiveBuffs[0];
		AssertBool(controller.IsPhysicsProcessing()).IsFalse();
		AssertBool(active.IsPhysicsProcessing()).IsFalse();
		controller.ApplyStatus(condition, source, 1);
		AssertBool(controller.IsPhysicsProcessing()).IsTrue();
		AssertBool(active.IsPhysicsProcessing()).IsTrue();
		controller.SetPersistentStatus(condition, source, true);
		AssertBool(controller.IsPhysicsProcessing()).IsFalse();
		AssertBool(active.IsPhysicsProcessing()).IsFalse();
		controller.ApplyStatus(condition, source, 1);
		active._PhysicsProcess(2); controller._PhysicsProcess(0);
		AssertBool(controller.HasCondition(condition)).IsFalse();
		AssertBool(controller.IsPhysicsProcessing()).IsFalse();
	}
}
