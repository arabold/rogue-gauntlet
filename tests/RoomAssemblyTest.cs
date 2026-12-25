namespace RogueGauntlet.Tests;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Rooms, as each realm assembles them, keep their doorways connected, their props apart and their choices reproducible.</summary>
[TestSuite, RequireGodotRuntime]
public class RoomAssemblyTest
{
	private const string Levels = "res://scenes/levels/";

	/// <summary>The room type of a "realm/room" case name: "garrison/hall", "sewer/prison".</summary>
	private static RoomType Load(string name) => TestFactories.Load<RoomType>($"{Levels}rooms/room_types/{name.Split('/').Last()}.tres");

	/// <summary>Assembles a "realm/room" case as that realm would.</summary>
	private static RoomAssemblyOptions In(string name, int floor = RoomAssemblyOptions.Seeded) => new() { Look = TestFactories.Look(name.Split('/')[0]), Floor = floor };

	/// <summary>Every room type: the pool's, the realm schedules' headlines, the floor plans' and the boss room.</summary>
	private static IEnumerable<RoomType> RoomTypes() =>
		DebugCatalog.Resources<RoomType>($"{Levels}rooms/room_types").Select(entry => entry.Resource);

	/// <summary>With the same wall accents every attempt, this seed left too few mounts for the two torches.</summary>
	[TestCase]
	public void SewerGatekeeperHallFitsRequiredLightsWithEitherDoorCount()
	{
		var hall = Load("gatekeeper_hall");
		foreach (int count in new[] { 1, 2 })
		{
			var room = RoomAssembler.Build(hall, 39595, In("sewer/gatekeeper_hall") with { MinDoorways = count, MaxDoorways = count });
			try
			{
				AssertInt(room.Doorways.Count).IsEqual(count);
				AssertBool(room.IsAcceptable).IsTrue();
			}
			finally { room.Room.Free(); }
		}
	}

	[TestCase]
	public void AFailedFitRedrawsOnlyTheRandomSlot()
	{
		using var hall = (RoomType)Load("hall").Duplicate();
		hall.MaxPerFloor = 0;
		using var cramped = (RoomType)hall.Duplicate();
		cramped.Id = "cramped";
		cramped.Shapes = [new RectangleShape { MinimumSize = Vector2I.One, MaximumSize = Vector2I.One }];
		using var pool = new RoomPool { Rooms = [cramped, hall] };
		using var rng = new RandomNumberGenerator { Seed = 42 };
		var options = In("garrison/hall") with { MinDoorways = 2, MaxDoorways = 2 };
		// A single tile cannot fit two separated doorways. The explicit request must still fail.
		bool rejected = false;
		try { pool.CreateFrom(cramped, rng, options).Free(); }
		catch (RoomFitException) { rejected = true; }
		AssertBool(rejected).IsTrue();
		// The balance score always chooses the unused room first.
		var cluster = pool.CreateStandardRoom(rng, def => def == cramped ? 0 : 2, options);
		try { AssertBool(cluster.Definition == hall).IsTrue(); }
		finally { cluster.Free(); }
	}

	[TestCase]
	public void AThreeDoorBranchCannotDrawATwoDoorWalkway()
	{
		var walkway = Load("fenced_walkway");
		var hall = Load("hall");
		using var pool = new RoomPool { Rooms = [walkway, hall] };
		using var rng = new RandomNumberGenerator { Seed = 1 };
		var options = In("garrison/hall") with { MinDoorways = 3, MaxDoorways = 3 };
		// The only compatible room has already hit its soft per-floor cap.
		var cluster = pool.CreateStandardRoom(rng, def => def == hall ? hall.MaxPerFloor : 0, options);
		try
		{
			AssertBool(cluster.Definition == hall).IsTrue();
			AssertInt(RoomCluster.GetExternalConnectors(cluster.Map).Count).IsEqual(3);
		}
		finally { cluster.Free(); }
	}

	/// <summary>
	/// Every room type, the pool and every realm with its corridor tiles validate; validation recurses into their styles,
	/// steps and props.
	/// </summary>
	[TestCase]
	public void EveryRoomAndRealmDefinitionValidates()
	{
		var pool = TestFactories.RoomPool();
		var errors = RoomTypes().Concat(pool.AllDefinitions).Distinct().SelectMany(type => type.Validate()).ToList();
		foreach (var realm in TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath).Realms)
		{
			errors.AddRange(realm.Validate());
			if (realm.Corridors != null) errors.AddRange(realm.Corridors.Validate());
		}
		AssertArray(errors.ToArray()).IsEmpty();
	}

	/// <summary>
	/// A wall style naming a motif builds only on floors carrying it and takes its turn there; a look left with only motif
	/// styles fails validation, so a floor without the motif can always build the room.
	/// </summary>
	[TestCase]
	public void MotifWallStylesBuildOnlyOnFloorsCarryingTheirMotif()
	{
		var jungle = TestFactories.Look("jungle");
		var worked = TestFactories.Motif("worked");
		var type = Load("timbered_mine");
		bool builtWorked = false;
		for (ulong seed = 1; seed <= 12; seed++)
		foreach (var motifs in new[] { new HashSet<WorldTag>(), new HashSet<WorldTag> { worked } })
		{
			var blueprint = RoomAssembler.Build(type, seed, new RoomAssemblyOptions { Furnish = false, Look = jungle, Motifs = motifs });
			try
			{
				var walls = blueprint.Room.Walls;
				AssertBool(WorldTag.Suits(walls.Motifs, motifs)).OverrideFailureMessage($"seed {seed} [{string.Join(",", motifs)}]: {walls.Id}").IsTrue();
				builtWorked |= walls.Motifs.Contains(worked);
			}
			finally { blueprint.Room.Free(); }
		}
		AssertBool(builtWorked).OverrideFailureMessage("no worked floor drew the worked walls").IsTrue();

		using var gated = (RoomType)type.Duplicate();
		gated.Walls = type.Walls.Where(style => style.Motifs.Length > 0).ToArray();
		AssertBool(gated.Validate().Any(error => error.Contains("without motifs"))).IsTrue();
	}

	/// <summary>A step with a density places its share of the floor, so a larger roll of the same room holds more.</summary>
	[TestCase]
	public void DensityKeepsTheFillAsTheRoomGrows()
	{
		using var type = (RoomType)TestFactories.Load<RoomType>($"{Levels}rooms/room_types/library.tres").Duplicate();
		var stacks = (FurnishingStep)type.Steps.Single(step => step.Id == "stacks").Duplicate();
		stacks.Density = .25f;
		stacks.MinimumCount = 0;
		type.Steps = [stacks];
		type.Interior = null;
		foreach (var size in new[] { new Vector2I(4, 5), new Vector2I(6, 7) })
		{
			type.Shapes = [new RectangleShape { MinimumSize = size, MaximumSize = size }];
			var blueprint = RoomAssembler.Build(type, 7, new RoomAssemblyOptions { Look = TestFactories.Look("garrison") });
			try
			{
				AssertInt(blueprint.Pieces.Count(piece => stacks.Content.Contains(piece.Prop))).OverrideFailureMessage($"{size}")
					.IsEqual(Mathf.RoundToInt(.25f * size.X * size.Y));
			}
			finally { blueprint.Room.Free(); }
		}
	}

	/// <summary>Long-axis ends and a single end (one end plus a side) both deliver exactly the authored doorway count.</summary>
	[TestCase]
	public void DirectionalDoorwaysRespectAuthoredCount()
	{
		using var type = (RoomType)TestFactories.Load<RoomType>("res://scenes/levels/rooms/room_types/storage.tres").Duplicate();
		type.MinDoorways = type.MaxDoorways = 2;
		foreach (var placement in new[] { DoorwayPlacement.LongAxisEnds, DoorwayPlacement.SingleEnd })
		{
			type.DoorwayPlacement = placement;
			for (ulong seed = 1; seed <= 12; seed++)
			{
				var blueprint = RoomAssembler.Build(type, seed, new RoomAssemblyOptions { Furnish = false, Look = TestFactories.Look("garrison") });
				try { AssertInt(blueprint.Doorways.Count).OverrideFailureMessage($"{placement} seed {seed}").IsEqual(2); }
				finally { blueprint.Room.Free(); }
			}
		}
	}

	[TestCase]
	public void DoorlessFramesFitAtCorners()
	{
		using var type = (RoomType)TestFactories.Load<RoomType>("res://scenes/levels/rooms/room_types/storage.tres").Duplicate();
		type.DoorChance = type.SecretDoorChance = 0;
		type.FrameChance = 1;
		int shortWalls = 0;
		for (ulong seed = 1; seed <= 20; seed++)
		{
			var blueprint = RoomAssembler.Build(type, seed, new RoomAssemblyOptions { Furnish = false, Look = TestFactories.Look("garrison") });
			try
			{
				AssertInt(blueprint.Room.FramedEdges.Count).IsEqual(blueprint.Doorways.Count);
				AssertString(WallFootprints.FindOverlap(blueprint.Room.WallGridMap)).IsEmpty();
				var grid = blueprint.Room.WallGridMap;
				foreach (Vector3I cell in grid.GetUsedCells())
					if (grid.MeshLibrary.GetItemName(grid.GetCellItem(cell)) == "wall_junction_short") shortWalls++;
			}
			finally { blueprint.Room.Free(); }
		}
		AssertInt(shortWalls).IsGreater(0);
	}

	/// <summary>
	/// Every room type a realm can assemble outside its trap gauntlets, entrance and exit included, as the realm assembles it: doorways stay mutually
	/// connected, pockets stay within budget, props never interpenetrate, walls never overlap, every floor style tiles
	/// the floor exactly once, stairs land arrivals on open reachable floor, arcades connect only under their arches, the
	/// room reproduces from its seed and turns losslessly.
	/// </summary>
	[TestCase("garrison")]
	[TestCase("sewer")]
	[TestCase("jungle")]
	public void EveryRoomTheRealmAssemblesKeepsItsContracts(string realm)
	{
		var pool = TestFactories.RoomPool();
		var slots = RoomTypes().Where(type => type.SupportsLook(TestFactories.Look(realm)) && !pool.Gauntlets.Contains(type))
			.Select(type => (type, Stairs: pool.Entrances.Contains(type) ? StairKind.Up : pool.Exits.Contains(type) ? StairKind.Down : StairKind.None))
			.ToList();
		var rotation = new List<string>();
		int rotatedDoors = 0, arches = 0;
		foreach (var (type, stairs) in slots)
		{
			int floors = type.FloorsIn(TestFactories.Look(realm)).Length;
			// Cycle the floor styles (they never move furniture) so each one tiles some room of the type.
			for (ulong seed = 1; seed <= (ulong)Mathf.Max(8, floors); seed++)
			{
				var options = new RoomAssemblyOptions { Look = TestFactories.Look(realm), Floor = (int)((seed - 1) % (ulong)floors) };
				var blueprint = RoomAssembler.Build(type, seed * 7919, options);
				try
				{
					string label = $"{realm}/{type.Id} seed {seed}";
					AssertBool(blueprint.IsConnected).OverrideFailureMessage($"{label}: doorways disconnected").IsTrue();
					AssertBool(blueprint.Grid.PocketShare(blueprint.ReachableFromDoorways()) <= type.MaxPocketShare + .001f).OverrideFailureMessage($"{label}: pocket budget exceeded").IsTrue();
					AssertString(Overlaps(blueprint)).OverrideFailureMessage($"{label}: props interpenetrate").IsEmpty();
					AssertString(WallFootprints.FindOverlap(blueprint.Room.WallGridMap)).OverrideFailureMessage($"{label}: walls overlap").IsEmpty();
					AssertString(FloorCoverage(blueprint)).OverrideFailureMessage($"{label} floor {blueprint.Floor.Id}").IsEmpty();
					var (arcadeFailure, roomArches) = CheckArcades(blueprint);
					AssertString(arcadeFailure).OverrideFailureMessage(label).IsEmpty();
					arches += roomArches;
					if (stairs != StairKind.None) AssertStairs(blueprint, stairs, label);
					if (seed > 1) continue;
					var again = RoomAssembler.Build(type, seed * 7919, options);
					try { AssertString(Signature(again)).OverrideFailureMessage($"{label}: not reproducible").IsEqual(Signature(blueprint)); }
					finally { again.Room.Free(); }
					rotatedDoors += blueprint.Room.Doors.Count;
					RoomRotationTest.CheckRotationSweep(blueprint, label, rotation);
				}
				finally
				{
					blueprint.Room.Free();
				}
			}
		}
		AssertInt(rotatedDoors).OverrideFailureMessage($"{realm}: no turned room had a door").IsGreater(0);
		if (slots.Any(slot => slot.type.Steps.OfType<ArcadeStep>().Any())) AssertInt(arches).OverrideFailureMessage($"{realm}: no arcade stood").IsGreater(0);
		AssertArray(rotation).OverrideFailureMessage(string.Join("\n", rotation)).IsEmpty();
	}

	private enum StairKind { None, Up, Down }

	/// <summary>
	/// Arcades divide a room into bays that connect only under their arches: a body stands in every arch's opening but
	/// not in its jambs or in the piers that close a row to the walls. Returns the first failure and the arches counted.
	/// </summary>
	private static (string Failure, int Arches) CheckArcades(RoomBlueprint blueprint)
	{
		var steps = blueprint.Type.Steps.OfType<ArcadeStep>().ToList();
		// The room's wall family may build them in its own stone, which keeps their IDs.
		var archProps = steps.SelectMany(step => step.Content).Select(prop => prop.Id).ToHashSet();
		var piers = steps.Select(step => step.Pier.Id).ToHashSet();
		int arches = 0;
		foreach (var piece in blueprint.Pieces)
		{
			var at = piece.Transform.Origin;
			if (archProps.Contains(piece.Prop.Id))
			{
				arches++;
				var along = piece.Transform.Basis.X.Normalized();
				if (!blueprint.Grid.IsStandable(RoomBlueprint.XZ(at))) return ($"arch at {at} is closed", arches);
				if (new[] { -1.5f, 1.5f }.Any(side => blueprint.Grid.IsStandable(RoomBlueprint.XZ(at + along * side)))) return ($"jamb beside {at} is open", arches);
			}
			else if (piers.Contains(piece.Prop.Id) && blueprint.Grid.IsStandable(RoomBlueprint.XZ(piece.Envelope.GetCenter())))
				return ($"pier at {piece.Envelope.GetCenter()} is open", arches);
		}
		return ("", arches);
	}

	/// <summary>
	/// An arch without a door is solid at its jambs and clear between them, whether it frames a room's doorway or spans a
	/// corridor. A thin scaffold frame leaves the whole gap clear.
	/// </summary>
	[TestCase("garrison/hall", false)]
	[TestCase("sewer/cistern_hall", true)]
	[TestCase("jungle/cavern", true)]
	[TestCase("cathedral/nave", true)]
	public void OpenArchesAreSolidOnlyAtTheirJambs(string name, bool arched)
	{
		var type = Load(name);
		int openings = 0;
		for (ulong seed = 1; seed <= 6; seed++)
		{
			var blueprint = RoomAssembler.Build(type, seed, In(name) with { DoorChance = 0, SecretDoorChance = 0, Furnish = false });
			try
			{
				foreach (var opening in blueprint.Room.FindChildren("Opening*", nameof(MeshInstance3D), false, false).Cast<MeshInstance3D>())
				{
					openings++;
					var solids = CollisionOutlines.FromStaticBodies(opening, Transform3D.Identity).ToList();
					AssertPassable(solids, $"{name} seed {seed}", arched);
				}
			}
			finally { blueprint.Room.Free(); }
		}
		AssertInt(openings).IsGreater(0);

		var look = TestFactories.Look(name.Split('/')[0]);
		var realms = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath).Realms.Where(realm => realm.Look.Id == look.Id).ToList();
		AssertInt(realms.Count).IsGreater(0);
		foreach (var realm in realms)
		foreach (var prop in realm.Corridors.Steps.OfType<CorridorPassagewayStep>().SelectMany(step => step.Content))
		{
			var own = realm.Corridors.Walls.InStone(prop);
			for (int variant = 0; variant < own.VariantCount; variant++)
			{
				var solids = own.Geometry(variant).Shapes.Select(entry => CollisionOutlines.FromShape(entry.Shape, entry.Transform)).ToList();
				AssertPassable(solids, $"{name} corridor {own.Id}", own.Id.EndsWith("passageway"));
			}
		}

		static void AssertPassable(List<SolidOutline> solids, string label, bool arched)
		{
			bool Blocks(float x) => solids.Any(solid => solid.Bottom < 1 && CollisionOutlines.DistanceTo(solid.Polygon, new Vector2(x, 0)) == 0);
			AssertBool(Blocks(0)).OverrideFailureMessage($"{label}: the way through is shut").IsFalse();
			foreach (float x in new[] { -1.5f, 1.5f })
				AssertBool(Blocks(x)).OverrideFailureMessage($"{label}: jamb at {x}").IsEqual(arched);
		}
	}

	/// <summary>Surface choices and furnishing are independent axes: a floor style never moves furniture or walls, and an unfurnished room keeps the same walls.</summary>
	[TestCase]
	public void FloorStylesNeverMoveFurnitureAndFurnishingLeavesWallsAlone()
	{
		var type = Load("garrison/barracks");
		var first = RoomAssembler.Build(type, 99, new RoomAssemblyOptions { Floor = 0 });
		var second = RoomAssembler.Build(type, 99, new RoomAssemblyOptions { Floor = 1 });
		var bare = RoomAssembler.Build(type, 99, new RoomAssemblyOptions { Floor = 0, Furnish = false, Columns = RoomAssemblyOptions.Off });
		try
		{
			AssertString(Signature(second)).IsEqual(Signature(first));
			AssertBool(first.Floor != second.Floor).IsTrue();
			AssertString(WallCells(second)).IsEqual(WallCells(first));
			AssertInt(bare.Pieces.Count).IsEqual(0);
			AssertString(WallCells(bare)).IsEqual(WallCells(first));
		}
		finally
		{
			first.Room.Free();
			second.Room.Free();
			bare.Room.Free();
		}
	}

	/// <summary>
	/// A step that names motifs runs only on a floor carrying one: an undead floor strews bones through the guardroom and
	/// any other floor leaves it tidy, whether the guardroom stands alone or as a member of a room group (the way gauntlets
	/// and boss halls are placed). A preview without a floor (no motifs given) runs every step.
	/// </summary>
	[TestCase]
	public void MotifStepsRunOnlyOnFloorsCarryingTheirMotif()
	{
		var type = Load("garrison/guardroom");
		var group = new RoomGroup { Id = "guardroom_group", Members = [new RoomGroupMember { Options = [type], SlotId = "guardroom" }] };
		var bones = new Dictionary<(RoomDefinition Definition, bool Undead), int>();
		for (ulong seed = 1; seed <= 8; seed++)
		foreach (var definition in new RoomDefinition[] { type, group })
		foreach (bool undead in new[] { true, false })
		{
			var motifs = undead ? new HashSet<WorldTag> { TestFactories.Motif("undead") } : new HashSet<WorldTag>();
			var cluster = RoomAssembler.AssembleCluster(definition, seed, new RoomAssemblyOptions { Look = TestFactories.Look("garrison"), Motifs = motifs });
			try
			{
				bones[(definition, undead)] = bones.GetValueOrDefault((definition, undead)) + cluster.Members
					.SelectMany(member => member.Room.GetNode("Props").GetChildren())
					.Count(prop => prop.HasMeta("prop_id") && prop.GetMeta("prop_id").AsString() == "bone_pile");
			}
			finally { cluster.Free(); }
		}
		foreach (var definition in new RoomDefinition[] { type, group })
		{
			AssertInt(bones[(definition, true)]).OverrideFailureMessage($"{definition.Id}: no bones on undead floors").IsGreater(0);
			AssertInt(bones[(definition, false)]).OverrideFailureMessage($"{definition.Id}: bones on a floor without undead").IsEqual(0);
		}
	}

	/// <summary>Rugs fit whole on the floor, use fringed ends in narrow fields and skip fields too small for two pieces.</summary>
	[TestCase]
	public void RugsLieWholeOnTheFloor()
	{
		foreach (var (name, layout, size, ends, corners) in new[]
		{
			("garrison/hall", RugLayout.Runner, new Vector2I(5, 5), 2, 0),
			("garrison/dining", RugLayout.Field, new Vector2I(5, 5), 0, 4),
			("garrison/dining", RugLayout.Field, new Vector2I(3, 4), 2, 0),
			("garrison/dining", RugLayout.Field, new Vector2I(3, 3), 0, 0),
		})
		{
			var type = (RoomType)Load(name).Duplicate();
			type.Shapes = [new RectangleShape { MinimumSize = size, MaximumSize = size }];
			int floor = Array.FindIndex(type.FloorsIn(In(name).Look), style => style.Rug?.Layout == layout);
			for (ulong seed = 1; seed <= 4; seed++)
			{
				var blueprint = RoomAssembler.Build(type, seed * 389, new RoomAssemblyOptions { Look = In(name).Look, Floor = floor, Furnish = false, Columns = RoomAssemblyOptions.Off });
				try
				{
					string label = $"{name} {size} seed {seed}";
					var grid = blueprint.Room.DecorationGridMap;
					var cells = grid.GetUsedCells().Cast<Vector3I>().ToArray();
					var items = cells.Select(cell => grid.MeshLibrary.GetItemName(grid.GetCellItem(cell))).ToArray();
					AssertBool(items.All(item => item.StartsWith("carpet_"))).OverrideFailureMessage(label).IsTrue();
					AssertBool(items.Length > 0).OverrideFailureMessage($"{label}: rug presence").IsEqual(ends + corners > 0);
					AssertBool(cells.All(cell => blueprint.IsFloor(new(cell.X / Room.TileSize, cell.Z / Room.TileSize))))
						.OverrideFailureMessage($"{label}: rug off the floor").IsTrue();
					AssertInt(items.Count(item => item.EndsWith("_runner_end_A"))).OverrideFailureMessage(label).IsEqual(ends);
					AssertInt(items.Count(item => item.EndsWith("_corner_A"))).OverrideFailureMessage(label).IsEqual(corners);
				}
				finally
				{
					blueprint.Room.Free();
				}
			}
		}
	}

	/// <summary>
	/// Channels let into the floor form whole networks: every open side of a tile meets an open side of its neighbour or the
	/// fountain feeding it at the wall, each tile shows the piece its sides ask for, and no other furniture stands in one.
	/// </summary>
	[TestCase("cathedral/nave")]
	[TestCase("cathedral/gargoyle_fountain")]
	public void FloorChannelsJoinUpAndStayClearOfFurniture(string name)
	{
		var type = Load(name);
		int channelled = 0;
		for (ulong seed = 1; seed <= 6; seed++)
		{
			var blueprint = RoomAssembler.Build(type, seed * 389, In(name));
			try
			{
				string label = $"{name} seed {seed}";
				var fountains = blueprint.Pieces.Where(piece => piece.Prop.FeedsChannel).ToArray();
				if (blueprint.Channels.Count > 0) channelled++;
				AssertBool(fountains.Length > 0).OverrideFailureMessage($"{label}: a channel without a fountain").IsEqual(blueprint.Channels.Count > 0);
				var grid = blueprint.Room.FloorGridMap;
				foreach (var (tile, sides) in blueprint.Channels)
				{
					var center = RoomFootprint.TileCenter(tile);
					string item = grid.MeshLibrary.GetItemName(grid.GetCellItem((Vector3I)center));
					AssertBool(item.Contains("_channel_")).OverrideFailureMessage($"{label}: {item} at {tile}").IsTrue();
					AssertBool(item.Contains("_end_")).OverrideFailureMessage($"{label}: {item} at {tile} open to {sides.Count} sides").IsEqual(sides.Count == 1);
					foreach (var side in sides)
					{
						bool joined = blueprint.Channels.TryGetValue(tile + side, out var next) && next.Contains(-side);
						var edge = RoomBlueprint.XZ(center) + (Vector2)side * (Room.TileSize / 2f);
						bool fed = fountains.Any(fountain => RoomBlueprint.XZ(fountain.Envelope).Grow(.6f).HasPoint(edge));
						AssertBool(joined || fed).OverrideFailureMessage($"{label}: the channel at {tile} opens to nothing at {side}").IsTrue();
					}
					foreach (var piece in blueprint.Pieces.Where(piece => piece.Prop.Mount == PropMount.Floor && !piece.Prop.FeedsChannel))
						AssertBool(RoomBlueprint.XZ(piece.Envelope).HasPoint(RoomBlueprint.XZ(center)))
							.OverrideFailureMessage($"{label}: {piece.Prop.Id} stands in the channel at {tile}").IsFalse();
				}
			}
			finally { blueprint.Room.Free(); }
		}
		AssertInt(channelled).OverrideFailureMessage($"{name}: no room got a channel").IsGreater(0);
	}

	/// <summary>
	/// Pools sink into the floor: their tiles become pits with floor all round, every quay wall faces that floor and every
	/// open side faces more of the pool, for water and slime, centered and scattered alike.
	/// </summary>
	[TestCase]
	public void PoolsSinkIntoTheFloorWithQuaysFacingIt()
	{
		foreach (string name in new[] { "sewer/cistern_hall", "sewer/settling_basin", "sewer/slime_pit" }) AssertPoolsSink(name);
	}

	private static void AssertPoolsSink(string name)
	{
		var type = (RoomType)Load(name).Duplicate();
		var pool = (PoolStep)type.Steps.OfType<PoolStep>().First().Duplicate();
		pool.Chance = 1;
		pool.MinimumCount = 1;
		type.Steps = [pool, .. type.Steps.Where(step => step is not PoolStep)];
		// Columns stand on tile corners, where a pool would need its edges; the cistern only gets its pool without them.
		type.ColumnChance = 0;
		// Authored quay sides per piece, as outward (x, z) normals before the piece's turn.
		var walled = new Dictionary<string, Vector2I[]>
		{
			["center"] = [], ["edge"] = [new(0, -1)], ["corner"] = [new(0, -1), new(-1, 0)],
			["runner"] = [new(0, -1), new(0, 1)], ["runner_end"] = [new(0, -1), new(0, 1), new(-1, 0)],
		};
		Vector2I[] sides = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];
		for (ulong seed = 1; seed <= 4; seed++)
		{
			var blueprint = RoomAssembler.Build(type, seed * 523, In(name));
			try
			{
				string label = $"{name} seed {seed}";
				var pieces = blueprint.Pieces.Where(piece => piece.Prop.Sunken)
					.ToDictionary(piece => Tile(piece.Transform.Origin), piece => piece);
				AssertInt(pieces.Count).OverrideFailureMessage($"{label}: no pool").IsGreaterEqual(2);
				foreach (var (tile, piece) in pieces)
				{
					AssertBool(blueprint.IsFloor(tile)).OverrideFailureMessage($"{label}: pool tile {tile} is still floor").IsFalse();
					var quays = walled[piece.Prop.Id[(piece.Prop.Id.IndexOf('_') + 1)..]].Select(side => Turned(piece.Transform, side)).ToArray();
					foreach (var side in sides)
					{
						bool water = pieces.ContainsKey(tile + side);
						AssertBool(water != quays.Contains(side))
							.OverrideFailureMessage($"{label}: {piece.Prop.Id} at {tile} has {(water ? "a quay toward water" : "no quay toward floor")} at {side}").IsTrue();
						AssertBool(water || blueprint.IsFloor(tile + side)).OverrideFailureMessage($"{label}: pool at {tile} not enclosed by floor").IsTrue();
					}
				}
			}
			finally
			{
				blueprint.Room.Free();
			}
		}

		static Vector2I Tile(Vector3 origin) => new(Mathf.RoundToInt(origin.X / Room.TileSize), Mathf.RoundToInt(origin.Z / Room.TileSize));
		static Vector2I Turned(Transform3D transform, Vector2I side)
		{
			var outward = transform.Basis * new Vector3(side.X, 0, side.Y);
			return new(Mathf.RoundToInt(outward.X), Mathf.RoundToInt(outward.Z));
		}
	}

	/// <summary>A courtyard on a floor carrying both the blood and the lava motif still gets one basin of one of them.</summary>
	[TestCase]
	public void ACourtyardHoldsOneLiquidWhereMotifsOverlap()
	{
		var type = Load("cathedral/courtyard");
		for (ulong seed = 1; seed <= 6; seed++)
		{
			var blueprint = RoomAssembler.Build(type, seed * 173, In("cathedral/courtyard"));
			try
			{
				var liquids = blueprint.Pieces.Where(piece => piece.Prop.Sunken).Select(piece => piece.Prop.Id.Split('_')[1]).Distinct();
				AssertArray(liquids.ToArray()).OverrideFailureMessage($"seed {seed}").HasSize(1);
				AssertBool(blueprint.WaterTiles.Count > 0).OverrideFailureMessage($"seed {seed}: a water monster may lurk in it").IsFalse();
			}
			finally { blueprint.Room.Free(); }
		}
	}

	/// <summary>
	/// The throne stands behind a moat that spans the room from wall to wall, broken only by the bridge straight ahead of
	/// it, and stays within reach of every doorway.
	/// </summary>
	[TestCase]
	public void AMoatBarsTheThroneButForItsBridge()
	{
		var type = Load("cathedral/throne_room");
		for (ulong seed = 1; seed <= 8; seed++)
		{
			var blueprint = RoomAssembler.Build(type, seed * 311, In("cathedral/throne_room"));
			try
			{
				string label = $"seed {seed}";
				var throne = blueprint.Pieces.Single(piece => piece.Prop.Id == "throne");
				var ahead = throne.Transform.Basis.Z.Round();
				var moat = blueprint.Pieces.Where(piece => piece.Prop.Id.StartsWith("basin_blood_")).Select(piece => piece.Transform.Origin).ToArray();
				AssertInt(moat.Length).OverrideFailureMessage($"{label}: no moat").IsGreaterEqual(4);
				float row = moat[0].Dot(ahead);
				AssertBool(moat.All(at => Mathf.IsEqualApprox(at.Dot(ahead), row))).OverrideFailureMessage($"{label}: the moat is not one row").IsTrue();
				AssertBool(row > throne.Transform.Origin.Dot(ahead)).OverrideFailureMessage($"{label}: the moat lies behind the throne").IsTrue();
				var dry = blueprint.Footprint.Tiles.Where(tile => blueprint.IsFloor(tile) && Mathf.IsEqualApprox(RoomFootprint.TileCenter(tile).Dot(ahead), row)).ToArray();
				AssertInt(dry.Length).OverrideFailureMessage($"{label}: the moat leaves {dry.Length} ways over").IsEqual(1);
				AssertBool(blueprint.IsReachable(RoomBlueprint.XZ(RoomFootprint.TileCenter(dry[0]) - ahead * Room.TileSize))).OverrideFailureMessage($"{label}: the throne is cut off").IsTrue();
			}
			finally { blueprint.Room.Free(); }
		}
	}

	[TestCase]
	public void AnUnfittableRequiredStepFailsWithItsReasonInsteadOfAnotherRoom()
	{
		var type = (RoomType)Load("garrison/barracks").Duplicate();
		var beds = (FurnishingStep)type.Steps[0].Duplicate();
		beds.MinimumCount = beds.MaximumCount = 40;
		type.Steps = [beds, .. type.Steps.Skip(1)];
		string message = "";
		try { RoomAssembler.Assemble(type, 5).Free(); }
		catch (InvalidOperationException error) { message = error.Message; }
		AssertString(message).Contains($"step {beds.Id}");
	}

	/// <summary>
	/// Both realms use one prison recipe: every cell has its own operable gate with a reachable interior behind it, and
	/// cell-floor variants change only its surfaces, never furniture or walkability.
	/// </summary>
	[TestCase]
	public void PrisonCellsHaveReachableGatedInteriorsAndVaryOnlyTheirFloors()
	{
		var type = Load("garrison/prison");
		using var plainType = (RoomType)type.Duplicate();
		using var plainCells = (CellsStep)type.Steps.OfType<CellsStep>().Single().Duplicate();
		plainCells.CellFloors = [];
		plainType.Steps = type.Steps.Select(step => step is CellsStep ? plainCells : step).ToArray();
		foreach (string realm in new[] { "garrison", "sewer" })
		{
			var seen = new HashSet<string>();
			var options = new RoomAssemblyOptions { Look = TestFactories.Look(realm), Floor = 0 };
			for (ulong seed = 1; seed <= 4; seed++)
			{
				var dirt = RoomAssembler.Build(type, seed, options);
				var plain = RoomAssembler.Build(plainType, seed, options);
				try
				{
					string label = $"{realm}/prison seed {seed}";
					AssertGatedCells(dirt, label);
					AssertString(Signature(dirt)).OverrideFailureMessage(label).IsEqual(Signature(plain));
					AssertString(string.Join(",", dirt.Grid.Save())).OverrideFailureMessage(label)
						.IsEqual(string.Join(",", plain.Grid.Save()));
					AssertInt(plain.FloorPatches.Count).IsEqual(0);
					AssertInt(dirt.FloorPatches.Count).IsGreater(0);
					var material = dirt.FloorPatches[0].Material;
					seen.Add(material.Id);
					AssertBool(dirt.FloorPatches.All(patch => FloorMaterial.Same(patch.Material, material))).IsTrue();
					var items = material.Large.Keys.Concat(material.Small.Keys).Concat(material.Wear.Keys).ToHashSet();
					var grid = dirt.Room.FloorGridMap;
					int inside = 0, outside = 0;
					foreach (Vector3I cell in grid.GetUsedCells())
					{
						if (items.Contains(grid.MeshLibrary.GetItemName(grid.GetCellItem(cell))))
						{
							AssertBool(dirt.FloorPatches.Any(patch => patch.Area.HasPoint(new Vector2(cell.X, cell.Z))))
								.OverrideFailureMessage($"{label}: cell material outside cells").IsTrue();
							inside++;
						}
						else outside++;
					}
					AssertInt(inside).IsGreater(0);
					AssertInt(outside).IsGreater(0);
					AssertString(FloorCoverage(dirt)).OverrideFailureMessage(label).IsEmpty();
				}
				finally { dirt.Room.Free(); plain.Room.Free(); }
			}
			AssertArray(seen.OrderBy(id => id).ToArray()).OverrideFailureMessage(realm).IsEqual(new[] { "dirt", "earth" });
		}
	}

	/// <summary>Every cell gate is a door with its own interior identity, and the cell behind it is reachable from the doorways.</summary>
	private static void AssertGatedCells(RoomBlueprint blueprint, string label)
	{
		var gates = blueprint.Room.GetNode("Props").GetChildren().OfType<Door>().ToArray();
		AssertBool(gates.Length > 0 && gates.All(gate => gate.Interior != null && !string.IsNullOrEmpty(gate.Interior.Id))).OverrideFailureMessage(label).IsTrue();
		AssertInt(gates.Select(gate => gate.Interior.Id).Distinct().Count()).OverrideFailureMessage(label).IsEqual(gates.Length);
		var reached = blueprint.ReachableFromDoorways();
		foreach (var gate in gates)
		{
			// Gates face the aisle with +Z, so the cell lies behind them.
			var cell = blueprint.Grid.CellAt(RoomBlueprint.XZ(gate.Transform * new Vector3(0, 0, -2.5f)));
			AssertBool(reached[blueprint.Grid.IndexOf(cell)]).OverrideFailureMessage($"{label}: cell behind {gate.Interior.Id} unreachable").IsTrue();
		}
	}

	/// <summary>The first quarter tile covered by no floor piece or by several, or pieces off the floor; empty when exact.</summary>
	internal static string FloorCoverage(RoomBlueprint blueprint)
	{
		var footprint = blueprint.Footprint;
		var counts = new int[footprint.Width * 2, footprint.Length * 2];
		var grid = blueprint.Room.FloorGridMap;
		foreach (Vector3I cell in grid.GetUsedCells())
		{
			var size = FloorMaterial.Footprint(grid.MeshLibrary, grid.GetCellItem(cell));
			if (grid.GetCellItemOrientation(cell) is 16 or 22) size = new Vector2(size.Y, size.X);
			// Quarter tile q spans cells 2q - 2 to 2q.
			int x0 = Mathf.RoundToInt((cell.X - size.X / 2 + 2) / 2), z0 = Mathf.RoundToInt((cell.Z - size.Y / 2 + 2) / 2);
			for (int x = x0; x < x0 + Mathf.RoundToInt(size.X / 2); x++)
			for (int z = z0; z < z0 + Mathf.RoundToInt(size.Y / 2); z++)
			{
				if (x < 0 || z < 0 || x >= counts.GetLength(0) || z >= counts.GetLength(1) || !blueprint.IsFloor(new(x / 2, z / 2)))
					return $"{grid.MeshLibrary.GetItemName(grid.GetCellItem(cell))} at {cell} reaches off the floor";
				counts[x, z]++;
			}
		}
		for (int x = 0; x < counts.GetLength(0); x++)
		for (int z = 0; z < counts.GetLength(1); z++)
			if (blueprint.IsFloor(new(x / 2, z / 2)) && counts[x, z] != 1) return $"quarter tile ({x}, {z}) covered {counts[x, z]} times";
		return "";
	}

	/// <summary>
	/// The stairs rooms at every realm border hand over to the neighbour with a few of its pieces and only there: the same
	/// rooms on other floors hold none of them. Both ends of a flight between realms are the lower realm's stairs.
	/// </summary>
	[TestCase]
	public void StairsRoomsHandOverAtRealmBorders()
	{
		var atlas = TestFactories.Load<WorldAtlas>("res://scenes/world/world_atlas.tres");
		var pool = TestFactories.RoomPool();
		foreach (bool down in new[] { true, false })
		foreach (var type in (down ? pool.Exits : pool.Entrances).OfType<RoomType>())
		foreach (var realm in atlas.Realms)
		{
			var across = atlas.Neighbour(realm, down ? 1 : -1);
			if (across == null) continue;
			var foreign = type.Steps.Where(step => step.Borders.Length > 0).SelectMany(step => step.Content).ToHashSet();
			string own = (down ? across.StairsDown : realm.StairsUp)?.Id ?? (down ? "stairs_down" : "stairs_up");
			int most = 0;
			for (ulong seed = 1; seed <= 6; seed++)
			foreach (var beyond in new[] { across, null })
			{
				string label = $"{type.Id} of {realm.Id}{(beyond == null ? "" : $" at {beyond.Id}")} seed {seed}";
				var blueprint = RoomAssembler.Build(type, seed * 7919, new RoomAssemblyOptions { Look = realm.Look }.WithStairs(realm, beyond, down));
				try
				{
					AssertStairs(blueprint, down ? StairKind.Down : StairKind.Up, label);
					AssertString(Overlaps(blueprint)).OverrideFailureMessage($"{label}: props interpenetrate").IsEmpty();
					int pieces = blueprint.Pieces.Count(piece => foreign.Contains(piece.Prop));
					if (beyond == null) AssertInt(pieces).OverrideFailureMessage($"{label}: foreign pieces away from a border").IsEqual(0);
					else
					{
						AssertBool(blueprint.Pieces.Any(piece => piece.Prop.Id == own)).OverrideFailureMessage($"{label}: not the {own} stairs").IsTrue();
						AssertInt(pieces).OverrideFailureMessage($"{label}: foreign pieces crowd the room").IsLessEqual(4);
						most = Mathf.Max(most, pieces);
					}
				}
				finally { blueprint.Room.Free(); }
			}
			AssertInt(most).OverrideFailureMessage($"{type.Id}: {realm.Id} never shows {across.Id}").IsGreater(0);
		}
	}

	/// <summary>
	/// Entrances and exits carry the level's stairs: one arrival spawn and one transition each way. Arrivals step off
	/// onto a landing every doorway reaches and no other prop covers; up-stairs back onto their wall, and the exit's
	/// stairwell maps as an enclosed two-tile pit.
	/// </summary>
	private static void AssertStairs(RoomBlueprint blueprint, StairKind stairs, string label)
	{
		bool up = stairs == StairKind.Up;
		var nodes = blueprint.Room.FindChildren("*", "", true, false);
		var spawn = nodes.OfType<PlayerSpawnPoint>().Single();
		AssertInt((int)spawn.SpawnAfterTravelDirection).OverrideFailureMessage(label)
			.IsEqual((int)(up ? GameSession.LevelTravelDirection.Down : GameSession.LevelTravelDirection.Up));
		AssertInt((int)nodes.OfType<LevelTransitionTrigger>().Single().Direction).OverrideFailureMessage(label)
			.IsEqual((int)(up ? GameSession.LevelTravelDirection.Up : GameSession.LevelTravelDirection.Down));
		if (up)
		{
			var stairsNode = spawn.GetParent<Node3D>();
			var mesh = stairsNode.GetNode<MeshInstance3D>("stairs_long");
			var visual = mesh.Transform * mesh.GetAabb();
			var back = stairsNode.Transform * new Vector3(0, 0, visual.Position.Z);
			bool touchesWall = blueprint.WallRuns.Any(run =>
			{
				float along = RoomBlueprint.AlongRun(run, back);
				if (run.Inward.Dot(stairsNode.Basis.Z) < .99f || along < 0 || along >= run.LengthUnits) return false;
				int index = Mathf.FloorToInt(along / Room.TileSize);
				float gap = (back - run.LineStart).Dot(run.Inward) - blueprint.WallDepth(run.TileAt(index), run.Outward);
				return Mathf.Abs(gap) < .02f;
			});
			AssertBool(touchesWall).OverrideFailureMessage($"{label}: up-stairs separated from their backing wall").IsTrue();
		}
		// The stairs scene sits directly under the room's Props node, which has no offset of its own.
		var landing = spawn.GetParent<Node3D>().Transform * spawn.Landing.Position;
		AssertBool(blueprint.IsReachable(RoomBlueprint.XZ(landing))).OverrideFailureMessage($"{label}: landing cut off").IsTrue();
		var area = blueprint.Landings.Single();
		AssertBool(area.HasPoint(RoomBlueprint.XZ(landing))).OverrideFailureMessage($"{label}: spawn landing outside the kept area").IsTrue();
		string covering = string.Join(", ", blueprint.Pieces.Where(piece => piece.Prop.Mount == PropMount.Floor
			&& RoomBlueprint.XZ(piece.Envelope).Intersects(area)).Select(piece => piece.Prop.Id));
		AssertString(covering).OverrideFailureMessage($"{label}: landing covered").IsEmpty();
		int chasms = 0;
		for (int x = 0; x < blueprint.Room.Map.Width; x++)
		for (int z = 0; z < blueprint.Room.Map.Height; z++)
			if (blueprint.Room.Map.IsChasm(x, z)) chasms++;
		AssertInt(chasms).OverrideFailureMessage($"{label}: pit tiles").IsEqual(up ? 0 : 2);
	}

	/// <summary>Side walls end flush with the floor under the original railing; both the top entrance and lower exit stay open.</summary>
	[TestCase]
	public void DownStairwellLinesSidesBelowFloorAndLeavesBothEndsOpen()
	{
		var stairs = TestFactories.Load<PackedScene>("res://scenes/levels/stairs/stairs_down.tscn").Instantiate<Node3D>();
		try
		{
			var enclosure = stairs.GetNode<GridMap>("Enclosure");
			var walls = CollisionOutlines.FromGridMap(enclosure, Transform3D.Identity).ToArray();
			var railing = CollisionOutlines.FromGridMap(stairs.GetNode<GridMap>("Railing"), Transform3D.Identity).ToArray();
			foreach (Vector3I cell in enclosure.GetUsedCells())
			{
				int item = enclosure.GetCellItem(cell);
				var visual = enclosure.Transform * enclosure.GetCellTransform(cell)
					* enclosure.MeshLibrary.GetItemMeshTransform(item) * enclosure.MeshLibrary.GetItemMesh(item).GetAabb();
				AssertFloat(visual.End.Y).OverrideFailureMessage("Stairwell wall top must align with the floor").IsEqualApprox(0, .001f);
			}
			bool Covered(Vector3 point) => (point.Y < 0 ? walls : railing).Any(wall => point.Y >= wall.Bottom && point.Y <= wall.Top
				&& Geometry2D.IsPointInPolygon(RoomBlueprint.XZ(point), wall.Polygon));
			for (float y = -3.5f; y <= .5f; y++)
			{
				for (float z = -3.75f; z <= 3.75f; z += .5f)
				{
					AssertBool(Covered(new(-2, y, z))).OverrideFailureMessage($"Left stairwell wall gap at y={y}, z={z}").IsTrue();
					AssertBool(Covered(new(2, y, z))).OverrideFailureMessage($"Right stairwell wall gap at y={y}, z={z}").IsTrue();
				}
				// Check the passage between the side walls, leaving their half-unit jambs in place.
				for (float x = -1; x <= 1; x += .5f)
					AssertBool(Covered(new(x, y, -4)))
						.OverrideFailureMessage($"Lower stairwell exit must be open below the floor and fenced above it: x={x}, y={y}")
						.IsEqual(y >= 0);
			}
			for (float x = -1; x <= 1; x += .5f)
				AssertBool(Covered(new(x, 1, 4))).OverrideFailureMessage($"Stairwell entrance blocked at x={x}").IsFalse();
		}
		finally { stairs.Free(); }
	}

	/// <summary>Blocking props may touch; envelope overlap is allowed only over pits, where railing turns overhang water.</summary>
	private static string Overlaps(RoomBlueprint blueprint)
	{
		var solids = blueprint.Pieces.Where(piece => piece.Prop.Blocking).ToArray();
		for (int a = 0; a < solids.Length; a++)
		for (int b = a + 1; b < solids.Length; b++)
		{
			var x = solids[a].Envelope;
			var y = solids[b].Envelope;
			bool vertical = x.Position.Y < y.End.Y - .01f && x.End.Y > y.Position.Y + .01f;
			if (!vertical) continue;
			var overlap = RoomBlueprint.XZ(x).Grow(-.03f).Intersection(RoomBlueprint.XZ(y).Grow(-.03f));
			if (!overlap.HasArea()) continue;
			float wetArea = blueprint.Pits.Sum(tile =>
			{
				var center = RoomBlueprint.XZ(RoomFootprint.TileCenter(tile));
				var intersection = overlap.Intersection(new Rect2(center - Vector2.One * (Room.TileSize / 2f), Vector2.One * Room.TileSize));
				return intersection.Size.X * intersection.Size.Y;
			});
			if (wetArea < overlap.Size.X * overlap.Size.Y - .001f) return $"{solids[a].Prop.Id} and {solids[b].Prop.Id}";
		}
		return "";
	}

	private static string WallCells(RoomBlueprint blueprint)
	{
		var grid = blueprint.Room.WallGridMap;
		return string.Join("|", grid.GetUsedCells().Cast<Vector3I>().OrderBy(cell => cell.X).ThenBy(cell => cell.Y).ThenBy(cell => cell.Z)
			.Select(cell => $"{cell}:{grid.GetCellItem(cell)}:{grid.GetCellItemOrientation(cell)}"));
	}

	/// <summary>
	/// Wall-mounted props hang on their wall's mounting face, 0.27 to 0.36 from the wall line, whatever stands beside or
	/// below it: cave rock in the Mines rooms, cracked walls' base rubble in the garrison's stores.
	/// </summary>
	[TestCase]
	public void WallMountedPropsHangOnTheirWallsMountingFace()
	{
		foreach (string id in new[] { "timbered_mine", "ore_chamber", "foremans_hut" })
		{
			var type = TestFactories.Load<RoomType>($"{Levels}rooms/room_types/{id}.tres");
			int styleCount = type.WallsIn(TestFactories.Look("jungle")).Length;
			for (int wallStyle = 0; wallStyle < styleCount; wallStyle++)
			for (ulong seed = 1; seed <= 8; seed++)
			{
				var blueprint = RoomAssembler.Build(type, seed * 97, new RoomAssemblyOptions { Look = TestFactories.Look("jungle"), Walls = wallStyle });
				try
				{
					AssertBool(blueprint.IsAcceptable).OverrideFailureMessage($"jungle/{id} style={wallStyle} seed={seed}").IsTrue();
					AssertWallMountsFlush(blueprint, $"jungle/{id} style={wallStyle} seed={seed}");
				}
				finally { blueprint.Room.Free(); }
			}
		}

		foreach (string name in new[] { "garrison/storage", "garrison/barracks" })
		{
			var type = Load(name);
			for (ulong seed = 1; seed <= 8; seed++)
			{
				var blueprint = RoomAssembler.Build(type, seed * 131, In(name));
				try { AssertWallMountsFlush(blueprint, $"{name} seed={seed}"); }
				finally { blueprint.Room.Free(); }
			}
		}
	}

	private static void AssertWallMountsFlush(RoomBlueprint blueprint, string label)
	{
		foreach (var piece in blueprint.Pieces.Where(p => p.Prop.Mount == PropMount.Wall))
		{
			Vector3 inward = piece.Transform.Basis.Z.Normalized();
			var outward = new Vector2I(-Mathf.RoundToInt(inward.X), -Mathf.RoundToInt(inward.Z));
			if (Mathf.Abs(outward.X) + Mathf.Abs(outward.Y) != 1) continue;

			var (inwardMin, _) = RoomBlueprint.Project(piece.Envelope, inward);
			var run = blueprint.WallRuns
				.Where(candidate => candidate.Outward == outward)
				.OrderBy(candidate => Mathf.RoundToInt(Mathf.Abs(candidate.LineStart.Dot(inward) - inwardMin) * 10f))
				.ThenBy(candidate =>
				{
					float centerAlong = RoomBlueprint.AlongRun(candidate, piece.Transform.Origin);
					return centerAlong >= 0f && centerAlong <= candidate.LengthUnits ? 0f : 100f;
				})
				.First();
			float backOffset = inwardMin - run.LineStart.Dot(inward);
			AssertFloat(backOffset)
				.OverrideFailureMessage($"{label}: '{piece.Prop.Id}' back face at {backOffset:F3} m from the wall line (expected 0.27..0.36 m)")
				.IsBetween(.27f, .36f);
		}
	}

	/// <summary>A room's furnishing and each door's secret choice, to compare two assemblies.</summary>
	internal static string Signature(RoomBlueprint blueprint) => string.Join("|", blueprint.Pieces.Select(piece =>
		$"{piece.Prop.Id}:{piece.Variant}:{piece.Transform.Origin.Snapped(Vector3.One * .001f)}"))
		+ string.Join(",", blueprint.Room.Doors.Values.Select(door => door.Secret?.IsSecret == true));
}