using Godot;

/// <summary>Draws a beveled gold rim beneath the slot contents, so equipped models can overhang it.</summary>
[Tool]
public partial class RoundSlot : PanelContainer
{
	protected static readonly Color DimmedColor = new(0.4f, 0.4f, 0.4f, 0.6f);
	/// <summary>A slot showing what its hand does not hold itself: the empty hand, or the other hand's two-handed weapon.</summary>
	protected static readonly Color FadedColor = new(1f, 1f, 1f, 0.35f);

	/// <summary>Greys the slot and its contents out while its action is unavailable.</summary>
	public bool Dimmed { get; set { field = value; Modulate = value ? DimmedColor : Colors.White; } }

	/// <summary>Brightens the rim with a soft glow while the slot's press waits for the hero to be free.</summary>
	public bool Lit
	{
		get;
		set
		{
			if (field == value) return;
			field = value;
			QueueRedraw();
		}
	}

	/// <summary>Check spell availability, at what a cast costs <paramref name="player"/>, without triggering a mana-shortfall warning.</summary>
	protected static bool CanAfford(IPlayerAction action, Player player)
	{
		if (action is not SpellCastAction spell) return true;
		float cost = spell.ManaCostFor(player?.Stats);
		return player?.ManaComponent?.CanSpend(cost) ?? cost == 0;
	}

	private const int CircleSegments = 40;
	private static readonly Vector2[] UnitCircle = CreateUnitCircle();
	private static readonly Vector2[] RimPointsBuffer = new Vector2[CircleSegments + 1];
	private static readonly Color[] RimColorsBuffer = new Color[CircleSegments + 1];

	private static Vector2[] CreateUnitCircle()
	{
		Vector2[] points = new Vector2[CircleSegments + 1];
		for (int i = 0; i < CircleSegments; i++)
			points[i] = Vector2.Up.Rotated(Mathf.Tau * i / CircleSegments);
		points[CircleSegments] = points[0];
		return points;
	}

	public override void _Draw()
	{
		DrawCircleRim(this);
		if (!Lit) return;
		Vector2 center = Size / 2;
		float radius = Mathf.Min(center.X, center.Y) - 1.5f;
		Color gold = GamePalette.UiGold;
		DrawCircle(center, radius, new Color(gold, .3f));
		DrawArc(center, radius + 3, 0, Mathf.Tau, CircleSegments, new Color(gold, .5f), 9, true);
		DrawArc(center, radius, 0, Mathf.Tau, CircleSegments, gold.Lerp(GamePalette.GoldGlint, .5f), 4, true);
	}

	/// <summary>Draws the gold rim of a round control along the edge of <paramref name="owner"/>.</summary>
	internal static void DrawCircleRim(Control owner)
	{
		Vector2 center = owner.Size / 2;
		float radius = Mathf.Min(center.X, center.Y) - 1.5f;
		if (radius <= 0) return;
		for (int i = 0; i <= CircleSegments; i++)
			RimPointsBuffer[i] = center + UnitCircle[i] * radius;
		DrawRim(owner, RimPointsBuffer, owner.Size.X < 60 ? 2 : 3);
	}

	/// <summary>Shared light direction and reflected bands for circular controls and the level shield.</summary>
	internal static void DrawRim(Control owner, Vector2[] outline, float width)
	{
		Color[] colors = outline.Length == RimColorsBuffer.Length ? RimColorsBuffer : new Color[outline.Length];
		Color shadow = GamePalette.GoldShadow, gold = GamePalette.UiGold, glint = GamePalette.GoldGlint;
		for (int i = 0; i < outline.Length; i++)
		{
			Vector2 uv = outline[i] / owner.Size;
			float t = uv.Y * .85f + uv.X * .15f;
			colors[i] = t switch
			{
				< .14f => gold.Lerp(glint, t / .14f),
				< .32f => glint.Lerp(gold, (t - .14f) / .18f),
				< .66f => gold.Lerp(shadow, (t - .32f) / .34f),
				< .84f => shadow.Lerp(gold, (t - .66f) / .18f),
				_ => gold.Lerp(shadow, (t - .84f) / .16f)
			};
		}
		owner.DrawPolyline(outline, GamePalette.GoldEdge, width + 2, true);
		owner.DrawPolylineColors(outline, colors, width, true);
	}
}