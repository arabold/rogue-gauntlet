using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Single reversible material owner for cloak and skins, including gear attached during an effect, and the actor's hit
/// flash. The flash lives in every shader an actor wears (<c>hit_flash.gdshaderinc</c>) and runs on per-mesh instance
/// uniforms, so a skin or a wall-clipped surface flashes in place; only plain authored materials swap, for the pulse, to
/// a wall-clipped copy that draws it.
/// </summary>
[GlobalClass]
public partial class SurfaceAppearanceController : Node
{
	private static readonly StringName HitFlashColorParam = "hit_flash_color";
	private static readonly StringName HitFlashAmountParam = "hit_flash_amount";
	private static readonly StringName HitProgressParam = "hit_progress";
	private static readonly StringName HitDirectionParam = "hit_direction";
	private static readonly StringName AmountParam = "amount";
	/// <summary>The target's height in the world, for skins that measure from the feet (a root climbing the legs).</summary>
	private static readonly StringName GroundParam = "target_ground";
	private const string FlashShaderPath = "res://scenes/effects/shaders/wall_clipped.gdshader";
	private const string FlashAlphaShaderPath = "res://scenes/effects/shaders/wall_clipped_alpha.gdshader";
	private static Shader _flashShader, _flashAlphaShader;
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
	/// <summary>A material slot the pulse swapped (surface -1 is the whole-mesh override), restored when it ends.</summary>
	private sealed record FlashSwap(MeshInstance3D Mesh, int Surface, Material Original, Material Flash);
	/// <summary>Meshes whose shaders draw the flash; the pulse drives their instance uniforms.</summary>
	private readonly List<MeshInstance3D> _flashMeshes = [];
	private readonly List<FlashSwap> _flashSwaps = [];
	/// <summary>Unshaded, translucent or multi-pass parts the flash shader cannot redraw, tinted instead.</summary>
	private readonly List<(BaseMaterial3D Material, Color Original)> _flashTints = [];
	/// <summary>
	/// Per authored source, kept across hits: its wall-clipped copy that draws the flash, or null when the source needs a
	/// tinted copy instead (<see cref="_tintMaterials"/>). A pulse then only writes uniforms and colors.
	/// </summary>
	private readonly Dictionary<BaseMaterial3D, WallClippedMaterial> _flashMaterials = [];
	private readonly Dictionary<BaseMaterial3D, BaseMaterial3D> _tintMaterials = [];
	private Color _flashColor;
	private float _flashAmount;
	private float _flashRemaining;
	private float _flashDuration;

	public override void _Ready() => SetProcess(false);

	public override void _Process(double delta)
	{
		_flashRemaining = Mathf.Max(0, _flashRemaining - (float)delta);
		float progress = _flashDuration <= 0 ? 1f : 1f - (_flashRemaining / _flashDuration);
		// White-hot for the blow's first frames, then gone quickly, so the wound and the pose show.
		float left = 1f - progress, amount = _flashAmount * left * left * left;
		foreach (var mesh in _flashMeshes)
			if (IsInstanceValid(mesh))
			{
				mesh.SetInstanceShaderParameter(HitFlashAmountParam, amount);
				mesh.SetInstanceShaderParameter(HitProgressParam, progress);
			}
		foreach (var (material, original) in _flashTints) material.AlbedoColor = original.Lerp(_flashColor, amount);
		if (_flashRemaining <= 0) ClearFlash();
	}

	/// <summary>Pulse the hit flash over every surface, from the blow's side; cloak and teleport transitions suppress it.</summary>
	public bool PulseHit(Color color, float amount, float duration, Vector3 hitDirection = default)
	{
		if (IsStopped || Target == null || HasCloak || _winner?.Profile.Kind == SurfaceAppearanceKind.Transition
			|| amount <= 0 || duration <= 0) return false;
		ClearFlash();
		_flashColor = color;
		_flashAmount = Mathf.Clamp(amount, 0, 1);
		_flashDuration = duration;
		_flashRemaining = duration;
		Vector3 direction = hitDirection.LengthSquared() > 0.0001f ? hitDirection.Normalized() : Vector3.Forward;
		// A skin's own shader draws the flash; plain surfaces need a material that does.
		if (_winner != null) _flashMeshes.AddRange(_meshes.Keys.Where(IsInstanceValid));
		else CaptureFlash(Target);
		foreach (var mesh in _flashMeshes)
		{
			mesh.SetInstanceShaderParameter(HitFlashColorParam, color);
			mesh.SetInstanceShaderParameter(HitFlashAmountParam, _flashAmount);
			mesh.SetInstanceShaderParameter(HitProgressParam, 0f);
			mesh.SetInstanceShaderParameter(HitDirectionParam, direction);
		}
		foreach (var (material, original) in _flashTints) material.AlbedoColor = original.Lerp(color, _flashAmount);
		bool flashing = _flashMeshes.Count > 0 || _flashTints.Count > 0;
		SetProcess(flashing);
		return flashing;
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
		foreach (var material in materials) material.SetShaderParameter(GroundParam, Target.GlobalPosition.Y);
		return new Surface(snapshot, materials);
	}
	private void ApplyAmount()
	{
		foreach (var (mesh, surface) in _meshes)
			if (IsInstanceValid(mesh))
				foreach (var material in surface.Materials)
				{
					material.SetShaderParameter(AmountParam, _winner.Amount);
					material.SetShaderParameter(GroundParam, Target.GlobalPosition.Y);
				}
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
			bool flashes = false;
			// A whole-mesh override hides the surface slots, so it is the one slot to flash.
			if (mesh.MaterialOverride != null) flashes = PrepareFlash(mesh, -1, mesh.MaterialOverride);
			else for (int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++) flashes |= PrepareFlash(mesh, i, mesh.GetActiveMaterial(i));
			if (flashes) _flashMeshes.Add(mesh);
		}
		foreach (Node child in node.GetChildren()) CaptureFlash(child);
	}

	/// <summary>
	/// Readies one material slot for the pulse; true when it draws the flash shader. A wall-clipped surface already does;
	/// a plain one the wall-clipped shader can reproduce swaps to its copy; any other keeps its own look, tinted.
	/// </summary>
	private bool PrepareFlash(MeshInstance3D mesh, int surface, Material active)
	{
		if (active is WallClippedMaterial) return true;
		// A nest or prop finished as a dungeon surface flashes as the material it was authored with.
		if (SurfaceFinishMaterial.SourceOf(active) is not BaseMaterial3D source) return false;
		if (!_flashMaterials.TryGetValue(source, out var flash))
		{
			_flashShader ??= GD.Load<Shader>(FlashShaderPath);
			_flashAlphaShader ??= GD.Load<Shader>(FlashAlphaShaderPath);
			_flashMaterials[source] = flash = WallClippedMaterial.Create(source, _flashShader, _flashAlphaShader);
		}
		Material swapped = flash;
		if (flash == null)
		{
			if (!_tintMaterials.TryGetValue(source, out var tint)) _tintMaterials[source] = tint = (BaseMaterial3D)source.Duplicate();
			if (!_flashTints.Exists(t => t.Material == tint)) _flashTints.Add((tint, source.AlbedoColor));
			swapped = tint;
		}
		_flashSwaps.Add(new FlashSwap(mesh, surface, Slot(mesh, surface), swapped));
		SetSlot(mesh, surface, swapped);
		return flash != null;
	}

	private static Material Slot(MeshInstance3D mesh, int surface) =>
		surface < 0 ? mesh.MaterialOverride : mesh.GetSurfaceOverrideMaterial(surface);

	private static void SetSlot(MeshInstance3D mesh, int surface, Material material)
	{
		if (surface < 0) mesh.MaterialOverride = material;
		else mesh.SetSurfaceOverrideMaterial(surface, material);
	}

	private void ClearFlash()
	{
		// Restore only slots still showing the pulse's material, so an effect that took a slot meanwhile keeps it.
		foreach (var swap in _flashSwaps)
			if (IsInstanceValid(swap.Mesh) && Slot(swap.Mesh, swap.Surface) == swap.Flash) SetSlot(swap.Mesh, swap.Surface, swap.Original);
		foreach (var mesh in _flashMeshes)
			if (IsInstanceValid(mesh)) mesh.SetInstanceShaderParameter(HitFlashAmountParam, 0f);
		foreach (var (material, original) in _flashTints) material.AlbedoColor = original;
		_flashSwaps.Clear();
		_flashMeshes.Clear();
		_flashTints.Clear();
		_flashRemaining = 0;
		SetProcess(false);
	}

	public override void _ExitTree()
	{
		ClearAndRestore();
		_flashMaterials.Clear();
		_tintMaterials.Clear();
	}
}