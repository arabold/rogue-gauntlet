using Godot;

/// <summary>A navigable world that owns actors spawned during play.</summary>
public interface IActorSpawnWorld : INavigableWorld
{
	/// <summary>Add an actor at its final position so its initialization sees the correct location.</summary>
	void AddWorldNode(Node3D node, Vector3 globalPosition);
}
