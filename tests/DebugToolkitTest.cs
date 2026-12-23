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

	/// <summary>Ordinary arrivals animate the model while the body holds its spot until the monster can act.</summary>
	[TestCase]
	public async Task LiveSpawnsRiseDiveOrMaterializeBeforeActing()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		var tool = harness.Monsters;
		tool.AIEnabled = false;
		tool.Count = 1;
		EnemyBase Spawn(string path) => (EnemyBase)tool.Scatter(TestFactories.Load<PackedScene>(path));
		var golem = Spawn("res://scenes/enemies/golem/stone_golem.tscn");
		var eye = Spawn("res://scenes/enemies/eye/vigil_eye.tscn");
		var ghost = Spawn("res://scenes/enemies/undead/ghost.tscn");
		var skeleton = Spawn(TestFactories.WarriorScene);
		EnemyBase[] actors = [golem, eye, ghost];
		Node3D Model(EnemyBase actor) => actor.Pivot.GetNode<Node3D>("Model");
		float RestHeight(string path)
		{
			var fresh = AutoFree(TestFactories.Load<PackedScene>(path).Instantiate<EnemyBase>());
			return fresh.GetNode<Node3D>("Pivot/Model").Position.Y;
		}
		float golemRest = RestHeight("res://scenes/enemies/golem/stone_golem.tscn");
		float eyeRest = RestHeight("res://scenes/enemies/eye/vigil_eye.tscn");
		float ghostRest = RestHeight("res://scenes/enemies/undead/ghost.tscn");
		var skeletonRest = Model(skeleton).Position;
		var spots = actors.Select(actor => actor.GlobalPosition).ToArray();
		await TestFactories.AwaitPhysicsFrames(runner, 10);
		AssertFloat(Model(golem).Position.Y).IsLess(golemRest);
		AssertFloat(Model(eye).Position.Y).IsGreater(eyeRest);
		AssertFloat(Model(ghost).Position.Y).IsEqualApprox(ghostRest, .001f);

		// A blow's recoil shifts the visual root without lifting the model out of its entrance.
		var motion = golem.GetNode<CombatVisualMotionComponent>("CombatVisualMotion");
		AssertBool(motion.Recoil(Vector3.Right, .2f, .15f)).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 4);
		AssertFloat(golem.Pivot.Position.Length()).IsGreater(0);
		AssertFloat(Model(golem).Position.Y).IsLess(golemRest);
		AssertVector(Model(skeleton).Position).IsEqual(skeletonRest);
		foreach (var actor in actors) AssertBool(actor.EnemyBehaviorComponent.TryAttack()).IsFalse();
		await TestFactories.AwaitPhysicsUntil(runner, () => actors.All(actor => actor.EnemyBehaviorComponent.CurrentAction == EnemyAction.None), 2);
		AssertFloat(Model(golem).Position.Y).IsEqualApprox(golemRest, .001f);
		AssertFloat(Model(eye).Position.Y).IsEqualApprox(eyeRest, .001f);
		for (int i = 0; i < actors.Length; i++)
		{
			AssertFloat(actors[i].GlobalPosition.HorizontalDistanceTo(spots[i])).IsLess(.01f);
		}

		// A skeleton climbs out through its own clip and stays held until that clip ends.
		StringName State() => skeleton.EnemyBehaviorComponent.Locomotion.Get("parameters/playback")
			.As<AnimationNodeStateMachinePlayback>().GetCurrentNode();
		AssertString(State().ToString()).IsEqual("Spawn");
		AssertBool(skeleton.EnemyBehaviorComponent.CurrentAction == EnemyAction.Spawning).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => skeleton.EnemyBehaviorComponent.CurrentAction == EnemyAction.None, 5);
		AssertString(State().ToString()).IsNotEqual("Spawn");
	}

	/// <summary>Placing a monster through the tool ends its authored entrance and plays it again, breach included.</summary>
	[TestCase]
	public async Task AReplayedEntranceBreaksTheGroundAgain()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		harness.Monsters.AIEnabled = false;
		harness.Monsters.Count = 1;
		var imp = (EnemyBase)harness.Monsters.Spawn(TestFactories.Load<PackedScene>("res://scenes/enemies/demon/imp_summoned.tscn"), animate: true);
		await TestFactories.AwaitPhysicsFrames(runner, 10);
		var entrance = (GroundSpawnComponent)imp.EnemyBehaviorComponent.SpawnAnimation;
		AssertBool(imp.EnemyBehaviorComponent.CurrentAction == EnemyAction.Spawning).IsTrue();
		AssertBool(entrance.Cracks.IsVisibleInTree()).IsTrue();
		AssertFloat(entrance.Cracks.GetInstanceShaderParameter("progress").AsSingle()).IsGreater(0);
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
	/// announced. Each worn piece becomes the best usable Normal, uncursed one of the same kind up to the newest tier the
	/// floor drops: for the default Barbarian at depth 25, a T3 wand keeping its crystal, T4 heavy body armor, and the T5
	/// polar bear medium helmet, all meeting requirements. The replaced pieces leave the pack.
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
		var boneWand = TestFactories.Load<MagicStaff>("res://scenes/items/weapons/wand/wand_bone.tres");
		SpellCrystal crystal = SpellCrystal.In(wand.Crystals).First(c => wand.Accepts(c) && boneWand.Accepts(c));
		Item[] staged = [items.Create(wand, crystal), items.Create(TestFactories.Load<Armor>("res://scenes/items/armor/body/knight_armor.tres")),
			items.Create(TestFactories.Load<Armor>("res://scenes/items/armor/helmet/bear_hood.tres"))];
		foreach (Item item in staged) AssertBool(items.Give(item, equip: true)).IsTrue();

		harness.Arena.Depth = 25;
		AssertBool(harness.Hero.UpgradeToMatchFloor()).IsTrue();
		Inventory inventory = harness.Player.Inventory;
		var hand = (MagicStaff)inventory.EquippedItems[EquipmentSlot.WeaponHand].Item;
		var body = (Armor)inventory.EquippedItems[EquipmentSlot.Chest].Item;
		var head = (Armor)inventory.EquippedItems[EquipmentSlot.Head].Item;
		AssertString(hand.DefinitionPath).IsEqual("res://scenes/items/weapons/wand/wand_bone.tres");
		AssertBool(hand.IsTwoHanded).IsFalse();
		AssertObject(hand.Crystal).IsSame(crystal);
		AssertString(body.DefinitionPath).IsEqual("res://scenes/items/armor/body/steel_plate_t4.tres");
		AssertBool(body.Weight == ((Armor)staged[1]).Weight).IsTrue();
		AssertString(head.DefinitionPath).IsEqual("res://scenes/items/armor/helmet/polar_bear_hood_t5.tres");
		AssertBool(head.Weight == ((Armor)staged[2]).Weight).IsTrue();
		foreach (EquipableItem piece in new EquipableItem[] { hand, body, head })
		{
			AssertBool(piece.Quality == ItemQuality.Normal && !piece.IsCursed).IsTrue();
			AssertBool(stats.MeetsRequirements(piece)).IsTrue();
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

	[TestCase]
	public async Task UpgradeToMatchFloorEquipsBestUsableGearForEachClass()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		var items = TestFactories.Tool<ItemSpawnTool>(runner.Scene());
		harness.Arena.Depth = 25;

		void EquipPiece(string path, EquipmentSlot? slot = null)
		{
			var item = ItemFactory.Create(TestFactories.Load<Item>(path));
			AssertBool(items.Give(item, equip: slot == null)).IsTrue();
			if (slot is { } target)
			{
				var entry = harness.Player.Inventory.Items.First(s => ReferenceEquals(s.Item, item));
				AssertBool(harness.Player.InventoryController.TryEquip(entry, target).Success).IsTrue();
			}
		}

		try
		{
			// Rogue: wears light armor, must not receive high-INT Mage robes (astral_vestments / amethyst_veil),
			// and dual-wielding daggers picks highest-DPS mainhand (Obsidian Fang) and highest-hit offhand (Heavy Hunting Dirk).
			GameSession.Instance.BeginRun(1, "rogue");
			EquipPiece("res://scenes/items/armor/body/ranger_coat.tres");
			EquipPiece("res://scenes/items/armor/helmet/rogue_hood.tres");
			EquipPiece("res://scenes/items/weapons/dagger.tres", EquipmentSlot.WeaponHand);
			EquipPiece("res://scenes/items/weapons/dagger.tres", EquipmentSlot.ShieldHand);
			AssertBool(harness.Hero.UpgradeToMatchFloor()).IsTrue();
			Inventory inv = harness.Player.Inventory;
			var rogueBody = (Armor)inv.EquippedItems[EquipmentSlot.Chest].Item;
			var rogueHead = (Armor)inv.EquippedItems[EquipmentSlot.Head].Item;
			var rogueWeapon = (Weapon)inv.EquippedItems[EquipmentSlot.WeaponHand].Item;
			var rogueOffhand = (Weapon)inv.EquippedItems[EquipmentSlot.ShieldHand].Item;
			AssertString(rogueBody.DefinitionPath).IsEqual("res://scenes/items/armor/body/nightweave_armor.tres");
			AssertString(rogueHead.DefinitionPath).IsEqual("res://scenes/items/armor/helmet/veil_of_the_eclipse.tres");
			AssertString(rogueWeapon.DefinitionPath).IsEqual("res://scenes/items/weapons/dagger/dagger_fang.tres");
			AssertString(rogueOffhand.DefinitionPath).IsEqual("res://scenes/items/weapons/dagger/dagger_dirk_t5.tres");
			foreach (EquipableItem piece in new EquipableItem[] { rogueBody, rogueHead, rogueWeapon, rogueOffhand })
				AssertBool(harness.Player.Stats.MeetsRequirements(piece)).IsTrue();

			// Mage: at 34 INT without jewelry, picks usable T5 light gear (nightweave_armor, veil_of_the_eclipse) and Celestial Wand;
			// wearing a Ring of Mind lifts INT to 39 and unlocks Astral Vestments (higher resistance than Nightweave) and Amethyst Veil.
			GameSession.Instance.BeginRun(1, "mage");
			EquipPiece("res://scenes/items/armor/body/mage_coat.tres");
			EquipPiece("res://scenes/items/armor/helmet/wizard_hat.tres");
			var wand = TestFactories.Load<MagicStaff>(WandPath);
			var celestial = TestFactories.Load<MagicStaff>("res://scenes/items/weapons/wand/wand_celestial.tres");
			SpellCrystal crystal = SpellCrystal.In(wand.Crystals).First(c => wand.Accepts(c) && celestial.Accepts(c));
			AssertBool(items.Give(items.Create(wand, crystal), equip: true)).IsTrue();
			AssertBool(harness.Hero.UpgradeToMatchFloor()).IsTrue();
			var mageBody = (Armor)inv.EquippedItems[EquipmentSlot.Chest].Item;
			var mageHead = (Armor)inv.EquippedItems[EquipmentSlot.Head].Item;
			var mageWeapon = (MagicStaff)inv.EquippedItems[EquipmentSlot.WeaponHand].Item;
			AssertString(mageBody.DefinitionPath).IsEqual("res://scenes/items/armor/body/nightweave_armor.tres");
			AssertString(mageHead.DefinitionPath).IsEqual("res://scenes/items/armor/helmet/veil_of_the_eclipse.tres");
			AssertString(mageWeapon.DefinitionPath).IsEqual("res://scenes/items/weapons/wand/wand_celestial.tres");
			AssertObject(mageWeapon.Crystal).IsSame(crystal);
			foreach (EquipableItem piece in new EquipableItem[] { mageBody, mageHead, mageWeapon })
				AssertBool(harness.Player.Stats.MeetsRequirements(piece)).IsTrue();

			items.Quality = ItemQuality.Normal;
			items.Cursed = false;
			EquipPiece("res://scenes/items/armor/helmet/wizard_hat.tres");
			EquipPiece("res://scenes/items/jewelry/ring/ring_mind_4.tres", EquipmentSlot.LeftRing);
			AssertBool(harness.Hero.UpgradeToMatchFloor()).IsTrue();
			mageBody = (Armor)inv.EquippedItems[EquipmentSlot.Chest].Item;
			mageHead = (Armor)inv.EquippedItems[EquipmentSlot.Head].Item;
			AssertString(mageBody.DefinitionPath).IsEqual("res://scenes/items/armor/body/astral_vestments.tres");
			AssertString(mageHead.DefinitionPath).IsEqual("res://scenes/items/armor/helmet/amethyst_veil.tres");
			foreach (EquipableItem piece in new EquipableItem[] { mageBody, mageHead })
				AssertBool(harness.Player.Stats.MeetsRequirements(piece)).IsTrue();

			// Knight: heavy armor, shield, and 1H sword — gets strongest usable T5 gear without exceeding STR 23.
			GameSession.Instance.BeginRun(1, "knight");
			EquipPiece("res://scenes/items/armor/body/knight_armor.tres");
			EquipPiece("res://scenes/items/armor/helmet/knight_helmet.tres");
			EquipPiece("res://scenes/items/armor/shield/shield_badge_color.tres", EquipmentSlot.ShieldHand);
			EquipPiece("res://scenes/items/weapons/sword.tres", EquipmentSlot.WeaponHand);
			AssertBool(harness.Hero.UpgradeToMatchFloor()).IsTrue();
			var knightBody = (Armor)inv.EquippedItems[EquipmentSlot.Chest].Item;
			var knightHead = (Armor)inv.EquippedItems[EquipmentSlot.Head].Item;
			var knightShield = (Armor)inv.EquippedItems[EquipmentSlot.ShieldHand].Item;
			var knightWeapon = (Weapon)inv.EquippedItems[EquipmentSlot.WeaponHand].Item;
			AssertString(knightBody.DefinitionPath).IsEqual("res://scenes/items/armor/body/bloodiron_full_plate.tres");
			AssertString(knightHead.DefinitionPath).IsEqual("res://scenes/items/armor/helmet/bloodiron_cathedral_helm.tres");
			AssertString(knightShield.DefinitionPath).IsEqual("res://scenes/items/armor/shield/shield_dragon_scale.tres");
			AssertString(knightWeapon.DefinitionPath).IsEqual("res://scenes/items/weapons/sword/sword_sunblade.tres");
			foreach (EquipableItem piece in new EquipableItem[] { knightBody, knightHead, knightShield, knightWeapon })
				AssertBool(harness.Player.Stats.MeetsRequirements(piece)).IsTrue();
		}
		finally
		{
			GameSession.Instance?.ClearSession();
		}
	}

	[TestCase]
	public async Task HeroToolTogglesInvulnerabilityAndUnlimitedManaWithHarnessDefaultsOnly()
	{
		using (var runner = TestFactories.LoadCombatHarness(keepHeroDebugDefaults: true))
		{
			var harness = await TestFactories.SettleCombatHarness(runner);
			var hero = harness.Hero;
			var player = harness.Player;
			AssertBool(hero.Invulnerable).IsTrue();
			AssertBool(hero.UnlimitedMana).IsTrue();
			AssertBool(player.HurtBoxComponent.Invulnerable).IsTrue();
			AssertBool(player.ManaComponent.Unlimited).IsTrue();

			player.ManaComponent.SetMana(5, 50);
			AssertBool(player.ManaComponent.TrySpend(200)).IsTrue();
			AssertFloat(player.ManaComponent.CurrentMana).IsEqual(5);
			var hit = new DamageContext { Amount = 10, Faction = DamageSourceFlags.Enemy, DeliveryKind = DamageDeliveryKind.DirectMelee, IncomingDirection = Vector3.Forward };
			AssertObject(player.HurtBoxComponent.ResolveDamage(in hit).Outcome).IsEqual(DamageOutcome.Invulnerable);
			AssertFloat(player.HealthComponent.CurrentHealth).IsEqual(player.HealthComponent.MaxHealth);

			TestFactories.Press(hero.Popup, "Invulnerable");
			TestFactories.Press(hero.Popup, "Unlimited mana");
			AssertBool(hero.Invulnerable).IsFalse();
			AssertBool(hero.UnlimitedMana).IsFalse();
			AssertBool(player.ManaComponent.TrySpend(200)).IsFalse();
			AssertObject(player.HurtBoxComponent.ResolveDamage(in hit).Outcome).IsEqual(DamageOutcome.Damaged);
			AssertFloat(player.HealthComponent.CurrentHealth).IsLess(player.HealthComponent.MaxHealth);
		}

		using (var gameRunner = TestFactories.LoadScene("res://scenes/main/main.tscn"))
		{
			await TestFactories.AwaitPhysicsFrames(gameRunner, 5);
			var scene = gameRunner.Scene();
			var hero = TestFactories.Tool<HeroTool>(scene);
			var player = scene.GetTree().GetNodesInGroup("player").OfType<Player>().Single();
			AssertBool(hero.Invulnerable).IsFalse();
			AssertBool(hero.UnlimitedMana).IsFalse();
			AssertBool(player.HurtBoxComponent.Invulnerable).IsFalse();
			AssertBool(player.ManaComponent.Unlimited).IsFalse();
		}
	}
}