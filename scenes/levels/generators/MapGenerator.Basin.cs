using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Open-basin floor realization: emits bridges into the floor GridMap, renders lake/lava surfaces via batched
/// MultiMesh instances, builds actor-only walking barriers along shores and bridge railings, sets the open liquid's
/// eruptions going, scatters open-island props without cutting off passage, and exposes shoreline water-monster sites.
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
	/// eruptions when the active <see cref="FloorProfile.Basin"/> is configured.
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
		var shoreFloors = new StaticBody3D
		{
			Name = "BasinShoreFloors",
			CollisionLayer = 1,
			CollisionMask = 0,
		};
		FloorContent.AddChild(shoreFloors);
		var barriers = new StaticBody3D
		{
			Name = "BasinWalkingBarriers",
			CollisionLayer = CollisionOutlines.WalkingTerrainLayer,
			CollisionMask = 0,
		};
		FloorContent.AddChild(barriers);

		BoxShape3D basinBlockShape = null;
		BoxShape3D railHoriz = null;
		BoxShape3D railVert = null;
		var floorItemIds = new Dictionary<string, int>();
		var basinItemIds = new Dictionary<string, int>();
		var liquidVisuals = new Dictionary<int, BasinVisualBatchKey?>();
		var liquidCollisions = new Dictionary<int, BasinCollisionCache?>();
		List<Vector3> eruptionSites = basin.Eruptions != null ? [] : null;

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
						if (eruptionSites != null && liquidKind == BasinPieceKind.Center && variantIndex == 0
							&& !Map.BordersOpen(x, z, flying: false))
						{
							float surface = (batchKey.LocalTransform * batchKey.Mesh.GetAabb()).End.Y;
							eruptionSites.Add((Vector3)world + Vector3.Up * surface);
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

		PlaceEruptions(basin, eruptionSites);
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
	/// Sets the basin's <see cref="BasinProfile.Eruptions"/> going over its open cells, <paramref name="sites"/> on the
	/// liquid's surface. Its rolls are cosmetic, so it changes nothing the generator decides.
	/// </summary>
	private void PlaceEruptions(BasinProfile basin, List<Vector3> sites)
	{
		if (basin.Eruptions == null || sites.Count == 0) return;
		var node = basin.Eruptions.Instantiate();
		if (node is not LavaEruptions eruptions)
		{
			GD.PushError($"{basin.ResourcePath}: Eruptions must have a LavaEruptions root.");
			node.Free();
			return;
		}
		eruptions.Name = "LavaEruptions";
		eruptions.Initialize([.. sites], Seed);
		FloorContent.AddChild(eruptions);
	}

	/// <summary>
	/// Scatters optional decorative and obstacle props across open volcanic/shore islands after floor walkability
	/// is built, verifying via <see cref="TryBlockReachably"/> that no bridge approach or island route is sealed.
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
			if (!Map.IsOpenGround(x, z) || IsAdjacentToConnector(x, z) || IsAdjacentToBridge(x, z)) continue;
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
			var envelope = transform * prop.Geometry(variant).Envelope;
			var node = RoomBlueprint.CreateNode(new PlacedPiece(prop, variant, transform, envelope));

			var solids = CollisionOutlines.FromStaticBodies(node, FloorContent.Transform * node.Transform).ToList();
			if (solids.Count > 0 && !TryBlockReachably(solids))
			{
				node.Free();
				continue;
			}

			node.Name = $"{prop.Id.Split('.').Last()}_{placed}";
			node.SetMeta("prop_id", prop.Id);
			root.AddChild(node);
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
	/// The corridor tiles that read as the basin's shore and take its island floor: open ground, corridors opening onto
	/// the liquid, and every corridor joined to them across an unwalled edge, so the gaps and corners the shore walks
	/// left (filled later by corridor routing) match the ground around them. One-wide passages, walled on two opposite
	/// sides, stop the spread, so tunnels leaving the shore keep the realm's corridor floor.
	/// </summary>
	private HashSet<Vector2I> ShoreCorridors()
	{
		var shore = new HashSet<Vector2I>();
		var frontier = new Queue<Vector2I>();
		for (int x = 0; x < Map.Width; x++)
		for (int z = 0; z < Map.Height; z++)
		{
			if (Map.IsOpenGround(x, z) || (Map.IsCorridor(x, z) && !IsOneWide(x, z)
				&& HasCardinalNeighbor(x, z, (nx, nz) => Map.IsBasin(nx, nz) && !Map.RequiresInteriorWall(x, z, new Vector2I(nx - x, nz - z)))))
			{
				shore.Add(new Vector2I(x, z));
				frontier.Enqueue(new Vector2I(x, z));
			}
		}
		while (frontier.TryDequeue(out var tile))
		{
			foreach (var direction in MapData.CardinalOffsets)
			{
				var next = tile + direction;
				if (!Map.IsWithinBounds(next.X, next.Y) || !Map.IsCorridor(next.X, next.Y) || shore.Contains(next)
					|| Map.HasWallToward(tile.X, tile.Y, direction) || IsOneWide(next.X, next.Y)) continue;
				shore.Add(next);
				frontier.Enqueue(next);
			}
		}
		return shore;
	}

	private bool IsOneWide(int x, int z) =>
		(Map.HasWallToward(x, z, Vector2I.Left) && Map.HasWallToward(x, z, Vector2I.Right))
		|| (Map.HasWallToward(x, z, Vector2I.Up) && Map.HasWallToward(x, z, Vector2I.Down));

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
			if (hidden.Contains(tile)) continue;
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
