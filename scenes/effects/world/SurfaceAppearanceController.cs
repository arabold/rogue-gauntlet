using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Single reversible material owner for cloak and skins, including gear attached during an effect.</summary>
[GlobalClass]
public partial class SurfaceAppearanceController : Node
{
	private static readonly StringName HitFlashColorParam = "hit_flash_color";
	private static readonly StringName HitFlashAmountParam = "hit_flash_amount";
	private static readonly StringName HitProgressParam = "hit_progress";
	private static readonly StringName HitDirectionParam = "hit_direction";
	private static Shader _hitImpactShader;
	[Signal] public delegate void StateChangedEventHandler();
	[Export] public Node3D Target { get; set; }
	public bool HasCloak => _requests.Values.Any(r => r.Profile.Kind == SurfaceAppearanceKind.Cloak);
	public float CloakAmount => _requests.Values.Where(r => r.Profile.Kind == SurfaceAppearanceKind.Cloak).Select(r => r.Amount).DefaultIfEmpty().Max();
	public bool IsStopped { get; private set; }
	private sealed class Request(StringName id, SurfaceAppearanceProfile profile, float amount)
	{
		public StringName Id = id;
		public SurfaceAppearanceProfile Profile = profile;
		public float Amount = amount;
	}
	private sealed record Surface(MeshMaterialSnapshot Snapshot, ShaderMaterial[] Materials);
	private readonly Dictionary<object, Request> _requests = [];
	private readonly Dictionary<MeshInstance3D, Surface> _meshes = [];
	private Request _winner;
	private Action _unwatch;
	private sealed record FlashSurface(MeshInstance3D Mesh, int Surface, Material OriginalOverride,
		Material Material, StringName ColorProperty, Color OriginalColor, bool IsShaderFlash);
	private readonly List<FlashSurface> _flashSurfaces = [];
	private Color _flashColor;
	private float _flashAmount;
	private float _flashRemaining;
	private float _flashDuration;
	private Vector3 _flashDirection = Vector3.Forward;

	public override void _Process(double delta)
	{
		if (_flashRemaining <= 0) return;
		_flashRemaining = Mathf.Max(0, _flashRemaining - (float)delta);
		float progress = _flashDuration <= 0 ? 1f : 1f - (_flashRemaining / _flashDuration);
		float amount = _flashAmount * (1f - progress);
		if (_winner?.Profile.Kind == SurfaceAppearanceKind.Skin)
		{
			foreach (var surface in _meshes.Values)
				foreach (var material in surface.Materials)
				{
					material.SetShaderParameter(HitFlashColorParam, _flashColor);
					material.SetShaderParameter(HitFlashAmountParam, amount);
					material.SetShaderParameter(HitProgressParam, progress);
				}
		}
		else
		{
			foreach (var surface in _flashSurfaces)
				if (IsInstanceValid(surface.Mesh) && surface.Surface < surface.Mesh.Mesh.GetSurfaceCount())
				{
					if (surface.IsShaderFlash && surface.Material is ShaderMaterial shaderMat)
					{
						shaderMat.SetShaderParameter(HitFlashColorParam, _flashColor);
						shaderMat.SetShaderParameter(HitFlashAmountParam, amount);
						shaderMat.SetShaderParameter(HitProgressParam, progress);
						shaderMat.SetShaderParameter(HitDirectionParam, _flashDirection);
					}
					else
					{
						surface.Material.Set(surface.ColorProperty, surface.OriginalColor.Lerp(_flashColor, amount));
					}
				}
		}
		if (_flashRemaining <= 0) ClearFlash();
	}

	/// <summary>Pulse a private source-preserving material channel; cloak and teleport transitions suppress it.</summary>
	public bool PulseHit(Color color, float amount, float duration, Vector3 hitDirection = default)
	{
		if (IsStopped || Target == null || HasCloak || _winner?.Profile.Kind == SurfaceAppearanceKind.Transition
			|| amount <= 0 || duration <= 0) return false;
		ClearFlash();
		_flashColor = color;
		_flashAmount = Mathf.Clamp(amount, 0, 1);
		_flashDuration = duration;
		_flashRemaining = duration;
		_flashDirection = hitDirection.LengthSquared() > 0.0001f ? hitDirection.Normalized() : Vector3.Forward;
		if (_winner?.Profile.Kind == SurfaceAppearanceKind.Skin) return true;
		CaptureFlash(Target);
		return _flashSurfaces.Count > 0;
	}

	/// <summary>Reject unsupported materials before modifying the subtree. Existing tokens update in place.</summary>
	public bool Acquire(object token, StringName effectId, SurfaceAppearanceProfile profile, float amount)
	{
		if (IsStopped || token == null || Target == null || profile?.Material?.Shader == null || !IsInsideTree()) return false;
		ClearFlash();
		if (_requests.Count == 0 && !SurfaceMaterialFactory.CanCapture(Target)) return false;
		if (_requests.TryGetValue(token, out var request))
		{ request.Id = effectId; request.Profile = profile; request.Amount = Mathf.Clamp(amount, 0, 1); }
		else _requests.Add(token, new Request(effectId, profile, Mathf.Clamp(amount, 0, 1)));
		_unwatch ??= this.SubscribeUntilExit(GetTree(), t => t.NodeAdded += OnAdded, t => t.NodeAdded -= OnAdded);
		Refresh(); return true;
	}
	public void SetAmount(object token, float amount)
	{
		if (!_requests.TryGetValue(token, out var request)) return;
		amount = Mathf.Clamp(amount, 0, 1);
		if (request.Amount == amount) return;
		request.Amount = amount;
		if (request == _winner) ApplyAmount();
	}
	public void Release(object token)
	{
		if (token != null && _requests.Remove(token)) Refresh();
	}
	/// <summary>Restore authored slots. Terminal shutdown prevents death fades being captured by later cues.</summary>
	public void ClearAndRestore(bool terminal = false)
	{
		ClearFlash();
		IsStopped |= terminal; _requests.Clear(); _winner = null;
		_unwatch?.Invoke(); _unwatch = null;
		foreach (var surface in _meshes.Values)
			if (surface.Snapshot.RestoreMaterials()) surface.Snapshot.Mesh.CastShadow = surface.Snapshot.CastShadow;
		_meshes.Clear(); EmitSignalStateChanged();
	}
	public bool CanApply => !IsStopped && Target != null && (_requests.Count > 0 || SurfaceMaterialFactory.CanCapture(Target));
	private void Refresh()
	{
		Request winner = null;
		foreach (var request in _requests.Values)
			if (SurfaceMaterialFactory.IsHigherPriority(request.Profile, request.Id, winner?.Profile, winner?.Id)) winner = request;
		if (winner == null) { ClearAndRestore(); return; }
		if (_winner != winner)
		{
			// Restore the one baseline before making the next material; never snapshot another effect.
			foreach (var surface in _meshes.Values) surface.Snapshot.RestoreMaterials();
			_winner = winner;
			foreach (var mesh in _meshes.Keys.ToArray())
				if (IsInstanceValid(mesh)) _meshes[mesh] = Build(_meshes[mesh].Snapshot); else _meshes.Remove(mesh);
		}
		Capture(Target); ApplyAmount(); EmitSignalStateChanged();
	}
	private void Capture(Node node)
	{
		if (VisualHelper.IsHelper(node)) return;
		if (node is MeshInstance3D { Mesh: not null } mesh && !_meshes.ContainsKey(mesh))
		{
			if (!SurfaceMaterialFactory.CanCapture(mesh)) return;
			_meshes.Add(mesh, Build(new MeshMaterialSnapshot(mesh)));
		}
		foreach (Node child in node.GetChildren()) Capture(child);
	}
	private Surface Build(MeshMaterialSnapshot snapshot)
	{
		var (overrides, materials) = SurfaceMaterialFactory.Create(snapshot, _winner.Profile, _winner.Amount);
		// A skin recolors a solid actor, so its overlay (the hero's x-ray mask) stays; cloak and transitions hide the actor.
		snapshot.ApplySurfaces(overrides, clearOverlay: _winner.Profile.Kind != SurfaceAppearanceKind.Skin);
		snapshot.Mesh.CastShadow = _winner.Profile.Kind == SurfaceAppearanceKind.Cloak ? GeometryInstance3D.ShadowCastingSetting.Off : snapshot.CastShadow;
		return new Surface(snapshot, materials);
	}
	private void ApplyAmount()
	{
		foreach (var (mesh, surface) in _meshes)
			if (IsInstanceValid(mesh)) foreach (var material in surface.Materials) material.SetShaderParameter("amount", _winner.Amount);
	}
	private void OnAdded(Node node)
	{
		if (node is not MeshInstance3D || !Target.IsAncestorOf(node)) return;
		Callable.From(() =>
		{
			if (IsInsideTree() && _winner != null && IsInstanceValid(node) && Target.IsAncestorOf(node) && !VisualHelper.IsInHelperSubtree(node)) Capture(node);
		}).CallDeferred();
	}

	private void CaptureFlash(Node node)
	{
		if (VisualHelper.IsHelper(node)) return;
		if (node is MeshInstance3D { Mesh: not null } mesh)
		{
			_hitImpactShader ??= GD.Load<Shader>("res://scenes/effects/combat/shaders/hit_impact_surface.gdshader");
			for (int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
			{
				var active = mesh.GetActiveMaterial(i);
				var source = WallClippedMaterial.SourceOf(active);
				if (UsesFlashShader(source) && _hitImpactShader != null)
				{
					var mat = new ShaderMaterial { Shader = _hitImpactShader, RenderPriority = source.RenderPriority };
					SurfaceMaterialFactory.ApplySource(mat, source);
					mat.SetShaderParameter("source_vertex_color", source.VertexColorUseAsAlbedo);
					mat.SetShaderParameter("source_mipmaps", source.TextureFilter == BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps);
					mat.SetShaderParameter("source_repeat", source.TextureRepeat);
					mat.SetShaderParameter("source_emission", source.Emission);
					mat.SetShaderParameter("source_emission_energy", source.EmissionEnabled ? source.EmissionEnergyMultiplier : 0f);
					mat.SetShaderParameter("source_emission_texture", source.EmissionTexture);
					mat.SetShaderParameter("source_emission_multiply", source.EmissionOperator == BaseMaterial3D.EmissionOperatorEnum.Multiply);
					mat.SetShaderParameter(HitFlashColorParam, _flashColor);
					mat.SetShaderParameter(HitFlashAmountParam, _flashAmount);
					mat.SetShaderParameter(HitProgressParam, 0f);
					mat.SetShaderParameter(HitDirectionParam, _flashDirection);
					_flashSurfaces.Add(new FlashSurface(mesh, i, mesh.GetSurfaceOverrideMaterial(i), mat, default, default, true));
					mesh.SetSurfaceOverrideMaterial(i, mat);
					continue;
				}
				if (WallClippedMaterial.PrivateCopy(active, blending: false) is not var (copy, color)) continue;
				Color original = source.AlbedoColor;
				_flashSurfaces.Add(new FlashSurface(mesh, i, mesh.GetSurfaceOverrideMaterial(i), copy, color, original, false));
				mesh.SetSurfaceOverrideMaterial(i, copy);
				copy.Set(color, original.Lerp(_flashColor, _flashAmount));
			}
		}
		foreach (Node child in node.GetChildren()) CaptureFlash(child);
	}

	/// <summary>
	/// The directional flash shader draws opaque and lit, so only solid, shaded single-pass surfaces take it; translucent,
	/// unshaded or multi-pass parts (a hellfire blade, a bubble) keep their own look through a tinted private copy.
	/// </summary>
	private static bool UsesFlashShader(BaseMaterial3D source) => source is
	{
		Transparency: BaseMaterial3D.TransparencyEnum.Disabled or BaseMaterial3D.TransparencyEnum.AlphaScissor,
		ShadingMode: not BaseMaterial3D.ShadingModeEnum.Unshaded,
		NextPass: null,
	};

	private void ClearFlash()
	{
		foreach (var surface in _flashSurfaces)
			if (IsInstanceValid(surface.Mesh)) surface.Mesh.SetSurfaceOverrideMaterial(surface.Surface, surface.OriginalOverride);
		_flashSurfaces.Clear();
		foreach (var surface in _meshes.Values)
			foreach (var material in surface.Materials)
			{
				material.SetShaderParameter(HitFlashAmountParam, 0f);
				material.SetShaderParameter(HitProgressParam, 0f);
				material.SetShaderParameter(HitFlashColorParam, Colors.White);
			}
		_flashRemaining = 0;
	}
	public override void _ExitTree() => ClearAndRestore();
}