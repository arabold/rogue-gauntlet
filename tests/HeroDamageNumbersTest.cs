namespace RogueGauntlet.Tests;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>The number over the hero is the HP they really lost: never a blocked, healed or restored amount, and never behind a menu.</summary>
[TestSuite, RequireGodotRuntime]
public class HeroDamageNumbersTest
{
	/// <summary>Runs <paramref name="body"/> with a list that fills with every number shown over the harness's hero.</summary>
	private static async Task WithNumbers(Func<ISceneRunner, CombatHarness, List<string>, Task> body)
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		var shown = new List<string>();
		void Capture(Node source, string id, IReadOnlyDictionary<string, object> fields)
		{
			if (id == "effect.damage_number" && source.GetParent() == hero) shown.Add((string)fields["text"]);
		}
		CombatTrace.Recorded += Capture;
		try { await body(runner, harness, shown); }
		finally { CombatTrace.Recorded -= Capture; }
	}

	private static void Hit(Player hero, float amount, DamageDeliveryKind delivery = DamageDeliveryKind.Hazard) => hero.ResolveDamage(
		new DamageContext { Amount = amount, BypassArmor = true, Faction = DamageSourceFlags.Environment, DeliveryKind = delivery });

	private static void WearBlight(Player hero, EquipmentSlot finger)
	{
		var ring = (EquipableItem)ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/jewelry/ring/ring_strength_1.tres"));
		ring.Curse = TestFactories.Load<CurseProfile>("res://scenes/items/curse_profiles/blight.tres");
		AssertBool(hero.Inventory.TryAdd(ring).Success).IsTrue();
		AssertBool(hero.Inventory.Equip(hero.Inventory.Items.First(entry => ReferenceEquals(entry.Item, ring)), finger).Success).IsTrue();
	}

	[TestCase]
	public async Task OnlyHealthReallyLostIsShown() => await WithNumbers((_, harness, shown) =>
	{
		var hero = harness.Player;
		var hp = hero.HealthComponent;
		hp.Heal(1000);
		hero.BuffController.ApplyBuff(new WardEffect { HealthShare = 30 / hp.MaxHealth, Seconds = 60 });
		Hit(hero, 20);
		AssertArray(shown.ToArray()).IsEmpty();
		Hit(hero, 25);
		AssertArray(shown.ToArray()).ContainsExactly("−15");
		Hit(hero, 6, DamageDeliveryKind.Status);
		AssertArray(shown.ToArray()).ContainsExactly("−15", "−6");

		shown.Clear();
		hp.Heal(10);
		hero.Stats.LevelUp();
		PlayerSaveCodec.Apply(hero, PlayerSaveCodec.Capture(hero, false));
		AssertArray(shown.ToArray()).IsEmpty();
		hp.CurrentHealth = 5;
		Hit(hero, 80);
		AssertBool(hero.IsDead).IsTrue();
		AssertArray(shown.ToArray()).ContainsExactly("−5");
		return Task.CompletedTask;
	});

	[TestCase]
	public async Task BindingBlightShowsOnlyWhatItCuts() => await WithNumbers((_, harness, shown) =>
	{
		var hero = harness.Player;
		var hp = hero.HealthComponent;
		hp.CurrentHealth = hp.MaxHealth * .7f;
		WearBlight(hero, EquipmentSlot.LeftRing);
		AssertArray(shown.ToArray()).IsEmpty();
		var first = hero.Inventory.EquippedItems[EquipmentSlot.LeftRing];
		hero.Inventory.ChangeItem<EquipableItem>(first, ring => ring.LiftCurse());
		hp.CurrentHealth = hp.MaxHealth * .9f;
		(string Source, float Lost) taken = default;
		hp.DamageTaken += (in DamageContext hit, float lost) => taken = (hit.Credit.SourceId, lost);
		WearBlight(hero, EquipmentSlot.RightRing);
		AssertArray(shown.ToArray()).ContainsExactly($"−{hp.MaxHealth * .1f:0}");
		AssertString(taken.Source).IsEqual("blight");
		AssertFloat(taken.Lost).IsEqualApprox(hp.MaxHealth * .1f, .01f);
		return Task.CompletedTask;
	});

	[TestCase]
	public async Task LossesBehindTheInventoryWaitAndShowOnceTogether() => await WithNumbers(async (runner, harness, shown) =>
	{
		var hero = harness.Player;
		var hp = hero.HealthComponent;
		hp.Heal(1000);
		var menu = TestFactories.AddRunMenu();
		try
		{
			menu.Open(hero, RunMenuPage.Inventory);
			AssertBool(hero.GetTree().Paused).IsTrue();
			float before = hp.CurrentHealth;
			WearBlight(hero, EquipmentSlot.LeftRing);
			hp.ShowLoss(2);
			float cut = before - hp.CurrentHealth;
			AssertFloat(cut).IsGreater(0);
			await TestFactories.AwaitPhysicsFrames(runner, 5);
			AssertArray(shown.ToArray()).IsEmpty();
			menu.Close();
			await TestFactories.AwaitPhysicsFrames(runner, 5);
			AssertArray(shown.ToArray()).ContainsExactly($"−{cut + 2:0}");
			menu.Open(hero, RunMenuPage.Inventory);
			menu.Close();
			await TestFactories.AwaitPhysicsFrames(runner, 5);
			AssertInt(shown.Count).IsEqual(1);
		}
		finally
		{
			menu.Close();
			menu.QueueFree();
		}
	});
}