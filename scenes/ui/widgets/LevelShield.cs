using Godot;

/// <summary>The hero level badge fills from the point upwards as experience accumulates.</summary>
[Tool]
public partial class LevelShield : Godot.Range
{
	/// <summary>Include the menu button where it extends below the shield.</summary>
	public Vector2 HitSize => Size + Vector2.Down * 14;

	public override bool _HasPoint(Vector2 point) => new Rect2(Vector2.Zero, HitSize).HasPoint(point);

	public override void _ValueChanged(double value) => QueueRedraw();

	public override void _Draw()
	{
		var rim = (StyleBoxFlat)GetThemeStylebox("panel", "RoundSlotPanel");
		Vector2[] shield = [
			new(.04f, .09f), new(.5f, .01f), new(.96f, .09f), new(.96f, .5f),
			new(.94f, .63f), new(.88f, .75f), new(.78f, .85f), new(.5f, .99f),
			new(.22f, .85f), new(.12f, .75f), new(.06f, .63f), new(.04f, .5f)
		];
		for (int i = 0; i < shield.Length; i++) shield[i] *= Size;
		DrawColoredPolygon(shield, rim.BgColor);
		if (Ratio > 0)
		{
			// The menu hides the point and the rim covers the sloped shoulders.
			// Keep a visible gap across the whole shield until the threshold is reached.
			float y = Ratio >= 1 ? 0 : Size.Y * Mathf.Lerp(.85f, .16f, (float)Ratio);
			Vector2[] filled = [new(0, y), new(Size.X, y), Size, new(0, Size.Y)];
			foreach (var polygon in Geometry2D.IntersectPolygons(shield, filled))
				DrawColoredPolygon(polygon, GamePalette.GoldShadow.Lerp(GamePalette.UiGold, .55f));
		}
		RoundSlot.DrawRim(this, [.. shield, shield[0]], 4);
	}
}