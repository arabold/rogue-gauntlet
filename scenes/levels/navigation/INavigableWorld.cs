using System;

/// <summary>
/// A world monsters navigate: a generated level or a debug arena. Monsters inside it find its grids through their
/// ancestors and follow them when the world rebuilds them.
/// </summary>
public interface INavigableWorld
{
	/// <summary>Raised after the world replaces its navigation grids.</summary>
	event Action NavigationRebuilt;

	/// <summary>
	/// The world's grid for <paramref name="layer"/>. Returns null while the layer has no navigation.
	/// </summary>
	FloorNavigation NavigationFor(NavigationLayer layer);
}
