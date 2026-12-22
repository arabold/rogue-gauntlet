using Godot;

/// <summary>An authored entrance replaces the fixed spawn timer. The behavior owns its clock and interruption.</summary>
[GlobalClass]
public abstract partial class SpawnAnimationComponent : Node3D
{
	/// <summary>Position in this cast's batch, assigned before the actor enters the tree.</summary>
	internal int BatchIndex { get; set; }
	/// <summary>Origin of a summoned entrance. Standalone previews have no caster.</summary>
	internal Vector3? SummonerPosition { get; set; }
	public abstract void Begin();
	/// <summary>Returns true when the monster can start making decisions.</summary>
	public abstract bool Advance(double delta);
	public abstract void Finish();
}