namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Authored scenes keep their edits when the models and scenes they build on change.</summary>
[TestSuite, RequireGodotRuntime]
public partial class SceneOverrideTest
{
	private static readonly string[] Roots = ["res://scenes", "res://assets"];

	/// <summary>
	/// Every node a scene file names exists once the scene is instanced. A scene edits a node inside an instanced model or
	/// scene (its material, its render layers) by path; when a re-export or a changed base scene renames that node, Godot
	/// drops the edit with only a warning, and the scene still loads and plays without it.
	/// </summary>
	[TestCase]
	public void EveryNodeAScenePlacesOrEditsExists()
	{
		var missing = new List<string>();
		// Held until the sweep ends, so the models and materials scenes share stay cached instead of reloading per scene.
		var loaded = new List<PackedScene>();
		foreach (string path in Roots.SelectMany(SceneFiles).Where(ReachesIntoAnotherScene))
		{
			var scene = TestFactories.Load<PackedScene>(path);
			if (scene == null) { missing.Add($"{path} does not load"); continue; }
			loaded.Add(scene);
			var state = scene.GetState();
			var root = scene.Instantiate();
			for (int index = 0; index < state.GetNodeCount(); index++)
			{
				NodePath node = state.GetNodePath(index);
				if (root.GetNodeOrNull(node) == null) missing.Add($"{path}: {node}");
			}
			root.Free();
		}
		AssertString(string.Join("\n", missing)).IsEmpty();
	}

	/// <summary>
	/// Whether the scene file edits a node it does not create, or places one under such a node: only those nodes can vanish.
	/// Each guarded load costs a collection, so reading the text first keeps the sweep to the few scenes that need it.
	/// </summary>
	private static bool ReachesIntoAnotherScene(string path)
	{
		var created = new HashSet<string> { "." };
		foreach (Match header in NodeHeader().Matches(FileAccess.GetFileAsString(path)))
		{
			Match parent = Parent().Match(header.Value);
			if (!parent.Success) continue;
			string under = parent.Groups[1].Value;
			if (!Creates().IsMatch(header.Value) || !created.Contains(under)) return true;
			string name = Name().Match(header.Value).Groups[1].Value;
			created.Add(under == "." ? name : $"{under}/{name}");
		}
		return false;
	}

	private static IEnumerable<string> SceneFiles(string directory)
	{
		foreach (string file in DirAccess.GetFilesAt(directory).Where(file => file.EndsWith(".tscn")))
			yield return $"{directory}/{file}";
		foreach (string child in DirAccess.GetDirectoriesAt(directory))
			foreach (string file in SceneFiles($"{directory}/{child}"))
				yield return file;
	}

	[GeneratedRegex(@"^\[node .*$", RegexOptions.Multiline)]
	private static partial Regex NodeHeader();

	[GeneratedRegex(@" name=""([^""]*)""")]
	private static partial Regex Name();

	[GeneratedRegex(@" parent=""([^""]*)""")]
	private static partial Regex Parent();

	[GeneratedRegex(@" (type|instance)=")]
	private static partial Regex Creates();
}
