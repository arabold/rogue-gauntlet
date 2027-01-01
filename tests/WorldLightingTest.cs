namespace RogueGauntlet.Tests;

using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Darkness removes environmental illumination and restores it without changing another world's resource.</summary>
[TestSuite, RequireGodotRuntime]
public class WorldLightingTest
{
	[TestCase]
	public void DarknessRestoresLightingAndEffectsWithoutChangingAnotherWorld()
	{
		var authored = new Godot.Environment
		{
			AmbientLightEnergy = .4f, FogEnabled = true, VolumetricFogEnabled = true, SsrEnabled = true,
			ReflectedLightSource = Godot.Environment.ReflectionSource.Sky
		};
		var dark = new WorldLighting { Environment = authored, IsDark = true };
		var lit = new WorldLighting { Environment = authored };
		var darkOverhead = new DirectionalLight3D();
		var litOverhead = new DirectionalLight3D();
		dark.OverheadLight = darkOverhead;
		lit.OverheadLight = litOverhead;
		dark.AddChild(darkOverhead);
		lit.AddChild(litOverhead);
		var world = new Node();
		var first = new SubViewport { OwnWorld3D = true };
		var second = new SubViewport { OwnWorld3D = true };
		first.AddChild(dark);
		second.AddChild(lit);
		world.AddChild(first);
		world.AddChild(second);
		TestFactories.AddToSceneTree(world);

		AssertBool(darkOverhead.IsVisibleInTree()).IsFalse();
		AssertBool(litOverhead.IsVisibleInTree()).IsTrue();
		AssertFloat(dark.Environment.AmbientLightEnergy).IsZero();
		AssertBool(dark.Environment.FogEnabled).IsFalse();
		AssertBool(dark.Environment.VolumetricFogEnabled).IsFalse();
		AssertThat(dark.Environment.ReflectedLightSource).IsEqual(Godot.Environment.ReflectionSource.Disabled);
		AssertBool(lit.Environment.FogEnabled).IsTrue();
		AssertBool(lit.Environment.VolumetricFogEnabled).IsTrue();
		AssertFloat(lit.Environment.AmbientLightEnergy).IsEqual(.4f);
		AssertBool(authored.FogEnabled).IsTrue();
		AssertBool(authored.VolumetricFogEnabled).IsTrue();
		AssertThat(authored.ReflectedLightSource).IsEqual(Godot.Environment.ReflectionSource.Sky);

		dark.IsDark = false;
		lit.IsDark = true;
		AssertBool(darkOverhead.IsVisibleInTree()).IsTrue();
		AssertBool(litOverhead.IsVisibleInTree()).IsFalse();
		AssertFloat(dark.Environment.AmbientLightEnergy).IsEqual(.4f);
		AssertBool(dark.Environment.FogEnabled).IsTrue();
		AssertBool(dark.Environment.VolumetricFogEnabled).IsTrue();
		AssertThat(dark.Environment.ReflectedLightSource).IsEqual(Godot.Environment.ReflectionSource.Sky);
		AssertBool(lit.Environment.FogEnabled).IsFalse();
		AssertBool(lit.Environment.VolumetricFogEnabled).IsFalse();

		dark.DisabledEffects = EnvironmentalEffect.Fog | EnvironmentalEffect.Reflections;
		dark.IsDark = true;
		dark.IsDark = false;
		AssertBool(dark.Environment.FogEnabled).IsFalse();
		AssertBool(dark.Environment.VolumetricFogEnabled).IsFalse();
		AssertBool(dark.Environment.SsrEnabled).IsFalse();
		AssertThat(dark.Environment.ReflectedLightSource).IsEqual(Godot.Environment.ReflectionSource.Disabled);
		AssertBool(lit.Environment.SsrEnabled).IsFalse();
		AssertBool(authored.SsrEnabled).IsTrue();
		dark.DisabledEffects = EnvironmentalEffect.None;
		AssertBool(dark.Environment.FogEnabled).IsTrue();
		AssertBool(dark.Environment.VolumetricFogEnabled).IsTrue();
		AssertBool(dark.Environment.SsrEnabled).IsTrue();
		AssertThat(dark.Environment.ReflectedLightSource).IsEqual(Godot.Environment.ReflectionSource.Sky);
	}

	/// <summary>A realm of darker surfaces asks for more fill, which the overhead light carries most of.</summary>
	[TestCase]
	public void AWorldsFillScaleBrightensTheOverheadLightAndTheAmbient()
	{
		var overhead = new DirectionalLight3D { LightEnergy = .1f };
		var lighting = new WorldLighting { Environment = new Godot.Environment { AmbientLightEnergy = .4f }, OverheadLight = overhead };
		lighting.AddChild(overhead);
		var viewport = new SubViewport { OwnWorld3D = true };
		viewport.AddChild(lighting);
		TestFactories.AddToSceneTree(viewport);

		lighting.FillScale = 2f;
		AssertFloat(overhead.LightEnergy).IsEqualApprox(.2f, .0001f);
		AssertFloat(lighting.Environment.AmbientLightEnergy).IsEqualApprox(.8f, .0001f);

		lighting.IsDark = true;
		AssertBool(overhead.Visible).IsFalse();
		AssertFloat(lighting.Environment.AmbientLightEnergy).IsZero();
	}

	/// <summary>A grade colors its own world only, on dark floors too, and its debug switch takes it off and back.</summary>
	[TestCase]
	public void AGradeColorsOnlyItsOwnWorld()
	{
		var authored = new Godot.Environment();
		var grade = new ColorGrade { Shadows = Colors.Blue };
		var lighting = new WorldLighting { Environment = authored };
		var viewport = new SubViewport { OwnWorld3D = true };
		viewport.AddChild(lighting);
		TestFactories.AddToSceneTree(viewport);

		lighting.Grade = grade;
		AssertObject(lighting.Environment.AdjustmentColorCorrection).IsSame(grade.Texture);
		AssertObject(authored.AdjustmentColorCorrection).IsNull();
		float contrast = lighting.Environment.AdjustmentContrast;
		lighting.Tension = 1f;
		AssertFloat(lighting.Environment.AdjustmentContrast).IsGreater(contrast);
		lighting.IsDark = true;
		AssertObject(lighting.Environment.AdjustmentColorCorrection).OverrideFailureMessage("a dark floor is graded").IsNull();
		AssertFloat(lighting.Environment.AdjustmentContrast).OverrideFailureMessage("a battle grades a dark floor").IsEqual(contrast);
		lighting.IsDark = false;
		lighting.Tension = 0f;
		AssertObject(lighting.Environment.AdjustmentColorCorrection).IsSame(grade.Texture);
		lighting.DisabledEffects = EnvironmentalEffect.ColorGrade;
		AssertObject(lighting.Environment.AdjustmentColorCorrection).IsNull();
		lighting.DisabledEffects = EnvironmentalEffect.None;
		AssertObject(lighting.Environment.AdjustmentColorCorrection).IsSame(grade.Texture);
	}

	[TestCase]
	public void FixtureAndPlayerLightsKeepTheirAuthoredShadowPolicies()
	{
		var flickerScene = TestFactories.Load<PackedScene>("res://scenes/effects/flickering_light.tscn");
		var playerLightScene = TestFactories.Load<PackedScene>("res://scenes/player/player_light.tscn");
		var fixtureLight = flickerScene.Instantiate<OmniLight3D>();
		var playerLight = playerLightScene.Instantiate<PlayerLight>();
		try
		{
			AssertThat(fixtureLight.OmniShadowMode).IsEqual(OmniLight3D.ShadowMode.DualParaboloid);
			AssertBool(fixtureLight.DistanceFadeEnabled).IsTrue();
			AssertFloat(fixtureLight.DistanceFadeShadow).IsEqual(22f);
			AssertFloat(fixtureLight.DistanceFadeLength).IsEqual(6f);

			AssertThat(playerLight.Light.OmniShadowMode).IsEqual(OmniLight3D.ShadowMode.Cube);
			AssertBool(playerLight.Light.DistanceFadeEnabled).IsFalse();
		}
		finally
		{
			fixtureLight.Free();
			playerLight.Free();
		}
	}
}