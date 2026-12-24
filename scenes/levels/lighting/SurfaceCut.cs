/// <summary>What happens to a dungeon surface where the wall it belongs to is cut away (<see cref="WallCutaway"/>).</summary>
public enum SurfaceCut
{
	/// <summary>Nothing: floors, door leaves and props standing on the floor.</summary>
	None,
	/// <summary>A wall or door frame: cut down to a jagged stub.</summary>
	Wall,
	/// <summary>A prop hanging on a wall, such as a torch or banner: it shrinks away.</summary>
	Mounted
}
