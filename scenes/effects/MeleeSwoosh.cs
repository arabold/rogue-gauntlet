using Godot;
using System;
using System.Collections.Generic;

/// <summary>Cosmetic attack ribbon; driven by contact progress and never participates in collision.</summary>
public partial class MeleeSwoosh : MeshInstance3D, IPooledNode
{
	[Export] public bool Vertical { get; set; }
	[Export] public float StartDegrees { get; set; } = -70;
	[Export] public float EndDegrees { get; set; } = 70;
	[Export] public float InnerRadiusScale { get; set; } = 0.65f;
	[Export] public float RadiusScale { get; set; } = 1;
	[Export] public float FadeDuration { get; set; } = 0.16f;
	/// <summary>
	/// A shockwave instead of a swing: a ring that spreads over the contact's footprint, from where the contact opened to
	/// the reach, and fades over <see cref="FadeDuration"/>, whatever the weapon. A slam's radial contact rings all around,
	/// a shove's arc throws a half ring ahead, so either reads as force going out. Swings take the theme's swoosh color and
	/// rings its slam color (<see cref="GamePalette"/>).
	/// </summary>
	[Export] public bool Ring { get; set; }
	/// <summary>The share of a partial ring's sweep over which each of its ends fades out, so the wave has no hard edges.</summary>
	private const float RingEndFade = .2f;
	private StandardMaterial3D _material;
	private Color _tint;
	private ImmediateMesh _mesh;
	private float _radius;
	/// <summary>The ring's sweep in radians, centred ahead: the full circle, or the contact's arc.</summary>
	private float _ringArc = Mathf.Tau;
	private bool _fading;
	private float _fade;
	private Marker3D _bladeBase, _bladeTip;
	private BoneAttachment3D _attachment;
	private readonly List<(Vector3 Base, Vector3 Tip)> _samples = new();
	/// <summary>Blade samples arrived since the ribbon was last drawn; it is redrawn once per frame, not per sample.</summary>
	private bool _bladeChanged;
	private const int MaxSamples = 96;
	/// <summary>How far the blade tip moves between two drawn ribbon points; the curve between samples is cut into such steps.</summary>
	private const float CurveStep = .05f;
	private const int MaxCurveSteps = 8;
	public bool FollowsWeapon { get; private set; }
	public int TrailSampleCount => _samples.Count;
	public Vector3 LastBladeBase => _samples.Count > 0 ? _samples[^1].Base : Vector3.Zero;
	public Vector3 LastBladeTip => _samples.Count > 0 ? _samples[^1].Tip : Vector3.Zero;

	public override void _Ready() => EnsureVisuals();

	private void EnsureVisuals()
	{
		if (_mesh != null) return;
		TopLevel = true;
		CastShadow = ShadowCastingSetting.Off;
		_mesh = new ImmediateMesh(); Mesh = _mesh;
		_material = new StandardMaterial3D {
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			CullMode = BaseMaterial3D.CullModeEnum.Disabled, VertexColorUseAsAlbedo = true
		};
		MaterialOverride = _material;
	}

	/// <summary>
	/// Starts the ribbon for a contact of <paramref name="reach"/> at <paramref name="frame"/>; a ring spreads over
	/// <paramref name="arcDegrees"/> centred ahead (360 for all around).
	/// </summary>
	public void Initialize(Transform3D frame, float reach, Node3D weapon = null, float arcDegrees = 360)
	{
		EnsureVisuals();
		_tint = Ring ? GamePalette.SwooshSlam : GamePalette.Swoosh;
		_bladeBase = weapon?.FindChild("TrailBase", true, false) as Marker3D;
		_bladeTip = weapon?.FindChild("TrailTip", true, false) as Marker3D;
		_attachment = weapon?.GetAncestorOrNull<BoneAttachment3D>();
		FollowsWeapon = !Ring && _bladeBase != null && _bladeTip != null;
		_samples.Clear();
		_bladeChanged = false;
		GlobalTransform = FollowsWeapon ? Transform3D.Identity : frame;
		_radius = reach * RadiusScale;
		_ringArc = Mathf.DegToRad(Mathf.Clamp(arcDegrees, 1, 360));
		// A ring runs on its own clock from the first contact; contact sampling and closing leave it alone.
		_fading = Ring; _fade = 0;
		_material.AlbedoColor = Colors.White;
		_mesh.ClearSurfaces();
		if (Ring) DrawRing(0);
	}

	/// <summary>Capture animated blade endpoints, or build a generic arc when no blade markers exist.</summary>
	public void Sample(Transform3D frame, float progress)
	{
		if (_fading) return;
		if (FollowsWeapon)
		{
			SampleBlade();
			return;
		}
		GlobalTransform = frame;
		progress = Mathf.Clamp(progress, 0.01f, 1);
		DrawBand(Math.Max(2, (int)(24 * progress)), Mathf.DegToRad(StartDegrees), Mathf.DegToRad(Mathf.Lerp(StartDegrees, EndDegrees, progress)),
			_radius * InnerRadiusScale, _radius, _tint.A, _tint.A * 0.15f, startShare: 0.15f, Vertical);
	}

	/// <summary>Seek updates bone poses immediately; refresh this mount before reading marker positions.</summary>
	public void RefreshWeaponPose()
	{
		if (GodotObject.IsInstanceValid(_attachment)) _attachment.OnSkeletonUpdate();
	}

	private void SampleBlade()
	{
		if (!GodotObject.IsInstanceValid(_bladeBase) || !GodotObject.IsInstanceValid(_bladeTip))
		{
			Finish();
			return;
		}
		RefreshWeaponPose();
		var pair = (_bladeBase.GlobalPosition, _bladeTip.GlobalPosition);
		if (_samples.Count > 0 && _samples[^1].Base.IsEqualApprox(pair.Item1)
			&& _samples[^1].Tip.IsEqualApprox(pair.Item2)) return;
		_samples.Add(pair);
		if (_samples.Count > MaxSamples) _samples.RemoveAt(0);
		_bladeChanged = true;
	}

	/// <summary>
	/// Draws the ribbon between blade base and tip along centripetal Catmull-Rom curves through the samples. The attack
	/// clips interpolate their keys linearly, so straight lines between samples would show a corner at every key.
	/// </summary>
	private void DrawBlade()
	{
		_bladeChanged = false;
		_mesh.ClearSurfaces();
		int count = _samples.Count;
		if (count < 2) return;
		_mesh.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
		void Vertex(Vector3 position, float age, bool tip)
		{
			_mesh.SurfaceSetColor(new Color(_tint.R, _tint.G, _tint.B, _tint.A * (.1f + .9f * age) * (tip ? .15f : 1)));
			_mesh.SurfaceAddVertex(position);
		}
		for (int i = 0; i < count - 1; i++)
		{
			int steps = Mathf.Clamp(Mathf.CeilToInt(_samples[i].Tip.DistanceTo(_samples[i + 1].Tip) / CurveStep), 1, MaxCurveSteps);
			// Each segment starts where the previous one ended.
			for (int step = i == 0 ? 0 : 1; step <= steps; step++)
			{
				float t = (float)step / steps, age = (i + t) / (count - 1);
				Vertex(CatmullRom(Point(i - 1, false), Point(i, false), Point(i + 1, false), Point(i + 2, false), t), age, false);
				Vertex(CatmullRom(Point(i - 1, true), Point(i, true), Point(i + 1, true), Point(i + 2, true), t), age, true);
			}
		}
		_mesh.SurfaceEnd();
	}

	/// <summary>A blade sample's base or tip; past either end, the first or last segment continued straight on.</summary>
	private Vector3 Point(int index, bool tip)
	{
		Vector3 At(int i) => tip ? _samples[i].Tip : _samples[i].Base;
		if (index < 0) return 2 * At(0) - At(1);
		if (index >= _samples.Count) return 2 * At(_samples.Count - 1) - At(_samples.Count - 2);
		return At(index);
	}

	/// <summary>
	/// The point at <paramref name="t"/> between <paramref name="p1"/> and <paramref name="p2"/> on a centripetal Catmull-Rom
	/// curve, which, unlike the uniform one, neither overshoots nor loops where sample spacing changes with blade speed.
	/// </summary>
	private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
	{
		static float Knot(Vector3 a, Vector3 b) => Mathf.Max(Mathf.Sqrt(a.DistanceTo(b)), 1e-4f);
		static Vector3 Blend(Vector3 a, Vector3 b, float from, float to, float at) => a.Lerp(b, (at - from) / (to - from));
		float t1 = Knot(p0, p1), t2 = t1 + Knot(p1, p2), t3 = t2 + Knot(p2, p3), at = Mathf.Lerp(t1, t2, t);
		Vector3 a1 = Blend(p0, p1, 0, t1, at), a2 = Blend(p1, p2, t1, t2, at), a3 = Blend(p2, p3, t2, t3, at);
		return Blend(Blend(a1, a2, 0, t2, at), Blend(a2, a3, t1, t3, at), t1, t2, at);
	}

	/// <summary>The spreading ring at <paramref name="t"/> of its life: fast at first, its bright front thinning as it fades.</summary>
	private void DrawRing(float t)
	{
		float spread = 1 - (1 - t) * (1 - t);
		float outer = _radius * Mathf.Lerp(InnerRadiusScale, 1, spread), inner = outer * Mathf.Lerp(.55f, .85f, spread);
		float alpha = _tint.A * (1 - t * t);
		bool full = _ringArc >= Mathf.Tau;
		DrawBand(Mathf.Max(8, Mathf.CeilToInt(48 * _ringArc / Mathf.Tau)), full ? 0 : -_ringArc / 2, full ? Mathf.Tau : _ringArc / 2,
			inner, outer, innerAlpha: 0, outerAlpha: alpha, endFade: full ? 0 : RingEndFade);
	}

	/// <summary>
	/// Redraws the mesh as a flat band between two radii, swept from <paramref name="from"/> to <paramref name="to"/> radians
	/// in <paramref name="segments"/> steps. Each edge has its own opacity, which rises from <paramref name="startShare"/> of it
	/// at the sweep's start to all of it at its end, and fades out over <paramref name="endFade"/> of the sweep at either end.
	/// A vertical band stands in the wielder's facing plane, as a vertical swing does.
	/// </summary>
	private void DrawBand(int segments, float from, float to, float inner, float outer, float innerAlpha, float outerAlpha,
		float startShare = 1, bool vertical = false, float endFade = 0)
	{
		_mesh.ClearSurfaces();
		_mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
		void Vertex(int step, bool isOuter)
		{
			float share = (float)step / segments, angle = Mathf.Lerp(from, to, share), radius = isOuter ? outer : inner;
			float ends = endFade > 0 ? Mathf.Min(1, Mathf.Min(share, 1 - share) / endFade) : 1;
			_mesh.SurfaceSetColor(new Color(_tint.R, _tint.G, _tint.B, (isOuter ? outerAlpha : innerAlpha) * Mathf.Lerp(startShare, 1, share) * ends));
			float side = Mathf.Sin(angle) * radius, ahead = -Mathf.Cos(angle) * radius;
			_mesh.SurfaceAddVertex(vertical ? new Vector3(0, side, ahead) : new Vector3(side, 0, ahead));
		}
		for (int i = 0; i < segments; i++)
		{
			Vertex(i, false); Vertex(i, true); Vertex(i + 1, true);
			Vertex(i, false); Vertex(i + 1, true); Vertex(i + 1, false);
		}
		_mesh.SurfaceEnd();
	}

	public void Finish()
	{
		if (Ring) return;
		_fading = true; _fade = 0;
		_bladeBase = _bladeTip = null;
		_attachment = null;
	}
	public override void _Process(double delta)
	{
		if (_bladeChanged) DrawBlade();
		if (!_fading) return;
		_fade += (float)delta;
		float t = Mathf.Min(1, _fade / Mathf.Max(.01f, FadeDuration));
		if (Ring) DrawRing(t);
		else _material.AlbedoColor = new Color(1, 1, 1, 1 - t);
		if (_fade >= FadeDuration) ScenePool.Despawn(this);
	}
	public void OnSpawnedFromPool() { _fading = false; _fade = 0; }
	public void OnDespawnedToPool()
	{
		_fading = false; FollowsWeapon = false;
		_bladeBase = _bladeTip = null; _attachment = null;
		_samples.Clear(); _bladeChanged = false; _mesh.ClearSurfaces();
	}
}