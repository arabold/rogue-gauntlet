namespace RogueGauntlet.Tests;

using System.Linq;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Monsters and items drawn by the material kinds baked into their models: finished in every world, shared between
/// models of one look, and still their authored material underneath for the effects that restyle surfaces.</summary>
[TestSuite, RequireGodotRuntime]
public partial class ActorSurfaceFinishTest
{
	private static EnemyBase Spawn(string path) =>
		TestFactories.AddToSceneTree(TestFactories.Load<PackedScene>(path).Instantiate<EnemyBase>());

	/// <summary>The finishes a model is drawn in; a monster's x-ray silhouettes share the meshes, not the look.</summary>
	private static WallClippedMaterial[] Finished(Node model) =>
		[.. model.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()
			.Where(mesh => mesh.Mesh != null && MaterialKindProfile.CarriesActorKinds(mesh.Mesh, 0))
			.Select(mesh => mesh.GetActiveMaterial(0)).OfType<WallClippedMaterial>()];

	[TestCase]
	public void MonstersOfOneLookShareAFinishOverTheirAuthoredMaterial()
	{
		var first = Finished(Spawn("res://scenes/enemies/orc/orc_warrior.tscn"));
		var second = Finished(Spawn("res://scenes/enemies/orc/orc_warrior.tscn"));
		AssertInt(first.Length).IsGreater(0);
		AssertBool(first.SequenceEqual(second)).IsTrue();
		AssertBool(first.All(material => material.Source != null && WallClippedMaterial.SourceOf(material) == material.Source)).IsTrue();
	}

	private partial class World : Node, ILitWorld
	{
		public WorldLighting Lighting { get; init; }
	}

	private static World LitWorld(EnvironmentalEffect disabled = EnvironmentalEffect.None)
	{
		var world = new World { Lighting = new WorldLighting { DisabledEffects = disabled } };
		world.AddChild(world.Lighting);
		return TestFactories.AddToSceneTree(world);
	}

	/// <summary>The bestiary stages a monster in its own world while the same one stands in the dungeon.</summary>
	[TestCase]
	public void AnotherWorldKeepsItsOwnSurfaceDetail()
	{
		var scene = TestFactories.Load<PackedScene>("res://scenes/enemies/orc/orc_warrior.tscn");
		World plain = LitWorld(EnvironmentalEffect.SurfaceDetail), detailed = LitWorld();
		var live = scene.Instantiate<EnemyBase>();
		plain.AddChild(live);
		var shown = scene.Instantiate<EnemyBase>();
		detailed.AddChild(shown);
		AssertBool(Finished(live).Any(material => material.Detailed)).IsFalse();
		AssertBool(Finished(shown).All(material => material.Detailed)).IsTrue();
		plain.Lighting.DisabledEffects = EnvironmentalEffect.None;
		AssertBool(Finished(live).All(material => material.Detailed)).IsTrue();
	}

	/// <summary>The Minotaur's finish is its clipped twin, which it keeps.</summary>
	[TestCase("res://scenes/enemies/orc/orc_warrior.tscn")]
	[TestCase("res://scenes/enemies/minotaur/minotaur.tscn")]
	public void AModelMovedToAnotherWorldTakesItsSurfaceDetail(string path)
	{
		var scene = TestFactories.Load<PackedScene>(path);
		World left = LitWorld(), entered = LitWorld();
		EnemyBase stays = scene.Instantiate<EnemyBase>(), moves = scene.Instantiate<EnemyBase>();
		left.AddChild(stays);
		left.AddChild(moves);
		var shaders = Finished(moves).Select(material => material.Shader).ToArray();
		moves.Reparent(entered);
		entered.Lighting.DisabledEffects = EnvironmentalEffect.SurfaceDetail;
		AssertBool(Finished(moves).Any(material => material.Detailed)).IsFalse();
		AssertBool(Finished(stays).All(material => material.Detailed)).IsTrue();
		AssertBool(Finished(moves).Select(material => material.Shader).SequenceEqual(shaders)).IsTrue();
	}

	/// <summary>Each actor watches its own model for new gear; the tree's additions must not cost more per actor.</summary>
	[TestCase]
	public void WatchedModelsShareOneTreeConnection()
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		int Connections() => tree.GetSignalConnectionList(SceneTree.SignalName.NodeAdded).Count;
		int before = Connections();
		var stage = TestFactories.AddToSceneTree(new Node());
		var seen = new System.Collections.Generic.List<string>();
		Node Watched(string name)
		{
			var root = new Node();
			stage.AddChild(root);
			VisualHelper.WatchMeshes(root, root, _ => seen.Add(name));
			return root;
		}
		Node first = Watched("first"), second = Watched("second");
		VisualHelper.WatchMeshes(second, stage, _ => seen.Add("stage"));
		AssertInt(Connections() - before).IsLessEqual(1);
		var limb = new Node();
		first.AddChild(limb);
		limb.AddChild(new MeshInstance3D());
		AssertArray(seen).ContainsExactly("first", "stage");
		seen.Clear();
		stage.RemoveChild(first);
		stage.AddChild(new MeshInstance3D());
		AssertArray(seen).ContainsExactly("stage");
		first.Free();
		stage.RemoveChild(second);
		seen.Clear();
		stage.AddChild(new MeshInstance3D());
		AssertArray(seen).IsEmpty();
		second.Free();
		AssertInt(Connections()).IsEqual(before);
	}

	/// <summary>A single-sided model must not show its inside: the rat is one, the orc captain's shells show both sides.</summary>
	[TestCase]
	public void AFinishShowsTheSidesItsAuthoredMaterialDoes()
	{
		var kinds = TestFactories.Load<MaterialKindProfile>("res://scenes/levels/lighting/surface_finishes/material_kinds.tres");
		var single = Finished(Spawn("res://scenes/enemies/rat/rat.tscn"));
		var both = Finished(Spawn("res://scenes/enemies/orc/orc_captain.tscn"));
		AssertBool(single.Any(material => material.Shader == kinds.ActorSurface)).IsTrue();
		AssertBool(both.Any(material => material.Shader == kinds.ActorSurfaceDoubleSided)).IsTrue();
		AssertBool(single.Concat(both).All(material => material.Shader ==
			(material.Source.CullMode == BaseMaterial3D.CullModeEnum.Back ? kinds.ActorSurface : kinds.ActorSurfaceDoubleSided))).IsTrue();
	}

	[TestCase]
	public void ABossThatStopsAtWallsKeepsItsKinds()
	{
		var finished = Finished(Spawn("res://scenes/enemies/minotaur/minotaur.tscn"));
		AssertInt(finished.Length).IsGreater(0);
		var kinds = TestFactories.Load<MaterialKindProfile>("res://scenes/levels/lighting/surface_finishes/material_kinds.tres");
		AssertBool(finished.All(material => material.Shader == kinds.ActorSurfaceClipped)).IsTrue();
	}

	/// <summary>The lichen wears the acid blob's model, but is a plant.</summary>
	[TestCase]
	public void ARecoloredVariantCanBeOfAnotherMaterial()
	{
		Vector4 Look(string path, MaterialKind kind) =>
			Finished(Spawn(path))[0].GetShaderParameter("kinds").AsGodotArray<Vector4>()[(int)kind];
		var plant = Look("res://scenes/enemies/slime/acid_blob.tscn", MaterialKind.Plant);
		AssertThat(Look("res://scenes/enemies/slime/lichen.tscn", MaterialKind.Slime)).IsEqual(plant);
		AssertThat(Look("res://scenes/enemies/slime/acid_blob.tscn", MaterialKind.Slime)).IsNotEqual(plant);
	}

	/// <summary>Gear is put on long after the hero's finish started watching.</summary>
	[TestCase]
	public void GearPutOnAShownHeroIsFinished()
	{
		var hero = TestFactories.AddToSceneTree(
			TestFactories.Load<PackedScene>("res://scenes/player/showcase/hero_showcase.tscn").Instantiate<HeroShowcase>());
		var inventory = new Inventory();
		hero.Show(TestFactories.Load<CharacterClass>("res://scenes/player/classes/class_knight.tres"), inventory);
		AssertInt(Finished(hero).Length).IsEqual(0);
		inventory.AddItem(ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/weapons/sword_royal.tres")));
		inventory.EquipAll();
		AssertInt(Finished(hero).Length).IsGreater(0);
	}

	[TestCase]
	public void APickupIsFinished()
	{
		var pickup = TestFactories.Load<PackedScene>("res://scenes/items/lootable_item.tscn").Instantiate<LootableItem>();
		pickup.Item = TestFactories.Load<Item>("res://scenes/items/weapons/sword_royal.tres");
		AssertInt(Finished(TestFactories.AddToSceneTree(pickup)).Length).IsGreater(0);
	}
}