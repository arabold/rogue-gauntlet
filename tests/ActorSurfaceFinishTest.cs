namespace RogueGauntlet.Tests;

using System.Linq;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Monsters drawn by the material kinds baked into their models: finished in every world, shared between
/// monsters of one look, and still their authored material underneath for the effects that restyle surfaces.</summary>
[TestSuite, RequireGodotRuntime]
public class ActorSurfaceFinishTest
{
	private static EnemyBase Spawn(string path) =>
		TestFactories.AddToSceneTree(TestFactories.Load<PackedScene>(path).Instantiate<EnemyBase>());

	/// <summary>The finishes a monster is drawn in; its x-ray silhouettes share the meshes, not the look.</summary>
	private static WallClippedMaterial[] Finished(EnemyBase monster) =>
		[.. monster.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()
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
}