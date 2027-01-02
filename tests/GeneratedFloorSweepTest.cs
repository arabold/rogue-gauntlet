namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Generated floors, swept across seeds because generation bugs are seed-dependent. Each floor is generated once and
/// checked for every contract: every tile edge that must be sealed is covered by wall meshes (a missing segment is a
/// see-through gap), wall pieces never interpenetrate, doorway frames and secret disguises keep clear of the floor's
/// walls, every walkable tile is reachable and every doorway opens onto a corridor, every room door stands in the
/// gap of its doorway, no solid corridor prop stands in a doorway's approach, corridor wall decor hangs on its wall's
/// mounting face, pipes enter plain wall, no prop placed on the finished floor stands inside another, and on floors with monsters every resident
/// keeps to its lair. A floor that fails to generate at all is a failure too. Coverage is measured from mesh footprints
/// (<see cref="WallFootprints"/>), not the narrower colliders.
/// </summary>
[TestSuite, RequireGodotRuntime]
public class GeneratedFloorSweepTest
{
	private const int TileSize = Room.TileSize;

	/// <summary>The shipped generator across all three realms, arriving anywhere on the map: in its middle, along each side
	/// and in corners. Seed 27 is a doorway-sealing regression.</summary>
	[TestCase]
	public async Task ProductionFloorsAreSealedAndConnected()
	{
		var (runner, generator) = await TestFactories.LoadGenerator(new PackedRoomLayout());
		using (runner)
		{
			TestFactories.UseAuthoredRealms(generator);
			var contracts = new FloorContracts();
			await Sweep(generator, contracts, 60, TestFactories.RealmDepth);
			contracts.AssertHeld();
			var arrivals = contracts.ArrivalRegions;
			AssertBool(arrivals.Contains(new(1, 1))).OverrideFailureMessage("No floor starts in the middle.").IsTrue();
			AssertInt(arrivals.Select(region => region.X).Distinct().Count()).IsEqual(3);
			AssertInt(arrivals.Select(region => region.Y).Distinct().Count()).IsEqual(3);
			AssertBool(arrivals.Any(region => region.X != 1 && region.Y != 1)).OverrideFailureMessage("No floor starts in a corner.").IsTrue();
		}
	}

	/// <summary>Most doorways hold doors, some concealed: frames, leaves and disguises must still fit and connect.</summary>
	[TestCase]
	public async Task DoorAndSecretHeavyFloorsAreSealedAndConnected()
	{
		var (runner, generator) = await TestFactories.LoadGenerator(TestFactories.ProfileWithDoorsAndSecrets());
		using (runner)
		{
			TestFactories.UseAuthoredRealms(generator);
			var contracts = new FloorContracts();
			await Sweep(generator, contracts, 40, TestFactories.RealmDepth);
			contracts.AssertHeld();
			AssertInt(contracts.Doors).IsGreater(0);
			AssertInt(contracts.Frames).IsGreater(0);
			AssertInt(contracts.Secrets).IsGreater(0);
			AssertInt(contracts.Pipes).IsGreater(0);
		}
	}

	/// <summary>Larger maps than the shipped 20x20 keep the same contracts.</summary>
	[TestCase]
	public async Task LargerFloorsAreSealedAndConnected()
	{
		var (runner, generator) = await TestFactories.LoadGenerator(new PackedRoomLayout());
		using (runner)
		{
			var contracts = new FloorContracts();
			generator.MapWidth = generator.MapDepth = 40;
			generator.MaxRooms = 25;
			await Sweep(generator, contracts, 3, _ => 1, "40x40");
			contracts.AssertHeld();
		}
	}

	/// <summary>
	/// Plate traps in every realm: each launcher's back touches its wall, it faces its plate, and its shot reaches the
	/// plate's middle with nothing in the way, measured against the floor's physics rather than generation's outlines. No
	/// trap, launcher plate or spike plate, lies over a drain grate (the sewer's floors set them in).
	/// </summary>
	[TestCase]
	public async Task PlateTrapLaunchersFaceTheirPlatesOverClearLanes()
	{
		var (runner, generator) = await TestFactories.LoadGenerator(new PackedRoomLayout());
		using (runner)
		{
			TestFactories.UseAuthoredRealms(generator);
			TestFactories.WireLootScenes(generator);
			generator.MinTraps = generator.MaxTraps = 3;
			generator.TriggeredTrapChance = 1;
			var failures = new List<string>();
			int launchers = 0;
			// One floor per realm.
			for (ulong seed = 1; seed <= 5; seed++)
			{
				generator.Seed = seed;
				generator.DungeonDepth = (uint)(2 + seed % 5 * 5);
				generator.GenerateMap(includeGameplay: true);
				// Wall collision exists once the grid map's octants have entered the physics space.
				await generator.ToSignal(generator.GetTree(), SceneTree.SignalName.PhysicsFrame);
				await generator.ToSignal(generator.GetTree(), SceneTree.SignalName.PhysicsFrame);
				string label = $"seed {seed} depth {generator.DungeonDepth} ({generator.CurrentRealm.Id})";
				foreach (var plate in generator.Floor.Plates)
				foreach (var launcher in plate.Output.Targets.OfType<WallLauncher>())
				{
					launchers++;
					Vector3 muzzle = launcher.Shot.Muzzle.GlobalPosition;
					Vector3 toPlate = (plate.GlobalPosition - muzzle) with { Y = 0 };
					string at = $"{label}: launcher at {launcher.GlobalPosition.Snapped(.01f)}";
					if (!DungeonSurfaceFinish.IsMounted(launcher)) failures.Add($"{at} stays behind when its wall is cut");
					if (launcher.Shot.FireDirection.Dot(toPlate.Normalized()) < .999f)
						failures.Add($"{at} does not face its plate at {plate.GlobalPosition}");
					if (launcher.Shot.MeasureLane() < toPlate.Length())
					{
						var hit = launcher.GetWorld3D().DirectSpaceState.IntersectRay(
							PhysicsRayQueryParameters3D.Create(muzzle, muzzle + toPlate, WorldSight.Blockers));
						string blocker = hit.Count > 0 ? hit["collider"].As<Node>().GetParent().Name : "nothing";
						failures.Add($"{at} is blocked by {blocker} after {launcher.Shot.MeasureLane():F2} m of {toPlate.Length():F2} m");
					}
					// Wall decor hangs on the flat face recessed behind the wall's trim (Prop.WallInset, 0.17), where the
					// collision stays: a launcher's back may sit that far, or a deeper trim's, behind it but never stand proud.
					if (GapToWall(launcher) is var gap and (< -.3f or > .05f))
						failures.Add($"{at} has its back {gap:F3} off its wall");
				}
				failures.AddRange(PlatesOnGrates(generator, label));
				failures.AddRange(FloorContracts.PropOverlaps(generator).Select(overlap => $"{label}: {overlap}"));
				await generator.ToSignal(generator.GetTree(), SceneTree.SignalName.ProcessFrame);
			}
			// Many spike plates where the sewer's floors lay their grates.
			generator.TriggeredTrapChance = 0;
			generator.MinTraps = generator.MaxTraps = 8;
			for (ulong seed = 1; seed <= 3; seed++)
			{
				generator.Seed = seed;
				generator.DungeonDepth = 12;
				generator.GenerateMap(includeGameplay: true);
				failures.AddRange(PlatesOnGrates(generator, $"spike plates seed {seed} depth 12"));
				await generator.ToSignal(generator.GetTree(), SceneTree.SignalName.ProcessFrame);
			}
			AssertThat(failures).OverrideFailureMessage(string.Join("\n", failures)).IsEmpty();
			AssertInt(launchers).IsGreater(3);
		}
	}

	/// <summary>Plates whose tile holds a grate piece, anywhere in the floor cells the tile spans.</summary>
	private static IEnumerable<string> PlatesOnGrates(MapGenerator generator, string label)
	{
		var grid = generator.FloorGridMap;
		var offsets = Enumerable.Range(-TileSize / 2, TileSize + 1).ToArray();
		foreach (var plate in generator.Floor.Plates)
		{
			var center = (Vector3I)generator.Map.TileToWorld(generator.Map.WorldToTile(plate.GlobalPosition));
			string grate = offsets.SelectMany(dx => offsets.Select(dz => grid.GetCellItem(center + new Vector3I(dx, 0, dz))))
				.Where(item => item >= 0).Select(item => grid.MeshLibrary.GetItemName(item)).FirstOrDefault(name => name.Contains("grate"));
			if (grate != null) yield return $"{label}: a plate at {plate.GlobalPosition} lies over {grate}";
		}
	}

	/// <summary>
	/// How far the launcher's back stands off the wall behind it: rays from the back's middle row at muzzle height, at
	/// its middle and a quarter of its width to each side, the nearest wall hit counting. A launcher centred on a tile
	/// edge sits on the seam between two wall pieces, which a single ray through that seam would slip past.
	/// </summary>
	private static float GapToWall(WallLauncher launcher)
	{
		const float probe = .5f;
		Vector3 facing = launcher.Shot.FireDirection;
		var box = FloorContracts.MeshBounds(launcher) ?? new Aabb(launcher.GlobalPosition, Vector3.Zero);
		Vector3 muzzle = launcher.Shot.Muzzle.GlobalPosition;
		bool alongX = Mathf.Abs(facing.X) > Mathf.Abs(facing.Z);
		// The back face's middle at muzzle height: the box's extreme along -facing.
		float back = alongX ? (facing.X > 0 ? box.Position.X : box.End.X) : (facing.Z > 0 ? box.Position.Z : box.End.Z);
		Vector3 start = (alongX ? muzzle with { X = back } : muzzle with { Z = back }) + facing * probe;
		Vector3 side = alongX ? Vector3.Back * (box.Size.Z / 4) : Vector3.Right * (box.Size.X / 4);
		float nearest = float.PositiveInfinity;
		foreach (var from in new[] { start, start + side, start - side })
		{
			var hit = launcher.GetWorld3D().DirectSpaceState.IntersectRay(
				PhysicsRayQueryParameters3D.Create(from, from - facing * (probe + 1), WorldSight.Structure));
			if (hit.Count > 0) nearest = Mathf.Min(nearest, from.DistanceTo(hit["position"].AsVector3()) - probe);
		}
		return nearest;
	}

	[TestCase]
	public async Task LabyrinthProfileAcrossRealmsIsSealedSolvableAndHasCorridorLoot()
	{
		var profile = TestFactories.Load<FloorProfile>("res://scenes/levels/generators/floor_profiles/labyrinth.tres");
		var (runner, generator) = await TestFactories.LoadGenerator(profile);
		using (runner)
		{
			TestFactories.UseAuthoredRealms(generator);
			TestFactories.WireLootScenes(generator);
			generator.MinChests = 1;
			generator.MaxChests = 3;
			generator.MinLooseItems = 2;
			generator.MaxLooseItems = 4;

			var contracts = new FloorContracts();
			int totalCorridorLoot = 0;
			int totalLockedDoors = 0;
			var realmDepths = TestFactories.ThemeDepths;

			for (ulong seed = 1; seed <= 9; seed++)
			{
				generator.Seed = seed;
				generator.DungeonDepth = realmDepths[(seed - 1) % 3];
				string label = $"labyrinth seed {seed} depth {generator.DungeonDepth}";
				string failure = null;
				try { generator.GenerateMap(includeGameplay: true); }
				catch (System.InvalidOperationException error) { failure = error.Message; }
				if (failure != null)
				{
					contracts.Fail("generation", $"{label}: {failure}");
					continue;
				}

				string fullLabel = $"{label} ({generator.CurrentRealm.Id})";
				contracts.Check(generator, fullLabel);

				int secrets = generator.Floor.Doors.Count(d => d.Door.Secret?.IsSecret == true);
				if (secrets > 0) contracts.Fail("generation", $"{fullLabel}: unexpected {secrets} secret door(s)");

				var map = generator.Map;
				int deadEnds = 0;
				for (int x = 1; x < map.Width - 1; x++)
				for (int z = 1; z < map.Height - 1; z++)
					if (map.IsCorridor(x, z) && map.OpenNeighborCount(x, z) == 1) deadEnds++;
				if (deadEnds == 0) contracts.Fail("connectivity", $"{fullLabel}: labyrinth produced 0 dead ends");

				foreach (var node in generator.FloorContent.GetChildren().OfType<Node3D>())
				{
					if (node.IsQueuedForDeletion()) continue;
					if (node is not (LootableItem or PressurePlate or Chest)) continue;
					var tile = map.WorldToTile(node.GlobalPosition);
					if (map.IsCorridor(tile.X, tile.Y)) totalCorridorLoot++;
					if (node is Chest && !map.IsRoom(tile.X, tile.Y)) contracts.Fail("chests outside rooms", $"{fullLabel}: {node.Name} at {tile}");

					if (!TestFactories.IsLootReachable(generator.Floor, node))
						contracts.Fail("connectivity", $"{fullLabel}: {node.Name} at {tile} is unreachable");
				}

				// A mimic takes a chest's spot, so it waits in a room too.
				foreach (var mimic in generator.EnemySpawnPoints.Where(spawn => spawn.PersistentId.Contains(":chest:")))
				{
					var tile = map.WorldToTile(mimic.GlobalPosition);
					if (!map.IsRoom(tile.X, tile.Y)) contracts.Fail("chests outside rooms", $"{fullLabel}: mimic {mimic.PersistentId} at {tile}");
				}

				var lockedDoors = generator.Floor.Doors.Where(d => d.Door.Lock?.IsLocked == true).ToList();
				totalLockedDoors += lockedDoors.Count;
				string lockError = TestFactories.CheckKeyLockSolvability(generator, lockedDoors);
				if (lockError != null) contracts.Fail("connectivity", $"{fullLabel}: {lockError}");

				await generator.ToSignal(generator.GetTree(), SceneTree.SignalName.ProcessFrame);
			}

			contracts.AssertHeld();
			AssertInt(totalCorridorLoot).IsGreater(0);
			AssertInt(totalLockedDoors).IsGreater(0);
		}
	}

	[TestCase]
	public async Task LargeClusterProfileAcrossRealmsHoldsContracts()
	{
		var profile = TestFactories.Load<FloorProfile>("res://scenes/levels/generators/floor_profiles/cluster_large.tres");
		var (runner, generator) = await TestFactories.LoadGenerator(profile);
		using (runner)
		{
			TestFactories.UseAuthoredRealms(generator);
			TestFactories.WireLootScenes(generator);
			var contracts = new FloorContracts();
			var realmDepths = TestFactories.ThemeDepths;

			for (ulong seed = 1; seed <= 6; seed++)
			{
				generator.Seed = seed;
				generator.DungeonDepth = realmDepths[(seed - 1) % 3];
				string label = $"cluster_large seed {seed} depth {generator.DungeonDepth}";
				string failure = null;
				try { generator.GenerateMap(includeGameplay: seed <= 3); }
				catch (System.InvalidOperationException error) { failure = error.Message; }
				if (failure != null)
				{
					contracts.Fail("generation", $"{label}: {failure}");
					continue;
				}

				string fullLabel = $"{label} ({generator.CurrentRealm.Id})";
				contracts.Check(generator, fullLabel);

				await generator.ToSignal(generator.GetTree(), SceneTree.SignalName.ProcessFrame);
			}

			contracts.AssertHeld();
		}
	}

	/// <summary>
	/// The cathedral, cloister and mine plans keep every contract in every realm, each with its defining shape:
	/// cathedral and cloister floors are built around a room at their center, and mine tunnels make the walk from the
	/// arrival to the descent at least as long as the floor is wide.
	/// </summary>
	[TestCase]
	public async Task NewFloorPlansAcrossRealmsHoldContractsAndTheirShape()
	{
		var (runner, generator) = await TestFactories.LoadGenerator(TestFactories.CreateFloorProfile());
		using (runner)
		{
			TestFactories.UseAuthoredRealms(generator);
			TestFactories.WireLootScenes(generator);
			var contracts = new FloorContracts();
			var realmDepths = TestFactories.ThemeDepths;
			foreach (string plan in new[] { "cathedral", "cloister", "mines" })
			{
				generator.Profile = TestFactories.Load<FloorProfile>($"res://scenes/levels/generators/floor_profiles/{plan}.tres");
				for (ulong seed = 1; seed <= 3; seed++)
				{
					generator.Seed = seed;
					// The cathedral and cloister plans open in the Cathedral and the Sanctum, whose looks alone build their center rooms.
					generator.DungeonDepth = plan == "mines" ? realmDepths[seed - 1] : seed == 2 ? TestFactories.SanctumDepth : TestFactories.CathedralDepth;
					string label = $"{plan} seed {seed} depth {generator.DungeonDepth}";
					string failure = null;
					try { generator.GenerateMap(includeGameplay: seed == 1); }
					catch (System.InvalidOperationException error) { failure = error.Message; }
					if (failure != null)
					{
						contracts.Fail("generation", $"{label}: {failure}");
						continue;
					}

					string fullLabel = $"{label} ({generator.CurrentRealm.Id})";
					contracts.Check(generator, fullLabel);
					var map = generator.Map;
					var center = new Vector2I(map.Width / 2, map.Height / 2);
					if (plan is "cathedral" or "cloister" && !generator.Floor.Rooms.Any(room => room.Tiles.Contains(center)))
						contracts.Fail("generation", $"{fullLabel}: no room at the center of the floor");
					if (plan == "mines")
					{
						var descentRoom = generator.Floor.Rooms[generator.RoomRegionFor(generator.Floor.Descent)].Tiles.ToHashSet();
						int walk = WalkLength(map, map.WorldToTile(generator.Floor.Arrival.LandingPosition), descentRoom);
						if (walk < map.Width) contracts.Fail("connectivity", $"{fullLabel}: the walk to the descent's room is only {walk} tiles");
					}
					await generator.ToSignal(generator.GetTree(), SceneTree.SignalName.ProcessFrame);
				}
			}
			contracts.AssertHeld();
		}
	}

	/// <summary>
	/// Mines floors dig dead-end shafts that rails, carts and ore piles fill. With many secret doors, whose corridor side
	/// reads as a dead end too, nothing solid may end up in front of a doorway.
	/// </summary>
	[TestCase]
	public async Task SecretHeavyMinesFloorsKeepTheirDoorwaysClear()
	{
		var profile = (FloorProfile)TestFactories.Load<FloorProfile>("res://scenes/levels/generators/floor_profiles/mines.tres").Duplicate();
		profile.SecretDoorChanceOverride = .6f;
		profile.SecretDetectionOverride = TestFactories.Load<SecretDetectionProfile>("res://scenes/levels/access/proximity_detection.tres");
		var (runner, generator) = await TestFactories.LoadGenerator(profile);
		using (runner)
		{
			TestFactories.UseAuthoredRealms(generator);
			var contracts = new FloorContracts();
			await Sweep(generator, contracts, 20, seed => 16 + (uint)(seed % 4), "mines");
			contracts.AssertHeld();
			AssertInt(contracts.Secrets).IsGreater(0);
		}
	}

	/// <summary>Steps on the shortest walk from a tile into any of <paramref name="targets"/> that crosses no wall; -1 when none exists.</summary>
	private static int WalkLength(MapData map, Vector2I from, IReadOnlySet<Vector2I> targets)
	{
		var distance = new Dictionary<Vector2I, int> { [from] = 0 };
		var queue = new Queue<Vector2I>();
		queue.Enqueue(from);
		while (queue.Count > 0)
		{
			var tile = queue.Dequeue();
			if (targets.Contains(tile)) return distance[tile];
			foreach (var offset in MapData.CardinalOffsets)
			{
				var next = tile + offset;
				if (distance.ContainsKey(next) || !map.IsWithinBounds(next.X, next.Y) || !map.IsWalkable(next.X, next.Y)
					|| map.RequiresInteriorWall(tile.X, tile.Y, offset)) continue;
				distance[next] = distance[tile] + 1;
				queue.Enqueue(next);
			}
		}
		return -1;
	}

	/// <summary>
	/// Hallway floors keep every contract across the realms, and their entrance and exit sit at opposite ends of the
	/// main hallway, so the walk between them spans the floor. Between them the floors run in all four directions.
	/// </summary>
	[TestCase]
	public async Task HallwayProfileAcrossRealmsHoldsContractsAndSpansTheFloor()
	{
		var profile = TestFactories.Load<FloorProfile>("res://scenes/levels/generators/floor_profiles/hallway.tres");
		var (runner, generator) = await TestFactories.LoadGenerator(profile);
		using (runner)
		{
			TestFactories.UseAuthoredRealms(generator);
			TestFactories.WireLootScenes(generator);
			var contracts = new FloorContracts();
			var realmDepths = TestFactories.ThemeDepths;
			var directions = new HashSet<Vector2I>();

			for (ulong seed = 1; seed <= 12; seed++)
			{
				generator.Seed = seed;
				generator.DungeonDepth = realmDepths[(seed - 1) % 3];
				string label = $"hallway seed {seed} depth {generator.DungeonDepth}";
				string failure = null;
				try { generator.GenerateMap(includeGameplay: seed <= 3); }
				catch (System.InvalidOperationException error) { failure = error.Message; }
				if (failure != null)
				{
					contracts.Fail("generation", $"{label}: {failure}");
					continue;
				}

				string fullLabel = $"{label} ({generator.CurrentRealm.Id})";
				contracts.Check(generator, fullLabel);
				var map = generator.Map;
				var arrival = map.WorldToTile(generator.Floor.Arrival.GlobalPosition);
				var descent = map.WorldToTile(generator.Floor.Descent.GlobalPosition);
				var walk = descent - arrival;
				directions.Add(System.Math.Abs(walk.X) > System.Math.Abs(walk.Y) ? new(System.Math.Sign(walk.X), 0) : new(0, System.Math.Sign(walk.Y)));
				int span = System.Math.Max(System.Math.Abs(walk.X), System.Math.Abs(walk.Y));
				if (span < System.Math.Max(map.Width, map.Height) / 2)
					contracts.Fail("generation", $"{fullLabel}: entrance and exit only {span} tiles apart");

				await generator.ToSignal(generator.GetTree(), SceneTree.SignalName.ProcessFrame);
			}

			contracts.AssertHeld();
			AssertInt(directions.Count).IsEqual(4);
		}
	}

	[TestCase]
	public async Task BossProfileAcrossRealmsEnforcesBossCutVertexAndFit()
	{
		var profile = TestFactories.Load<FloorProfile>("res://scenes/levels/generators/floor_profiles/boss.tres");
		var (runner, level) = await TestFactories.LoadLevel(profile);
		using (runner)
		{
			var generator = level.MapGenerator;
			TestFactories.UseAuthoredRealms(generator);
			TestFactories.WireLootScenes(generator);
			generator.MobFactory = TestFactories.Load<MobFactory>(TestFactories.EncounterCatalogPath);
			var contracts = new FloorContracts();
			uint[] realmDepths = [TestFactories.GarrisonGatekeeperDepth, TestFactories.ThemeDepths[1], TestFactories.ThemeDepths[2]];
			int gatekeepersChecked = 0;

			for (ulong seed = 1; seed <= 9; seed++)
			{
				generator.Seed = seed;
				generator.DungeonDepth = realmDepths[(seed - 1) % 3];
				string label = $"boss seed {seed} depth {generator.DungeonDepth}";
				string failure = null;
				try { level.Generate(); }
				catch (System.InvalidOperationException error) { failure = error.Message; }
				if (failure != null)
				{
					contracts.Fail("generation", $"{label}: {failure}");
					continue;
				}

				string fullLabel = $"{label} ({generator.CurrentRealm.Id})";
				contracts.Check(generator, fullLabel);

				int secrets = generator.Floor.Doors.Count(d => d.Door.Secret?.IsSecret == true);
				if (secrets > 0) contracts.Fail("generation", $"{fullLabel}: unexpected {secrets} secret door(s)");

				var bossRoom = generator.Floor.Rooms.FirstOrDefault(r => r.SlotId == "boss");
				var exitRoom = generator.Floor.Rooms.FirstOrDefault(r => r.SlotId == "exit");
				if (bossRoom == null || !bossRoom.MustTraverse)
					contracts.Fail("generation", $"{fullLabel}: missing MustTraverse boss room");
				if (exitRoom == null || !exitRoom.ReserveAccess)
					contracts.Fail("generation", $"{fullLabel}: missing ReserveAccess exit room");

				if (bossRoom != null && (bossRoom.WayOut == null || bossRoom.Doors.Count < 2 || bossRoom.Doors.Any(door => door.Lock?.IsLocked == true)))
					contracts.Fail("generation", $"{fullLabel}: the boss room lacks a door to seal, or the access generator locked one");

				if (bossRoom != null && exitRoom != null && generator.Floor.Arrival != null)
				{
					int arrivalId = generator.RoomRegionFor(generator.Floor.Arrival);
					var arrivalTile = generator.Map.WorldToTile(generator.Floor.Arrival.GlobalPosition);
					foreach (var must in generator.Floor.Rooms.Where(r =>
						r.MustTraverse && r.Id != arrivalId && r.Id != exitRoom.Id))
					{
						var blocked = new HashSet<Vector2I>(must.Tiles.Count + must.ConnectorTiles.Count);
						foreach (var t in must.Tiles) blocked.Add(t);
						foreach (var c in must.ConnectorTiles) blocked.Add(c);
						var reached = AccessSolutionValidator.Reachable(generator.Map, arrivalTile, blocked);
						if (exitRoom.Tiles.Any(t => generator.Map.IsWalkable(t.X, t.Y) && reached.Contains(t)))
							contracts.Fail("connectivity", $"{fullLabel}: MustTraverse room {must.Id} ({must.SlotId}) bypassed");
					}
				}

				if (bossRoom != null && generator.Floor.GatekeeperSite is Transform3D site)
				{
					gatekeepersChecked++;
					int siteRoom = generator.Floor.RoomIdAt(site.Origin);
					if (siteRoom != bossRoom.Id && siteRoom != exitRoom?.Id)
						contracts.Fail("generation", $"{fullLabel}: gatekeeper placed outside the boss and exit rooms");
				}

				await generator.ToSignal(generator.GetTree(), SceneTree.SignalName.ProcessFrame);
			}

			contracts.AssertHeld();
			AssertInt(gatekeepersChecked).IsGreater(0);
		}
	}

	/// <summary>
	/// The shipped level's last floor of every realm, on two seeds each, from its realm's own plans. A gatekeeper floor
	/// builds from its boss profile: the gatekeeper waits in its realm's own room with its back to the far end, which the
	/// camera always sees, and the descent cannot be reached without passing through that room. The stairs down are the ones
	/// the realm below comes up by, so both ends of the flight match.
	/// </summary>
	[TestCase]
	public async Task ShippedLastFloorsGuardTheirDescentAndOpenIntoTheNextRealm()
	{
		var (runner, level) = await TestFactories.GenerateLevel(1, TestFactories.GarrisonGatekeeperDepth);
		using (runner)
		{
			var generator = level.MapGenerator;
			var contracts = new FloorContracts();
			var atlas = generator.Atlas;
			var lastDepths = atlas.Realms.Select(atlas.LastDepthOf).ToArray();
			int gatekeeperFloors = 0;
			var floors = lastDepths.SelectMany(depth => new[] { (Seed: 1UL, Depth: depth), (Seed: 2UL, Depth: depth) }).ToArray();
			for (int index = 0; index < floors.Length; index++)
			{
				var (seed, depth) = floors[index];
				// Let the previous floor's freed rooms go before the next one piles up.
				if (index > 0) await generator.ToSignal(generator.GetTree(), SceneTree.SignalName.ProcessFrame);
				if (index > 0 || level.Depth != depth)
				{
					level.ConfigureGeneration(new RunState(seed), depth, null, null);
					level.Generate();
				}
				string label = $"last floor seed {seed} depth {depth} ({generator.CurrentRealm.Id})";
				contracts.Check(generator, label);

				var floor = generator.Floor;
				string down = atlas.RealmAt(depth + 1).StairsDown?.Scenes[0].ResourcePath ?? "res://scenes/levels/stairs/stairs_down.tscn";
				if (depth == atlas.LastDepth)
				{
					if (floor.WorldAnchor == null || floor.Descent != null)
						contracts.Fail("generation", $"{label}: the final depth must place WorldAnchor instead of Descent");
				}
				else if (atlas.RealmAt(depth + 1) != generator.CurrentRealm && floor.Descent?.SceneFilePath != down && floor.Descent?.GetParent()?.SceneFilePath != down)
				{
					contracts.Fail("descent stairs", $"{label}: the stairs down are not the realm below's ({down})");
				}
				if (floor.Encounter?.GatekeeperId == null) continue;
				gatekeeperFloors++;

				var bossRoom = floor.Rooms.FirstOrDefault(r => r.SlotId == "boss");
				int descentRoom = generator.RoomRegionFor(floor.Goal);
				if (bossRoom == null || descentRoom < 0)
				{
					contracts.Fail("generation", $"{label}: no boss room or descent room");
					continue;
				}
				contracts.CheckGatekeepersCompany(generator, bossRoom, label);
				if (floor.GatekeeperSite is not Transform3D site)
					contracts.Fail("generation", $"{label}: no gatekeeper site");
				else
				{
					if (floor.RoomIdAt(site.Origin) != bossRoom.Id || bossRoom.TypeId != generator.CurrentRealm.GatekeeperRoom.Id)
						contracts.Fail("generation", $"{label}: the gatekeeper waits outside its realm's room (boss room {bossRoom.TypeId})");
					if ((-site.Basis.Z).Dot(new Vector3(1, 0, 1).Normalized()) <= .5f)
						contracts.Fail("generation", $"{label}: the gatekeeper's back is to the camera");
				}

				var blocked = bossRoom.Tiles.Concat(bossRoom.ConnectorTiles).ToHashSet();
				var reached = AccessSolutionValidator.Reachable(generator.Map, generator.Map.WorldToTile(floor.Arrival.GlobalPosition), blocked);
				if (floor.Rooms[descentRoom].Tiles.Any(reached.Contains))
					contracts.Fail("connectivity", $"{label}: the descent is reachable around the boss room");
			}
			contracts.AssertHeld();
			AssertInt(gatekeeperFloors).IsGreater(0);
		}
	}

	/// <summary>
	/// Garrison floors 2 to 4, the nest floor and the graveyard floors: residents move into their lairs first, each lair
	/// takes no other pack, nest or gatekeeper, and monsters that only reside never stand outside a lair.
	/// </summary>
	[TestCase]
	public async Task ResidentsKeepTheirLairsToThemselves()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using (runner)
		{
			var contracts = new FloorContracts();
			int residents = 0;
			for (ulong seed = 1; seed <= 6; seed++)
			{
				uint depth = 2 + (uint)((seed - 1) % 3);
				TestFactories.Regenerate(level, seed, depth);
				contracts.CheckLairs(level.MapGenerator, $"seed {seed} depth {depth}");
				contracts.CheckProps(level.MapGenerator, $"seed {seed} depth {depth}");
				residents += level.Floor.Lairs.Count;
				await TestFactories.AwaitPhysicsFrames(runner, 1);
			}
			contracts.AssertHeld();
			AssertInt(residents).IsGreater(0);
		}
	}

	/// <summary>
	/// One whole run, every depth of every realm with its gameplay content, which the wider sweeps leave out for speed: no
	/// prop stands in another, and the run held every kind of prop the check knows.
	/// </summary>
	[TestCase]
	public async Task AWholeRunKeepsItsPropsApart()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using (runner)
		{
			var generator = level.MapGenerator;
			var contracts = new FloorContracts();
			// A run with docks, which only some runs' lakes have.
			var run = new RunState(7);
			for (uint depth = 1; depth <= generator.Atlas.Realms.Sum(realm => realm.FloorCount); depth++)
			{
				level.ConfigureGeneration(run, depth, null, null);
				ResourceCacheGuard.Settle();
				generator.GenerateMap(includeGameplay: true);
				contracts.CheckProps(generator, $"depth {depth}");
				await generator.ToSignal(generator.GetTree(), SceneTree.SignalName.ProcessFrame);
			}
			contracts.AssertHeld();
			AssertArray(contracts.PropKinds.Order().ToArray())
				.ContainsExactly("Chest", "Docks", "Fountain", "IslandProps", "Nest", "Plate", "Shopkeeper");
		}
	}

	private static async Task Sweep(MapGenerator generator, FloorContracts contracts, int seeds, System.Func<ulong, uint> depth,
		string config = "")
	{
		for (ulong seed = 1; seed <= (ulong)seeds; seed++)
		{
			generator.Seed = seed;
			generator.DungeonDepth = depth(seed);
			string label = $"{config} seed {seed} depth {generator.DungeonDepth}".TrimStart();
			string failure = null;
			try { generator.GenerateMap(includeGameplay: false); }
			catch (System.InvalidOperationException error) { failure = error.Message; }
			if (failure != null) contracts.Fail("generation", $"{label}: {failure}");
			else contracts.Check(generator, $"{label} ({generator.CurrentRealm.Id})");
			// GenerateMap queue-frees the previous floor's rooms; let them go before the next one piles up.
			await generator.ToSignal(generator.GetTree(), SceneTree.SignalName.ProcessFrame);
		}
	}

	/// <summary>Seed-labelled failures per contract, collected over a sweep and asserted together.</summary>
	internal sealed class FloorContracts
	{
		private readonly Dictionary<string, List<string>> _failures = new()
		{
			["generation"] = [], ["wall gaps"] = [], ["overlapping wall pieces"] = [], ["doorway frames overlapping walls"] = [],
			["connectivity"] = [], ["doors outside their doorways"] = [], ["solid corridor props in doorways"] = [],
			["corridor wall props off their wall"] = [], ["pipes off plain wall"] = [], ["descent stairs"] = [], ["walls outside their motifs"] = [],
			["gatekeeper's company"] = [], ["lairs"] = [], ["chests outside rooms"] = [], ["props inside other props"] = [],
		};

		public int Doors { get; private set; }
		public int Frames { get; private set; }
		public int Secrets { get; private set; }
		public int Pipes { get; private set; }
		/// <summary>The kinds of placed prop <see cref="CheckProps"/> has inspected.</summary>
		public HashSet<string> PropKinds { get; } = [];
		/// <summary>The ninths of the map, three across and three deep, that some floor's arrival lay in.</summary>
		public HashSet<Vector2I> ArrivalRegions { get; } = [];

		public void Check(MapGenerator generator, string label)
		{
			var grid = generator.WallGridMap;
			int frameItem = grid.MeshLibrary.FindItemByName("wall"); // the 4x1 footprint of doors, frames and disguises
			var frames = generator.FloorContent.GetChildren().OfType<Room>()
				.SelectMany(room => room.FramedEdges.Select(edge => ((Vector3I)grid.ToLocal(room.ToGlobal(edge.Center)), edge.Horizontal)))
				.ToList();
			Frames += frames.Count;
			var arrival = generator.Map.WorldToTile(generator.Floor.Arrival.GlobalPosition);
			ArrivalRegions.Add(new(arrival.X * 3 / generator.Map.Width, arrival.Y * 3 / generator.Map.Height));
			Secrets += generator.Floor.Doors.Count(pair => pair.Door.Secret?.IsSecret == true);

			foreach (string gap in WallGaps(generator, frames, frameItem)) _failures["wall gaps"].Add($"{label}: {gap}");
			string overlap = WallFootprints.FindOverlap(grid);
			if (overlap != "") _failures["overlapping wall pieces"].Add($"{label}: {overlap}");
			var itemCache = new Dictionary<int, (Aabb Bounds, string Name)>();
			var cells = new List<(Vector3I Cell, int Item, int Orientation)>();
			var cellBuckets = new Dictionary<Vector2I, List<int>>();
			foreach (Vector3I cell in grid.GetUsedCells())
			{
				int item = grid.GetCellItem(cell), orientation = grid.GetCellItemOrientation(cell);
				var (local, _) = WallFootprints.GetItemInfo(grid.MeshLibrary, item, itemCache);
				int idx = cells.Count;
				cells.Add((cell, item, orientation));
				WallFootprints.AddToBuckets(cellBuckets, WallFootprints.FootprintWorld(local, orientation, cell), idx);
			}
			var frameInfo = WallFootprints.GetItemInfo(grid.MeshLibrary, frameItem, itemCache);
			var seen = new HashSet<int>();
			foreach (var (center, horizontal) in frames)
			{
				int facing = horizontal ? GridTurns.Turn0 : GridTurns.Turn90;
				var frameBounds = WallFootprints.FootprintWorld(frameInfo.Bounds, facing, center);
				foreach (int idx in WallFootprints.QueryBuckets(cellBuckets, frameBounds, seen))
				{
					var w = cells[idx];
					var wallInfo = itemCache[w.Item];
					if (WallFootprints.PiecesOverlap(frameInfo.Bounds, frameInfo.Name, facing, center, wallInfo.Bounds, wallInfo.Name, w.Orientation, w.Cell))
						_failures["doorway frames overlapping walls"].Add($"{label}: doorway {center} overlaps wall {w.Cell}");
				}
			}
			var laid = cells.Select(cell => itemCache[cell.Item].Name).ToHashSet();
			foreach (string failure in WallsOutsideTheirMotifs(generator, laid)) _failures["walls outside their motifs"].Add($"{label}: {failure}");
			foreach (string failure in TestFactories.ConnectivityFailures(generator)) _failures["connectivity"].Add($"{label}: {failure}");
			foreach (string failure in MisplacedDoors(generator)) _failures["doors outside their doorways"].Add($"{label}: {failure}");
			if (generator.GetNodeOrNull<Node3D>("CorridorProps") is { } corridorProps)
			{
				foreach (string failure in PropsInDoorways(generator.Map, corridorProps))
					_failures["solid corridor props in doorways"].Add($"{label}: {failure}");
				foreach (string failure in WallPropsOffTheirWall(generator, corridorProps))
					_failures["corridor wall props off their wall"].Add($"{label}: {failure}");
			}
			foreach (string failure in PipesOffPlainWall(generator)) _failures["pipes off plain wall"].Add($"{label}: {failure}");
			CheckLairs(generator, label);
			CheckProps(generator, label);
		}

		/// <summary>No chest, fountain, keeper, nest, trap plate or island prop stands in another prop or in a wall.</summary>
		public void CheckProps(MapGenerator generator, string label)
		{
			foreach (string failure in PropOverlaps(generator, PropKinds)) _failures["props inside other props"].Add($"{label}: {failure}");
		}

		/// <summary>
		/// Every resident stands in its lair, no other pack, nest, gatekeeper or escort stands in a lair (a chest's mimic
		/// may), and a monster that only residing packs hold stands in a lair. Floors generated without monsters hold.
		/// </summary>
		public void CheckLairs(MapGenerator generator, string label)
		{
			var floor = generator.Floor;
			var packs = (generator.MobFactory as EncounterCatalog)?.Packs.Where(pack => pack != null).ToArray() ?? [];
			var residentOnly = packs.Where(pack => pack.Residence == PackResidence.Resides).SelectMany(pack => pack.Members)
				.Except(packs.Where(pack => pack.Residence != PackResidence.Resides).SelectMany(pack => pack.Members)).ToHashSet();
			foreach (var spawn in generator.EnemySpawnPoints)
			{
				int room = floor.RoomIdAt(spawn.GlobalPosition);
				string id = spawn.PersistentId;
				string pack = floor.Lairs.Values.FirstOrDefault(resident => id.StartsWith(resident + ":"));
				bool encounter = id.Contains(":pack:") || id.Contains(":gatekeeper");
				if (pack != null && floor.Lairs.GetValueOrDefault(room) != pack) _failures["lairs"].Add($"{label}: resident {id} stands in room {room}, outside its lair");
				else if (pack == null && encounter && floor.Lairs.TryGetValue(room, out string resident))
					_failures["lairs"].Add($"{label}: {id} stands in room {room}, the lair of {resident}");
				else if (pack == null && residentOnly.Contains(spawn.Scenes[0].ResourcePath))
					_failures["lairs"].Add($"{label}: {id} only resides, but stands outside a lair");
			}
		}

		/// <summary>
		/// The gatekeeper's whole escort is in its room and nobody else but a chest's mimic, and its statues guard the way to
		/// it from both sides, clear of its arena.
		/// </summary>
		public void CheckGatekeepersCompany(MapGenerator generator, RoomRegion bossRoom, string label)
		{
			const string contract = "gatekeeper's company";
			var floor = generator.Floor;
			var company = TestFactories.GatekeeperEscort(generator);
			int expected = EncounterCatalog.EscortOf(floor.Encounter.Gatekeeper).Length;
			if (company.Length != expected) Fail(contract, $"{label}: {company.Length} of its {expected} escorts found space");
			float arena = floor.Encounter.GatekeeperFit.MinimumClearance;
			if (company.Any(spawn => spawn.Scenes[0].ResourcePath.EndsWith("_statue.tscn")
				&& spawn.GlobalPosition.HorizontalDistanceTo(floor.GatekeeperSpawn.GlobalPosition) <= arena + 1))
				Fail(contract, $"{label}: its statues found no posts away from it");
			foreach (var spawn in generator.EnemySpawnPoints.Where(spawn => spawn != floor.GatekeeperSpawn && !spawn.PersistentId.Contains(":chest:")))
			{
				bool inside = bossRoom.Tiles.Contains(generator.Map.WorldToTile(spawn.GlobalPosition));
				if (inside != company.Contains(spawn))
					Fail(contract, $"{label}: {spawn.PersistentId} stands {(inside ? "in" : "outside")} the gatekeeper's room");
			}
		}

		public void Fail(string contract, string failure) => _failures[contract].Add(failure);

		/// <summary>
		/// Every room's walls suit the motifs it was built with, and the floor
		/// shows no piece that only a corridor family it does not carry would lay, such as crystal accents before the
		/// crystals or moss on the sewer's first floors. Room walls share the floor's wall grid, so pieces of the rooms'
		/// own families do not count.
		/// </summary>
		private static IEnumerable<string> WallsOutsideTheirMotifs(MapGenerator generator, IReadOnlySet<string> laid)
		{
			var place = generator.CurrentPlace;
			if (place == null) yield break;
			var rooms = generator.FloorContent.GetChildren().OfType<Room>().Where(room => room.Walls != null && !room.IsQueuedForDeletion()).ToList();
			foreach (var room in rooms)
			{
				if (!WorldTag.Suits(room.Walls.Motifs, place.Motifs))
					yield return $"{room.Name} is walled in {room.Walls.Id} on a floor carrying [{string.Join(", ", place.Motifs)}]";
			}
			var corridors = generator.CurrentRealm.Corridors;
			var family = corridors.WallsFor(place.Motifs);
			var foreign = corridors.MotifWalls.Append(corridors.Walls).Where(style => style != null && style != family)
				.SelectMany(style => style.PieceNames).Except(family.PieceNames).Except(rooms.SelectMany(room => room.Walls.PieceNames)).ToHashSet();
			foreach (string name in laid.Where(foreign.Contains))
				yield return $"wall piece {name} belongs to a corridor family the floor does not carry ([{string.Join(", ", place.Motifs)}], corridors in {family.Id})";
		}

		public void AssertHeld()
		{
			string report = string.Join("\n", _failures.Where(pair => pair.Value.Count > 0)
				.Select(pair => $"{pair.Key} ({pair.Value.Count}):\n  " + string.Join("\n  ", pair.Value)));
			AssertString(report).OverrideFailureMessage(report == "" ? "contracts held" : report).IsEmpty();
		}

		/// <summary>Every registered room door stands in the wall gap of a single-direction doorway that opens onto a corridor, facing along it.</summary>
		private IEnumerable<string> MisplacedDoors(MapGenerator generator)
		{
			MapData map = generator.Map;
			foreach (var (door, connector) in generator.Floor.Doors)
			{
				Doors++;
				var directions = map.GetConnectorDirections(connector.X, connector.Y);
				if (directions.Count != 1)
				{
					yield return $"door at connector {connector} has {directions.Count} doorway directions";
					continue;
				}
				var direction = directions[0];
				var outside = connector + direction;
				if (!map.IsWithinBounds(outside.X, outside.Y) || !map.IsPassage(outside.X, outside.Y))
					yield return $"door at connector {connector} does not open onto a corridor";
				Vector3 edge = map.TileToWorld(connector) + new Vector3(direction.X, 0, direction.Y) * (TileSize / 2f);
				float turn = Mathf.AngleDifference(door.GlobalRotation.Y, Mathf.DegToRad(MapData.FacingYaw(direction)));
				if (door.GlobalPosition.DistanceTo(edge) > .01f || Mathf.Abs(turn) > .01f)
					yield return $"door at {door.GlobalPosition} does not stand in its doorway's gap at {edge} facing {direction}";
			}
		}

		/// <summary>
		/// Corridor props whose collision stands in a doorway's approach: the strip a body crosses on the corridor side to
		/// pass through, an opening wide and a body deep. Secret doors count: a found secret room must stay enterable.
		/// </summary>
		private static IEnumerable<string> PropsInDoorways(MapData map, Node3D corridorProps)
		{
			const float halfWidth = .9f, depth = 1.2f;
			var approaches = new List<(Vector2I Connector, Rect2 Area)>();
			for (int x = 0; x < map.Width; x++)
			for (int z = 0; z < map.Height; z++)
			{
				if (!map.IsConnector(x, z)) continue;
				var connector = new Vector2I(x, z);
				foreach (var direction in map.GetConnectorDirections(x, z))
				{
					var outside = connector + direction;
					if (!map.IsWithinBounds(outside.X, outside.Y) || !map.IsPassage(outside.X, outside.Y)) continue;
					Vector3 edge = map.TileToWorld(connector) + new Vector3(direction.X, 0, direction.Y) * (TileSize / 2f);
					var near = new Vector2(edge.X, edge.Z);
					var far = near + new Vector2(direction.X, direction.Y) * depth;
					var across = new Vector2(Mathf.Abs(direction.Y), Mathf.Abs(direction.X)) * halfWidth;
					approaches.Add((connector, new Rect2(near - across, Vector2.Zero).Expand(near + across).Expand(far - across).Expand(far + across)));
				}
			}
			foreach (var prop in corridorProps.GetChildren().OfType<Node3D>())
			foreach (var shape in prop.FindChildren("*", nameof(CollisionShape3D), true, false).OfType<CollisionShape3D>())
			{
				if (shape.Disabled || shape.Shape == null || shape.GetParent() is not StaticBody3D) continue;
				var box = shape.GlobalTransform * shape.Shape.GetDebugMesh().GetAabb();
				var area = new Rect2(box.Position.X, box.Position.Z, box.Size.X, box.Size.Z);
				foreach (var (connector, approach) in approaches.Where(entry => entry.Area.Intersects(area)))
					yield return $"{prop.GetMeta("prop_id", prop.Name)} at {prop.GlobalPosition} stands in the doorway at connector {connector}";
			}
		}

		/// <summary>
		/// Wall-mounted corridor props whose visible back is not on the wall's mounting face, 0.27 to 0.36 from the wall
		/// line: pushed out by base rubble or a deeper neighbouring piece, or sunk into the wall.
		/// </summary>
		private static IEnumerable<string> WallPropsOffTheirWall(MapGenerator generator, Node3D corridorProps)
		{
			var wallProps = (generator.CurrentRealm?.Corridors?.Steps ?? []).Where(step => step != null)
				.SelectMany(step => step.Content).Where(prop => prop?.Mount == PropMount.Wall).Select(prop => prop.Id).ToHashSet();
			foreach (var node in corridorProps.GetChildren().OfType<Node3D>())
			{
				if (!wallProps.Contains(node.GetMeta("prop_id", "").AsString())) continue;
				Vector3 facing = node.GlobalTransform.Basis.Z.Normalized();
				if (Mathf.Max(Mathf.Abs(facing.X), Mathf.Abs(facing.Z)) < .999f || MeshBounds(node) is not Aabb box) continue;
				// Models may sit off their origin and carry authored turns (banners hang in front of theirs, facing -Z), so the
				// visible mesh picks the tile and its back is measured from the nearer of that tile's two walls across the
				// facing axis. The tile's edges along the wall are open corridor, which a wide prop's ends may come close to.
				Vector3 center = generator.Map.TileToWorld(generator.Map.WorldToTile(box.GetCenter()));
				float half = TileSize / 2f;
				float offset = (Mathf.Abs(facing.X) > Mathf.Abs(facing.Z)
					? new[] { box.Position.X - (center.X - half), center.X + half - box.End.X }
					: new[] { box.Position.Z - (center.Z - half), center.Z + half - box.End.Z }).MinBy(Mathf.Abs);
				if (offset < .27f || offset > .36f)
					yield return $"{node.GetMeta("prop_id")} at {node.GlobalPosition} has its back {offset:F3} from the wall line";
			}
		}

		/// <summary>Pipes (<see cref="Prop.NeedsPlainWall"/>) with a junction's post or seam behind them on the finished floor.</summary>
		private IEnumerable<string> PipesOffPlainWall(MapGenerator generator)
		{
			MountSpan[] MountsAt(Vector2I tile, Vector2I outward) =>
				WallFootprints.MeasureEdge(generator.WallGridMap, WallStyle.EdgeCell(tile, outward), -outward, TileSize).Mounts;
			foreach (var node in generator.FloorContent.GetChildren().OfType<Room>().Where(room => !room.IsQueuedForDeletion())
				.SelectMany(room => room.GetNode("Props").GetChildren()).OfType<Node3D>())
			{
				if (node.GetMeta("prop_id", "").AsString() is not ("pipe_outlet" or "pipe_run" or "valve") || MeshBounds(node) is not Aabb box) continue;
				Pipes++;
				if (!RoomBlueprint.HasWallSupport(box, WallRun.Behind(box, node.GlobalTransform.Basis.Z.Normalized()), MountsAt))
					yield return $"{node.GetMeta("prop_id")} at {node.GlobalPosition}";
			}
		}

		/// <summary>
		/// Every prop placed on the finished floor whose meshes reach into another prop's, or whose collision reaches
		/// into a wall. Measured from the meshes' own convex outlines, not from the boxes generation spaces props by. What
		/// lies flat enough to walk over (rugs, litter) may lie under a prop. Adds the kinds it measured to <paramref name="kinds"/>.
		/// </summary>
		internal static List<string> PropOverlaps(MapGenerator generator, HashSet<string> kinds = null)
		{
			const float tolerance = -.01f;
			var content = generator.FloorContent.GetChildren().Where(node => !node.IsQueuedForDeletion()).ToList();
			var placed = content.Where(node => node is Chest or Fountain or Shopkeeper)
				.Concat(content.Where(node => node.Name == "IslandProps" || node.Name == "Docks").SelectMany(root => root.GetChildren()))
				.Cast<Node3D>()
				// A keeper's meshes rest with the arms spread, unlike the pose they stand in, so their body counts instead.
				.Select(node =>
				{
					List<SolidOutline> solids = [.. CollisionOutlines.FromStaticBodies(node, node.GlobalTransform)];
					return (Node: node, Shapes: node is Shopkeeper ? solids : MeshOutlines(node), Solids: solids);
				}).ToList();
			// A plate's spikes rest below the floor and shoot up through everything standing on it.
			placed.AddRange(generator.Floor.Plates.Select(plate => ((Node3D)plate, MeshOutlines(plate)
				.Select(shape => shape with { Bottom = 0, Top = ClearanceGrid.MaximumBlockingHeight }).ToList(), new List<SolidOutline>())));
			// Nests spawn later, so their scene's body is measured where it will stand.
			foreach (var spawn in generator.EnemySpawnPoints.Where(spawn => spawn.PersistentId.EndsWith(":nest")))
			{
				var nest = spawn.Scenes[0].Instantiate<Node3D>();
				List<SolidOutline> body = [.. CollisionOutlines.FromStaticBodies(nest, spawn.GlobalTransform)];
				nest.Free();
				placed.Add((spawn, body, body));
			}
			if (placed.Count == 0) return [];
			kinds?.UnionWith(placed.Where(prop => prop.Shapes.Count > 0).Select(prop => prop.Node switch
			{
				Chest => "Chest", Fountain => "Fountain", Shopkeeper => "Shopkeeper", PressurePlate => "Plate", SpawnPoint => "Nest",
				_ => prop.Node.GetParent().Name.ToString(),
			}));

			var furnishings = content.OfType<Room>().Append(generator.GetNodeOrNull("CorridorProps")).Where(root => root != null)
				.SelectMany(root => root.FindChildren("*", "", true, false)).OfType<Node3D>()
				.Where(node => node.HasMeta("prop_id") || node is Door).ToList();
			var walls = CollisionOutlines.FromGridMap(generator.WallGridMap, Transform3D.Identity).ToList();
			var measured = new Dictionary<Node3D, List<SolidOutline>>();
			var failures = new List<string>();
			for (int index = 0; index < placed.Count; index++)
			{
				var (node, shapes, solids) = placed[index];
				// No prop reaches farther than this from its origin; measuring the rest of the floor would only take time.
				foreach (var other in furnishings.Where(other => other.GlobalPosition.HorizontalDistanceTo(node.GlobalPosition) < 8))
				{
					if (!measured.TryGetValue(other, out var shape)) measured[other] = shape = MeshOutlines(other);
					if (Overlap(shapes, shape)) failures.Add($"{Describe(node)} stands in {Describe(other)}");
				}
				foreach (var (other, shape, _) in placed.Skip(index + 1))
					if (Overlap(shapes, shape)) failures.Add($"{Describe(node)} stands in {Describe(other)}");
				if (Overlap(solids, walls)) failures.Add($"{Describe(node)} stands in a wall");
			}
			return failures;

			static bool Overlap(List<SolidOutline> first, List<SolidOutline> second) => first.Any(a => second.Any(b =>
				a.Top > ClearanceGrid.MinimumBlockingHeight && b.Top > ClearanceGrid.MinimumBlockingHeight
				&& a.Bottom < b.Top && b.Bottom < a.Top && CollisionOutlines.Overlap(a.Polygon, b.Polygon, tolerance)));

			static string Describe(Node3D node) => $"{node.GetMeta("prop_id", node.Name)} at {node.GlobalPosition.Snapped(.01f)}";
		}

		private static readonly Dictionary<ulong, Vector3[]> _meshPoints = [];

		/// <summary>The convex floor outline and height range of every mesh under <paramref name="root"/> but effects. Hidden ones
		/// count: plates and exploration-gated props only show once their tile is discovered.</summary>
		private static List<SolidOutline> MeshOutlines(Node3D root)
		{
			var outlines = new List<SolidOutline>();
			foreach (var mesh in root.FindChildren("*", nameof(MeshInstance3D), true, false).OfType<MeshInstance3D>())
			{
				if (mesh.Mesh == null || (mesh.Layers & ~VisualHelper.EffectsRenderLayer) == 0) continue;
				if (!_meshPoints.TryGetValue(mesh.Mesh.GetRid().Id, out var points))
					_meshPoints[mesh.Mesh.GetRid().Id] = points = [.. mesh.Mesh.GetFaces().Distinct()];
				if (points.Length == 0) continue;
				var outline = CollisionOutlines.FromPoints(points, mesh.GlobalTransform);
				if (outline.Polygon.Length >= 3) outlines.Add(outline);
			}
			return outlines;
		}

		/// <summary>The world bounds of every mesh under <paramref name="root"/>, null without meshes.</summary>
		internal static Aabb? MeshBounds(Node root)
		{
			Aabb? bounds = null;
			foreach (var mesh in root.FindChildren("*", nameof(MeshInstance3D), true, false).OfType<MeshInstance3D>())
			{
				if (mesh.Mesh == null) continue;
				var box = mesh.GlobalTransform * mesh.GetAabb();
				bounds = bounds?.Merge(box) ?? box;
			}
			return bounds;
		}

		/// <summary>
		/// Edges that must be sealed but are not fully covered: walkable tiles facing void, and room/corridor contacts no
		/// connector sanctions (<see cref="MapData.RequiresInteriorWall"/>). A doorway frame seals the half unit where a
		/// perpendicular wall meets its end.
		/// </summary>
		private static List<string> WallGaps(MapGenerator generator, List<(Vector3I Center, bool Horizontal)> frames, int frameItem)
		{
			var gaps = new List<string>();
			MapData map = generator.Map;
			var library = generator.WallGridMap.MeshLibrary;
			List<Aabb> wallBoxes = WallFootprints.Collect(generator.WallGridMap);
			Aabb frameBounds = WallFootprints.MeshBounds(library, frameItem);
			foreach (var (center, horizontal) in frames)
				wallBoxes.Add(WallFootprints.FootprintWorld(frameBounds, horizontal ? GridTurns.Turn0 : GridTurns.Turn90, center));

			var boxBuckets = new Dictionary<Vector2I, List<int>>();
			for (int i = 0; i < wallBoxes.Count; i++)
				WallFootprints.AddToBuckets(boxBuckets, wallBoxes[i], i);
			var seen = new HashSet<int>();
			var localBoxes = new List<Aabb>();

			var directions = new (int Dx, int Dz, string Name)[] { (0, -1, "N"), (0, 1, "S"), (-1, 0, "W"), (1, 0, "E") };
			for (int x = 0; x < map.Width; x++)
			for (int z = 0; z < map.Height; z++)
			{
				if (!map.IsExplorable(x, z)) continue;
				float cx = (x - map.Width / 2) * TileSize;
				float cz = (z - map.Height / 2) * TileSize;
				foreach (var (dx, dz, name) in directions)
				{
					if (!map.HasWallToward(x, z, new Vector2I(dx, dz))) continue;
					bool horizontal = dz != 0;
					float line = horizontal ? cz + dz * (TileSize / 2f) : cx + dx * (TileSize / 2f);
					float from = (horizontal ? cx : cz) - TileSize / 2f;
					var query = horizontal
						? new Aabb(new Vector3(from, -10f, line - WallFootprints.Eps), new Vector3(TileSize, 20f, WallFootprints.Eps * 2f))
						: new Aabb(new Vector3(line - WallFootprints.Eps, -10f, from), new Vector3(WallFootprints.Eps * 2f, 20f, TileSize));
					localBoxes.Clear();
					foreach (int i in WallFootprints.QueryBuckets(boxBuckets, query, seen))
						localBoxes.Add(wallBoxes[i]);
					if (!WallFootprints.EdgeFullyCovered(localBoxes, horizontal, line, from, from + TileSize))
						gaps.Add($"tile=({x},{z}) edge={name} span=[{from:0.#},{from + TileSize:0.#}]");
				}
			}
			return gaps;
		}
	}
}
