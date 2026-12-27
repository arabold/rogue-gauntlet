using System.Collections.Generic;
using Godot;

/// <summary>A projected view of explored floor tiles and a small set of live navigation markers, in the theme's map colors (<see cref="GamePalette"/>).</summary>
public partial class FloorMap : Control
{
	[Export] public Control Markers { get; set; }
	[Export(PropertyHint.Range, "8,96,1")] public float MaxTilePixels { get; set; } = 42f;
	/// <summary>Sideways variation of the hand-drawn wall strokes, in tiles.</summary>
	[Export(PropertyHint.Range, "0,0.2,0.01")] public float WallWaviness { get; set; } = 0.11f;

	private enum MarkerKind { Ascent, Descent, Lock, Loot, Monster }

	private const double MarkerRefreshSeconds = 0.1;
	private const int WallSegments = 6;
	private const int FeatherTextureSize = 24;
	private const float FeatherWidthInTiles = 0.62f;
	private static readonly Vector2[] StairArrow = [new(-5, -1), new(0, -6), new(0, -6), new(5, -1), new(0, -6), new(0, 6)];
	private static readonly Vector2[] LootDiamond = [new(0, -5), new(5, 0), new(0, 5), new(-5, 0), new(0, -5)];

	private readonly List<(Vector2I Position, ImageTexture Feather)> _tiles = [];
	private readonly List<(Vector2I Position, ImageTexture Feather)> _basinTiles = [];
	private readonly ImageTexture[] _feathersByEdgeMask = new ImageTexture[1 << MapData.CardinalOffsets.Count];
	private readonly List<(Vector2 Start, Vector2 End)> _interiorWalls = [];
	private readonly List<Vector2> _edges = [];
	private readonly List<Vector2> _shoreEdges = [];
	private readonly List<(Vector2 Start, Vector2 End)> _closedDoors = [];
	private readonly List<(Vector2 Position, MarkerKind Kind)> _markers = [];
	private Vector2[] _screenEdges = [];
	private Vector2[] _screenShoreEdges = [];
	private MapData _map;
	private BasinKind _basinKind;
	private int _revealedCount;
	private uint _doorRevision;
	private Transform2D _view = Transform2D.Identity;
	private Transform2D _tileToScreen = Transform2D.Identity;
	private Vector2 _playerPosition;
	private double _untilMarkerRefresh;

	public override void _Ready()
	{
		if (Markers == null)
		{
			GD.PushError($"{Name}: assign the marker drawing control.");
			return;
		}
		Markers.Draw += DrawMarkers;
		Resized += Reframe;
	}

	/// <summary>Refreshes the view from the level's existing exploration history and current world state.</summary>
	public void Present(Level level, Vector3 playerPosition, Transform2D view, double delta, bool refreshMarkers = false)
	{
		var discovery = level.Discovery;
		var revealed = discovery.MapTiles;
		MapData map = level.Floor.Map;
		bool floorChanged = _map != map;
		bool terrainChanged = floorChanged || _revealedCount != revealed.Count || _doorRevision != discovery.DoorRevision;
		if (terrainChanged)
		{
			_map = map;
			_basinKind = level.Floor.BasinKind;
			if (floorChanged) CacheInteriorWalls(level.Floor.InteriorWallSegments);
			_revealedCount = revealed.Count;
			_doorRevision = discovery.DoorRevision;
			RebuildTerrain(discovery, revealed);
		}
		if (terrainChanged || !_view.IsEqualApprox(view))
		{
			_view = view;
			Reframe();
		}

		_untilMarkerRefresh -= delta;
		bool markersChanged = refreshMarkers || terrainChanged || _untilMarkerRefresh <= 0;
		if (markersChanged)
		{
			RefreshMarkers(level);
			_untilMarkerRefresh = MarkerRefreshSeconds;
		}
		Vector2 playerTile = _map.WorldToTileSpace(playerPosition);
		if (markersChanged || _playerPosition != playerTile) Markers?.QueueRedraw();
		_playerPosition = playerTile;
	}

	/// <summary>Converts fixed partition centerlines to the same tile space as perimeter walls.</summary>
	private void CacheInteriorWalls(IReadOnlyList<(Vector2 Start, Vector2 End)> walls)
	{
		_interiorWalls.Clear();
		Vector2 origin = _map.WorldBounds.Position;
		foreach (var (start, end) in walls)
			_interiorWalls.Add(((start - origin) / Room.TileSize, (end - origin) / Room.TileSize));
	}

	/// <summary>
	/// Stops a partition at unexplored tiles. On a tile edge, sight from either side is enough to draw it, unless the
	/// terrain pass already walls that edge: a divider junction's crossbar or a cell corner's arm lying on a perimeter wall.
	/// </summary>
	private void AddExploredInteriorWalls(FloorDiscovery discovery, IReadOnlySet<Vector2I> revealed)
	{
		const float edgeTolerance = 0.0001f;
		foreach (var (start, end) in _interiorWalls)
		{
			bool horizontal = start.Y == end.Y;
			float across = horizontal ? start.Y : start.X;
			float from = horizontal ? start.X : start.Y;
			float to = horizontal ? end.X : end.Y;
			int near = Mathf.FloorToInt(across - edgeTolerance);
			int far = Mathf.FloorToInt(across + edgeTolerance);
			for (int along = Mathf.FloorToInt(from); along < Mathf.CeilToInt(to); along++)
			{
				var nearTile = horizontal ? new Vector2I(along, near) : new Vector2I(near, along);
				var farTile = horizontal ? new Vector2I(along, far) : new Vector2I(far, along);
				if (!KnownFloor(nearTile) && (near == far || !KnownFloor(farTile))) continue;
				if (near != far && !(Walkable(nearTile) && Walkable(farTile) && discovery.CanSeeAcross(nearTile, farTile))) continue;

				float visibleFrom = Mathf.Max(from, along);
				float visibleTo = Mathf.Min(to, along + 1);
				Vector2 clippedStart = horizontal ? new(visibleFrom, across) : new(across, visibleFrom);
				Vector2 clippedEnd = horizontal ? new(visibleTo, across) : new(across, visibleTo);
				AddWallStroke(clippedStart, clippedEnd, WallWaviness * 0.65f);
			}
		}

		bool KnownFloor(Vector2I tile) => revealed.Contains(tile) && Walkable(tile);
		bool Walkable(Vector2I tile) => _map.IsWithinBounds(tile.X, tile.Y) && _map.IsWalkable(tile.X, tile.Y);
	}

	private void RebuildTerrain(FloorDiscovery discovery, IReadOnlySet<Vector2I> revealed)
	{
		_tiles.Clear();
		_basinTiles.Clear();
		_edges.Clear();
		_shoreEdges.Clear();
		foreach (Vector2I tile in revealed)
		{
			bool isWalkable = _map.IsWalkable(tile.X, tile.Y);
			bool isBasin = _map.IsBasin(tile.X, tile.Y);
			if (!isWalkable && !isBasin) continue;

			int openEdges = 0;
			for (int i = 0; i < MapData.CardinalOffsets.Count; i++)
			{
				Vector2I direction = MapData.CardinalOffsets[i];
				Vector2I other = tile + direction;
				// Room chasms keep their inked rim; only an open basin's shore fades into a light line.
				bool openNeighbor = _map.IsWithinBounds(other.X, other.Y) && (_map.IsWalkable(other.X, other.Y) || _map.IsBasin(other.X, other.Y));
				bool knownNeighbor = openNeighbor && revealed.Contains(other);
				if (openNeighbor && discovery.CanSeeAcross(tile, other))
				{
					if (!knownNeighbor) openEdges |= 1 << i;
					if (isWalkable != _map.IsWalkable(other.X, other.Y) && (!knownNeighbor || direction.X + direction.Y > 0))
					{
						AddEdge(_shoreEdges, tile, direction, WallWaviness * 0.55f);
					}
				}
				else if (!knownNeighbor || direction.X + direction.Y > 0)
				{
					// Draw a shared wall once. Closed doors keep their outline as well.
					AddEdge(_edges, tile, direction, WallWaviness);
				}
			}
			ImageTexture feather = openEdges == 0 ? null : _feathersByEdgeMask[openEdges] ??= CreateTileFeather(openEdges);
			if (isWalkable) _tiles.Add((tile, feather));
			else _basinTiles.Add((tile, feather));
		}
		AddExploredInteriorWalls(discovery, revealed);

		static void AddEdge(List<Vector2> target, Vector2I tile, Vector2I direction, float waviness)
		{
			Vector2 normal = direction;
			Vector2 middle = (Vector2)tile + (Vector2.One + normal) * 0.5f;
			Vector2 halfEdge = normal.Orthogonal() * 0.5f;
			AddWallStroke(target, middle - halfEdge, middle + halfEdge, waviness);
		}
	}

	/// <summary>Varies the curve by position while keeping endpoints fixed so adjacent strokes meet.</summary>
	private void AddWallStroke(Vector2 start, Vector2 end, float waviness) => AddWallStroke(_edges, start, end, waviness);

	private static void AddWallStroke(List<Vector2> target, Vector2 start, Vector2 end, float waviness)
	{
		Vector2 tangent = end - start;
		float length = tangent.Length();
		if (length < 0.0001f) return;
		Vector2 normal = -tangent.Orthogonal() / length;
		Vector2 middle = (start + end) * 0.5f;
		float amplitude = waviness * Mathf.Min(length, 1f);
		float phase = middle.Dot(new Vector2(2.18f, 3.73f));
		float bend = Mathf.Sin(phase) * 0.72f;
		Vector2 previous = start;
		for (int i = 1; i < WallSegments; i++)
		{
			float t = (float)i / WallSegments;
			float ripple = Mathf.Sin(phase + t * Mathf.Tau) * 0.28f;
			float offset = amplitude * Mathf.Sin(t * Mathf.Pi) * (bend + ripple);
			Vector2 next = start + tangent * t + normal * offset;
			target.Add(previous);
			target.Add(next);
			previous = next;
		}
		target.Add(previous);
		target.Add(end);
	}

	/// <summary>Feathers the explored tile inward from edges that open into the fog.</summary>
	private static ImageTexture CreateTileFeather(int edgeMask)
	{
		using var image = Image.CreateEmpty(FeatherTextureSize, FeatherTextureSize, false, Image.Format.Rgba8);
		for (int y = 0; y < FeatherTextureSize; y++)
		for (int x = 0; x < FeatherTextureSize; x++)
		{
			Vector2 fromCenter = new Vector2(x, y) / (FeatherTextureSize - 1) - Vector2.One * 0.5f;
			float nearestEdge = 1f;
			for (int i = 0; i < MapData.CardinalOffsets.Count; i++)
			{
				if ((edgeMask & (1 << i)) == 0) continue;
				float distance = 0.5f - fromCenter.Dot(MapData.CardinalOffsets[i]);
				nearestEdge = Mathf.Min(nearestEdge, distance);
			}
			float alpha = Mathf.SmoothStep(0f, FeatherWidthInTiles, nearestEdge);
			image.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
		}
		return ImageTexture.CreateFromImage(image);
	}

	private void Reframe()
	{
		// The corners of each projected tile share the same offsets from its projected origin.
		Vector2 min = _view.X.Min(Vector2.Zero) + _view.Y.Min(Vector2.Zero);
		Vector2 max = _view.X.Max(Vector2.Zero) + _view.Y.Max(Vector2.Zero);
		Rect2 bounds = default;
		bool hasBounds = false;
		void Expand(List<(Vector2I Position, ImageTexture Feather)> list)
		{
			foreach (var (tile, _) in list)
			{
				Vector2 point = _view.BasisXform(tile);
				if (!hasBounds)
				{
					bounds = new Rect2(point + min, max - min);
					hasBounds = true;
				}
				else bounds = bounds.Expand(point + min).Expand(point + max);
			}
		}
		Expand(_tiles);
		Expand(_basinTiles);
		Vector2 available = Size * 0.8f;
		Vector2 extent = bounds.Size.Max(Vector2.One);
		float tilePixels = Mathf.Min(MaxTilePixels, Mathf.Min(available.X / extent.X, available.Y / extent.Y));
		_tileToScreen = new Transform2D(_view.X * tilePixels, _view.Y * tilePixels,
			Size * 0.5f - bounds.GetCenter() * tilePixels);
		if (_screenEdges.Length != _edges.Count) _screenEdges = new Vector2[_edges.Count];
		for (int i = 0; i < _edges.Count; i++) _screenEdges[i] = Project(_edges[i]);
		if (_screenShoreEdges.Length != _shoreEdges.Count) _screenShoreEdges = new Vector2[_shoreEdges.Count];
		for (int i = 0; i < _shoreEdges.Count; i++) _screenShoreEdges[i] = Project(_shoreEdges[i]);
		QueueRedraw();
		Markers?.QueueRedraw();
	}

	private Vector2 Project(Vector2 tilePosition) => _tileToScreen * tilePosition;

	public override void _Draw()
	{
		if (_tiles.Count == 0 && _basinTiles.Count == 0) return;
		DrawSetTransformMatrix(_tileToScreen);
		if (_basinTiles.Count > 0)
		{
			DrawTiles(_basinTiles, _basinKind == BasinKind.Lava ? GamePalette.MapLava : GamePalette.MapLake);
		}
		DrawTiles(_tiles, GamePalette.MapFloor);
		DrawSetTransformMatrix(Transform2D.Identity);
		if (_screenShoreEdges.Length > 0)
		{
			DrawMultiline(_screenShoreEdges, GamePalette.MapShore, 1.5f, antialiased: true);
		}
		if (_screenEdges.Length > 0)
		{
			DrawMultiline(_screenEdges, GamePalette.MapInk, 5f, antialiased: true);
			DrawMultiline(_screenEdges, GamePalette.MapOutline, 2.2f, antialiased: true);
		}

		void DrawTiles(List<(Vector2I Position, ImageTexture Feather)> tiles, Color color)
		{
			foreach (var (tile, feather) in tiles)
			{
				var rect = new Rect2(tile, Vector2.One);
				if (feather == null) DrawRect(rect, color);
				else DrawTextureRect(feather, rect, tile: false, modulate: color);
			}
		}
	}

	private void RefreshMarkers(Level level)
	{
		var discovery = level.Discovery;
		var floor = level.Floor;
		bool mapped = discovery.IsMapped;
		_markers.Clear();
		_closedDoors.Clear();
		foreach (Node node in GetTree().GetNodesInGroup(LootableItem.Group))
		{
			if (node is (LootableItem { IsCollected: false } or Chest { IsOpen: false, LootTable: not null })
				&& node is Node3D loot && level.IsAncestorOf(node) && !node.IsQueuedForDeletion())
				AddRevealedMarker(discovery, loot.GlobalPosition, MarkerKind.Loot);
		}
		foreach (var (door, _) in floor.DoorBaselines.Values)
		{
			if (!IsInstanceValid(door) || !door.IsInsideTree() || door.IsOpen
				|| !door.IsDiscovered || !(mapped || discovery.IsDoorRevealed(door))) continue;
			AddClosedDoorStroke(door);
			if (door.Lock?.IsLocked == true)
				_markers.Add((_map.WorldToTileSpace(door.GlobalPosition), MarkerKind.Lock));
		}
		// A mapped floor shows its stairs; its loot still waits to be seen.
		if (IsInstanceValid(floor.Arrival))
			AddMappedMarker(discovery, floor.Arrival.LandingPosition, MarkerKind.Ascent);
		if (IsInstanceValid(floor.ArrivalFromBelow))
			AddMappedMarker(discovery, floor.ArrivalFromBelow.LandingPosition, MarkerKind.Descent);
		else if (IsInstanceValid(floor.Descent))
			AddMappedMarker(discovery, floor.Descent.GlobalPosition, MarkerKind.Descent);
		else if (IsInstanceValid(floor.WorldAnchor))
			AddMappedMarker(discovery, floor.WorldAnchor.GlobalPosition, MarkerKind.Descent);
		if (!discovery.HeroSensesMonsters) return;
		foreach (Node node in GetTree().GetNodesInGroup(CombatAllegiance.EnemyGroup))
		{
			if (node is EnemyBase { IsDead: false, IsHiddenFromHero: false } monster && level.IsAncestorOf(monster))
				_markers.Add((_map.WorldToTileSpace(monster.GlobalPosition), MarkerKind.Monster));
		}
	}

	/// <summary>Uses the closed leaf's width and pose to draw across the actual doorway.</summary>
	private void AddClosedDoorStroke(Door door)
	{
		if (door.Collision?.Shape is not BoxShape3D leaf) return;
		Transform3D pose = door.GlobalTransform * door.LeafPose(open: false);
		Vector3 halfWidth = pose.Basis.X * (leaf.Size.X * 0.5f);
		_closedDoors.Add((_map.WorldToTileSpace(pose.Origin - halfWidth), _map.WorldToTileSpace(pose.Origin + halfWidth)));
	}

	private void AddRevealedMarker(FloorDiscovery discovery, Vector3 position, MarkerKind kind)
	{
		if (discovery.IsRevealedAt(position)) _markers.Add((_map.WorldToTileSpace(position), kind));
	}

	private void AddMappedMarker(FloorDiscovery discovery, Vector3 position, MarkerKind kind)
	{
		if (discovery.IsMappedAt(position)) _markers.Add((_map.WorldToTileSpace(position), kind));
	}

	private void DrawMarkers()
	{
		Markers.DrawSetTransform(Vector2.Zero);
		foreach (var (start, end) in _closedDoors)
		{
			Vector2 from = Project(start);
			Vector2 to = Project(end);
			Markers.DrawLine(from, to, GamePalette.MapInk, 7f, antialiased: true);
			Markers.DrawLine(from, to, GamePalette.MapClosedDoor, 3.4f, antialiased: true);
		}
		foreach (var (position, kind) in _markers)
		{
			Markers.DrawSetTransform(Project(position), kind == MarkerKind.Descent ? Mathf.Pi : 0f);
			switch (kind)
			{
				case MarkerKind.Ascent:
				case MarkerKind.Descent:
					Markers.DrawCircle(Vector2.Zero, 10f, GamePalette.MapInk, antialiased: true);
					Markers.DrawMultiline(StairArrow, GamePalette.MapStairs, 2.3f, antialiased: true);
					break;
				case MarkerKind.Lock:
					Markers.DrawCircle(Vector2.Zero, 10f, GamePalette.MapInk, antialiased: true);
					Markers.DrawArc(new Vector2(0, -2), 3.5f, Mathf.Pi, Mathf.Tau, 10, GamePalette.MapLock, 1.8f, antialiased: true);
					Markers.DrawRect(new Rect2(-5, -2, 10, 8), GamePalette.MapLock);
					Markers.DrawCircle(new Vector2(0, 2), 1.3f, GamePalette.MapInk, antialiased: true);
					break;
				case MarkerKind.Loot:
					Markers.DrawCircle(Vector2.Zero, 6f, GamePalette.MapInk, antialiased: true);
					Markers.DrawPolyline(LootDiamond, GamePalette.MapLoot, 2f, antialiased: true);
					break;
				case MarkerKind.Monster:
					// Sensed, not seen: the hostile silhouette's tint, as the world shows it through walls.
					Markers.DrawCircle(Vector2.Zero, 5.5f, GamePalette.MapInk, antialiased: true);
					Markers.DrawCircle(Vector2.Zero, 3.5f, GamePalette.XrayHostile, antialiased: true);
					break;
			}
		}
		Markers.DrawSetTransform(_tiles.Count == 0 ? Size * 0.5f : Project(_playerPosition));
		Markers.DrawCircle(Vector2.Zero, 10f, GamePalette.MapInk, antialiased: true);
		Markers.DrawCircle(Vector2.Zero, 7.5f, GamePalette.MapHero, filled: false, width: 2.2f, antialiased: true);
		Markers.DrawCircle(Vector2.Zero, 3f, GamePalette.MapHero, antialiased: true);
	}
}