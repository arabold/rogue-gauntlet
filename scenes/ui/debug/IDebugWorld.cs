using Godot;

/// <summary>
/// The world debug tools act in: where spawned nodes go, the navigation monsters use, the floor spawned equipment rolls on,
/// and its lighting, whose darkness the tools toggle. A generated <see cref="Level"/> is one, so the tools never assume a
/// particular scene layout.
/// </summary>
public interface IDebugWorld : ILitWorld, IActorSpawnWorld
{
	/// <summary>The floor spawned equipment is rolled on; null when the world has no atlas to place it in.</summary>
	FloorPlace Place { get; }

	/// <summary>Seeds the combat streams of spawned monsters, so a debug encounter replays the same way.</summary>
	ulong RunSeed { get; }

	/// <summary>A free standing spot near <paramref name="origin"/>; the origin itself when there is no floor to search.</summary>
	Vector3 FindFreePositionNear(Vector3 origin);

	/// <summary>Where an item thrown from <paramref name="source"/> lands, as a monster drop would.</summary>
	Vector3 FindDropLanding(Vector3 source, Vector3 direction, float distance);
}
