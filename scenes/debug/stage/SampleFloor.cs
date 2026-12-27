using System.Collections.Generic;
using Godot;

/// <summary>
/// A floor paved with one real dungeon tile from its mesh library, so harnesses and workbenches stand their subjects on
/// the game's own ground rather than a flat colour. A tile's walking surface lies above its cell, where actors in the
/// game stand on its collision, so the grid drops by that height: the surface sits at the parent's origin, level with the
/// flat colliders and staged subjects there. Paved when it enters a running game; the editor shows it empty, so saving a
/// scene never writes the tiles into it.
/// </summary>
[GlobalClass]
public partial class SampleFloor : GridMap
{
	/// <summary>The tile to pave with, by its name in <see cref="GridMap.MeshLibrary"/>.</summary>
	[Export]
	public string Tile
	{
		get;
		set
		{
			field = value;
			if (IsNodeReady()) { Pave(); }
		}
	} = "floor_tile_large";

	/// <summary>How far the paving reaches from the floor's centre, in metres, rounded down to whole tiles.</summary>
	[Export]
	public int HalfExtent
	{
		get;
		set
		{
			field = value;
			if (IsNodeReady()) { Pave(); }
		}
	} = 8;

	/// <summary>How far the outermost tiles' centers lie from the floor's.</summary>
	private int Reach => HalfExtent / Room.TileSize * Room.TileSize;

	private HashSet<Vector2I> _holes = [];

	public override void _Ready() => Pave();

	/// <summary>The paved tiles as a floor map, for what fills a generated floor. A floor at the world's origin covers the
	/// map's own <see cref="MapData.WorldBounds"/>.</summary>
	public MapData CreateMap()
	{
		int side = 2 * Reach / Room.TileSize + 1;
		var map = new MapData(side, side);
		for (int x = 0; x < side; x++)
		for (int z = 0; z < side; z++) map.SetTile(x, z, MapTile.Room);
		return map;
	}

	/// <summary>Leaves out the tiles at <paramref name="holes"/>, in <see cref="CreateMap"/>'s coordinates, and paves the rest again.</summary>
	public void Cut(IEnumerable<Vector2I> holes)
	{
		_holes = [.. holes];
		Pave();
	}

	private void Pave()
	{
		Clear();
		int tile = MeshLibrary?.FindItemByName(Tile) ?? -1;
		if (tile < 0)
		{
			GD.PushError($"{Name}: the floor library has no tile named {Tile}.");
			return;
		}

		Position = Position with { Y = -WalkingSurface(tile) };
		for (int x = -Reach; x <= Reach; x += Room.TileSize)
		{
			for (int z = -Reach; z <= Reach; z += Room.TileSize)
			{
				if (_holes.Contains(new Vector2I(x + Reach, z + Reach) / Room.TileSize)) continue;
				SetCellItem(new Vector3I(x, 0, z), tile);
			}
		}
	}

	/// <summary>Height of the tile's walking surface above its cell: the top of its collision, or 0 without any.</summary>
	private float WalkingSurface(int tile)
	{
		var shapes = MeshLibrary.GetItemShapes(tile);
		float top = 0;
		for (int index = 0; index + 1 < shapes.Count; index += 2)
		{
			if (shapes[index].AsGodotObject() is Shape3D shape)
			{
				top = Mathf.Max(top, CollisionOutlines.FromShape(shape, shapes[index + 1].AsTransform3D()).Top);
			}
		}
		return top;
	}
}