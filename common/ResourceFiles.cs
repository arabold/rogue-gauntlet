using System;
using System.Collections.Generic;
using Godot;

/// <summary>Finds authored files by folder, in exported builds too, where a resource keeps its path but not its file.</summary>
public static class ResourceFiles
{
	/// <summary>Every file ending in <paramref name="ending"/> under <paramref name="directory"/>, skipping folders named <paramref name="skipFolder"/>.</summary>
	public static IEnumerable<string> Under(string directory, string ending, string skipFolder = null)
	{
		directory = directory.TrimEnd('/');
		if (!DirAccess.DirExistsAbsolute(directory))
		{
			yield break;
		}
		foreach (string name in ResourceLoader.ListDirectory(directory))
		{
			string path = directory + "/" + name.TrimEnd('/');
			if (!name.EndsWith('/'))
			{
				if (name.EndsWith(ending, StringComparison.Ordinal)) { yield return path; }
			}
			else if (name.TrimEnd('/') != skipFolder)
			{
				foreach (string nested in Under(path, ending, skipFolder)) { yield return nested; }
			}
		}
	}
}
