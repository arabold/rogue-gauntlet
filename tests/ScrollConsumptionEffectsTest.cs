namespace RogueGauntlet.Tests;

using Godot;
using GdUnit4;
using System.Linq;
using System.Threading.Tasks;
using static GdUnit4.Assertions;

/// <summary>Committed scroll reading is additive to result cues and uses the real run-assigned art.</summary>
[TestSuite, RequireGodotRuntime]
public class ScrollConsumptionEffectsTest
{
	[TestCase]
	public async Task EveryScrollUsesItsAssignedRingWithoutMutatingTheSharedAppearance()
	{
		using var runner = TestFactories.LoadScene("res://scenes/debug/effects/actor_item_effect_preview.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 2); var preview = (ActorItemEffectPreview)runner.Scene(); preview.ClearEffects();
		var player = preview.Stage.GetChildren().OfType<Player>().Single();
		var identity = new IdentificationService(); identity.Initialize(42); player.ItemUseEffects.Identification = identity;
		var category = TestFactories.Load<IdentityCatalog>("res://scenes/items/identity/identity_catalog.tres").Categories.Single(c => c.Category == "scroll");
		foreach (var scroll in category.Types.OfType<Scroll>())
		{
			player.WorldEffects.Clear(); player.Inventory.NotifyConsumed(scroll);
			var ring = player.WorldEffects.InstancesRoot.GetChildren().OfType<RuneRingEffect>().Single(e => e.IsInsideTree() && !e.IsQueuedForDeletion());
			var appearance = identity.GetAppearance(scroll);
			AssertBool(ring.Glyphs.All(g => g.Mesh == appearance.GlyphMesh)).IsTrue();
			AssertBool(ring.AccentLight.LightColor.IsEqualApprox(appearance.GlyphColor)).IsTrue();
			AssertBool(ring.Definition == player.ItemUseEffects.ScrollReading).IsTrue();
			AssertBool(identity.IsIdentified(scroll)).IsFalse();
		}
	}
	[TestCase]
	public async Task ActualConsumptionPlaysReadingAndResultCueOnceAndCancellationPlaysNeither()
	{
		using var runner = TestFactories.LoadScene("res://scenes/debug/effects/actor_item_effect_preview.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 2); var preview = (ActorItemEffectPreview)runner.Scene(); preview.ClearEffects();
		var player = preview.Stage.GetChildren().OfType<Player>().Single();
		var identity = new IdentificationService(); identity.Initialize(42); player.ItemUseEffects.Identification = identity;
		var scroll = (Scroll)ItemFactory.CopyDefinition(TestFactories.Load<Scroll>("res://scenes/items/scrolls/scroll_clarity.tres"));
		scroll.UseCue = "healing"; scroll.Set("PerformDuration", 0f); player.Inventory.TryAdd(scroll, 2);
		var slot = player.Inventory.Items.First(s => s.Item == scroll);
		int heard = 0;
		SignalBus.WorldSoundEmittedEventHandler listen = (cue, source, _) => heard += cue == scroll.EffectCue && source == player ? 1 : 0;
		AssertObject(scroll.EffectCue).IsNotNull();
		SignalBus.Instance.WorldSoundEmitted += listen;
		AssertBool(player.InventoryController.TryUse(slot).Success).IsTrue();
		AssertInt(player.WorldEffects.ActiveInstanceCount).IsEqual(2);
		AssertBool(player.WorldEffects.InstancesRoot.GetChildren().OfType<RuneRingEffect>().Any()).IsTrue();
		player.WorldEffects.Clear(); scroll.Set("PerformDuration", 1f);
		AssertBool(player.InventoryController.TryUse(slot).Success).IsTrue();
		player.InventoryController.CancelItemUse(ActionInterruptReason.Damage);
		await TestFactories.AwaitPhysicsSeconds(runner, 1.1f); // Past the 1 s read, when an uncancelled use would commit.
		AssertInt(player.WorldEffects.ActiveInstanceCount).IsEqual(0);
		SignalBus.Instance.WorldSoundEmitted -= listen;
		AssertInt(heard).IsEqual(1);
		// The completed read spent one scroll; the cancelled one spent nothing.
		AssertBool(player.Inventory.Items.Contains(slot)).IsTrue();
		AssertInt(slot.Quantity).IsEqual(1);
	}
	[TestCase]
	public async Task DepartureStaysAtItsOriginAndArrivalFollowsTheActorUntilCleanup()
	{
		using var runner = TestFactories.LoadScene("res://scenes/debug/effects/actor_item_effect_preview.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 2); var preview = (ActorItemEffectPreview)runner.Scene(); preview.ClearEffects();
		var player = preview.Stage.GetChildren().OfType<Player>().Single(); var host = player.WorldEffects;
		var departure = TestFactories.Load<WorldEffectDefinition>("res://scenes/effects/world/teleport_departure/teleport_departure.tres");
		var arrival = TestFactories.Load<WorldEffectDefinition>("res://scenes/effects/world/teleport_arrival/teleport_arrival.tres");
		Vector3 origin = player.GlobalPosition;
		host.PlayBurstAt(departure, 42, origin); player.GlobalPosition += Vector3.Right * 5; host.PlayBurst(arrival, 42);
		var effects = host.InstancesRoot.GetChildren().OfType<WorldEffectInstance>().Where(e => !e.IsQueuedForDeletion()).ToArray();
		AssertBool(effects.Single(e => e.Definition == departure).GlobalPosition.IsEqualApprox(origin)).IsTrue();
		AssertBool(effects.Single(e => e.Definition == arrival).GlobalPosition.IsEqualApprox(player.GlobalPosition)).IsTrue();
		// The wakes outlast both phases, then clean up as well.
		await TestFactories.AwaitPhysicsSeconds(runner, 2f); AssertInt(host.ActiveInstanceCount).IsEqual(0);
	}
	[TestCase]
	public async Task CombatHarnessResolvesScrollAppearanceWithoutALevelAncestor()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		var scroll = (Scroll)ItemFactory.CopyDefinition(TestFactories.Load<Scroll>("res://scenes/items/scrolls/scroll_protection.tres"));
		harness.Player.Inventory.NotifyConsumed(scroll);
		var ring = harness.Player.WorldEffects.InstancesRoot.GetChildren().OfType<RuneRingEffect>().Single(e => e.IsInsideTree() && !e.IsQueuedForDeletion());
		await TestFactories.AwaitPhysicsSeconds(runner, .2f);
		AssertFloat(ring.AccentLight.LightEnergy).IsGreater(0f);
	}
}