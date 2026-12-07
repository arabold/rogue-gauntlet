using Godot;

/// <summary>
/// A cast flare's colors, from its spell's color in <see cref="GamePalette"/>: a near-white core, the spell's color as
/// the halo, and a paler light.
/// </summary>
public static class SpellCastPalette
{
	public static (Color Primary, Color Secondary, Color Light) For(DamageElement element)
	{
		Color halo = GamePalette.Spell(element);
		return (halo.Lerp(Colors.White, 0.75f), halo, halo.Lerp(Colors.White, 0.35f));
	}
}