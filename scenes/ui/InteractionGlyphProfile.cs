using Godot;
using Godot.Collections;

/// <summary>
/// The gold glyphs of the touch interact button, one per thing the hero can do with what it faces, keyed by the offer's
/// operation id (<see cref="InteractionOffer.OperationId"/>): opening a chest, opening or closing a door, unlocking it with
/// a key or picking its lock, drinking from a fountain and trading. The UI kit draws them
/// (<c>asset-studio/ui/ui_kit.py</c>); a new kind of interaction adds its operation here. The prompt above the target
/// names the action in words.
/// </summary>
[Tool, GlobalClass]
public partial class InteractionGlyphProfile : Resource
{
	[Export] public Dictionary<string, Texture2D> Operations { get; set; } = new();

	/// <summary>The glyph of <paramref name="offer"/>'s operation, or null for an operation without one.</summary>
	public Texture2D For(in InteractionOffer offer) =>
		offer.OperationId != null && Operations.TryGetValue(offer.OperationId, out var glyph) ? glyph : null;
}