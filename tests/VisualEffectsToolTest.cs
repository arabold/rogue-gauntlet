namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Visual diagnostics act on the active world and preserve independent effect settings.</summary>
[TestSuite, RequireGodotRuntime]
public class VisualEffectsToolTest
{
	[TestCase]
	public async Task GameplayVisualControlsChangeTheirEffects()
	{
		using var runner = TestFactories.LoadScene("res://scenes/main/main.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 5);
		var scene = runner.Scene();
		var tool = TestFactories.Tool<VisualEffectsTool>(scene);
		tool.Refresh();
		var popup = tool.Popup;
		var level = scene.GetNode<Level>("Level");
		var lighting = level.Lighting;
		bool originalXray = GameDebug.DoorXrayEnabled;
		TestFactories.Press(popup, "Door x-ray");
		AssertBool(GameDebug.DoorXrayEnabled).IsEqual(!originalXray);
		TestFactories.Press(popup, "Door x-ray");
		AssertBool(GameDebug.DoorXrayEnabled).IsEqual(originalXray);
		bool originalFog = lighting.IsEffectEnabled(EnvironmentalEffect.Fog);
		bool originalSsao = lighting.Environment.SsaoEnabled;
		bool originalBlur = tool.Menu.FocusBlur.Visible;
		TestFactories.Press(popup, "Atmospheric fog");
		TestFactories.Press(popup, "Ambient occlusion");
		TestFactories.Press(popup, "Focus blur");
		AssertBool(lighting.IsEffectEnabled(EnvironmentalEffect.Fog)).IsEqual(!originalFog);
		AssertBool(lighting.Environment.SsaoEnabled).IsEqual(!originalSsao);
		AssertBool(tool.Menu.FocusBlur.Visible).IsEqual(!originalBlur);
		var haze = level.Atmosphere.GetChildren().OfType<AtmosphereHaze>().Single();
		AssertBool(haze.IsProcessing() || haze.Visible).IsFalse();
		TestFactories.Press(popup, "Atmospheric fog");
		AssertBool(haze.IsProcessing() && haze.Visible).IsTrue();

		var particles = level.Atmosphere.GetChildren().OfType<AtmosphereParticles>().ToArray();
		var dust = particles.Single(layer => layer.Category == EnvironmentalEffect.Dust);
		var drips = particles.Single(layer => layer.Category == EnvironmentalEffect.Drips);
		TestFactories.Press(popup, "Dust and glimmer");
		AssertBool(dust.Visible || dust.Particles.Emitting || dust.CanProcess()).IsFalse();
		AssertBool(drips.Visible && drips.Particles.Emitting).IsTrue();
		TestFactories.Press(popup, "Drips and splashes");
		AssertBool(drips.Visible || drips.Particles.Emitting || drips.CanProcess()).IsFalse();
		TestFactories.Press(popup, "Dust and glimmer");
		TestFactories.Press(popup, "Drips and splashes");
		AssertBool(dust.Visible && dust.Particles.Emitting && drips.Visible && drips.Particles.Emitting).IsTrue();
		bool authoredWind = level.Airflow.Enabled;
		TestFactories.Press(popup, "Wind (banners and plants)");
		AssertBool(level.Airflow.IsActive || level.Airflow.IsProcessing()).IsFalse();
		AssertBool(level.Airflow.Enabled).IsEqual(authoredWind);
		TestFactories.Press(popup, "Wind (banners and plants)");
		AssertBool(level.Airflow.IsActive && level.Airflow.IsProcessing()).IsTrue();

		var mark = level.FindChildren("*", "", true, false).OfType<SurfaceMark>().First();
		TestFactories.Press(popup, "Surface marks");
		AssertBool(mark.IsVisibleInTree() || mark.CanProcess()).IsFalse();
		TestFactories.Press(popup, "Surface marks");
		AssertBool(mark.IsVisibleInTree() && mark.CanProcess()).IsTrue();

		// A chest that arrives after generation, as a mimic's disguise does, is drawn like the floor's own props.
		var chest = TestFactories.Load<PackedScene>("res://scenes/props/chest.tscn").Instantiate<Node3D>();
		level.AddWorldNode(chest, new Vector3(0, 40, 0));
		var lid = chest.GetNode<MeshInstance3D>("chest/chest_lid");
		var kinds = level.MapGenerator.SurfaceFinish.Kinds;
		AssertObject(lid.GetActiveMaterial(0)).IsInstanceOf<SurfaceFinishMaterial>();
		// Without the wall cutaway, surfaces draw with the profile's own shaders, and the hero's visuals stop at the
		// whole walls; with it the hero stays whole.
		var player = scene.GetTree().GetFirstNodeInGroup("player") as Player;
		var body = player.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()
			.First(mesh => mesh.Mesh != null && mesh.GetActiveMaterial(0) is WallClippedMaterial);
		Vector2 ClipAnchor() => body.GetInstanceShaderParameter("wall_clip_anchor").AsVector2();
		AssertFloat(ClipAnchor().X).IsGreater(1e29f);
		TestFactories.Press(popup, "Wall cutaway");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertFloat(ClipAnchor().DistanceTo(new Vector2(player.GlobalPosition.X, player.GlobalPosition.Z))).IsLess(1f);
		TestFactories.Press(popup, "Surface detail (grain, damp, metal)");
		AssertObject(((ShaderMaterial)lid.GetActiveMaterial(0)).Shader).IsSame(kinds.PlainSurface);
		TestFactories.Press(popup, "Surface detail (grain, damp, metal)");
		AssertObject(((ShaderMaterial)lid.GetActiveMaterial(0)).Shader).IsSame(kinds.Surface.Shader);
		TestFactories.Press(popup, "Wall cutaway");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertFloat(ClipAnchor().X).IsGreater(1e29f);
		chest.QueueFree();

		// Every floor and wall tile the surface shader can draw is finished, so none stands plain beside its neighbors.
		foreach (var library in new[] { level.MapGenerator.FloorGridMap.MeshLibrary, level.MapGenerator.WallGridMap.MeshLibrary })
		{
			var plain = library.GetItemList().Where(id => Enumerable.Range(0, library.GetItemMesh(id).GetSurfaceCount())
					.Any(surface => library.GetItemMesh(id).SurfaceGetMaterial(surface) is BaseMaterial3D material && SurfaceFinishMaterial.Supports(material)))
				.Select(id => library.GetItemName(id));
			AssertString(string.Join(", ", plain)).IsEmpty();
		}

		float authoredAmbient = lighting.Environment.AmbientLightEnergy;
		var fixture = level.FindChildren("*", "", true, false).OfType<EnvironmentalLightComponent>().First(lit => lit.Light.Visible && lit.Flame.Visible);
		TestFactories.Press(popup, "Overhead light");
		AssertBool(lighting.OverheadLight.Visible).IsFalse();
		AssertFloat(lighting.Environment.AmbientLightEnergy).IsZero();
		AssertBool(fixture.Light.Visible && fixture.Flame.Visible).IsTrue();
		TestFactories.Press(popup, "Overhead light");
		AssertBool(lighting.OverheadLight.Visible).IsTrue();
		AssertFloat(lighting.Environment.AmbientLightEnergy).IsEqual(authoredAmbient);

		var authoredReflections = lighting.Environment.ReflectedLightSource;
		TestFactories.Press(popup, "Reflections");
		AssertThat(lighting.Environment.ReflectedLightSource).IsEqual(Godot.Environment.ReflectionSource.Disabled);
		lighting.IsDark = true;
		lighting.IsDark = false;
		AssertThat(lighting.Environment.ReflectedLightSource).IsEqual(Godot.Environment.ReflectionSource.Disabled);
		TestFactories.Press(popup, "Reflections");
		AssertThat(lighting.Environment.ReflectedLightSource).IsEqual(authoredReflections);
	}

	[TestCase]
	public async Task ArenaDisablesUnavailableFocusBlur()
	{
		using var runner = TestFactories.LoadCombatHarness();
		await TestFactories.SettleCombatHarness(runner);
		var tool = TestFactories.Tool<VisualEffectsTool>(runner.Scene());
		tool.Refresh();
		var popup = tool.Popup;
		int blur = Enumerable.Range(0, popup.ItemCount).Single(i => popup.GetItemText(i) == "Focus blur");
		int fog = Enumerable.Range(0, popup.ItemCount).Single(i => popup.GetItemText(i) == "Atmospheric fog");
		AssertBool(popup.IsItemDisabled(blur)).IsTrue();
		AssertBool(popup.IsItemDisabled(fog)).IsFalse();

		// A cold brazier smolders until smoke is switched off.
		var brazier = TestFactories.Load<PackedScene>("res://scenes/props/furnishings/brazier_cold.tscn").Instantiate<Node3D>();
		runner.Scene().AddChild(brazier);
		var wisp = brazier.FindChildren("*", "", true, false).OfType<PropSmoke>().Single().Visual;
		AssertBool(wisp.IsVisibleInTree()).IsTrue();
		TestFactories.Press(popup, "Smoke and vapor");
		AssertBool(wisp.IsVisibleInTree()).IsFalse();
		TestFactories.Press(popup, "Smoke and vapor");
		AssertBool(wisp.IsVisibleInTree()).IsTrue();

		// Smoke takes no floor and blocks nothing: lit or cold, the brazier measures as its bare model.
		var prop = TestFactories.Load<Prop>("res://scenes/levels/rooms/props/decor/brazier.tres");
		var model = PropGeometry.FromScene(TestFactories.Load<PackedScene>("res://assets/custom-props/chapel/brazier.glb"), prop.Turn, prop.Blocking)
			.WithoutBack(prop.WallReach);
		for (int variant = 0; variant < prop.VariantCount; variant++)
		{
			AssertThat(prop.Geometry(variant).Envelope).IsEqual(model.Envelope);
			AssertThat(prop.Geometry(variant).Solids.Single()).IsEqual(model.Solids.Single());
		}
	}

	/// <summary>F1 hides the HUD, its debug menu, the harness panel and the labels drawn in the world for recording, and brings them back.</summary>
	[TestCase]
	public async Task F1HidesTheInterfaceAndBringsItBack()
	{
		using var runner = TestFactories.LoadCombatHarness();
		await TestFactories.SettleCombatHarness(runner);
		var scene = runner.Scene();
		var tool = TestFactories.Tool<VisualEffectsTool>(scene);
		var hud = scene.GetNode<Control>("UI/HUD");
		var panel = scene.GetNode<Control>("Instructions/Panel");
		Camera3D camera = scene.GetViewport().GetCamera3D();
		try
		{
			await PressF1(runner);
			AssertBool(hud.IsVisibleInTree() || tool.Menu.IsVisibleInTree() || panel.IsVisibleInTree()).IsFalse();
			AssertBool(DrawsWorldLabels(camera)).IsFalse();
			await PressF1(runner);
			AssertBool(hud.IsVisibleInTree() && tool.Menu.IsVisibleInTree() && panel.IsVisibleInTree()).IsTrue();
			AssertBool(DrawsWorldLabels(camera)).IsTrue();
		}
		finally
		{
			// The switch outlives the scene, so a failure must not leave later suites without a HUD.
			tool.InterfaceHidden = false;
		}
	}

	private static bool DrawsWorldLabels(Camera3D camera) => (camera.CullMask & VisualHelper.InterfaceRenderLayer) != 0;

	private static async Task PressF1(ISceneRunner runner)
	{
		Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.F1, Keycode = Key.F1, Pressed = true });
		Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.F1, Keycode = Key.F1, Pressed = false });
		await TestFactories.AwaitPhysicsFrames(runner, 1);
	}
}