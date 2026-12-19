namespace RogueGauntlet.Tests;

using System.Linq;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The touch interact button shows what it will do: every action the hero can take with what it faces has a glyph, and
/// each kind its own: open or close a door, unlock it with a key, pick its lock, open a chest, drink from a fountain and
/// trade with a shopkeeper.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class InteractGlyphTest
{
	[TestCase]
	public void EachKindOfInteractionShowsItsOwnGlyph()
	{
		var glyphs = TestFactories.Load<InteractionGlyphProfile>("res://scenes/ui/interaction_glyphs.tres");
		var gold = TestFactories.Load<KeyItem>("res://scenes/items/keys/key/key_gold_treasury.tres");
		var pick = TestFactories.Load<LockpickItem>("res://scenes/items/tools/tool/tool_lockpick_set.tres");
		var inventory = new Inventory();
		var context = new ActorInteractionContext(null, new ActorCapabilities { CanOpenDoors = true, CanPickMechanicalLocks = true }, inventory);
		T Spawn<T>(string path) where T : Node => TestFactories.AddToSceneTree(TestFactories.Load<PackedScene>(path).Instantiate<T>());
		var offers = new System.Collections.Generic.List<string>();
		Texture2D Glyph(InteractiveComponent target)
		{
			var offer = target.GetOffer(context);
			offers.Add(offer.OperationId);
			return glyphs.For(offer);
		}

		var door = Spawn<Door>("res://scenes/props/door.tscn");
		var doorTarget = door.GetNode<InteractiveComponent>("InteractiveComponent");
		Texture2D open = Glyph(doorTarget);
		door.IsOpen = true;
		Texture2D close = Glyph(doorTarget);
		door.IsOpen = false;
		door.Lock.Initialize(new DoorLockDefinition { RequiredKey = gold, Methods = [new KeyUnlockMethod(), new LockpickUnlockMethod()] });
		inventory.AddItem(pick, 1);
		Texture2D picked = Glyph(doorTarget);
		inventory.AddItem(gold, 1);
		Texture2D unlocked = Glyph(doorTarget);

		Texture2D chest = Glyph(Spawn<Chest>("res://scenes/props/chest.tscn").Interactive);
		Texture2D drink = Glyph(Spawn<Fountain>("res://scenes/props/fountains/fountain_spring_health.tscn").Interactive);
		Texture2D trade = Glyph(Spawn<Node>("res://scenes/shops/quartermaster.tscn").GetNode<InteractiveComponent>("Interaction"));

		Texture2D[] kinds = [open, unlocked, picked, chest, drink, trade];
		AssertBool(kinds.All(glyph => glyph != null)).OverrideFailureMessage($"offers: {string.Join(", ", offers)}").IsTrue();
		AssertObject(close).IsSame(open);
		AssertInt(kinds.Distinct().Count()).IsEqual(kinds.Length);
	}
}