using Godot;

/// <summary>Remaining action time drains clockwise behind the artwork, leaving the icon and binding readable.</summary>
public partial class RadialCooldown : Control
{
	private float _remaining;

	public void UpdateTime(float remaining, float total)
	{
		float fraction = total > 0 ? Mathf.Clamp(remaining / total, 0, 1) : 0;
		if (_remaining == fraction) return;
		_remaining = fraction;
		QueueRedraw();
	}

	public override void _Draw()
	{
		if (_remaining <= 0) return;
		Vector2 center = Size * 0.5f;
		float radius = Mathf.Min(center.X, center.Y);
		Color fill = new(GamePalette.UiGold, 0.46f);
		if (_remaining >= 1)
		{
			DrawCircle(center, radius, fill);
			return;
		}

		int steps = Mathf.CeilToInt(64 * _remaining);
		System.Span<Vector2> sector = stackalloc Vector2[steps + 2];
		sector[0] = center;
		for (int i = 0; i <= steps; i++)
			sector[i + 1] = center + Vector2.Up.Rotated(Mathf.Tau * _remaining * i / steps) * radius;
		DrawColoredPolygon(sector, fill, [], null);
	}
}