#if TOOLS
using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Resaves the project's text scenes and resources in this editor's format: the safe replacement for the editor's
/// Upgrade Project Files after an engine upgrade. That tool loads and saves every file in one run, which revives cached
/// C# resources whose wrapper the GC already collected (godotengine/godot#83762) and writes each of their exports as
/// null, and it opens every scene, which lets tool scripts store what they generate in the editor. Here each file loads
/// and saves on its own behind <see cref="ResourceCacheGuard"/>, and scenes are saved as packed, never instantiated.
/// Third-party addons and binary resources are left as they are. Run it from Project > Tools, or from a shell with
/// <c>godot --editor --path . -- --resave-project</c>, which quits when done (exit code 1 on failures). Never headless:
/// the headless renderer knows no shader defaults and would write every unset shader parameter as null.
/// </summary>
[Tool]
public partial class ProjectResavePlugin : EditorPlugin
{
	private const string MenuItem = "Resave project files";
	private const string CommandLineFlag = "--resave-project";
	private static readonly string[] Extensions = ["tscn", "tres"];

	public override void _EnterTree() => AddToolMenuItem(MenuItem, new Callable(this, MethodName.ResaveFromMenu));

	/// <summary>Only a command-line run processes: readying a node that overrides <c>_Process</c> turns processing on.</summary>
	public override void _Ready() => SetProcess(OS.GetCmdlineUserArgs().Contains(CommandLineFlag));

	public override void _ExitTree() => RemoveToolMenuItem(MenuItem);

	/// <summary>Command-line runs wait for the editor's first scan and imports, resave, and quit.</summary>
	public override void _Process(double delta)
	{
		var fileSystem = EditorInterface.Singleton.GetResourceFilesystem();
		if (fileSystem.IsScanning() || fileSystem.IsImporting() || fileSystem.GetFilesystem().GetSubdirCount() == 0) return;
		SetProcess(false);
		GetTree().Quit(Resave() == 0 ? 0 : 1);
	}

	private void ResaveFromMenu() => Resave();

	/// <summary>Resaves every project scene and resource; returns how many failed.</summary>
	public static int Resave()
	{
		if (DisplayServer.GetName() == "headless")
		{
			GD.PushError("Resave project files needs a windowed editor: headless, every unset shader parameter is saved as null.");
			return 1;
		}
		var paths = new List<string>();
		Collect(EditorInterface.Singleton.GetResourceFilesystem().GetFilesystem(), paths);
		int failures = 0;
		foreach (string path in paths)
		{
			Error error = ResourceCacheGuard.LoadProtected(() =>
			{
				Resource resource = ResourceLoader.Load(path);
				return resource == null ? Error.FileCantOpen : ResourceSaver.Save(resource, path);
			});
			if (error == Error.Ok) continue;
			failures++;
			GD.PushError($"Resave failed ({error}): {path}");
		}
		ResourceCacheGuard.Settle();
		GD.Print($"Resaved {paths.Count - failures} of {paths.Count} scenes and resources.");
		return failures;
	}

	private static void Collect(EditorFileSystemDirectory directory, List<string> paths)
	{
		if (directory.GetPath() == "res://addons/") return;
		for (int i = 0; i < directory.GetFileCount(); i++)
			if (Extensions.Contains(directory.GetFile(i).GetExtension())) paths.Add(directory.GetFilePath(i));
		for (int i = 0; i < directory.GetSubdirCount(); i++) Collect(directory.GetSubdir(i), paths);
	}
}
#endif
