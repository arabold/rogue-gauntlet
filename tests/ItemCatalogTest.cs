namespace RogueGauntlet.Tests;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Validates authored content against the production factory, codec, loot and identity systems.</summary>
[TestSuite]
[RequireGodotRuntime]
public class ItemCatalogTest
{
	private static IEnumerable<string> Paths(string folder, string extension) =>
		Directory.EnumerateFiles(ProjectSettings.GlobalizePath(folder), "*" + extension, SearchOption.AllDirectories)
			.OrderBy(path => path, StringComparer.Ordinal).Select(path => "res://" + Path.GetRelativePath(ProjectSettings.GlobalizePath("res://"), path));

	// Retain the catalog roots throughout this audit rather than repeatedly releasing
	// and reloading hundreds of interconnected native Resource wrappers between cases.
	private Resource[] _catalogRoots;
	private IEnumerable<Item> Definitions()
	{
		_catalogRoots ??= Paths("res://scenes/items", ".tres")
			.Select(path => TestFactories.Load<Resource>(path)).ToArray();
		return _catalogRoots.OfType<Item>();
	}

	private Backpack _startingPack;
	/// <summary>The pack the hero wears from the start, as the player scene authors it.</summary>
	private Backpack StartingPack => _startingPack ??= StartingPackOf(TestFactories.Load<PackedScene>("res://scenes/player/player.tscn").GetState());

	private static Backpack StartingPackOf(SceneState player)
	{
		for (int i = 0; i < player.GetNodePropertyCount(0); i++)
			if (player.GetNodePropertyName(0, i) == "Inventory") return player.GetNodePropertyValue(0, i).As<Inventory>().Pack;
		return null;
	}

	/// <summary>Only packs larger than the starting one drop: no hero could take any other.</summary>
	private bool ExcludedFromLoot(Item item) => item is Backpack pack && !Backpack.IsUseful(pack, StartingPack.Capacity)
		|| item.ResourcePath.StartsWith("res://scenes/items/tools/", StringComparison.Ordinal)
		|| item.ResourcePath.StartsWith("res://scenes/items/keys/", StringComparison.Ordinal);

	[TestCase]
	public void EveryDefinitionInitializesAndRestoresWithoutChangingAuthoredState()
	{
		var policy = TestFactories.Load<ItemCreationPolicy>("res://scenes/items/dungeon_item_policy.tres");
		AssertObject(policy).IsNotNull();
		AssertInt(Definitions().Count()).IsGreater(175);
		using var rng = GenerationRandom.Create(42, "catalog-validation");
		var place = TestFactories.Place(10);
		foreach (Item definition in Definitions())
		{
			AssertBool(definition.IsRuntimeInstance).IsFalse();
			AssertBool(!string.IsNullOrWhiteSpace(definition.Name)).IsTrue();
			// Disguised types only ever show their run appearance, so they carry no model of their own; a crystal hides
			// only its spell and shows its element's model.
			if (definition is IIdentifiable { HasIdentity: true } and not SpellCrystal) { AssertObject(definition.Scene).IsNull(); }
			else { AssertObject(definition.Scene).IsNotNull(); }
			Item runtime = ItemFactory.Create(definition, ExcludedFromLoot(definition) ? null : policy, place, rng);
			AssertString(runtime.DefinitionPath).IsEqual(definition.ResourcePath);
			var record = ItemSaveCodec.Capture(runtime, 1);
			var restored = ItemSaveCodec.Restore(record);
			AssertString(JsonSerializer.Serialize(ItemSaveCodec.Capture(restored, 1))).IsEqual(JsonSerializer.Serialize(record));
			AssertBool(definition.IsRuntimeInstance).IsFalse();
			if (definition is FoodItem food)
			{
				AssertBool(food.CanStack || food.IsPoisoned).IsFalse();
				AssertInt(food.Spoiled.Length).IsGreater(0);
			}
			if (definition is BuffedItem buffed)
			{
				AssertBool(Effect.AreValid(buffed.Effects)).OverrideFailureMessage($"{definition.ResourcePath} has an invalid effect").IsTrue();
			}
			if (definition is ConsumableItem consumable)
			{
				AssertBool(consumable.Effects.Length > 0 || consumable.Spell != null || consumable is Scroll { Effect: not null }).IsTrue();
				if (definition is not FoodItem) { AssertInt(definition.MaxStackSize).IsEqual(20); }
			}
			if (ExcludedFromLoot(definition) && definition is not PortableLightItem) { AssertBool(definition is EquipableItem).IsFalse(); }
			// What only the off hand holds, a shield or a light, guards: without a guard it would shove like an empty hand.
			if (definition is EquipableItem { ValidSlots: ValidSlots.ShieldHand } offhand)
				AssertObject(offhand.Guard).OverrideFailureMessage($"{definition.ResourcePath} has no guard").IsNotNull();
		}
	}

	[TestCase]
	public void EveryCustomExportIsADisguiseOrADefinitionModelButNeverBoth()
	{
		var catalog = TestFactories.Load<IdentityCatalog>("res://scenes/items/identity/identity_catalog.tres");
		// A model that is a disguise must belong to exactly one appearance and never also be a definition's own model,
		// or two items would share a look; every other custom export must be some definition's model.
		string[] appearanceModels = catalog.Categories
			.SelectMany(category => category.AppearancePool.Appearances)
			.SelectMany(appearance => appearance.Models.Values)
			.Select(scene => scene.ResourcePath)
			.ToArray();
		var definitionModels = Definitions().Where(item => item.Scene != null).Select(item => item.Scene.ResourcePath).ToHashSet();
		foreach (string model in Paths("res://assets/custom-items", ".glb"))
		{
			string wrapperPath = model.Replace("assets/custom-items", "scenes/items").Replace(".glb", ".tscn");
			AssertBool(ResourceLoader.Exists(wrapperPath)).OverrideFailureMessage($"Missing wrapper {wrapperPath}").IsTrue();
			int appearanceUses = appearanceModels.Count(path => path == wrapperPath);
			bool definitionUse = definitionModels.Contains(wrapperPath);
			AssertBool(appearanceUses == 1 ^ definitionUse)
				.OverrideFailureMessage($"{wrapperPath}: {appearanceUses} appearances, definition model {definitionUse}").IsTrue();
			AssertInt(appearanceUses).IsLessEqual(1);

			Node modelNode = TestFactories.Load<PackedScene>(wrapperPath).Instantiate();
			AssertInt(modelNode.FindChildren("*", "MeshInstance3D", true, false).Count).IsGreater(0);
			modelNode.Free();
		}
	}

	/// <summary>
	/// Every pickup reads on the floor beside the 2.2 m hero: none is too small to spot from the game camera, and a model
	/// that only ever shows as a pickup stays at the pack's prop scale (its bottles and key are 0.9 m) instead of rivaling
	/// the hero. Weapons and armor lie at about the size the hero holds or wears them, so only the minimum binds them.
	/// </summary>
	[TestCase]
	public void EveryPickupModelReadsOnTheFloorAtThePacksScale()
	{
		const float minimumSize = 0.5f, maximumPickupOnlySize = 1.25f;
		var catalog = TestFactories.Load<IdentityCatalog>("res://scenes/items/identity/identity_catalog.tres");
		var models = Definitions().Where(item => item.Scene != null)
			.Select(item => (item.Scene, Held: item is Weapon or Armor, Pack: item is Backpack))
			.Concat(catalog.Categories.SelectMany(category => category.AppearancePool.Appearances)
				.SelectMany(appearance => appearance.Models.Values).Select(scene => (Scene: scene, Held: false, Pack: false)))
			.DistinctBy(model => model.Scene.ResourcePath);
		foreach (var (scene, held, pack) in models)
		{
			Node model = scene.Instantiate();
			Aabb? bounds = LocalMeshBounds(model, Transform3D.Identity);
			model.Free();
			float size = bounds?.GetLongestAxisSize() ?? 0f;
			AssertFloat(size).OverrideFailureMessage($"{scene.ResourcePath} is {size:F2} m, too small to read on the floor").IsGreaterEqual(pack ? .9f : minimumSize);
			if (!held)
			{
				AssertFloat(size).OverrideFailureMessage($"{scene.ResourcePath} is {size:F2} m, oversized next to the hero").IsLessEqual(pack ? 1.35f : maximumPickupOnlySize);
			}
		}
	}

	/// <summary>The bounds of the visible meshes under <paramref name="node"/> in its root's space, outside the scene tree.</summary>
	private static Aabb? LocalMeshBounds(Node node, Transform3D toRoot)
	{
		if (node is Node3D { Visible: false } || VisualHelper.IsHelper(node)) return null;
		if (node is Node3D spatial) toRoot *= spatial.Transform;
		Aabb? bounds = node is MeshInstance3D { Mesh: not null } mesh ? toRoot * mesh.GetAabb() : null;
		foreach (Node child in node.GetChildren())
		{
			if (LocalMeshBounds(child, toRoot) is Aabb box) bounds = bounds?.Merge(box) ?? box;
		}
		return bounds;
	}

	[TestCase]
	public void LootCoversEveryActiveDefinitionAndExcludesDeferredMechanics()
	{
		_ = Definitions().ToArray();
		var paths = new HashSet<string>();
		var atlas = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath);
		FloorPlace[] places = [.. new uint[] { 1, 3, 5, 8, 12, 25 }.Select(depth => atlas.Place(depth, 1))];
		foreach (string path in Paths("res://scenes/items/loot", ".tres"))
		{
			// Pools are checked through the tables that weight them.
			if (TestFactories.Load<Resource>(path) is not LootTable table) { continue; }
			AssertArray(table.Validate()).OverrideFailureMessage($"Invalid table: {path}").IsEmpty();
			if (table.Groups.Length > 0)
			{
				AssertInt(table.Items.Length).IsEqual(0);
				// Groups that drop at every depth share 100; one that fills only some depths adds its weight there.
				AssertFloat(table.Groups.Where(group => group.Pool?.SomeDepthsOnly != true).Sum(group => group.Weight)).IsEqual(100);
			}
			else { AssertInt(table.Items.Length).IsGreater(0); }
			foreach (var entry in table.Entries)
			{
				AssertBool(ExcludedFromLoot(entry.Item)).IsFalse();
				AssertBool(float.IsFinite(entry.Weight) && entry.Weight > 0 && entry.Quantity > 0).IsTrue();
				paths.Add(entry.Item.ResourcePath);
			}
			using var rng = GenerationRandom.Create(42, "catalog-loot");
			foreach (FloorPlace place in places)
			{
				for (int i = 0; i < 100; i++) { AssertBool(table.PickEntry(place, rng)?.IsEligibleAt(place) == true).IsTrue(); }
			}
		}
		// A Unique comes with its run's set instead of a table.
		var uniques = atlas.UniqueSets.Pieces.Select(piece => piece.ResourcePath).ToHashSet();
		foreach (Item item in Definitions())
		{
			bool unique = item is EquipableItem { Quality: ItemQuality.Unique };
			AssertBool(uniques.Contains(item.ResourcePath)).OverrideFailureMessage($"{item.ResourcePath}: set piece or not").IsEqual(unique);
			AssertBool(paths.Contains(item.ResourcePath)).OverrideFailureMessage($"{item.ResourcePath}: in a loot table or not")
				.IsEqual(!unique && !ExcludedFromLoot(item));
		}
	}

	[TestCase]
	public void HiddenFamiliesHaveUniqueAppearancesAndCorrectTemplates()
	{
		_ = Definitions().ToArray();
		var catalog = TestFactories.Load<IdentityCatalog>("res://scenes/items/identity/identity_catalog.tres");
		AssertObject(catalog).IsNotNull();
		var service = new IdentificationService();
		service.Initialize(42);
		foreach (var category in catalog.Categories)
		{
			var families = category.Types.OfType<IIdentifiable>().Select(item => item.TypeId).Distinct().ToArray();
			AssertBool(category.AppearancePool.Appearances.Count >= families.Length).IsTrue();
			AssertInt(category.AppearancePool.Appearances.Select(a => a.Descriptor).Distinct().Count())
				.IsEqual(category.AppearancePool.Appearances.Count);
		}
		foreach (var item in Definitions().OfType<IIdentifiable>().Where(item => item.HasIdentity && item is not SpellCrystal))
		{
			ItemAppearance appearance = service.GetAppearance(item);
			AssertObject(appearance).IsNotNull();
			AssertObject(appearance.GetModel(item.AppearanceForm))
				.OverrideFailureMessage($"{item.TypeId} has no '{item.AppearanceForm}' model in its appearance").IsNotNull();
			AssertBool(service.GetDisplayName(item).Contains('{') || service.GetDisplayName(item).Contains('}')).IsFalse();
		}
	}

	[TestCase]
	public void JewelryWithPointsComesInTiersThatGiveMore()
	{
		IdentifiableEquipableItem[] jewelry = Definitions().OfType<IdentifiableEquipableItem>().ToArray();
		AssertInt(jewelry.Count(item => item.IdentityCategory == "ring")).IsGreater(0);
		AssertInt(jewelry.Count(item => item.IdentityCategory == "amulet")).IsGreater(0);
		foreach (IdentifiableEquipableItem item in jewelry)
		{
			AssertObject(item.RollTable).OverrideFailureMessage($"{item.TypeId} has no roll table").IsNotNull();
			AssertBool(item.UnidentifiedNameTemplate.StartsWith("{descriptor} ")).IsTrue();
			AssertInt(item.IntrinsicModifiers.Length).IsGreater(0);
		}
		foreach (var type in jewelry.GroupBy(item => item.TypeId))
		{
			IdentifiableEquipableItem[] tiers = type.OrderBy(item => item.Tier).ToArray();
			// A percentage piece is worth the same at every depth: one untiered definition. A piece with points has one
			// definition per tier, each giving more than the last, all sharing the type's name and appearance.
			if (tiers[0].IntrinsicModifiers.All(modifier => modifier.Op == ModifierOp.Percent))
			{
				AssertInt(tiers.Length).IsEqual(1);
				AssertInt(tiers[0].Tier).IsEqual(0);
				continue;
			}
			AssertArray(tiers.Select(item => item.Tier).ToArray()).OverrideFailureMessage($"{type.Key} tiers")
				.ContainsExactly(1, 2, 3, 4, 5);
			for (int i = 1; i < tiers.Length; i++)
			{
				AssertString(tiers[i].TrueName).IsEqual(tiers[0].TrueName);
				float Magnitude(IdentifiableEquipableItem item) => item.IntrinsicModifiers.Sum(modifier => Mathf.Abs(modifier.Value));
				AssertFloat(Magnitude(tiers[i])).OverrideFailureMessage($"{type.Key} T{tiers[i].Tier}").IsGreater(Magnitude(tiers[i - 1]));
			}
		}
	}

	[TestCase]
	public void EquipmentNamesLeaveConditionToQualityAndAllowTierVariants()
	{
		var words = Paths("res://scenes/items/quality/tables", ".tres").Select(path => TestFactories.Load<EquipmentRollTable>(path))
			.SelectMany(table => table.PoorAdjectives.Concat(table.SuperiorAdjectives)).Append("old").Append("common").Append("worn")
			.ToHashSet(StringComparer.OrdinalIgnoreCase);
		EquipableItem[] equipment = Definitions().OfType<EquipableItem>().Where(item => item is not IdentifiableEquipableItem).ToArray();
		foreach (EquipableItem item in equipment)
		{
			if (!ExcludedFromLoot(item))
			{ AssertObject(item.RollTable).OverrideFailureMessage($"{item.ResourcePath} has no roll table").IsNotNull(); }
			AssertBool(item.Name.Split(' ').Any(words.Contains)).OverrideFailureMessage($"'{item.Name}' carries a condition word").IsFalse();
		}
		// Worn color variants share a name across tiers while keeping the same slot and weight, and weapon tier variants
		// while keeping the same model and attack.
		foreach (IGrouping<string, EquipableItem> sameName in equipment.GroupBy(item => item.Name))
		{
			if (sameName.All(item => item is Armor { WornScene: not null }))
			{
				AssertInt(sameName.Cast<Armor>().Select(item => (item.ValidSlots, item.Weight)).Distinct().Count())
					.OverrideFailureMessage($"'{sameName.Key}' spans different armor types").IsEqual(1);
				continue;
			}
			if (sameName.All(item => item is Weapon))
			{
				AssertInt(sameName.Cast<Weapon>().Select(item => (item.Scene?.ResourcePath, (string)item.AttackStyle, item.IsTwoHanded))
					.Distinct().Count()).OverrideFailureMessage($"'{sameName.Key}' names different weapons").IsEqual(1);
				AssertInt(sameName.Select(item => item.Tier).Distinct().Count())
					.OverrideFailureMessage($"'{sameName.Key}' repeats a tier").IsEqual(sameName.Count());
				continue;
			}
			AssertInt(sameName.Select(item => item.Tier).Distinct().Count())
				.OverrideFailureMessage($"'{sameName.Key}' names several tiers").IsEqual(1);
		}
	}

	[TestCase]
	public void EveryPotionTypeComesInThreeSizesSharingOneIdentity()
	{
		IdentifiableItem[] potions = Definitions().OfType<IdentifiableItem>()
			.Where(item => item.ResourcePath.StartsWith("res://scenes/items/potions/", StringComparison.Ordinal))
			.ToArray();
		AssertInt(potions.Length).IsGreater(0);
		foreach (var family in potions.GroupBy(potion => potion.TypeId))
		{
			AssertArray(family.Select(potion => potion.AppearanceForm).OrderBy(form => form).ToArray())
				.OverrideFailureMessage($"{family.Key} sizes").ContainsExactly("large", "medium", "small");
		}
	}

	[TestCase]
	public void EveryAuthoredPoisonCarriesThePoisonedCondition()
	{
		// A poison source authored without the condition would poison the player without the overlay.
		var poisoned = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/poisoned.tres");
		Item[] items = Definitions().ToArray();
		HealthOverTime[] poisons = items.OfType<BuffedItem>().SelectMany(item => item.Effects)
			.Concat(items.OfType<FoodItem>().SelectMany(item => item.Spoiled))
			.OfType<HealthOverTime>()
			.Where(effect => effect.LossPerSecond(0) > 0)
			.ToArray();
		AssertInt(poisons.Length).IsGreaterEqual(4);
		AssertBool(poisons.All(effect => effect.Look == poisoned)).IsTrue();
	}

	[TestCase]
	public void CustomCastingWeaponsUseRangedStrategiesAndScrollsAreReadable()
	{
		foreach (Item item in Definitions())
		{
			if (item.ResourcePath.StartsWith("res://scenes/items/scrolls/", StringComparison.Ordinal))
			{ AssertBool(item is Scroll).IsTrue(); }
			if (item is MagicStaff staff)
			{
				AssertObject(staff.PrimaryAttackDefinition?.ProjectileScene).IsNotNull();
				AssertBool(staff.PrimaryAttackDefinition.ProjectileScene != staff.Scene).IsTrue();
			}
			if (item.ResourcePath.Contains("crossbow", StringComparison.Ordinal) || item.ResourcePath.Contains("wand", StringComparison.Ordinal)) { AssertBool(item is RangedWeapon).IsTrue(); }
		}
	}

	[TestCase]
	public void EveryWandAndStaffCastsEachCrystalsSpellAtItsTierAndFiresThatSpellsMissile()
	{
		var weapons = Definitions().OfType<MagicStaff>().ToArray();
		AssertArray(weapons.Where(weapon => weapon.IsTwoHanded).Select(weapon => weapon.Tier).Distinct().Order().ToArray())
			.ContainsExactly(1, 2, 3, 4, 5);
		foreach (var weapon in weapons)
		{
			AssertBool(weapon.Crystals != null && weapon.Missiles != null).OverrideFailureMessage(weapon.ResourcePath).IsTrue();
			foreach (var spell in SpellCrystal.In(weapon.Crystals).Select(crystal => crystal.Spell).Append(weapon.BoundSpell))
				AssertBool(weapon.CanBind(spell)).OverrideFailureMessage($"{weapon.ResourcePath}: {spell?.ResourcePath}").IsTrue();
		}

		// Each spell scene casts every level a weapon can ask of it and shows the definition's name.
		var spells = weapons.SelectMany(weapon => SpellCrystal.In(weapon.Crystals).Select(crystal => crystal.Spell).Append(weapon.BoundSpell)).Distinct();
		foreach (var spell in spells)
		{
			var instance = spell.Instantiate();
			AssertBool(instance != null && !string.IsNullOrEmpty(spell.ItemTitle)).OverrideFailureMessage(spell.ResourcePath).IsTrue();
			AssertInt(instance.LevelCount).OverrideFailureMessage(spell.ResourcePath).IsEqual(SpellLevels.Max);
			AssertString(instance.DisplayName).IsEqual(spell.DisplayName);
			// The weapon's missiles take the spell's element, so it must be the element its contacts deal.
			var contacts = ((Node)instance).Get("Definition").As<SpellContactDefinition>();
			AssertBool(spell.Element != DamageElement.None && contacts?.Element == spell.Element)
				.OverrideFailureMessage($"{spell.ResourcePath}: {spell.Element} against {contacts?.Element}").IsTrue();
			((Node)instance).Free();
		}

		// Every missile set fires a homing volley of each element.
		foreach (var missiles in weapons.Select(weapon => weapon.Missiles).Distinct())
			foreach (DamageElement element in Enum.GetValues<DamageElement>().Where(element => element != DamageElement.None))
			{
				var attack = missiles.For(element);
				AssertString(attack.ResourcePath).OverrideFailureMessage(missiles.ResourcePath).StartsWith("res://scenes/magic/missile/");
				AssertBool(attack.HomingTurnRate > 0 && attack.ProjectileCount > 1 && attack.HasValidFlight()).IsTrue();
				AssertObject(attack.Element).OverrideFailureMessage($"{missiles.ResourcePath}: {element}").IsEqual(element);
			}
	}
}