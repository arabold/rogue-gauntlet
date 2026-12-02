using System;

/// <summary>
/// A world monsters navigate: a generated level or a debug arena. Monsters inside it find its grids through their
/// ancestors and follow them when the world rebuilds them.
/// </summary>
public interface INavigableWorld
{
	/// <summary>Raised after the world replaces its ground and air navigation grids.</summary>
	event Action NavigationRebuilt;

	/// <summary>
	/// The world's grid for <paramref name="layer"/>: the ground walkers keep to, the air flyers cross, or the ground with
	/// every door open that phasing walkers drift through. Null while it has none, which holds that layer's monsters still.
	/// </summary>
	FloorNavigation NavigationFor(NavigationLayer layer);
}
