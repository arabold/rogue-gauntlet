using Godot;

/// <summary>Maps each <see cref="DamageElement"/> to a Diablo-style cast flare color triad.</summary>
public static class SpellCastPalette
{
	public static (Color Primary, Color Secondary, Color Light) For(DamageElement element) => element switch
	{
		DamageElement.Fire => (new(1.0f, 0.88f, 0.38f, 1.0f), new(1.0f, 0.38f, 0.06f, 1.0f), new(1.0f, 0.58f, 0.18f, 1.0f)),
		DamageElement.Water => (new(0.88f, 0.98f, 1.0f, 1.0f), new(0.22f, 0.68f, 1.0f, 1.0f), new(0.42f, 0.82f, 1.0f, 1.0f)),
		DamageElement.Air => (new(0.82f, 0.97f, 1.0f, 1.0f), new(0.25f, 0.72f, 1.0f, 1.0f), new(0.45f, 0.84f, 1.0f, 1.0f)),
		DamageElement.Earth => (new(1.0f, 0.9f, 0.58f, 1.0f), new(0.76f, 0.52f, 0.16f, 1.0f), new(0.95f, 0.72f, 0.32f, 1.0f)),
		_ => (new(0.95f, 0.88f, 1.0f, 1.0f), new(0.62f, 0.35f, 0.95f, 1.0f), new(0.76f, 0.55f, 1.0f, 1.0f)),
	};
}