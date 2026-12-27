using Godot;
using System.Linq;

/// <summary>Reusable test stage on a sample dungeon floor, with selectable, authored arrangements of walls or a pool.</summary>
public partial class DebugStage : Node3D
{
	[Signal] public delegate void ArrangementChangedEventHandler();
	/// <summary>The paved ground the walls stand on.</summary>
	[Export] public SampleFloor Floor { get; set; }
	[Export] public StaticBody3D WestWall { get; set; }
	[Export] public StaticBody3D[] DefaultWalls { get; set; } = [];
	[Export] public StaticBody3D[] RoomWalls { get; set; } = [];
	[Export] public DebugArrangement[] Arrangements { get; set; } = [];
	/// <summary>Arrangement the stage starts with; an arena that must stay open picks one without walls.</summary>
	[Export] public int InitialArrangement { get; set; }
	private StaticBody3D[] _walls = [];
	private Room _pool;
	public int Arrangement { get; private set; }
	/// <summary>The stage's tiles with the arrangement's pool, for monsters that live in water; null without one.</summary>
	public GeneratedFloor PoolFloor { get; private set; }

	public override void _Ready()
	{
		_walls = new[] { WestWall }.Concat(DefaultWalls).Concat(RoomWalls).ToArray();
		SetArrangement(InitialArrangement);
	}

	/// <summary>Changes visible geometry and physics together; unknown indices are ignored.</summary>
	public void SetArrangement(int index)
	{
		if (index < 0 || index >= Arrangements.Length) return;
		var preset = Arrangements[index];
		if (preset == null || preset.Walls.Any(i => i < 0 || i >= _walls.Length))
		{ GD.PushError("Invalid debug stage arrangement."); return; }
		Arrangement = index;
		for (int i = 0; i < _walls.Length; i++) SetWall(_walls[i], preset.Walls.Contains(i));
		SetPool(preset.Pool);
		EmitSignalArrangementChanged();
	}

	/// <summary>
	/// Replaces the pool with the one <paramref name="step"/> cuts into the floor, assembled as in a dungeon room: the same
	/// water, railings and walking barrier.
	/// </summary>
	private void SetPool(PoolStep step)
	{
		if (IsInstanceValid(_pool))
		{
			RemoveChild(_pool);
			_pool.QueueFree();
		}
		_pool = null;
		PoolFloor = null;
		Floor?.Cut([]);
		if (step == null || Floor == null) return;

		var map = Floor.CreateMap();
		var tiles = new bool[map.Width, map.Height];
		for (int x = 0; x < map.Width; x++)
		for (int z = 0; z < map.Height; z++) tiles[x, z] = true;
		var room = new Room { Name = "Pool", Position = map.TileToWorld(0, 0) + Vector3.Up * Floor.Position.Y };
		var blueprint = new RoomBlueprint(room, new RoomType { Id = "debug_pool" }, new RoomFootprint(tiles), [], seed: 1, RoomAssembler.ActorRadius);
		using var rng = blueprint.Random(step.Id);
		if (step.Furnish(blueprint, rng) == 0)
		{
			GD.PushError($"{Name}: pool {step.Id} does not fit the floor: {blueprint.LastRejection}");
			room.Free();
			return;
		}
		blueprint.EmitProps();
		_pool = room;
		AddChild(room);
		Floor.Cut(blueprint.Pits);

		foreach (var pit in blueprint.Pits) map.SetTile(pit.X, pit.Y, MapTile.Chasm);
		var region = new RoomRegion(0) { TypeId = room.Name };
		region.WaterTiles.UnionWith(blueprint.WaterTiles);
		PoolFloor = new GeneratedFloor(map, this, null);
		PoolFloor.AddRoom(region);
	}

	private static void SetWall(StaticBody3D wall, bool active)
	{
		wall.Visible = active;
		wall.CollisionLayer = active ? CollisionOutlines.WallLayer : 0u;
	}
}