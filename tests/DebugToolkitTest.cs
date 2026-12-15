namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>The debug tools create content through the production factories and rolls.</summary>
[TestSuite, RequireGodotRuntime]
public class DebugToolkitTest
{
	private const string WandPath = "res://scenes/items/weapons/wand.tres";
	private const string StaffPath = "res://scenes/items/weapons/staff.tres";

	/// <summary>A forced quality and curse roll the weapon without redrawing the crystal picked for it, on the arena's floor.</summary>
	[TestCase]
	public async Task SpawnedSpellWeaponsKeepThePickedCrystalThroughAForcedRoll()
	{
		using var runner = TestFactories.LoadCombatHarness();
		await TestFactories.AwaitPhysicsFrames(runner, 1);
		var tool = TestFactories.Tool<ItemSpawnTool>(runner.Scene());
		tool.Quality = ItemQuality.Rare;
		tool.Cursed = true;
		foreach (string path in new[] { WandPath, StaffPath })
		{
			var definition = TestFactories.Load<MagicStaff>(path);
			var crystals = SpellCrystal.In(definition.Crystals).Where(definition.Accepts).ToArray();
			AssertBool(crystals.Length > 1).IsTrue();
			foreach (SpellCrystal crystal in crystals)
			{
				var staff = (MagicStaff)tool.Create(definition, crystal);
				AssertObject(staff.Crystal).IsSame(crystal);
				AssertBool(staff.Quality == ItemQuality.Rare).IsTrue();
				AssertBool(staff.IsCursed).IsTrue();
			}
		}
	}

	/// <summary>
	/// A monster spawned on a generated floor with the game's default settings plays like a regular monster: it chases
	/// the player over the floor's navigation, attacks them and keeps its counterattacks. Invulnerable, it takes hits without losing
	/// health. Killed, it awards its experience and records no cleared entity, so the floor's save never claims a
	/// monster it did not generate.
	/// </summary>
	[TestCase]
	public async Task ASpawnedMonsterPlaysLikeARegularMonsterAndClearsNothingWhenKilled()
	{
		using var runner = TestFactories.LoadScene("res://scenes/main/main.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 5);
		var scene = runner.Scene();
		var level = scene.GetNode<Level>("Level");
		var player = scene.GetTree().GetNodesInGroup("player").OfType<Player>().Single();
		if (level.Floor?.Arrival != null)
		{
			player.GlobalPosition = level.Floor.Arrival.LandingPosition;
			player.ResetPhysicsInterpolation();
			Vector3 roomForward = level.Floor.Arrival.LandingPosition - level.Floor.Arrival.GlobalPosition;
			roomForward.Y = 0;
			if (roomForward.LengthSquared() > 0.001f)
			{
				player.MovementComponent.FaceDirection(roomForward);
			}
		}
		player.HurtBoxComponent.Invulnerable = true;
		foreach (var door in level.Floor.NavigationGates) door.IsOpen = true;
		// The floor's own monsters would join the chase.
		foreach (var enemy in level.FindChildren("*", "", true, false).OfType<EnemyBase>()) enemy.QueueFree();
		await TestFactories.AwaitPhysicsFrames(runner, 1);
		var cleared = level.Run.CaptureClearedIds();
		var tool = TestFactories.Tool<MonsterTool>(scene);

		var monster = (EnemyBase)tool.Spawn(TestFactories.Load<PackedScene>("res://scenes/enemies/skeleton/skeleton_warrior.tscn"), 7);
		AssertObject(monster).IsNotNull();
		AssertBool(monster.DefenseController.RiposteEnabled).IsTrue();
		AssertFloat(monster.GlobalPosition.HorizontalDistanceTo(player.GlobalPosition)).IsGreater(4);
		// It closes in over the floor's navigation and swings at the player without being told to.
		await TestFactories.AwaitPhysicsUntil(runner, () => monster.AttackController.IsAttacking, 10);
		AssertFloat(monster.GlobalPosition.HorizontalDistanceTo(player.GlobalPosition)).IsLess(4);

		DamageResolution Hit() => monster.ResolveDamage(new DamageContext
		{
			Amount = 5, Faction = DamageSourceFlags.Player, DeliveryKind = DamageDeliveryKind.DirectMelee,
			IncomingDirection = Vector3.Forward,
		});
		float health = monster.HealthComponent.CurrentHealth;
		tool.Invulnerable = true;
		AssertObject(Hit().Outcome).IsEqual(DamageOutcome.Invulnerable);
		AssertFloat(monster.HealthComponent.CurrentHealth).IsEqual(health);
		tool.Invulnerable = false;
		AssertObject(Hit().Outcome).IsEqual(DamageOutcome.Damaged);
		AssertFloat(monster.HealthComponent.CurrentHealth).IsLess(health);

		int xp = player.Stats.Xp;
		tool.KillAll();
		AssertBool(monster.IsDead).IsTrue();
		AssertInt(player.Stats.Xp).IsGreater(xp);
		AssertArray(level.Run.CaptureClearedIds()).IsEqual(cleared);
	}

	/// <summary>
	/// The Hero tool's Statuses submenu lists every look and holds the one pressed on the hero, with its rules, until it is
	/// pressed again or cleared: webbed holds the hero and chilled slows them, while burning shows alone and never burns.
	/// Switching a look off leaves the same look from a real source on.
	/// </summary>
	[TestCase]
	public async Task HeroStatusesHoldEachLookWithItsRulesUntilSwitchedOff()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		Player player = harness.Player;
		var looks = DebugCatalog.Resources<StatusCondition>(harness.Hero.ConditionDirectory);
		var statuses = harness.Hero.Popup.GetNode<PopupMenu>("StatusMenu");
		AssertInt(statuses.ItemCount).IsEqual(looks.Count + 2); // every look, a separator and Clear all
		var poisoned = looks.Single(look => look.Resource.ResourceName == "Poisoned").Resource;

		TestFactories.Press(statuses, "Webbed");
		TestFactories.Press(statuses, "Chilled");
		TestFactories.Press(statuses, "Burning");
		float health = player.HealthComponent.CurrentHealth;
		await TestFactories.AwaitPhysicsSeconds(runner, 1.2f);
		AssertBool(player.Frozen && player.Slowed && player.Burning).IsTrue();
		AssertFloat(player.HealthComponent.CurrentHealth).IsEqual(health);

		TestFactories.Press(statuses, "Webbed");
		AssertBool(player.Frozen).IsFalse();
		AssertBool(player.Slowed).IsTrue();

		player.BuffController.ApplyBuff(new HealthOverTime { Points = -1, Seconds = 30, Look = poisoned });
		TestFactories.Press(statuses, "Poisoned");
		TestFactories.Press(statuses, "Poisoned");
		AssertBool(player.BuffController.HasCondition(poisoned)).IsTrue();

		TestFactories.Press(statuses, "Clear all");
		AssertBool(player.Slowed || player.Burning).IsFalse();
		AssertBool(player.BuffController.HasCondition(poisoned)).IsTrue();
	}

	/// <summary>
	/// With the Hero tool's loot magnet off, a pickup beside the hero stays where it lies, so loot can be staged and looked
	/// at; switched back on, the hero pulls it in.
	/// </summary>
	[TestCase]
	public async Task TheLootMagnetSwitchLeavesLootBesideTheHeroUntilSwitchedBackOn()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		harness.Hero.SetLootMagnet(false);
		var pickup = TestFactories.Pickup("res://scenes/items/potions/potion_healing_small.tres");
		runner.Scene().AddChild(pickup);
		pickup.GlobalPosition = harness.Player.GlobalPosition + Vector3.Right * 2;
		Vector3 resting = pickup.GlobalPosition;

		await TestFactories.AwaitPhysicsSeconds(runner, .4f);
		AssertBool(pickup.IsCollected).IsFalse();
		AssertVector(pickup.GlobalPosition).IsEqual(resting);

		harness.Hero.SetLootMagnet(true);
		await TestFactories.AwaitPhysicsUntil(runner, () => pickup.IsCollected);
	}

	/// <summary>
	/// The arena's spawn menu scatters monsters around the hero with room to move: each stands in view, within the tool's
	/// radius, and at least its separation from the hero and from every other monster, copies of one spawn included.
	/// </summary>
	[TestCase]
	public async Task ArenaSpawnsScatterWithRoomAroundTheHeroAndEachOther()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		var tool = harness.Monsters;
		var skeleton = TestFactories.Load<PackedScene>("res://scenes/enemies/skeleton/skeleton_warrior.tscn");
		// Farther than the ring's arm's length, or scattering would be indistinguishable from it.
		AssertFloat(tool.ScatterSeparation).IsGreater(2);
		tool.Count = 3;
		tool.Scatter(skeleton);
		tool.Scatter(skeleton);

		Vector3[] spots = [harness.Player.GlobalPosition, .. tool.Spawned.OfType<EnemyBase>().Select(monster => monster.GlobalPosition)];
		AssertInt(spots.Length).IsEqual(7);
		for (int i = 0; i < spots.Length; i++)
		{
			AssertBool(harness.Arena.Bounds.HasPoint(new Vector2(spots[i].X, spots[i].Z))).IsTrue();
			AssertFloat(spots[i].HorizontalDistanceTo(spots[0])).IsLessEqual(tool.ScatterRadius);
			for (int j = i + 1; j < spots.Length; j++)
				AssertFloat(spots[i].HorizontalDistanceTo(spots[j])).IsGreaterEqual(tool.ScatterSeparation);
		}
	}

	/// <summary>
	/// Upgrade to match floor turns the hero into the one the balance model sizes the arena's depth against. Their stats
	/// match a hero of their class who played up to that depth's level and drank its share of attribute potions, at full
	/// health, and a second upgrade to a shallower depth replaces the first rather than adding to it, with no level-up
	/// announced. Each worn piece becomes a Normal, uncursed one of the same kind at the newest tier the floor drops, or
	/// the kind's highest below it: a T1 wand a T5 one keeping its crystal, heavy T1 body armor heavy T5 armor, and a
	/// medium helmet, which has no higher tier, a fresh T1 one. The replaced pieces leave the pack.
	/// </summary>
	[TestCase]
	public async Task UpgradeToMatchFloorGivesTheModelsHeroOfTheArenaDepth()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		PlayerStats stats = harness.Player.Stats;
		PlayerStats played = stats.CreateRuntimeCopy();
		int announced = 0;
		stats.LeveledUp += _ => announced++;
		var items = TestFactories.Tool<ItemSpawnTool>(runner.Scene());
		items.Quality = ItemQuality.Rare;
		var wand = TestFactories.Load<MagicStaff>(WandPath);
		var deepWand = TestFactories.Load<MagicStaff>("res://scenes/items/weapons/wand/wand_celestial.tres");
		SpellCrystal crystal = SpellCrystal.In(wand.Crystals).First(c => wand.Accepts(c) && deepWand.Accepts(c));
		Item[] staged = [items.Create(wand, crystal), items.Create(TestFactories.Load<Armor>("res://scenes/items/armor/body/knight_armor.tres")),
			items.Create(TestFactories.Load<Armor>("res://scenes/items/armor/helmet/bear_hood.tres"))];
		foreach (Item item in staged) AssertBool(items.Give(item, equip: true)).IsTrue();

		harness.Arena.Depth = 25;
		AssertBool(harness.Hero.UpgradeToMatchFloor()).IsTrue();
		Inventory inventory = harness.Player.Inventory;
		var hand = (MagicStaff)inventory.EquippedItems[EquipmentSlot.WeaponHand].Item;
		var body = (Armor)inventory.EquippedItems[EquipmentSlot.Chest].Item;
		var head = (Armor)inventory.EquippedItems[EquipmentSlot.Head].Item;
		AssertInt(hand.Tier).IsEqual(5);
		AssertBool(hand.IsTwoHanded).IsFalse();
		AssertObject(hand.Crystal).IsSame(crystal);
		AssertInt(body.Tier).IsEqual(5);
		AssertBool(body.Weight == ((Armor)staged[1]).Weight).IsTrue();
		AssertInt(head.Tier).IsEqual(5);
		AssertBool(head.Weight == ((Armor)staged[2]).Weight).IsTrue();
		foreach (EquipableItem piece in new EquipableItem[] { hand, body, head })
		{
			AssertBool(piece.Quality == ItemQuality.Normal && !piece.IsCursed).IsTrue();
		}
		AssertBool(inventory.Items.Any(entry => staged.Contains(entry.Item))).IsFalse();

		harness.Player.HealthComponent.SetHealth(1, stats.MaxHealth);
		harness.Arena.Depth = 12;
		AssertBool(harness.Hero.UpgradeToMatchFloor()).IsTrue();

		ExpectedHeroProfile expected = harness.Hero.ExpectedHero;
		CharacterClass heroClass = GameSession.Instance?.ActiveCharacterClass ?? CharacterCatalog.LoadDefault().DefaultClass;
		heroClass.ApplyToStats(played);
		played.AddXp(played.Leveling.XpToReach(expected.LevelAt(12)));
		foreach (StatType attribute in new[] { StatType.Strength, StatType.Dexterity, StatType.Vitality, StatType.Intelligence })
			played.RaiseAttribute(attribute, expected.AttributePointsAt(12));

		AssertInt(stats.XpLevel).IsEqual(expected.LevelAt(12));
		AssertInt(stats.Xp).IsEqual(played.Xp);
		AssertFloat(stats.BaseStrength).IsEqualApprox(played.BaseStrength, 0.001f);
		AssertFloat(stats.BaseDexterity).IsEqualApprox(played.BaseDexterity, 0.001f);
		AssertFloat(stats.BaseVitality).IsEqualApprox(played.BaseVitality, 0.001f);
		AssertFloat(stats.BaseIntelligence).IsEqualApprox(played.BaseIntelligence, 0.001f);
		AssertFloat(harness.Player.HealthComponent.CurrentHealth).IsEqualApprox(stats.MaxHealth, 0.001f);
		AssertInt(announced).IsEqual(0);
	}
}