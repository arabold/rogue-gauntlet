namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Opening a menu must not turn static slot previews into permanent 3D rendering workloads.</summary>
[TestSuite, RequireGodotRuntime]
public class ItemIconRenderingTest
{
	[TestCase]
	public async Task ReopeningIconsRestoresIdleAndAnimatedRenderingPolicies()
	{
		var scene = TestFactories.Load<PackedScene>("res://scenes/ui/item_icon.tscn");
		var holder = new Control();
		var icon = scene.Instantiate<ItemIcon>();
		holder.AddChild(icon);
		TestFactories.AddToSceneTree(holder);
		for (int cycle = 0; cycle < 3; cycle++)
		{
			holder.Hide();
			await holder.ToSignal(holder.GetTree(), SceneTree.SignalName.ProcessFrame);
			AssertThat(icon.Preview.RenderTargetUpdateMode).IsEqual(SubViewport.UpdateMode.Disabled);
			holder.Show();
			await holder.ToSignal(holder.GetTree(), SceneTree.SignalName.ProcessFrame);
			await holder.ToSignal(holder.GetTree(), SceneTree.SignalName.ProcessFrame);
			// A renderer may already have consumed the one requested frame.
			AssertBool(icon.Preview.RenderTargetUpdateMode is SubViewport.UpdateMode.Once or SubViewport.UpdateMode.Disabled).IsTrue();
			AssertBool(icon.Preview.IsProcessing()).IsFalse();
		}
		icon.Preview.Animated = true;
		holder.Hide();
		holder.Show();
		await holder.ToSignal(holder.GetTree(), SceneTree.SignalName.ProcessFrame);
		await holder.ToSignal(holder.GetTree(), SceneTree.SignalName.ProcessFrame);
		AssertThat(icon.Preview.RenderTargetUpdateMode).IsEqual(SubViewport.UpdateMode.Always);
		AssertBool(icon.Preview.IsProcessing()).IsTrue();
		holder.Hide();
		holder.Show();
		holder.Hide();
		await holder.ToSignal(holder.GetTree(), SceneTree.SignalName.ProcessFrame);
		await holder.ToSignal(holder.GetTree(), SceneTree.SignalName.ProcessFrame);
		AssertThat(icon.Preview.RenderTargetUpdateMode).IsEqual(SubViewport.UpdateMode.Disabled);
	}

	[TestCase]
	public async Task ClearingVisiblePreviewKeepsPendingClearUntilFrameDraws()
	{
		var scene = TestFactories.Load<PackedScene>("res://scenes/ui/item_icon.tscn");
		var swordScene = TestFactories.Load<PackedScene>("res://scenes/items/weapons/sword.tscn");
		var holder = new Control();
		var icon = scene.Instantiate<ItemIcon>();
		holder.AddChild(icon);
		TestFactories.AddToSceneTree(holder);

		icon.Preview.Scene = swordScene;
		await holder.ToSignal(holder.GetTree(), SceneTree.SignalName.ProcessFrame);

		// Simulates ItemInspector.ShowItem(null) when sway is idle: ShowItem(null) then Animated = false on the same frame.
		icon.Preview.ShowItem(null);
		icon.Preview.Animated = false;
		AssertThat(icon.Preview.RenderTargetUpdateMode).IsEqual(SubViewport.UpdateMode.Once);

		await holder.ToSignal(holder.GetTree(), SceneTree.SignalName.ProcessFrame);
		AssertThat(icon.Preview.RenderTargetUpdateMode).IsEqual(SubViewport.UpdateMode.Disabled);
	}

	[TestCase]
	public async Task PreviewClearedAndHiddenWhileSwayingDrawsTheClearOnReopening()
	{
		var scene = TestFactories.Load<PackedScene>("res://scenes/ui/item_icon.tscn");
		var swordScene = TestFactories.Load<PackedScene>("res://scenes/items/weapons/sword.tscn");
		var holder = new Control();
		var icon = scene.Instantiate<ItemIcon>();
		holder.AddChild(icon);
		TestFactories.AddToSceneTree(holder);
		icon.Preview.Scene = swordScene;
		icon.Preview.Animated = true;
		for (int i = 0; i < 30; i++) await holder.ToSignal(holder.GetTree(), SceneTree.SignalName.ProcessFrame);

		icon.Preview.ShowItem(null);
		icon.Preview.Animated = false;
		holder.Hide();
		for (int i = 0; i < 30; i++) await holder.ToSignal(holder.GetTree(), SceneTree.SignalName.ProcessFrame);
		AssertBool(icon.Preview.IsProcessing()).IsFalse();

		holder.Show();
		icon.Preview.RefreshRendering();
		AssertThat(icon.Preview.RenderTargetUpdateMode).IsEqual(SubViewport.UpdateMode.Once);
	}

	[TestCase]
	public async Task RefreshingAFilledIconDoesNotRenderItAgain()
	{
		var scene = TestFactories.Load<PackedScene>("res://scenes/ui/item_icon.tscn");
		var holder = new Control();
		var icon = scene.Instantiate<ItemIcon>();
		holder.AddChild(icon);
		TestFactories.AddToSceneTree(holder);
		icon.Preview.Scene = TestFactories.Load<PackedScene>("res://scenes/items/weapons/sword.tscn");
		await holder.ToSignal(holder.GetTree(), SceneTree.SignalName.ProcessFrame);
		icon.Preview.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;

		icon.Filled = true;
		AssertThat(icon.Preview.RenderTargetUpdateMode).IsEqual(SubViewport.UpdateMode.Disabled);
	}
}