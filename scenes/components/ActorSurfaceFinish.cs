using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// Draws an actor or item by the material kinds baked into its model, so horn shines, cloth stays dull and iron looks beaten:
/// every mesh under <see cref="Target"/> that carries them renders its authored material through a
/// <see cref="WallClippedMaterial"/> with the dungeon's own kind tables. That material also draws the hit flash, and
/// skins, fades and wall clipping work on it as on any actor's. Models in one world that share an authored material share
/// the finished one. Models without kinds, such as the bare heroes, keep their materials. Kinds follow the world's
/// <see cref="EnvironmentalEffect.SurfaceDetail"/> switch.
/// </summary>
[GlobalClass]
public partial class ActorSurfaceFinish : Node
{
	/// <summary>One finish per authored material and swapped kind, for every model lit by one world, so a bestiary preview
	/// never switches the detail of the monsters in play; null for a source the shader cannot reproduce.</summary>
	private sealed class SharedFinishes
	{
		public readonly Dictionary<(BaseMaterial3D, MaterialKindProfile, MaterialKind, MaterialKind), WallClippedMaterial> Finishes = [];
		public int Claims;
	}

	/// <summary>By the instance ID of the world's lighting, 0 without one. An entry goes when its last user leaves.</summary>
	private static readonly Dictionary<ulong, SharedFinishes> Worlds = [];

	/// <summary>The root of the models to finish: an actor's visuals, a lying item's pivot or an icon's viewport.</summary>
	[Export] public Node Target { get; set; }
	/// <summary>The look of every kind. Unassigned keeps the authored materials.</summary>
	[Export] public MaterialKindProfile Kinds { get; set; }

	/// <summary>A palette variant made of something else than its base: faces of <see cref="Replaced"/> look like
	/// <see cref="Replacement"/> instead, as the lichen's slime does like a plant. None changes nothing.</summary>
	[Export] public MaterialKind Replaced { get; set; }
	[Export] public MaterialKind Replacement { get; set; }

	private readonly HashSet<WallClippedMaterial> _worn = [];
	/// <summary>While re-entering the tree: what the models still wear from the world they left.</summary>
	private WallClippedMaterial[] _former = [];
	private Action _unwatch, _unlight;
	private WorldLighting _lighting;
	private ulong _world;
	private SharedFinishes _shared;

	/// <summary>Finishes before any sibling's <c>_Ready</c>, so effects started there capture the finished materials, and
	/// before a <see cref="WallClipComponent"/> added after it clips them.</summary>
	public override void _EnterTree()
	{
		if (Engine.IsEditorHint() || Target == null || Kinds?.ActorSurface == null) return;
		_lighting = this.GetAncestorOrNull<ILitWorld>()?.Lighting;
		_world = _lighting?.GetInstanceId() ?? 0;
		if (!Worlds.TryGetValue(_world, out _shared)) Worlds[_world] = _shared = new SharedFinishes();
		_shared.Claims++;
		_former = [.. _worn];
		_worn.Clear();
		_unwatch = VisualHelper.WatchMeshes(this, Target, Dress);
		_former = [];
		if (_lighting == null) return;
		_unlight = this.SubscribeUntilExit(_lighting, world => world.EffectsChanged += ApplyEffects, world => world.EffectsChanged -= ApplyEffects);
		ApplyEffects();
	}

	/// <summary>Ends both subscriptions for good: re-entering the tree makes new ones, for the world it enters.</summary>
	public override void _ExitTree()
	{
		if (_unwatch == null) return;
		_unwatch();
		_unlight?.Invoke();
		_unwatch = _unlight = null;
		if (--_shared.Claims == 0) Worlds.Remove(_world);
		_shared = null;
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
		// A model from another world trades its finish for this world's, and stays clipped if it was.
		if (active is WallClippedMaterial worn && Array.Find(_former, finish => finish.Draws(worn)) is { } former)
			return FinishFor(former.Source) is { } own ? worn == former ? own : own.Clipped : null;
		if (active is not BaseMaterial3D source) return null;
		var look = (source, Kinds, Replaced, Replacement);
		if (!_shared.Finishes.TryGetValue(look, out var finish))
			_shared.Finishes[look] = finish = WallClippedMaterial.Finish(source, Kinds, Replaced, Replacement);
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