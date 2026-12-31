namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

/// <summary>Exercise the Blight curse through real inventory, healing, save and scroll actions.</summary>
[TestSuite, RequireGodotRuntime]
public class BlightTest
{
	private static bool GiveRing(ItemSpawnTool tool, SpawnCurse variant, bool equip = false)
	{
		tool.Quality = ItemQuality.Normal;
		tool.Curse = variant;
		var ring = (EquipableItem)tool.Create(TestFactories.Load<Item>("res://scenes/items/jewelry/ring/ring_strength_1.tres"));
		if (ring.IsCursed) ring.Curse = tool.CreationPolicy.CurseProfiles.Single(p => p.Family == CurseFamily.Blight);
		return tool.Give(ring, equip);
	}

	[TestCase]
	public async Task BoundRingsShareOneCeilingAcrossGrowthAndRestore()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var player = (await TestFactories.SettleCombatHarness(runner)).Player;
		var items = TestFactories.Tool<ItemSpawnTool>(runner.Scene());
		var hp = player.HealthComponent;
		var pack = player.Inventory;
		float DamageRatio() => player.Stats.ResolveDirectAttack(pack.EquippedWeapon).Average
			/ player.Stats.ResolveAttack(pack.EquippedWeapon).Average;
		hp.Heal(hp.MaxHealth);
		float full = hp.MaxHealth;
		hp.CurrentHealth = full * .9f;
		float totalLoss = 0;
		hp.HpLost += loss => totalLoss += loss;
		AssertBool(GiveRing(items, SpawnCurse.Ordinary)).IsTrue();
		var first = pack.Items.Last();
		var ring = (EquipableItem)first.Item;
		AssertBool(ring.CurseStatusKnown).IsFalse();
		AssertBool(pack.Equip(first, EquipmentSlot.LeftRing).Success).IsTrue();
		AssertBool(ring.CurseStatusKnown).IsTrue();
		AssertBool(pack.Unequip(first).Success).IsFalse();
		AssertFloat(hp.CurrentHealth).IsEqualApprox(full * 0.8f, 0.001f);
		hp.CurrentHealth = full * 0.4f;
		AssertFloat(DamageRatio()).IsEqual(1);
		AssertBool(GiveRing(items, SpawnCurse.Bargain)).IsTrue();
		AssertBool(pack.Equip(pack.Items.Last(), EquipmentSlot.RightRing).Success).IsTrue();
		AssertFloat(hp.CurrentHealth).IsEqualApprox(full * 0.4f, 0.001f);
		AssertFloat(DamageRatio()).IsEqualApprox(1.25f, 0.00001f);
		hp.CurrentHealth = full / 2;
		AssertFloat(DamageRatio()).IsEqual(1);
		hp.Heal(full);
		player.Stats.LevelUp();
		AssertFloat(hp.CurrentHealth).IsEqualApprox(hp.MaxHealth * 0.8f, 0.001f);
		var save = PlayerSaveCodec.Capture(player, false);
		PlayerSaveCodec.Apply(player, save);
		AssertFloat(totalLoss).IsEqualApprox(full * .1f, .001f);
		var restored = pack.EquippedItems[EquipmentSlot.RightRing];
		AssertBool(restored.Item is EquipableItem { IsBargain: true, CurseStatusKnown: true }).IsTrue();
		float cap = hp.MaxHealth * 0.8f;
		hp.CurrentHealth = hp.MaxHealth;
		AssertFloat(player.Stats.Health).IsEqualApprox(cap, 0.001f);
		pack.ChangeItem<ICursable>(restored, item => item.LiftCurse());
		hp.Heal(full);
		AssertFloat(hp.CurrentHealth).IsEqualApprox(cap, 0.001f);
		pack.ChangeItem<ICursable>(pack.EquippedItems[EquipmentSlot.LeftRing], item => item.LiftCurse());
		AssertFloat(hp.CurrentHealth).IsEqualApprox(cap, 0.001f);
		hp.Heal(full);
		AssertFloat(hp.CurrentHealth).IsEqual(hp.MaxHealth);
	}

	[TestCase]
	public async Task TheSameSwordStrikeHitsHarderOnlyBelowHalf()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		var hero = harness.Player;
		AssertBool(GiveRing(harness.Items, SpawnCurse.Bargain, equip: true)).IsTrue();
		hero.InputController.SetPhysicsProcess(false);
		hero.MovementComponent.SetPhysicsProcess(false);
		async Task<float> Strike(float fraction)
		{
			var hp = TestFactories.ResetPracticeTarget(harness);
			harness.PracticeTarget.Position = hero.Position + Vector3.Forward;
			hero.MovementComponent.SetLookAtDirection(Vector3.Forward);
			hero.HealthComponent.CurrentHealth = hero.Stats.MaxHealth * fraction;
			hero.ConfigureCombatRandom(42);
			await TestFactories.AwaitPhysicsFrames(runner);
			harness.Attack();
			await TestFactories.AwaitPhysicsUntil(runner, () => hp.CurrentHealth < hp.MaxHealth, 2);
			await TestFactories.AwaitPhysicsUntil(runner, () => !hero.AttackController.IsAttacking, 2);
			return hp.MaxHealth - hp.CurrentHealth;
		}
		float normal = await Strike(0.5f);
		AssertFloat(normal).IsGreater(0);
		AssertFloat(await Strike(0.49f)).IsEqualApprox(normal * 1.25f, 0.01f);
	}

	[TestCase]
	public async Task EnchantmentFreesOnlyTheOrdinaryRing()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var hero = (await TestFactories.SettleCombatHarness(runner)).Player;
		var tool = TestFactories.Tool<ItemSpawnTool>(runner.Scene());
		var ladder = TestFactories.Load<QualityLadder>("res://scenes/items/quality/quality_ladder.tres");
		var place = TestFactories.Place(10);
		using var rng = new RandomNumberGenerator { Seed = 2 };
		foreach (bool bargain in new[] { false, true })
		{
			AssertBool(GiveRing(tool, bargain ? SpawnCurse.Bargain : SpawnCurse.Ordinary)).IsTrue();
			var ring = (EquipableItem)hero.Inventory.Items.Last().Item;
			AssertBool(LootRoller.Enchant(ring, place, rng, ladder)).IsTrue();
			AssertBool(ring.CurseStatusKnown).IsTrue();
			AssertBool(ring.IsCursed).IsEqual(bargain);
			AssertInt(ring.Affixes.Count).IsEqual(1);
		}
	}

	[TestCase]
	public async Task OnlyAnInformedSecondChoiceSpendsTheScroll()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var hero = (await TestFactories.SettleCombatHarness(runner)).Player;
		var items = TestFactories.Tool<ItemSpawnTool>(runner.Scene());
		var pack = hero.Inventory;
		var controller = hero.InventoryController;
		AssertBool(GiveRing(items, SpawnCurse.Bargain)).IsTrue();
		var saved = PlayerSaveCodec.Capture(hero, false);
		PlayerSaveCodec.Apply(hero, saved);
		var target = pack.Items.Single(s => s.Item is EquipableItem { Curse.Family: CurseFamily.Blight });
		var ring = (EquipableItem)target.Item;
		var scroll = TestFactories.Load<Scroll>("res://scenes/items/scrolls/scroll_remove_curse.tres");
		AssertBool(items.Give(ItemFactory.Create(scroll), false)).IsTrue();
		var source = pack.Items.Single(s => s.Item is Scroll { Effect: RemoveCurseScrollEffect });
		var unknown = controller.PreviewRemoval(source, target);
		AssertBool(unknown.HasValue).IsTrue();
		AssertBool(GiveRing(items, SpawnCurse.None)).IsTrue();
		AssertString(controller.PreviewRemoval(source, pack.Items.Last())?.Warning).IsEqual(unknown.Value.Warning);
		AssertBool(pack.Equip(target, EquipmentSlot.LeftRing).Success).IsTrue();
		AssertBool(controller.TryBeginItemUse(source, target, unknown).Success).IsFalse();
		AssertBool(controller.TryUse(source, target).Success).IsFalse();
		var menu = TestFactories.AddRunMenu();
		try
		{
			menu.Open(hero, RunMenuPage.Inventory);
			var tab = menu.InventoryTab;
			void Choose(InventoryItemSlot slot)
			{
				tab.List.Panels.Append(tab.LeftRingSlot).Single(p => p.Slot == slot).FocusSlot();
				tab.Invoke("ui_accept");
			}
			Choose(source);
			Choose(target);
			AssertBool(tab.Cancel()).IsTrue();
			AssertBool(pack.Items.Contains(source) && ring.IsCursed).IsTrue();
			Choose(source);
			Choose(target);
			Choose(target);
		}
		finally
		{
			menu.Close();
			menu.QueueFree();
		}
		await TestFactories.AwaitPhysicsUntil(runner, () => !ring.IsCursed, 2);
		AssertBool(pack.Items.Contains(source)).IsFalse();
		AssertBool(pack.Unequip(target).Success).IsTrue();
	}
}