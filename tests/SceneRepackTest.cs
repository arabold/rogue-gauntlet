namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Authored scenes keep their edits once packed again, as an export (which converts every scene to binary) and an
/// editor save do. Packing keeps a property override on, or a child added under, a node that belongs to an instanced
/// scene only when that instance is marked editable (<c>[editable path="..."]</c>). Without the mark, a scene written
/// by hand plays right from the project and loses the edit in exported builds: flyers became walkers on Android.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public partial class SceneRepackTest
{
	private static readonly Regex NodeName = new(@"^\[node name=""(?<name>[^""]+)""");
	private static readonly Regex NodeParent = new(@" parent=""(?<parent>[^""]*)""");
	private static readonly Regex NodeInstance = new(@" instance=ExtResource\(""(?<id>[^""]+)""\)");
	private static readonly Regex ExtResourceEntry = new(@"^\[ext_resource [^\]]*path=""(?<path>[^""]+)""[^\]]*id=""(?<id>[^""]+)""");
	private static readonly Regex EditableEntry = new(@"^\[editable path=""(?<path>[^""]+)""\]");

	/// <summary>Node3D placement properties a scene file may set; the node stores them all as its transform.</summary>
	private static readonly HashSet<string> TransformAliases = ["position", "rotation", "rotation_degrees", "scale", "quaternion", "basis"];

	[TestCase]
	public void EveryEditInsideAnInstancedSceneSurvivesARepack()
	{
		var scenes = new Dictionary<string, SceneFile>();
		var lost = new List<string>();
		foreach (string folder in new[] { "res://scenes", "res://assets" })
		{
			foreach (string file in Directory.EnumerateFiles(ProjectSettings.GlobalizePath(folder), "*.tscn", SearchOption.AllDirectories))
			{
				string path = ProjectSettings.LocalizePath(file);
				// Repacking needs the scene loaded, and loads are slow; only a scene that edits inside an instance without
				// marking it can lose anything, so only those are packed again to list what Godot drops.
				if (UnmarkedEdits(scenes, path).Count == 0) continue;
				lost.AddRange(LostEntries(TestFactories.Load<PackedScene>(path)).Select(entry => $"{path}: {entry}"));
			}
		}
		AssertString(string.Join("\n", lost)).IsEmpty();
	}

	/// <summary>The scan above loads only the scenes it suspects, so it must still suspect a scene that lost its mark.</summary>
	[TestCase]
	public void AnEditInsideAnUnmarkedInstanceIsSuspected()
	{
		const string bat = "res://scenes/enemies/bat/giant_bat.tscn";
		var scenes = new Dictionary<string, SceneFile>();
		AssertArray(UnmarkedEdits(scenes, bat)).IsEmpty();
		var unmarked = File.ReadLines(ProjectSettings.GlobalizePath(bat)).Where(line => line != "[editable path=\"EnemyBehaviorComponent\"]");
		scenes[bat] = SceneFile.Parse(unmarked);
		AssertArray(UnmarkedEdits(scenes, bat)).Contains("EnemyBehaviorComponent/Navigation");
	}

	/// <summary>A scene file's nodes as packing sees them; a scene that does not inherit has no <see cref="Base"/>.</summary>
	private sealed class SceneFile
	{
		public string Base;
		/// <summary>Nodes the file itself creates, by type or as an instance; their own edits always pack.</summary>
		public readonly HashSet<string> Declared = [];
		public readonly HashSet<string> Instances = [];
		public readonly HashSet<string> Editable = [];
		/// <summary>The node each entry edits: the one it overrides, or the parent of one it adds.</summary>
		public readonly List<string> Edits = [];

		public static SceneFile Parse(IEnumerable<string> lines)
		{
			var scene = new SceneFile();
			var resources = new Dictionary<string, string>();
			foreach (string line in lines)
			{
				if (ExtResourceEntry.Match(line) is { Success: true } resource) resources[resource.Groups["id"].Value] = resource.Groups["path"].Value;
				else if (EditableEntry.Match(line) is { Success: true } editable) scene.Editable.Add(editable.Groups["path"].Value);
				else if (NodeName.Match(line) is { Success: true } name)
				{
					Match instance = NodeInstance.Match(line);
					Match parent = NodeParent.Match(line);
					if (!parent.Success)
					{
						if (instance.Success) scene.Base = resources.GetValueOrDefault(instance.Groups["id"].Value);
						continue;
					}
					string parentPath = parent.Groups["parent"].Value;
					string path = parentPath == "." ? name.Groups["name"].Value : $"{parentPath}/{name.Groups["name"].Value}";
					bool declares = instance.Success || line.Contains(" type=\"");
					if (instance.Success) scene.Instances.Add(path);
					if (declares) scene.Declared.Add(path);
					scene.Edits.Add(declares ? parentPath : path);
				}
			}
			return scene;
		}
	}

	/// <summary>
	/// The nodes <paramref name="path"/> edits inside a scene it, or a scene it inherits, instances, outside any instance
	/// it marks editable. Nodes the scene or its bases create pack with it; a base that is not a scene file
	/// (an imported model) has no instances of its own.
	/// </summary>
	private static List<string> UnmarkedEdits(Dictionary<string, SceneFile> scenes, string path)
	{
		SceneFile scene = Scene(scenes, path);
		var chain = new List<SceneFile> { scene };
		for (SceneFile at = scene; at.Base?.EndsWith(".tscn") == true && chain.Count < 16;) chain.Add(at = Scene(scenes, at.Base));
		var declared = chain.SelectMany(file => file.Declared).ToHashSet();
		var instances = chain.SelectMany(file => file.Instances).ToList();
		return [.. scene.Edits.Where(target => target != "." && !declared.Contains(target)
			&& instances.Any(instance => target.StartsWith(instance + "/"))
			&& !scene.Editable.Any(editable => target == editable || target.StartsWith(editable + "/"))).Distinct()];
	}

	private static SceneFile Scene(Dictionary<string, SceneFile> scenes, string path) =>
		scenes.TryGetValue(path, out SceneFile scene) ? scene
			: scenes[path] = SceneFile.Parse(File.ReadLines(ProjectSettings.GlobalizePath(path)));

	/// <summary>
	/// The nodes and overridden properties of <paramref name="scene"/> that are missing or differ after packing it again,
	/// as "node" or "node.property". Properties the node does not store (a bone attachment's transform) are left out.
	/// </summary>
	private static List<string> LostEntries(PackedScene scene)
	{
		SceneState state = scene.GetState();
		Node original = scene.Instantiate(PackedScene.GenEditState.Instance);
		var repacked = new PackedScene();
		repacked.Pack(original);
		Node copy = repacked.Instantiate(PackedScene.GenEditState.Instance);
		var lost = new List<string>();
		try
		{
			for (int node = 0; node < state.GetNodeCount(); node++)
			{
				NodePath nodePath = state.GetNodePath(node);
				Node before = original.GetNodeOrNull(nodePath), after = copy.GetNodeOrNull(nodePath);
				if (before == null || after == null)
				{
					lost.Add(nodePath);
					continue;
				}
				if (state.GetNodeType(node) != "" || state.GetNodeInstance(node) != null) continue;
				var stored = before.GetPropertyList()
					.Where(property => ((PropertyUsageFlags)property["usage"].AsInt32()).HasFlag(PropertyUsageFlags.Storage))
					.Select(property => property["name"].AsString()).ToHashSet();
				for (int property = 0; property < state.GetNodePropertyCount(node); property++)
				{
					StringName name = state.GetNodePropertyName(node, property);
					string storedAs = before is Node3D && TransformAliases.Contains(name) ? "transform" : name;
					if (!stored.Contains(storedAs) && !storedAs.StartsWith("metadata/")) continue;
					if (!Same(original, before.Get(name), copy, after.Get(name))) lost.Add($"{nodePath}.{name}");
				}
			}
		}
		finally
		{
			original.Free();
			copy.Free();
		}
		return lost;
	}

	/// <summary>Values match across the two instances: nodes by their place in the scene, resources by identity or path.</summary>
	private static bool Same(Node rootA, Variant a, Node rootB, Variant b)
	{
		if (a.VariantType != b.VariantType) return false;
		switch (a.VariantType)
		{
			case Variant.Type.Object:
				GodotObject x = a.AsGodotObject(), y = b.AsGodotObject();
				return (x, y) switch
				{
					(Node nx, Node ny) => rootA.GetPathTo(nx) == rootB.GetPathTo(ny),
					(Resource rx, Resource ry) => rx == ry || (rx.ResourcePath != "" && rx.ResourcePath == ry.ResourcePath)
						|| (rx.ResourceLocalToScene && rx.GetClass() == ry.GetClass()),
					_ => x == y,
				};
			case Variant.Type.Array:
				var xs = a.AsGodotArray();
				var ys = b.AsGodotArray();
				return xs.Count == ys.Count && xs.Zip(ys).All(pair => Same(rootA, pair.First, rootB, pair.Second));
			default:
				return GD.VarToStr(a) == GD.VarToStr(b);
		}
	}
}
