using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Open-basin floor realization: emits bridges into the floor GridMap, renders lake/lava surfaces via batched
/// MultiMesh instances, builds actor-only walking barriers along shores and bridge railings, sets the open liquid's
/// ambience going, scatters open-island props without cutting off passage, and exposes shoreline water-monster sites.
/// </summary>
public partial class MapGenerator
{
	private readonly record struct BasinVisualBatchKey(Mesh Mesh, Transform3D LocalTransform);

	/// <summary>A shore piece's collision: flat floor under its dry ground, and curb prisms over its basin.</summary>
	private readonly record struct BasinCollisionCache(
		(Shape3D Shape, Transform3D Transform)[] Floors,
		Shape3D[] Curbs);

	/// <summary>
	/// Emits bridge tiles, batched basin liquid surfaces, actor-only shore/bridge-railing barriers and the open liquid's
	/// ambience when the active <see cref="FloorProfile.Basin"/> is configured.
	/// </summary>
	private void PlaceBasin()
	{
		var basin = CurrentProfile?.Basin;
		if (basin == null || basin.Kind == BasinKind.None) return;

		Floor.BasinKind = basin.Kind;
		var floorLibrary = FloorGridMap.MeshLibrary;
		var basinLibrary = basin.Library ?? floorLibrary;
		if (basinLibrary == null || floorLibrary == null) return;

		var batches = new Dictionary<BasinVisualBatchKey, List<Transform3D>>();
		// Both bodies join the tree with all their shapes: a body already in the physics space rebuilds for every shape added.
		var shoreFloors = new StaticBody3D
		{
			Name = "BasinShoreFloors",
			CollisionLayer = 1,
			CollisionMask = 0,
		};
		var barriers = new StaticBody3D
		{
			Name = "BasinWalkingBarriers",
			CollisionLayer = CollisionOutlines.WalkingTerrainLayer,
			CollisionMask = 0,
		};

		BoxShape3D basinBlockShape = null;
		BoxShape3D railHoriz = null;
		BoxShape3D railVert = null;
		var floorItemIds = new Dictionary<string, int>();
		var basinItemIds = new Dictionary<string, int>();
		var liquidVisuals = new Dictionary<int, BasinVisualBatchKey?>();
		var liquidCollisions = new Dictionary<int, BasinCollisionCache?>();
		List<Vector3> openSites = [];

		int FindFloorItem(string itemName)
		{
			if (!floorItemIds.TryGetValue(itemName, out int id))
			{
				id = floorLibrary.FindItemByName(itemName);
				floorItemIds[itemName] = id;
			}
			return id;
		}

		int FindBasinItem(string itemName)
		{
			if (!basinItemIds.TryGetValue(itemName, out int id))
			{
				id = basinLibrary.FindItemByName(itemName);
				basinItemIds[itemName] = id;
			}
			return id;
		}

		BasinCollisionCache? GetLiquidCollision(int id)
		{
			if (liquidCollisions.TryGetValue(id, out var cached)) return cached;
			var shapes = basinLibrary.GetItemShapes(id);
			var floors = new List<(Shape3D Shape, Transform3D Transform)>();
			var curbs = new List<Shape3D>();
			for (int i = 0; i + 1 < shapes.Count; i += 2)
			{
				if (shapes[i].AsGodotObject() is not Shape3D shape) continue;
				var shapeTransform = shapes[i + 1].AsTransform3D();
				var outline = CollisionOutlines.FromShape(shape, shapeTransform);
				if (outline.Top <= ClearanceGrid.MinimumBlockingHeight) floors.Add((shape, shapeTransform));
				else curbs.Add(CollisionOutlines.CreatePrism(outline.Polygon, 2.2f));
			}
			BasinCollisionCache? result = floors.Count > 0 && curbs.Count > 0
				? new BasinCollisionCache([.. floors], [.. curbs])
				: null;
			liquidCollisions[id] = result;
			return result;
		}

		for (int x = 0; x < Map.Width; x++)
		for (int z = 0; z < Map.Height; z++)
		{
			var world = Map.TileToWorld(x, z);
			if (Map.IsBridge(x, z))
			{
				var (bridgeKind, bridgeDeg) = BasinTiling.ResolveBridgePiece(Map, x, z);
				string[] bridgeItems = basin.BridgeItems(bridgeKind);
				if (bridgeItems.Length > 0)
				{
					string item = bridgeItems[_random.Decoration.RandiRange(0, bridgeItems.Length - 1)];
					int id = FindFloorItem(item);
					if (id >= 0) FloorGridMap.SetCellItem(world, id, GridTurns.FromDegrees(bridgeDeg));
				}

				foreach (var side in BasinTiling.BridgeClosedSides(Map, x, z))
				{
					BoxShape3D railShape = side.Y != 0
						? railHoriz ??= new BoxShape3D { Size = new Vector3(Room.TileSize, 2.2f, 0.65f) }
						: railVert ??= new BoxShape3D { Size = new Vector3(0.65f, 2.2f, Room.TileSize) };
					Vector3 offset = new Vector3(side.X, 0, side.Y) * (Room.TileSize * 0.5f - 0.325f) + new Vector3(0, 1.1f, 0);
					barriers.AddChild(new CollisionShape3D { Shape = railShape, Position = (Vector3)world + offset });
				}
			}

			if (!BasinTiling.HasLiquid(Map, x, z)) continue;

			int placedLiquidId = -1;
			var tileTransform = Transform3D.Identity;
			var (liquidKind, liquidDeg) = BasinTiling.ResolveLiquidPiece(Map, x, z);
			string[] liquidItems = basin.LiquidItems(liquidKind);
			if (liquidItems.Length > 0)
			{
				// Never let a center shoal outcrop protrude through an overhead bridge span; keep outcrops sparse elsewhere.
				int variantIndex = Map.IsBridge(x, z) && liquidKind == BasinPieceKind.Center
					? 0
					: liquidKind == BasinPieceKind.Center && liquidItems.Length > 1
						? (_random.Decoration.Randf() < basin.CenterVariantChance ? _random.Decoration.RandiRange(1, liquidItems.Length - 1) : 0)
						: _random.Decoration.RandiRange(0, liquidItems.Length - 1);
				int id = FindBasinItem(liquidItems[variantIndex]);
				if (id >= 0)
				{
					if (!liquidVisuals.TryGetValue(id, out var key))
					{
						key = basinLibrary.GetItemMesh(id) is { } mesh
							? new BasinVisualBatchKey(mesh, basinLibrary.GetItemMeshTransform(id))
							: null;
						liquidVisuals[id] = key;
					}
					if (key is { } batchKey)
					{
						placedLiquidId = id;
						tileTransform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(liquidDeg)), world);
						if (!batches.TryGetValue(batchKey, out var list)) batches[batchKey] = list = [];
						list.Add(tileTransform);
						// A plain center has liquid all around; with no bridge among it either, blobs leave and land a
						// whole cell away from any shore or bridge.
						if (liquidKind == BasinPieceKind.Center && variantIndex == 0
							&& !Map.BordersOpen(x, z, flying: false))
						{
							float surface = (batchKey.LocalTransform * batchKey.Mesh.GetAabb()).End.Y;
							openSites.Add((Vector3)world + Vector3.Up * surface);
						}
					}
				}
			}

			if (Map.IsBasin(x, z) && Map.BordersOpen(x, z, flying: false))
			{
				if (placedLiquidId >= 0 && GetLiquidCollision(placedLiquidId) is { } cached)
				{
					foreach (var (shape, transform) in cached.Floors)
						shoreFloors.AddChild(new CollisionShape3D { Shape = shape, Transform = tileTransform * transform });
					foreach (var curb in cached.Curbs)
						barriers.AddChild(new CollisionShape3D { Shape = curb, Transform = tileTransform });
					continue;
				}

				basinBlockShape ??= new BoxShape3D { Size = new Vector3(Room.TileSize, 2.2f, Room.TileSize) };
				barriers.AddChild(new CollisionShape3D
				{
					Shape = basinBlockShape,
					Position = (Vector3)world + new Vector3(0, 1.1f, 0),
				});
			}
		}

		FloorContent.AddChild(shoreFloors);
		FloorContent.AddChild(barriers);
		PlaceBasinAmbience(basin, openSites);
		if (batches.Count == 0) return;

		var surfaceRoot = new Node3D { Name = "BasinSurface" };
		FloorContent.AddChild(surfaceRoot);
		int batchIndex = 0;
		foreach (var (key, transforms) in batches)
		{
			var multiMesh = new MultiMesh
			{
				TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
				Mesh = key.Mesh,
				InstanceCount = transforms.Count,
			};
			for (int i = 0; i < transforms.Count; i++)
			{
				multiMesh.SetInstanceTransform(i, transforms[i] * key.LocalTransform);
			}
			surfaceRoot.AddChild(new MultiMeshInstance3D
			{
				Name = $"Batch_{batchIndex++}",
				Multimesh = multiMesh,
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			});
		}
	}

	/// <summary>
	/// Sets the basin's <see cref="BasinProfile.Ambience"/> going over its open cells, <paramref name="sites"/> on the
	/// liquid's surface. Its rolls are cosmetic, so it changes nothing the generator decides.
	/// </summary>
	private void PlaceBasinAmbience(BasinProfile basin, List<Vector3> sites)
	{
		if (sites.Count == 0) return;
		foreach (var scene in basin.Ambience)
		{
			var node = scene?.Instantiate();
			if (node is not LavaAmbience ambience)
			{
				GD.PushError($"{basin.ResourcePath}: every Ambience scene needs a LavaAmbience root.");
				node?.Free();
				continue;
			}
			ambience.Initialize([.. sites], Seed);
			FloorContent.AddChild(ambience);
		}
	}

	/// <summary>The water tiles docks lie on and the shore tiles beside them, kept free of lurkers and island props.</summary>
	private readonly HashSet<Vector2I> _dockTiles = [];

	/// <summary>
	/// Lays the basin's docks: a prop moored on open water two tiles deep, lengthwise along a shore the hero reaches, and
	/// on the shore tile beside it a prop facing the water. A shore whose prop would cut off passage keeps the moored one
	/// alone. Runs once walkability is built, on its own stream.
	/// </summary>
	private void PlaceDocks()
	{
		var basin = CurrentProfile?.Basin;
		if (basin == null || basin.MooredProps.Length == 0 || basin.MaxDocks <= 0 || FloorContent == null) return;

		var sites = new List<(Vector2I Water, Vector2I Out)>();
		for (int x = 1; x < Map.Width - 1; x++)
		for (int z = 1; z < Map.Height - 1; z++)
		if (Map.IsBasin(x, z))
		foreach (var outward in MapData.CardinalOffsets)
		{
			var water = new Vector2I(x, z);
			var shore = water - outward;
			if (!Map.IsWithinBounds(shore.X, shore.Y) || !Map.IsOpenGround(shore.X, shore.Y)
				|| IsAdjacentToConnector(shore.X, shore.Y) || IsAdjacentToBridge(shore.X, shore.Y)) continue;
			if (!Floor.IsReachable(Map.TileToWorld(shore)) || Floor.IsInSpawnClearance(Map.TileToWorld(shore))) continue;
			if (DockWater(water, outward).All(tile => Map.IsWithinBounds(tile.X, tile.Y) && Map.IsBasin(tile.X, tile.Y)
				&& !Map.IsBridge(tile.X, tile.Y) && !IsAdjacentToBridge(tile.X, tile.Y))) sites.Add((water, outward));
		}

		using var rng = GenerationRandom.Create(Seed, GenerationRandom.Decoration, $"docks:{GenerationAttempt}");
		GenerationRandom.Shuffle(sites, rng);
		var quayProps = basin.QuayProps.ToList();
		int target = Enumerable.Range(0, basin.MaxDocks).Count(_ => rng.Randf() < basin.DockChance);
		var root = new Node3D { Name = "Docks" };
		FloorContent.AddChild(root);
		int placed = 0;
		foreach (var (water, outward) in sites)
		{
			if (placed >= target) break;
			var shore = water - outward;
			if (_dockTiles.Contains(shore) || DockWater(water, outward).Any(_dockTiles.Contains)) continue;

			var toWater = new Vector3(outward.X, 0, outward.Y);
			var moored = basin.MooredProps[rng.RandiRange(0, basin.MooredProps.Length - 1)];
			// The shore's dry margin reaches into the first water tile, so the hull floats across the seam to the second.
			if (!AddDockProp(root, moored, Map.TileToWorld(water) + toWater * MooringOffset, toWater.Cross(Vector3.Up), rng)) continue;
			if (quayProps.Find(prop => AddDockProp(root, prop, Map.TileToWorld(shore) + toWater * QuayOffset, toWater, rng, blocks: true)) is { } quay)
				quayProps.Remove(quay);
			_dockTiles.Add(shore);
			_dockTiles.UnionWith(DockWater(water, outward));
			placed++;
		}
	}

	/// <summary>How far from the first water tile's center a moored prop floats, and from the shore tile's center a quay prop stands, toward the water.</summary>
	private const float MooringOffset = 2.4f, QuayOffset = .9f;

	/// <summary>The three-by-two block of tiles a moored prop needs, from the shoreline tile <paramref name="water"/> out.</summary>
	private static IEnumerable<Vector2I> DockWater(Vector2I water, Vector2I outward)
	{
		var along = new Vector2I(outward.Y, -outward.X);
		for (int depth = 0; depth < 2; depth++)
		for (int side = -1; side <= 1; side++)
			yield return water + outward * depth + along * side;
	}

	/// <summary>Stands a dock prop with its front toward <paramref name="front"/>; false when it stands in something or <paramref name="blocks"/> the way.</summary>
	private bool AddDockProp(Node3D root, Prop prop, Vector3 point, Vector3 front, RandomNumberGenerator rng, bool blocks = false)
	{
		int variant = prop.VariantCount > 1 ? rng.RandiRange(0, prop.VariantCount - 1) : 0;
		var transform = new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(front.X, front.Z)), blocks ? point + Vector3.Up * GetFloorSurfaceHeight(point) : point);
		return TryStandProp(root, prop, variant, transform, blocks);
	}

	/// <summary>Adds a prop under <paramref name="root"/>; false, leaving nothing, when it stands in something, or <paramref name="blocks"/> and would cut off passage.</summary>
	private bool TryStandProp(Node3D root, Prop prop, int variant, Transform3D transform, bool blocks)
	{
		var measured = prop.Geometry(variant).Envelope;
		var footprint = CollisionOutlines.FromBox(measured, transform);
		if (!IsFootprintFree(footprint)) return false;
		var node = RoomBlueprint.CreateNode(new PlacedPiece(prop, variant, transform, transform * measured), root.GetChildCount());
		if (!blocks) AddStanding(footprint);
		else if (!TryClaimFootprint(footprint, [.. CollisionOutlines.FromStaticBodies(node, FloorContent.Transform * node.Transform)]))
		{
			node.Free();
			return false;
		}
		root.AddChild(node);
		return true;
	}

	/// <summary>
	/// Scatters optional decorative and obstacle props across open volcanic/shore islands after floor walkability
	/// is built, verifying via <see cref="TryClaimFootprint"/> that each stands clear and seals no bridge approach or island route.
	/// </summary>
	private void PlaceIslandProps()
	{
		var basin = CurrentProfile?.Basin;
		if (basin == null || basin.IslandProps.Length == 0 || basin.IslandPropDensity <= 0f || FloorContent == null)
		{
			return;
		}

		var candidates = new List<Vector2I>();
		for (int x = 1; x < Map.Width - 1; x++)
		for (int z = 1; z < Map.Height - 1; z++)
		{
			if (!Map.IsOpenGround(x, z) || IsAdjacentToConnector(x, z) || IsAdjacentToBridge(x, z) || _dockTiles.Contains(new(x, z))) continue;
			Vector3 world = Map.TileToWorld(x, z);
			if (!Floor.IsReachable(world)) continue;
			if (Floor.StairLandings.Any(landing => world.HorizontalDistanceTo(landing) < 4.5f)) continue;
			candidates.Add(new Vector2I(x, z));
		}
		if (candidates.Count == 0) return;

		using var rng = GenerationRandom.Create(Seed, GenerationRandom.Decoration, $"island-props:{GenerationAttempt}");
		GenerationRandom.Shuffle(candidates, rng);

		int target = Mathf.RoundToInt(candidates.Count * basin.IslandPropDensity);
		if (target <= 0) return;

		var root = new Node3D { Name = "IslandProps" };
		FloorContent.AddChild(root);
		var validProps = basin.IslandProps.Where(p => p != null).ToArray();
		if (validProps.Length == 0) return;

		int placed = 0;
		var placedPoints = new List<Vector3>();
		foreach (var tile in candidates)
		{
			if (placed >= target) break;
			var prop = validProps[rng.RandiRange(0, validProps.Length - 1)];
			int variant = prop.VariantCount > 1 ? rng.RandiRange(0, prop.VariantCount - 1) : 0;
			Vector3 center = Map.TileToWorld(tile);
			Vector3 point = center + new Vector3(rng.RandfRange(-0.6f, 0.6f), 0f, rng.RandfRange(-0.6f, 0.6f));
			if (placedPoints.Any(p => p.HorizontalDistanceTo(point) < 2.2f)) continue;

			float yaw = rng.RandfRange(0f, Mathf.Tau);
			float y = GetFloorSurfaceHeight(point);
			var transform = new Transform3D(new Basis(Vector3.Up, yaw), point + Vector3.Up * y);
			if (!TryStandProp(root, prop, variant, transform, blocks: true)) continue;
			placedPoints.Add(point);
			placed++;
		}
	}

	private bool HasCardinalNeighbor(int x, int z, Func<int, int, bool> match)
	{
		foreach (var offset in MapData.CardinalOffsets)
		{
			int nx = x + offset.X, nz = z + offset.Y;
			if (Map.IsWithinBounds(nx, nz) && match(nx, nz)) return true;
		}
		return false;
	}

	private bool IsAdjacentToBridge(int x, int z) =>
		HasCardinalNeighbor(x, z, (nx, nz) => Map.IsBridge(nx, nz));

	/// <summary>
	/// Reachable shoreline spots in an open basin where water monsters may lurk, grouped into spatial pockets so
	/// <see cref="PlaceWaterPacks"/> spreads lurkers around the lake rather than stacking them on one bank.
	/// </summary>
	private IEnumerable<List<Transform3D>> BasinWaterSites(HashSet<Vector2I> hidden)
	{
		if (CurrentProfile?.Basin?.SpawnWaterMonsters != true) yield break;

		var sites = new List<Transform3D>();
		for (int x = 1; x < Map.Width - 1; x++)
		for (int z = 1; z < Map.Height - 1; z++)
		{
			if (!Map.IsBasin(x, z)) continue;
			var tile = new Vector2I(x, z);
			if (hidden.Contains(tile) || _dockTiles.Contains(tile)) continue;
			AddWaterSitesForTile(tile, hidden, (bx, bz) => Map.IsCorridor(bx, bz), sites);
		}
		if (sites.Count == 0) yield break;

		// Partition shoreline sites into 3 spatial bands so multiple water packs can spawn across the lake.
		var buckets = new List<Transform3D>[3] { [], [], [] };
		for (int i = 0; i < sites.Count; i++)
		{
			buckets[i * 3 / sites.Count].Add(sites[i]);
		}
		foreach (var bucket in buckets)
		{
			if (bucket.Count > 0) yield return bucket;
		}
	}
}
