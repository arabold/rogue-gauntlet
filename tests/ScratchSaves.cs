namespace RogueGauntlet.Tests;

using System;
using System.IO;
using Godot;

/// <summary>Points saves at a scratch folder, then ends any run and removes the folder, so no state leaks into later suites.</summary>
public sealed class ScratchSaves : IDisposable
{
	private readonly string _previous = SaveService.SaveDirectory;
	private readonly string _directory = $"user://test-saves-{Guid.NewGuid():N}";

	public ScratchSaves() => SaveService.SaveDirectory = _directory;

	public void Dispose()
	{
		GameSession.Instance.SceneChangeOverride = null;
		GameSession.Instance.ClearSession();
		LoadingScreen.Instance?.Dismiss();
		GameLog.ResetToDefaults();
		((SceneTree)Engine.GetMainLoop()).Paused = false;
		SaveService.SaveDirectory = _previous;
		string path = ProjectSettings.GlobalizePath(_directory);
		if (Directory.Exists(path)) Directory.Delete(path, true);
	}
}
