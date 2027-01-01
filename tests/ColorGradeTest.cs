namespace RogueGauntlet.Tests;

using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>A grade tints what is grey and leaves black, and the vivid colors that carry meaning, recognizable.</summary>
[TestSuite, RequireGodotRuntime]
public class ColorGradeTest
{
	private static readonly Color Stone = new(.3f, .3f, .3f);

	[TestCase]
	public void ANeutralGradeChangesNothing()
	{
		var color = new Color(.2f, .5f, .7f);
		AssertBool(new ColorGrade().Apply(color).IsEqualApprox(color)).IsTrue();
		AssertBool(new ColorGrade { Strength = 0, Midtones = Colors.Red, Gamma = 1.4f }.Apply(color).IsEqualApprox(color)).IsTrue();
	}

	[TestCase]
	public void TintsColorStoneWithoutBrighteningIt()
	{
		Color graded = new ColorGrade { Shadows = new(1, .5f, .5f), Midtones = new(1, .5f, .5f) }.Apply(Stone);
		AssertFloat(graded.R).IsGreater(graded.G + .1f);
		AssertFloat(graded.R * .2126f + graded.G * .7152f + graded.B * .0722f).IsEqualApprox(.3f, .005f);
	}

	[TestCase]
	public void EveryRealmKeepsTheVoidBlackAndWarningsRed()
	{
		var atlas = TestFactories.Load<WorldAtlas>("res://scenes/world/world_atlas.tres");
		foreach (Realm realm in atlas.Realms)
		{
			AssertObject(realm.Grade).OverrideFailureMessage($"{realm.Id} has no grade.").IsNotNull();
			AssertBool(realm.Grade.Apply(Colors.Black) == Colors.Black).IsTrue();
			Color warning = realm.Grade.Apply(new Color(1f, .25f, .2f));
			AssertFloat(warning.R).OverrideFailureMessage($"{realm.Id} dulls a red warning to {warning}.").IsGreater(Mathf.Max(warning.G, warning.B) + .5f);
		}
	}
}
