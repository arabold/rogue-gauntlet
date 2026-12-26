using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Puts worn armor on a character model, shared by the in-game <see cref="BoneAttachmentManager"/> and the menu's
/// <see cref="CharacterPreview"/>.
/// <list type="bullet">
/// <item>Skinned armor (exported on the hero rig) has its meshes moved onto the model's own skeleton, so it bends with
/// the body; its skin binds by bone name. Cloth on bones of its own swings (<see cref="WornCloth"/>).</item>
/// <item>Model parts a worn piece covers (<see cref="Armor.HiddenModelParts"/>) are hidden: a helmet's hair, a suit's arms
/// and legs. The scalp under the hair shows only while the hair is hidden.</item>
/// </list>
/// </summary>
public static class WornEquipment
{
	/// <summary>The model node suffix of the scalp that lies under a hero's hair.</summary>
	private const string Scalp = "Scalp";
	/// <summary>Marks a model part a worn piece hid, so it shows again once nothing covers it.</summary>
	private static readonly StringName CoveredMeta = "worn_equipment_covered";

	/// <summary>
	/// Moves <paramref name="scene"/>'s skinned meshes onto <paramref name="skeleton"/> on the player render
	/// <paramref name="layers"/> and returns them, the meshes first and then what swings their cloth. Returns an empty list
	/// (and leaves nothing behind) when the scene has no skinned mesh, so the caller mounts it rigidly instead.
	/// </summary>
	public static List<Node3D> Wear(Skeleton3D skeleton, PackedScene scene, uint layers, StringName meta = null)
	{
		var instance = scene.Instantiate<Node>();
		var worn = instance.FindChildren("*", nameof(MeshInstance3D), true, false).OfType<MeshInstance3D>()
			.Where(mesh => mesh.Skin != null).ToList();
		var added = new List<Node3D>(worn);
		// The skins bind to the cloth bones too, so those come first.
		if (worn.Count > 0 && WornCloth.Hang(skeleton, worn[0].GetParent() as Skeleton3D) is { } cloth)
		{
			if (meta != null) cloth.SetMeta(meta, true);
			added.Add(cloth);
		}
		foreach (MeshInstance3D mesh in worn)
		{
			mesh.GetParent().RemoveChild(mesh);
			mesh.Owner = null;
			mesh.Layers = layers;
			if (meta != null) mesh.SetMeta(meta, true);
			skeleton.AddChild(mesh);
			mesh.Skeleton = "..";
			mesh.Transform = Transform3D.Identity;
		}
		instance.Free();
		return added;
	}

	/// <summary>
	/// Hides the hero model parts <paramref name="hidden"/> names (by node-name suffix: <c>_Hair</c>, <c>_Ears</c>, the
	/// <c>_Arms</c> and <c>_Legs</c> a body armor suit replaces with its own) and shows again those an earlier call hid
	/// that nothing covers now; the scalp shows exactly while the hair is hidden. A full node name (<c>Knight_Hair</c>)
	/// hides the part on that hero alone.
	/// </summary>
	public static void ShowModelParts(Node model, IEnumerable<string> hidden)
	{
		var covered = hidden.ToHashSet();
		bool Covers(string hero, string part) => covered.Contains(part) || covered.Contains($"{hero}_{part}");
		foreach (MeshInstance3D mesh in model.FindChildren("*", nameof(MeshInstance3D), true, false).OfType<MeshInstance3D>())
		{
			string name = mesh.Name;
			int split = name.LastIndexOf('_');
			if (split < 0) continue;
			string hero = name[..split], part = name[(split + 1)..];
			if (part == Scalp)
			{
				mesh.Visible = Covers(hero, "Hair");
			}
			else if (Covers(hero, part))
			{
				mesh.Visible = false;
				mesh.SetMeta(CoveredMeta, true);
			}
			else if (mesh.HasMeta(CoveredMeta))
			{
				mesh.Visible = true;
				mesh.RemoveMeta(CoveredMeta);
			}
		}
	}

	/// <summary>The model parts all of <paramref name="items"/> cover together.</summary>
	public static IEnumerable<string> CoveredParts(IEnumerable<Item> items) =>
		items.OfType<Armor>().SelectMany(armor => armor.HiddenModelParts ?? []);
}