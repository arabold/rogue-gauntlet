namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The interface takes its gaps and margins from the theme's steps (<c>GAPS</c> and <c>MARGINS</c> in
/// <c>asset-studio/godot/build_ui_theme.gd</c>), so that no screen invents its own.
/// </summary>
[TestSuite]
public partial class UiSpacingTest
{
	/// <summary>Files that scale a gap with the page's size, and how many times they may.</summary>
	private static readonly Dictionary<string, int> Scaled = new() { ["scenes/ui/menu/HeroTab.cs"] = 1, ["scenes/ui/menu/ItemCard.cs"] = 1 };

	[GeneratedRegex(@"(theme_override_constants/|AddThemeConstantOverride\("")(\w*separation|margin_\w+|line_spacing)\b")]
	private static partial Regex RawSpacing { get; }

	[TestCase]
	public void ScreensTakeTheirSpacingFromTheTheme()
	{
		string root = Root();
		string[] raw = [.. new[] { "scenes/ui", "scenes/menu" }
			.SelectMany(folder => Directory.EnumerateFiles(Path.Combine(root, folder), "*", SearchOption.AllDirectories))
			.Where(file => Path.GetExtension(file) is ".tscn" or ".cs")
			.Select(file => (Name: Path.GetRelativePath(root, file).Replace('\\', '/'), Count: RawSpacing.Count(File.ReadAllText(file))))
			.Where(file => file.Count > Scaled.GetValueOrDefault(file.Name))
			.Select(file => $"{file.Name}: {file.Count}")];
		AssertArray(raw).OverrideFailureMessage($"Use a theme gap or margin instead of a typed number:\n{string.Join("\n", raw)}").IsEmpty();
	}

	private static string Root([CallerFilePath] string here = "") => Path.GetDirectoryName(Path.GetDirectoryName(here));
}
