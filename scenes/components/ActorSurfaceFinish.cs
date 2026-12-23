using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// Draws an actor or item by the material kinds baked into its model, so horn shines, cloth stays dull and iron looks beaten:
/// every mesh under <see cref="Target"/> that carries them renders its authored material through a
/// <see cref="WallClippedMaterial"/> with the dungeon's own kind tables. That material also draws the hit flash, and
/// skins, fades and wall clipping work on it as on any actor's. Models that share an authored material share the
/// finished one. Models without kinds, such as the bare heroes, keep their materials. Kinds follow the world's
/// <see cref="EnvironmentalEffect.SurfaceDetail"/> switch.
/// </summary>
[GlobalClass]
public partial class ActorSurfaceFinish : Node
{
	/// <summary>One finish per authored material and swapped kind, for every model in the tree; null for a source the
	/// shader cannot reproduce. Emptied when the last finish leaves.</summary>
	private static readonly Dictionary<(BaseMaterial3D, MaterialKindProfile, MaterialKind, MaterialKind), WallClippedMaterial> Shared = [];
	private static int _claims;

	/// <summary>The root of the models to finish: an actor's visuals, a lying item's pivot or an icon's viewport.</summary>
	[Export] public Node Target { get; set; }
	/// <summary>The look of every kind. Unassigned keeps the authored materials.</summary>
	[Export] public MaterialKindProfile Kinds { get; set; }

	/// <summary>A palette variant made of something else than its base: faces of <see cref="Replaced"/> look like
	/// <see cref="Replacement"/> instead, as the lichen's slime does like a plant. None changes nothing.</summary>
	[Export] public MaterialKind Replaced { get; set; }
	[Export] public MaterialKind Replacement { get; set; }

	private readonly HashSet<WallClippedMaterial> _worn = [];
	private Action _unwatch;
	private WorldLighting _lighting;

	/// <summary>Finishes before any sibling's <c>_Ready</c>, so effects started there capture the finished materials, and
	/// before a <see cref="WallClipComponent"/> added after it clips them.</summary>
	public override void _EnterTree()
	{
		if (Engine.IsEditorHint() || Target == null || Kinds?.ActorSurface == null) return;
		_claims++;
		_lighting = this.GetAncestorOrNull<ILitWorld>()?.Lighting;
		_unwatch = VisualHelper.WatchMeshes(this, Target, Dress);
		if (_lighting == null) return;
		this.SubscribeUntilExit(_lighting, world => world.EffectsChanged += ApplyEffects, world => world.EffectsChanged -= ApplyEffects);
		ApplyEffects();
	}

	public override void _ExitTree()
	{
		if (_unwatch == null) return;
		_unwatch = null;
		if (--_claims == 0) Shared.Clear();
	}

	private void Dress(MeshInstance3D instance)
	{
		if (instance.Mesh is not { } mesh) return;
		for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
		{
			if (!MaterialKindProfile.CarriesActorKinds(mesh, surface)) continue;
			// A palette variant recolors the whole mesh by one override.
			if (instance.MaterialOverride is { } whole)
			{
				if (FinishFor(whole) is { } recolored) instance.MaterialOverride = recolored;
				return;
			}
			if (FinishFor(instance.GetActiveMaterial(surface)) is { } finish) instance.SetSurfaceOverrideMaterial(surface, finish);
		}
	}

	private WallClippedMaterial FinishFor(Material active)
	{
		if (active is not BaseMaterial3D source) return null;
		var look = (source, Kinds, Replaced, Replacement);
		if (!Shared.TryGetValue(look, out var finish))
			Shared[look] = finish = WallClippedMaterial.Finish(source, Kinds, Replaced, Replacement);
		if (finish == null) return null;
		_worn.Add(finish);
		if (_lighting != null) finish.Detailed = _lighting.IsEffectEnabled(EnvironmentalEffect.SurfaceDetail);
		return finish;
	}

	private void ApplyEffects()
	{
		bool detailed = _lighting.IsEffectEnabled(EnvironmentalEffect.SurfaceDetail);
		foreach (var finish in _worn) finish.Detailed = detailed;
	}
}