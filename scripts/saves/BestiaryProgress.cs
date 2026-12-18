using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

/// <summary>One journal per player installation, independent of slot replacement, death and run format changes.
/// A missing ID is undiscovered, false is unread, true is read. Keep absent content's IDs across roster changes.</summary>
public sealed class BestiaryProgress
{
	private static BestiaryProgress _current;
	private readonly string _path;
	private readonly Dictionary<string, bool> _entries = new();
	private readonly bool _readOnly;

	public static BestiaryProgress Current
	{
		get
		{
			string path = $"{SaveService.SaveDirectory}/bestiary.json";
			if (_current?._path != path) _current = new BestiaryProgress(path);
			return _current;
		}
	}

	internal BestiaryProgress(string path)
	{
		_path = path;
		string file = ProjectSettings.GlobalizePath(path);
		try
		{
			if (File.Exists(file))
				_entries = JsonSerializer.Deserialize(File.ReadAllText(file), SaveJsonContext.Default.BestiaryEntries)
					?? throw new JsonException("Missing bestiary entries.");
		}
		catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
		{
			_readOnly = true;
			GD.PushWarning($"Cannot read {_path}. Leaving the file untouched. {error.Message}");
		}
	}

	public bool HasSeen(string id) => _entries.ContainsKey(id);
	public bool IsUnread(string id) => _entries.TryGetValue(id, out bool read) && !read;

	public void Discover(string id)
	{
		if (_entries.TryAdd(id, false)) Save();
	}

	public void MarkRead(string id)
	{
		if (!IsUnread(id)) return;
		_entries[id] = true;
		Save();
	}

	private void Save()
	{
		if (_readOnly) return;
		try
		{
			string path = ProjectSettings.GlobalizePath(_path);
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			SaveService.WriteAtomically(path, JsonSerializer.Serialize(_entries, SaveJsonContext.Default.BestiaryEntries));
		}
		catch (Exception error) when (error is IOException or UnauthorizedAccessException)
		{
			GD.PushWarning($"Could not save {_path}. {error.Message}");
		}
	}
}
