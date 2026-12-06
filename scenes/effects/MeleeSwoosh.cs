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
	/// A shockwave instead of a swing: a full ring that spreads from where the contact opened to the reach and fades over
	/// <see cref="FadeDuration"/>, whatever the weapon, so a slam reads as hitting all around. Swings take the theme's
	/// swoosh color and rings its slam color (<see cref="GamePalette"/>).
	/// </summary>
	[Export] public bool Ring { get; set; }
	private StandardMaterial3D _material;
	private Color _tint;
	private ImmediateMesh _mesh;
	private float _radius;
	private bool _fading;
	private float _fade;
	private Marker3D _bladeBase, _bladeTip;
	private BoneAttachment3D _attachment;
	private readonly List<(Vector3 Base, Vector3 Tip)> _samples = new();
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

	public void Initialize(Transform3D frame, float reach, Node3D weapon = null)
	{
		EnsureVisuals();
		_tint = Ring ? GamePalette.SwooshSlam : GamePalette.Swoosh;
		_bladeBase = weapon?.FindChild("TrailBase", true, false) as Marker3D;
		_bladeTip = weapon?.FindChild("TrailTip", true, false) as Marker3D;
		_attachment = weapon?.GetAncestorOrNull<BoneAttachment3D>();
		FollowsWeapon = !Ring && _bladeBase != null && _bladeTip != null;
		_samples.Clear();
		GlobalTransform = FollowsWeapon ? Transform3D.Identity : frame;
		_radius = reach * RadiusScale;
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
		if (_samples.Count > 96) _samples.RemoveAt(0);
		_mesh.ClearSurfaces();
		if (_samples.Count < 2) return;
		_mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
		void Vertex(int index, bool tip)
		{
			float age = (float)index / (_samples.Count - 1);
			_mesh.SurfaceSetColor(new Color(_tint.R, _tint.G, _tint.B, _tint.A * (.1f + .9f * age) * (tip ? .15f : 1)));
			_mesh.SurfaceAddVertex(tip ? _samples[index].Tip : _samples[index].Base);
		}
		for (int i = 1; i < _samples.Count; i++)
		{
			Vertex(i - 1, false); Vertex(i - 1, true); Vertex(i, true);
			Vertex(i - 1, false); Vertex(i, true); Vertex(i, false);
		}
		_mesh.SurfaceEnd();
	}

	/// <summary>The spreading ring at <paramref name="t"/> of its life: fast at first, its bright front thinning as it fades.</summary>
	private void DrawRing(float t)
	{
		float spread = 1 - (1 - t) * (1 - t);
		float outer = _radius * Mathf.Lerp(InnerRadiusScale, 1, spread), inner = outer * Mathf.Lerp(.55f, .85f, spread);
		float alpha = _tint.A * (1 - t * t);
		DrawBand(48, 0, Mathf.Tau, inner, outer, innerAlpha: 0, outerAlpha: alpha);
	}

	/// <summary>
	/// Redraws the mesh as a flat band between two radii, swept from <paramref name="from"/> to <paramref name="to"/> radians
	/// in <paramref name="segments"/> steps. Each edge has its own opacity, which rises from <paramref name="startShare"/> of it
	/// at the sweep's start to all of it at its end. A vertical band stands in the wielder's facing plane, as a vertical swing does.
	/// </summary>
	private void DrawBand(int segments, float from, float to, float inner, float outer, float innerAlpha, float outerAlpha,
		float startShare = 1, bool vertical = false)
	{
		_mesh.ClearSurfaces();
		_mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
		void Vertex(int step, bool isOuter)
		{
			float share = (float)step / segments, angle = Mathf.Lerp(from, to, share), radius = isOuter ? outer : inner;
			_mesh.SurfaceSetColor(new Color(_tint.R, _tint.G, _tint.B, (isOuter ? outerAlpha : innerAlpha) * Mathf.Lerp(startShare, 1, share)));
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
		_samples.Clear(); _mesh.ClearSurfaces();
	}
}