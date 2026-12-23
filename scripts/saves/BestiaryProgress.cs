using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

/// <summary>One journal per player installation, independent of slot replacement, death and run format changes.
/// A missing ID is undiscovered, false is unread, true is read. Keep absent content's IDs across roster changes.</summary>
public sealed class BestiaryProgress
{
	private static BestiaryProgress _current;
	private static string _currentDirectory;
	private readonly string _path;
	private readonly Dictionary<string, bool> _entries = new();
	private readonly bool _readOnly;

	/// <summary>The journal's file, beside the save slots.</summary>
	public static string FilePath => $"{SaveService.SaveDirectory}/bestiary.json";

	/// <summary>The installation's journal, loaded again only when the save directory moves (as tests do).</summary>
	public static BestiaryProgress Current
	{
		get
		{
			if (_current == null || _currentDirectory != SaveService.SaveDirectory)
			{
				_currentDirectory = SaveService.SaveDirectory;
				_current = new BestiaryProgress(FilePath);
			}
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
		catch (JsonException error)
		{
			// Damaged for good: keep it aside for recovery and start afresh, rather than dropping every later sighting.
			try
			{
				File.Move(file, file + ".corrupt", true);
				GD.PushWarning($"Cannot read {_path}; kept it as {_path}.corrupt and started a new journal. {error.Message}");
			}
			catch (Exception moveError) when (moveError is IOException or UnauthorizedAccessException)
			{
				_readOnly = true;
				GD.PushWarning($"Cannot read or move {_path}. Leaving it untouched. {moveError.Message}");
			}
		}
		catch (Exception error) when (error is IOException or UnauthorizedAccessException)
		{
			// Perhaps only locked for now: leave it untouched this session and read it again on the next launch.
			_readOnly = true;
			GD.PushWarning($"Cannot read {_path}. Leaving the file untouched. {error.Message}");
		}
	}

	public bool HasSeen(string id) => _entries.ContainsKey(id);
	public bool IsUnread(string id) => _entries.TryGetValue(id, out bool read) && !read;
	/// <summary>Whether any sighting waits to be read; sightings without a page are read when the guide
	/// opens (<see cref="MarkPagelessRead"/>), so this needs no roster.</summary>
	public bool HasUnread => _entries.ContainsValue(false);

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

	/// <summary>Reads every sighting without a page among <paramref name="pages"/>, such as a removed monster's, so it cannot
	/// hold the unread star forever. The open guide calls it, as only then is the roster loaded.</summary>
	public void MarkPagelessRead(IEnumerable<string> pages)
	{
		string[] pageless = [.. _entries.Where(entry => !entry.Value).Select(entry => entry.Key).Except(pages)];
		if (pageless.Length == 0) return;
		foreach (string id in pageless) _entries[id] = true;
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
