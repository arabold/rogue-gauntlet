using System;
using Godot;

/// <summary>
/// Lets its world's <see cref="WorldLighting.MonsterLight"/> reach a monster, so it stands out from a floor as dark as
/// itself. One lying in wait stays out of that light until something wakes it, or a gargoyle would give itself away
/// among real statues.
/// </summary>
[GlobalClass]
public partial class MonsterLightComponent : Node
{
	[Export] public EnemyBase Actor { get; set; }
	/// <summary>The monster's visual root; gear and models added later are lit too.</summary>
	[Export] public Node3D Target { get; set; }

	private Action _unwatch;

	private bool IsLit => Actor.AmbushComponent is not { State: AmbushState.Waiting };

	public override void _EnterTree()
	{
		if (Actor == null || Target == null) return;
		_unwatch = VisualHelper.WatchMeshes(this, Target, Apply);
	}

	public override void _Ready()
	{
		if (Actor?.AmbushComponent is not { } ambush) return;
		ambush.Woke += ApplyAll;
		ambush.Hid += ApplyAll;
	}

	public override void _ExitTree()
	{
		_unwatch?.Invoke();
		_unwatch = null;
	}

	private void ApplyAll() => VisualHelper.ForEachMesh(Target, Apply);

	private void Apply(MeshInstance3D mesh)
	{
		// Drawn effects, such as an aura, are no part of the body.
		if ((mesh.Layers & ~(VisualHelper.EffectsRenderLayer | VisualHelper.MonsterLightRenderLayer)) == 0) return;
		mesh.Layers = IsLit ? mesh.Layers | VisualHelper.MonsterLightRenderLayer : mesh.Layers & ~VisualHelper.MonsterLightRenderLayer;
	}
}
