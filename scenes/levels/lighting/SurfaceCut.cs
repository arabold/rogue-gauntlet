/// <summary>What happens to a dungeon surface where the wall it belongs to is cut away (<see cref="WallCutaway"/>).</summary>
public enum SurfaceCut
{
	/// <summary>Nothing: floors, door leaves and whatever carries no cut.</summary>
	None,
	/// <summary>A wall or door frame: cut down to a jagged stub.</summary>
	Wall,
	/// <summary>A prop: it shrinks away if it hangs off the floor, such as a torch, and stays whole if it stands on it.</summary>
	Prop,
	/// <summary>A prop authored around the wall's foot but hanging on the wall, such as a banner: it always shrinks away.</summary>
	Hung
}
