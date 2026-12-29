using Godot;

/// <summary>
/// Deterministic 2D atmospheric overlay drawn over <see cref="StorybookSlideStage"/> plates (embers, smoke plumes,
/// crypt water glints, lantern halos, storm ash, sunbeams, hearth smoke, and ascending wisps). Uses only exported
/// palette colors and simulated elapsed time.
/// </summary>
[GlobalClass]
public partial class StorybookAtmosphereLayer : Control
{
	private static readonly Vector2[] LanternSpots =
	[
		new(0.19f, 0.51f),
		new(0.24f, 0.52f),
		new(0.29f, 0.53f),
		new(0.37f, 0.55f),
		new(0.64f, 0.67f),
		new(0.75f, 0.66f),
		new(0.80f, 0.59f),
	];

	[Export] public Texture2D SoftGlowTexture { get; set; }
	[Export] public Color EmberColor { get; set; } = Colors.White;
	[Export] public Color MistColor { get; set; } = Colors.White;
	[Export] public Color WaterGlintColor { get; set; } = Colors.White;
	[Export] public Color LanternGlowColor { get; set; } = Colors.White;
	[Export] public Color SunbeamColor { get; set; } = Colors.White;
	[Export] public Color WispCyanColor { get; set; } = Colors.White;
	[Export] public Color WispGoldColor { get; set; } = Colors.White;

	public StorybookSlideMood ActiveMood { get; private set; }

	private float _elapsed;
	private float _opacity;

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		Visible = false;
	}

	/// <summary>Sets the active slide mood for subsequent draws.</summary>
	public void Configure(StorybookSlideMood mood)
	{
		ActiveMood = mood;
		QueueRedraw();
	}

	/// <summary>Updates animation time and overall opacity smoothly from simulated elapsed seconds.</summary>
	public void SetState(float elapsed, float opacity)
	{
		_elapsed = elapsed;
		_opacity = Mathf.Clamp(opacity, 0f, 1f);
		Visible = _opacity > 0.001f;
		if (Visible)
		{
			QueueRedraw();
		}
	}

	/// <summary>Hides the atmosphere layer immediately.</summary>
	public void Clear()
	{
		_opacity = 0f;
		Visible = false;
	}

	public override void _Draw()
	{
		if (_opacity <= 0.001f)
		{
			return;
		}

		Vector2 size = Size;
		if (size.X <= 1f || size.Y <= 1f)
		{
			return;
		}

		switch (ActiveMood)
		{
			case StorybookSlideMood.AbyssalFall:
				DrawAbyssalFall(size);
				break;
			case StorybookSlideMood.BuriedAges:
				DrawBuriedAges(size);
				break;
			case StorybookSlideMood.SurfaceAwakening:
				DrawSurfaceAwakening(size);
				break;
			case StorybookSlideMood.DawnReturn:
				DrawDawnReturn(size);
				break;
			case StorybookSlideMood.PeacefulDaylight:
				DrawPeacefulDaylight(size);
				break;
			case StorybookSlideMood.DyingDusk:
			case StorybookSlideMood.EndlessDark:
				DrawDyingDusk(size);
				break;
			case StorybookSlideMood.ReturningLight:
				DrawReturningLight(size);
				break;
		}
	}

	private void DrawAbyssalFall(Vector2 size)
	{
		// 10 soft chasm smoke/mist plumes rising from the central rift.
		for (int i = 0; i < 10; i++)
		{
			float cycle = Wrap01(Hash01(i, 11) + _elapsed * (0.042f + 0.015f * Hash01(i, 12)));
			float envelope = Mathf.Sin(cycle * Mathf.Pi);
			float xNorm = Mathf.Lerp(0.22f, 0.78f, Hash01(i, 13)) + Mathf.Sin(_elapsed * 0.5f + i) * 0.025f;
			float yNorm = Mathf.Lerp(0.76f, 0.24f, cycle);
			float radius = Mathf.Lerp(55f, 125f, cycle) * (size.Y / 1080f);
			DrawGlow(new Vector2(xNorm * size.X, yNorm * size.Y), radius, MistColor, 0.14f * envelope);
		}

		// 36 glowing embers rising from the lower fissures with wind sway and twinkle.
		for (int i = 0; i < 36; i++)
		{
			float speed = 0.055f + 0.05f * Hash01(i, 21);
			float cycle = Wrap01(Hash01(i, 22) + _elapsed * speed);
			float envelope = Mathf.Sin(cycle * Mathf.Pi);
			float xStart = Mathf.Lerp(0.14f, 0.86f, Hash01(i, 23));
			float sway = Mathf.Sin(_elapsed * (1.4f + Hash01(i, 24)) + i * 1.3f) * 0.02f;
			float xNorm = xStart + sway;
			float yNorm = Mathf.Lerp(0.84f, 0.12f, cycle);
			float twinkle = 0.65f + 0.35f * Mathf.Sin(_elapsed * 5.5f + i * 2.1f);
			float radius = Mathf.Lerp(9f, 22f, Hash01(i, 25)) * (size.Y / 1080f);
			Vector2 pos = new(xNorm * size.X, yNorm * size.Y);

			DrawGlow(pos, radius * 1.9f, EmberColor, 0.28f * envelope * twinkle);
			DrawGlow(pos, radius * 0.55f, SunbeamColor, 0.62f * envelope * twinkle);
		}

		// 14 ash flecks drifting downward into the central chasm.
		for (int i = 0; i < 14; i++)
		{
			float cycle = Wrap01(Hash01(i, 31) + _elapsed * (0.06f + 0.03f * Hash01(i, 32)));
			float envelope = Mathf.Sin(cycle * Mathf.Pi);
			float xNorm = Mathf.Lerp(0.36f, 0.64f, Hash01(i, 33)) + Mathf.Cos(_elapsed + i) * 0.015f;
			float yNorm = Mathf.Lerp(0.30f, 0.82f, cycle);
			float r = Mathf.Lerp(2.2f, 4.5f, Hash01(i, 34)) * (size.Y / 1080f);
			DrawTintedCircle(new Vector2(xNorm * size.X, yNorm * size.Y), r, MistColor, 0.32f * envelope);
		}
	}

	private void DrawBuriedAges(Vector2 size)
	{
		// 3 diagonal warm sunbeams gently breathing over the sunlit town.
		for (int i = 0; i < 3; i++)
		{
			float breath = 0.65f + 0.35f * Mathf.Sin(_elapsed * (0.6f + i * 0.15f) + i * 1.7f);
			float topX = Mathf.Lerp(0.42f, 0.66f, i / 2f) * size.X;
			float spread = size.X * (0.14f + 0.03f * i);
			float botY = size.Y * 0.39f;
			float slant = -size.X * 0.08f;
			Vector2[] quad =
			[
				new(topX - spread * 0.35f, 0f),
				new(topX + spread * 0.35f, 0f),
				new(topX + slant + spread * 0.8f, botY),
				new(topX + slant - spread * 0.8f, botY),
			];
			DrawTintedPolygon(quad, SunbeamColor, 0.055f * breath);
		}

		// 18 slow floating golden dust motes above ground.
		for (int i = 0; i < 18; i++)
		{
			float cycle = Wrap01(Hash01(i, 41) + _elapsed * (0.028f + 0.018f * Hash01(i, 42)));
			float envelope = Mathf.Sin(cycle * Mathf.Pi);
			float xNorm = Mathf.Lerp(0.08f, 0.92f, Hash01(i, 43)) + Mathf.Sin(_elapsed * 0.7f + i) * 0.015f;
			float yNorm = Mathf.Lerp(0.35f, 0.06f, cycle);
			float radius = Mathf.Lerp(6f, 13f, Hash01(i, 44)) * (size.Y / 1080f);
			DrawGlow(new Vector2(xNorm * size.X, yNorm * size.Y), radius, SunbeamColor, 0.30f * envelope);
		}

		// 16 horizontal shimmering water glints inside the flooded crypt pool.
		for (int i = 0; i < 16; i++)
		{
			float phase = _elapsed * (0.9f + 0.8f * Hash01(i, 51)) + i * 1.9f;
			float pulse = Mathf.Max(0f, Mathf.Sin(phase));
			float xNorm = WrapRange(Mathf.Lerp(0.27f, 0.73f, Hash01(i, 52)) + _elapsed * 0.012f * (i % 2 == 0 ? 1f : -1f), 0.27f, 0.73f);
			float yNorm = Mathf.Lerp(0.62f, 0.77f, Hash01(i, 53));
			float halfW = Mathf.Lerp(18f, 44f, Hash01(i, 54)) * (size.X / 1920f);
			float thick = 2.5f * (size.Y / 1080f);
			Vector2 center = new(xNorm * size.X, yNorm * size.Y);
			DrawTintedLine(center - new Vector2(halfW, 0f), center + new Vector2(halfW, 0f), WaterGlintColor, 0.26f * pulse, thick);
		}

		// 8 slow dark-sepia mist drifts creeping across the abyss bottom.
		for (int i = 0; i < 8; i++)
		{
			float cycle = Wrap01(Hash01(i, 61) + _elapsed * (0.025f + 0.01f * Hash01(i, 62)));
			float envelope = Mathf.Sin(cycle * Mathf.Pi);
			float xNorm = Mathf.Lerp(0.10f, 0.90f, cycle);
			float yNorm = Mathf.Lerp(0.78f, 0.94f, Hash01(i, 63));
			float radius = Mathf.Lerp(70f, 130f, Hash01(i, 64)) * (size.Y / 1080f);
			DrawGlow(new Vector2(xNorm * size.X, yNorm * size.Y), radius, MistColor, 0.09f * envelope);
		}
	}

	private void DrawSurfaceAwakening(Vector2 size)
	{
		// 7 flickering warm amber halos over the lantern procession and road fissures.
		for (int i = 0; i < LanternSpots.Length; i++)
		{
			float flicker = 0.72f + 0.28f * Mathf.Sin(_elapsed * (5.4f + i * 0.7f)) * Mathf.Cos(_elapsed * 3.1f + i);
			float radius = (i < 4 ? 54f : 44f) * (size.Y / 1080f) * (0.94f + 0.08f * flicker);
			DrawGlow(new Vector2(LanternSpots[i].X * size.X, LanternSpots[i].Y * size.Y), radius, LanternGlowColor, 0.22f * flicker);
		}

		// 12 curling mist wisps rising from the cracked road and drifting leftward.
		for (int i = 0; i < 12; i++)
		{
			float cycle = Wrap01(Hash01(i, 71) + _elapsed * (0.048f + 0.02f * Hash01(i, 72)));
			float envelope = Mathf.Sin(cycle * Mathf.Pi);
			float xNorm = Mathf.Lerp(0.54f, 0.88f, Hash01(i, 73)) - cycle * 0.07f;
			float yNorm = Mathf.Lerp(0.70f, 0.42f, cycle);
			float radius = Mathf.Lerp(42f, 88f, cycle) * (size.Y / 1080f);
			DrawGlow(new Vector2(xNorm * size.X, yNorm * size.Y), radius, MistColor, 0.14f * envelope);
		}

		// 26 wind-driven storm ash/mist streaks sweeping upper-right to lower-left.
		for (int i = 0; i < 26; i++)
		{
			float cycle = Wrap01(Hash01(i, 81) + _elapsed * (0.14f + 0.06f * Hash01(i, 82)));
			float xStart = Mathf.Lerp(0.05f, 1.05f, Hash01(i, 83));
			float yStart = Mathf.Lerp(-0.05f, 0.65f, Hash01(i, 84));
			Vector2 pos = new((xStart - cycle * 0.28f) * size.X, (yStart + cycle * 0.18f) * size.Y);
			Vector2 tail = pos + new Vector2(28f, -18f) * (size.Y / 1080f);
			float alpha = 0.18f * Mathf.Sin(cycle * Mathf.Pi);
			DrawTintedLine(pos, tail, MistColor, alpha, 1.6f * (size.Y / 1080f));
		}
	}

	private void DrawDawnReturn(Vector2 size)
	{
		// 5 soft diagonal morning sunbeams fanning from upper-left.
		Vector2 origin = new(size.X * 0.24f, -size.Y * 0.05f);
		for (int i = 0; i < 5; i++)
		{
			float breath = 0.72f + 0.28f * Mathf.Sin(_elapsed * (0.55f + i * 0.11f) + i * 1.4f);
			float endX = Mathf.Lerp(0.18f, 0.76f, i / 4f) * size.X;
			float endY = size.Y * 0.62f;
			float halfW = size.X * (0.045f + 0.01f * (i % 2));
			Vector2[] beam =
			[
				origin + new Vector2(-halfW * 0.25f, 0f),
				origin + new Vector2(halfW * 0.25f, 0f),
				new(endX + halfW, endY),
				new(endX - halfW, endY),
			];
			DrawTintedPolygon(beam, SunbeamColor, 0.065f * breath);
		}

		// 22 slowly rising golden dawn motes.
		for (int i = 0; i < 22; i++)
		{
			float cycle = Wrap01(Hash01(i, 91) + _elapsed * (0.032f + 0.02f * Hash01(i, 92)));
			float envelope = Mathf.Sin(cycle * Mathf.Pi);
			float xNorm = Mathf.Lerp(0.06f, 0.94f, Hash01(i, 93)) + Mathf.Sin(_elapsed * 0.6f + i) * 0.012f;
			float yNorm = Mathf.Lerp(0.66f, 0.08f, cycle);
			float radius = Mathf.Lerp(7f, 15f, Hash01(i, 94)) * (size.Y / 1080f);
			DrawGlow(new Vector2(xNorm * size.X, yNorm * size.Y), radius, SunbeamColor, 0.26f * envelope);
		}

		// 8 gentle curling hearth-smoke puffs rising from village chimneys.
		for (int i = 0; i < 8; i++)
		{
			float cycle = Wrap01(Hash01(i, 101) + _elapsed * (0.04f + 0.015f * Hash01(i, 102)));
			float envelope = Mathf.Sin(cycle * Mathf.Pi);
			float xBase = Mathf.Lerp(0.16f, 0.44f, (i % 4) / 3f);
			float xNorm = xBase + Mathf.Sin(_elapsed * 0.9f + i * 2.1f) * 0.016f;
			float yNorm = Mathf.Lerp(0.45f, 0.14f, cycle);
			float radius = Mathf.Lerp(26f, 64f, cycle) * (size.Y / 1080f);
			DrawGlow(new Vector2(xNorm * size.X, yNorm * size.Y), radius, MistColor, 0.15f * envelope);
		}

		// 10 ascending cyan-gold spirit wisps rising above the keep.
		for (int i = 0; i < 10; i++)
		{
			float speed = 0.06f + 0.03f * Hash01(i, 111);
			float cycle = Wrap01(Hash01(i, 112) + _elapsed * speed);
			float envelope = Mathf.Sin(cycle * Mathf.Pi);
			float xBase = Mathf.Lerp(0.56f, 0.86f, Hash01(i, 113));
			Color headColor = i % 2 == 0 ? WispCyanColor : WispGoldColor;

			Vector2 prev = WispPoint(xBase, cycle, 0f, i, size);
			for (int seg = 1; seg <= 6; seg++)
			{
				float tailFrac = seg / 6f;
				Vector2 next = WispPoint(xBase, cycle, tailFrac * 0.10f, i, size);
				float segAlpha = envelope * (1f - tailFrac * 0.82f) * 0.55f;
				DrawTintedLine(prev, next, headColor, segAlpha, (4.2f - tailFrac * 2.8f) * (size.Y / 1080f));
				prev = next;
			}
			DrawGlow(WispPoint(xBase, cycle, 0f, i, size), 18f * (size.Y / 1080f), headColor, 0.45f * envelope);
		}
	}

	private void DrawPeacefulDaylight(Vector2 size)
	{
		// 4 soft diagonal golden sunbeams gently breathing across the upper sky.
		Vector2 origin = new(size.X * 0.30f, -size.Y * 0.06f);
		for (int i = 0; i < 4; i++)
		{
			float breath = 0.70f + 0.30f * Mathf.Sin(_elapsed * (0.50f + i * 0.12f) + i * 1.5f);
			float endX = Mathf.Lerp(0.20f, 0.78f, i / 3f) * size.X;
			float endY = size.Y * 0.58f;
			float halfW = size.X * (0.048f + 0.01f * (i % 2));
			Vector2[] beam =
			[
				origin + new Vector2(-halfW * 0.25f, 0f),
				origin + new Vector2(halfW * 0.25f, 0f),
				new(endX + halfW, endY),
				new(endX - halfW, endY),
			];
			DrawTintedPolygon(beam, SunbeamColor, 0.06f * breath);
		}

		// 20 slow golden sunlit dust/pollen motes drifting gently over the town.
		for (int i = 0; i < 20; i++)
		{
			float cycle = Wrap01(Hash01(i, 121) + _elapsed * (0.028f + 0.018f * Hash01(i, 122)));
			float envelope = Mathf.Sin(cycle * Mathf.Pi);
			float xNorm = Mathf.Lerp(0.08f, 0.92f, Hash01(i, 123)) + Mathf.Sin(_elapsed * 0.55f + i) * 0.014f;
			float yNorm = Mathf.Lerp(0.62f, 0.10f, cycle);
			float radius = Mathf.Lerp(6f, 13f, Hash01(i, 124)) * (size.Y / 1080f);
			DrawGlow(new Vector2(xNorm * size.X, yNorm * size.Y), radius, SunbeamColor, 0.28f * envelope);
		}

		// 6 gentle rising warm chimney smoke puffs.
		for (int i = 0; i < 6; i++)
		{
			float cycle = Wrap01(Hash01(i, 131) + _elapsed * (0.036f + 0.014f * Hash01(i, 132)));
			float envelope = Mathf.Sin(cycle * Mathf.Pi);
			float xBase = Mathf.Lerp(0.18f, 0.72f, (i % 3) / 2f);
			float xNorm = xBase + Mathf.Sin(_elapsed * 0.75f + i * 1.9f) * 0.012f;
			float yNorm = Mathf.Lerp(0.42f, 0.14f, cycle);
			float radius = Mathf.Lerp(24f, 56f, cycle) * (size.Y / 1080f);
			DrawGlow(new Vector2(xNorm * size.X, yNorm * size.Y), radius, MistColor, 0.10f * envelope);
		}
	}

	private void DrawDyingDusk(Vector2 size)
	{
		// 12 slow cold twilight mist wisps drifting across the hills and foreground.
		for (int i = 0; i < 12; i++)
		{
			float cycle = Wrap01(Hash01(i, 141) + _elapsed * (0.032f + 0.015f * Hash01(i, 142)));
			float envelope = Mathf.Sin(cycle * Mathf.Pi);
			float xNorm = Mathf.Lerp(0.08f, 0.92f, Hash01(i, 143)) - cycle * 0.05f;
			float yNorm = Mathf.Lerp(0.80f, 0.38f, Hash01(i, 144));
			float radius = Mathf.Lerp(48f, 104f, cycle) * (size.Y / 1080f);
			DrawGlow(new Vector2(xNorm * size.X, yNorm * size.Y), radius, MistColor, 0.11f * envelope);
		}
	}

	private void DrawReturningLight(Vector2 size)
	{
		// 10 slow quiet ash/mist drifts across the ruins.
		for (int i = 0; i < 10; i++)
		{
			float cycle = Wrap01(Hash01(i, 151) + _elapsed * (0.026f + 0.012f * Hash01(i, 152)));
			float envelope = Mathf.Sin(cycle * Mathf.Pi);
			float xNorm = Mathf.Lerp(0.08f, 0.92f, Hash01(i, 153)) + cycle * 0.04f;
			float yNorm = Mathf.Lerp(0.76f, 0.42f, Hash01(i, 154));
			float radius = Mathf.Lerp(44f, 92f, cycle) * (size.Y / 1080f);
			DrawGlow(new Vector2(xNorm * size.X, yNorm * size.Y), radius, MistColor, 0.10f * envelope);
		}

		// 10 faint pale dust motes drifting upward over the horizon.
		for (int i = 0; i < 10; i++)
		{
			float cycle = Wrap01(Hash01(i, 161) + _elapsed * (0.030f + 0.016f * Hash01(i, 162)));
			float envelope = Mathf.Sin(cycle * Mathf.Pi);
			float xNorm = Mathf.Lerp(0.22f, 0.78f, Hash01(i, 163)) + Mathf.Sin(_elapsed * 0.45f + i) * 0.012f;
			float yNorm = Mathf.Lerp(0.56f, 0.22f, cycle);
			float radius = Mathf.Lerp(6f, 12f, Hash01(i, 164)) * (size.Y / 1080f);
			DrawGlow(new Vector2(xNorm * size.X, yNorm * size.Y), radius, SunbeamColor, 0.16f * envelope);
		}
	}

	private Vector2 WispPoint(float xBase, float cycle, float lag, int index, Vector2 size)
	{
		float t = Mathf.Max(0f, cycle - lag);
		float phase = (_elapsed - lag * 4f) * (1.8f + 0.5f * (index % 3)) + index * 1.4f;
		float xNorm = xBase + Mathf.Sin(phase) * 0.022f;
		float yNorm = Mathf.Lerp(0.43f, 0.02f, t);
		return new Vector2(xNorm * size.X, yNorm * size.Y);
	}

	private void DrawGlow(Vector2 center, float radius, Color baseColor, float alpha)
	{
		float effective = alpha * _opacity;
		if (effective <= 0.002f)
		{
			return;
		}

		Color tint = baseColor;
		tint.A = effective;
		if (SoftGlowTexture != null)
		{
			Vector2 ext = new(radius, radius);
			DrawTextureRect(SoftGlowTexture, new Rect2(center - ext, ext * 2f), false, tint);
		}
		else
		{
			DrawCircle(center, radius, tint);
		}
	}

	private void DrawTintedCircle(Vector2 center, float radius, Color baseColor, float alpha)
	{
		float effective = alpha * _opacity;
		if (effective <= 0.002f) return;
		Color tint = baseColor;
		tint.A = effective;
		DrawCircle(center, radius, tint);
	}

	private void DrawTintedLine(Vector2 from, Vector2 to, Color baseColor, float alpha, float width)
	{
		float effective = alpha * _opacity;
		if (effective <= 0.002f) return;
		Color tint = baseColor;
		tint.A = effective;
		DrawLine(from, to, tint, width, antialiased: true);
	}

	private void DrawTintedPolygon(Vector2[] points, Color baseColor, float alpha)
	{
		float effective = alpha * _opacity;
		if (effective <= 0.002f) return;
		Color tint = baseColor;
		tint.A = effective;
		DrawColoredPolygon(points, tint);
	}

	private static float Wrap01(float value) => value - Mathf.Floor(value);

	private static float WrapRange(float value, float min, float max)
	{
		float span = max - min;
		return min + Wrap01((value - min) / span) * span;
	}

	private static float Hash01(int index, int salt)
	{
		uint n = (uint)(index * 747796405 + salt * 2891336453);
		n = ((n >> 16) ^ n) * 0x45d9f3bu;
		n = ((n >> 16) ^ n) * 0x45d9f3bu;
		n = (n >> 16) ^ n;
		return (n & 0xFFFFu) / 65535f;
	}
}