using Godot;

/// <summary>
/// The world debug tools act in: where spawned nodes go, the navigation monsters use, the floor spawned equipment rolls on,
/// and its lighting, whose darkness the tools toggle. A generated <see cref="Level"/> is one, so the tools never assume a
/// particular scene layout.
/// </summary>
public interface IDebugWorld : ILitWorld, IActorSpawnWorld, IFloorWorld
{
	/// <summary>The floor spawned equipment is rolled on; null when the world has no atlas to place it in.</summary>
	FloorPlace Place { get; }

	/// <summary>Seeds the combat streams of spawned monsters, so a debug encounter replays the same way.</summary>
	ulong RunSeed { get; }

	/// <summary>A free standing spot near <paramref name="origin"/>; the origin itself when none is found or there is no floor to search.</summary>
	Vector3 FindFreePositionNear(Vector3 origin) => TryFindFreePositionNear(origin, null, out Vector3 spot) ? spot : origin;

	/// <summary>
	/// A free standing spot near <paramref name="origin"/> that <paramref name="accept"/> allows; false when none is. With no
	/// floor to search, the origin, if accepted.
	/// </summary>
	bool TryFindFreePositionNear(Vector3 origin, System.Func<Vector3, bool> accept, out Vector3 spot);

	/// <summary>Where an item thrown from <paramref name="source"/> lands, as a monster drop would.</summary>
	Vector3 FindDropLanding(Vector3 source, Vector3 direction, float distance);
}
