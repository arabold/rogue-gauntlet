namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Capes and robes hang on bones only the suit brings, so they must survive swapping suits and never swing ahead
/// of a hero who dashes. Needs the Godot runtime for the player scene and the suits.</summary>
[TestSuite]
[RequireGodotRuntime]
public class WornClothTest
{
	private const string Robe = "res://scenes/items/armor/body/astral_vestments.tres";
	private const string Coat = "res://scenes/items/armor/body/mage_coat.tres";

	[TestCase]
	public async Task ClothFollowsTheSuitWornAndTrailsADash()
	{
		var player = TestFactories.AddToSceneTree(TestFactories.Load<PackedScene>("res://scenes/player/player.tscn").Instantiate<Player>());
		player.SetPhysicsProcess(false);
		Skeleton3D rig = CharacterModel.FindSkeleton(player);
		await TestFactories.AwaitPhysicsFrames(player);

		await Wear(player, Robe);
		AssertInt(Cloths(rig).Length).IsEqual(1);
		var worn = await Wear(player, Coat);
		AssertInt(Cloths(rig).Length).IsEqual(1);

		WornCloth cloth = Cloths(rig).Single();
		int root = rig.FindBone("cloth_cape1_0"), end = rig.FindBone("cloth_cape1_2");
		Vector3 forward = rig.GlobalBasis.Z.Normalized();
		int head = rig.FindBone("head"), seen = 0;
		float furthestAhead = float.MinValue;
		bool dashing = false;
		// The simulated pose exists only while the modifiers run.
		cloth.ModificationProcessed += () =>
		{
			if (!dashing) return;
			seen++;
			Vector3 hang = rig.GlobalBasis * (rig.GetBoneGlobalPose(end).Origin - rig.GetBoneGlobalPose(root).Origin);
			furthestAhead = Mathf.Max(furthestAhead, hang.Dot(forward));
		};
		for (int i = 0; i < 10; i++)
		{
			dashing = true;
			player.GlobalPosition += forward * .6f;
			// A combat clip poses the skeleton in the physics step, on top of the frame's own update.
			rig.SetBonePoseRotation(head, rig.GetBonePoseRotation(head));
			await TestFactories.AwaitPhysicsFrames(player, 1);
		}
		AssertInt(seen).IsGreater(0);
		AssertFloat(furthestAhead).OverrideFailureMessage($"The cape swung {furthestAhead:0.00} m ahead of the dash").IsLess(0f);

		AssertBool(player.InventoryController.TryUnequip(worn).Success).IsTrue();
		await TestFactories.AwaitPhysicsFrames(player);
		AssertInt(Cloths(rig).Length).IsEqual(0);
	}

	private static async Task<InventoryItemSlot> Wear(Player player, string path)
	{
		Item item = ItemFactory.Create(TestFactories.Load<Item>(path));
		AssertBool(player.Inventory.TryAdd(item).Success).IsTrue();
		var entry = player.Inventory.Items.Single(slot => slot.Item == item);
		AssertBool(player.InventoryController.TryEquip(entry, EquipmentSlot.Chest).Success).IsTrue();
		await TestFactories.AwaitPhysicsFrames(player);
		return entry;
	}

	private static WornCloth[] Cloths(Skeleton3D rig) => [.. rig.GetChildren().OfType<WornCloth>().Where(cloth => !cloth.IsQueuedForDeletion())];
}
