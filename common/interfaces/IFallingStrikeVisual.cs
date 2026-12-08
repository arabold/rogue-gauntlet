using Godot;

/// <summary>
/// One fall of a <see cref="FallingStrikeDelivery"/> wave: its spell <paramref name="Level"/>, the wave's
/// <paramref name="Delay"/>, its <paramref name="Index"/> in the wave, whether it is <paramref name="Cosmetic"/> debris,
/// the seed of its procedural shape and the area it shows in.
/// </summary>
public readonly record struct FallingStrike(int Level, float Delay, int Index, bool Cosmetic, ulong ShapeSeed, AreaVisibility Visibility);

/// <summary>An authored visual that drops one falling strike, such as a boulder or a meteor, onto a floor point.</summary>
public interface IFallingStrikeVisual
{
	/// <summary>Whether the scene holds what a fall needs.</summary>
	bool CanFall { get; }

	/// <summary>
	/// Configures the fall, adds it under <paramref name="parent"/> standing on <paramref name="floor"/> and returns the
	/// seconds until it lands. Debris falls smaller and harms no one.
	/// </summary>
	double Drop(Node parent, Vector3 floor, in FallingStrike strike);
}
