/// <summary>A world laid out on floor tiles: a generated level, or a debug arena with staged rooms or water.</summary>
public interface IFloorWorld
{
	/// <summary>The rooms and water actors here can look up; null while there are none.</summary>
	GeneratedFloor Floor { get; }
}