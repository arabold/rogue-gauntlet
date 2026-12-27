namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Water is blocked terrain for walking actors, independent of optional bank fencing.</summary>
[TestSuite, RequireGodotRuntime]
public class SewerWaterTest
{
	private static RoomType Load(string name) => TestFactories.Load<RoomType>($"res://scenes/levels/rooms/room_types/{name}.tres");
	private static readonly RoomAssemblyOptions Sewer = new() { Look = TestFactories.Look("sewer") };

	[TestCase]
	public void CisternsAlwaysHaveCenteredWaterAndReachableBanks()
	{
		var cistern = Load("cistern_hall");
		for (ulong seed = 1; seed <= 12; seed++)
		{
			var room = RoomAssembler.Build(cistern, seed * 523, Sewer);
			try
			{
				AssertInt(room.Pits.Count).IsGreaterEqual(4);
				float centerX = (room.Pits.Min(tile => tile.X) + room.Pits.Max(tile => tile.X)) / 2f;
				float centerZ = (room.Pits.Min(tile => tile.Y) + room.Pits.Max(tile => tile.Y)) / 2f;
				AssertFloat(Mathf.Abs(centerX - (room.Footprint.Width - 1) / 2f)).IsLessEqual(.5f);
				AssertFloat(Mathf.Abs(centerZ - (room.Footprint.Length - 1) / 2f)).IsLessEqual(.5f);
				AssertWaterTerrain(room);
			}
			finally { room.Room.Free(); }
		}
	}

	[TestCase]
	public void WalkwaysKeepADrySpineWithWaterReachingTheSideWalls()
	{
		var tunnel = Load("drain_tunnel");
		foreach (int width in new[] { 3, 5 })
		foreach (var sides in new[] { PoolSides.Left, PoolSides.Right, PoolSides.Both })
			AssertWalkway(tunnel, width, sides);
	}

	private static void AssertWalkway(RoomType tunnel, int width, PoolSides sides)
	{
		using var type = (RoomType)tunnel.Duplicate();
		using var shape = (RoomShape)type.Shapes[0].Duplicate();
		shape.MinimumSize = shape.MaximumSize = new Vector2I(width, 6);
		type.Shapes = [shape];
		using var water = (PoolStep)type.Steps.OfType<PoolStep>().Single().Duplicate();
		water.Sides = sides;
		type.Steps = [water, .. type.Steps.Where(step => step is not PoolStep)];
		for (ulong seed = 1; seed <= 4; seed++)
		{
			var room = RoomAssembler.Build(type, seed * 631, Sewer);
			try
			{
				for (int z = 0; z < room.Footprint.Length; z++)
				{
					AssertBool(room.IsFloor(new(width / 2, z))).IsTrue();
					if (z == 0 || z == room.Footprint.Length - 1) continue;
					AssertBool(room.Pits.Contains(new(0, z))).IsEqual(sides is PoolSides.Left or PoolSides.Both);
					AssertBool(room.Pits.Contains(new(width - 1, z))).IsEqual(sides is PoolSides.Right or PoolSides.Both);
				}
				AssertWaterTerrain(room);
			}
			finally { room.Room.Free(); }
		}
	}

	[TestCase]
	public void OptionalFencesNeverRerollWaterOrBlockDoorways()
	{
		foreach (string name in new[] { "cistern_hall", "drain_tunnel" }) AssertOptionalFences(name);
	}

	private static void AssertOptionalFences(string name)
	{
		using var type = (RoomType)Load(name).Duplicate();
		using var water = (PoolStep)type.Steps.OfType<PoolStep>().Single().Duplicate();
		type.Steps = [water];
		type.Interior = null;
		for (ulong seed = 1; seed <= 4; seed++)
		{
			water.FenceChance = 0;
			var bare = RoomAssembler.Build(type, seed * 617, Sewer);
			water.FenceChance = 1;
			var fenced = RoomAssembler.Build(type, seed * 617, Sewer);
			try
			{
				AssertArray(fenced.Pits.ToArray()).IsEqual(bare.Pits.ToArray());
				AssertInt(bare.Pieces.Count(piece => piece.Prop == water.Fence)).IsEqual(0);
				AssertInt(fenced.Pieces.Count(piece => piece.Prop == water.Fence)).IsGreater(0);
				AssertBool(fenced.IsConnected).IsTrue();
				// Blows reach across the built railings, which still stop actors.
				var rails = RoomBlueprint.PropsById(fenced.Room, water.Fence.Id).SelectMany(rail => rail.FindChildren("*", nameof(StaticBody3D), true, false)).Cast<StaticBody3D>().ToArray();
				AssertArray(rails).IsNotEmpty();
				AssertBool(rails.All(body => body.CollisionLayer == (CollisionOutlines.PropsLayer | CollisionOutlines.RailingLayer))).IsTrue();
				foreach (var fence in fenced.Pieces.Where(piece => piece.Prop == water.Fence))
					foreach (var pit in fenced.Pits)
					{
						var center = RoomBlueprint.XZ(RoomFootprint.TileCenter(pit));
						AssertBool(RoomBlueprint.XZ(fence.Envelope).Intersects(new Rect2(center - Vector2.One * 2, Vector2.One * 4))).IsFalse();
					}
			}
			finally { bare.Room.Free(); fenced.Room.Free(); }
		}
	}

	[TestCase]
	public void BankFencesJoinTheirTurnsWithCornerPieces()
	{
		var cistern = Load("cistern_hall");
		var tunnel = Load("drain_tunnel");
		foreach (var (type, sides, corners) in new[] { (cistern, PoolSides.Random, 4), (tunnel, PoolSides.Left, 2), (tunnel, PoolSides.Right, 2), (tunnel, PoolSides.Both, 4) })
			AssertFenceTurns(type, sides, corners);
	}

	private static void AssertFenceTurns(RoomType authored, PoolSides sides, int expectedCorners)
	{
		string name = authored.Id;
		using var type = (RoomType)authored.Duplicate();
		using var water = (PoolStep)type.Steps.OfType<PoolStep>().Single().Duplicate();
		water.Sides = sides;
		water.FenceChance = 1;
		type.Steps = [water];
		type.Interior = null;
		for (ulong seed = 1; seed <= 4; seed++)
		{
			var room = RoomAssembler.Build(type, seed * 617, Sewer);
			try
			{
				var corners = room.Pieces.Where(piece => piece.Prop == water.FenceCorner).ToArray();
				var straights = room.Pieces.Where(piece => piece.Prop == water.Fence).ToArray();
				AssertInt(corners.Length).OverrideFailureMessage($"{name} {sides} seed {seed}: missing fence turns").IsEqual(expectedCorners);
				foreach (var corner in corners)
				foreach (var end in new Vector3[] { new(-2, .5f, 0), new(0, .5f, 2) })
				{
					var point = RoomBlueprint.XZ(corner.Transform * end);
					AssertBool(straights.Any(piece => RoomBlueprint.XZ(piece.Envelope).Grow(.06f).HasPoint(point)))
						.OverrideFailureMessage($"{name} {sides} seed {seed}: a corner leg does not meet a straight segment at {point}").IsTrue();
				}
				AssertBool(room.IsConnected).IsTrue();
				// Pit overhang must not exempt the dry arms from collision checks or leave failed placements behind.
				int before = room.Pieces.Count;
				var duplicate = new PlacementPlan();
				duplicate.Add(corners[0].Prop, corners[0].Variant, corners[0].Transform, optional: false);
				AssertBool(room.TryPlace(duplicate, Transform3D.Identity, allowPitOverhang: true)).IsFalse();
				AssertInt(room.Pieces.Count).IsEqual(before);
			}
			finally { room.Room.Free(); }
		}
	}

	/// <summary>
	/// Walking actors of every body size (player, skeleton, rat, Warden) stop at the bank of an unfenced pool, both on a
	/// sweep and under sustained movement, while projectiles and sight pass over the actor-only barrier. They walk at
	/// once from the same bank without colliding with each other.
	/// </summary>
	[TestCase]
	public async Task ActorCollisionStopsAtUnfencedWater()
	{
		using var type = (RoomType)Load("cistern_hall").Duplicate();
		using var water = (PoolStep)type.Steps.OfType<PoolStep>().Single().Duplicate();
		water.Fence = null;
		type.Steps = [water];
		type.Interior = null;
		var room = RoomAssembler.Build(type, 523, Sewer);
		var root = new Node3D();
		root.AddChild(room.Room);
		var bank = room.Pits.OrderBy(tile => tile.X).ThenBy(tile => tile.Y).First();
		var walkers = new List<(CharacterBody3D Body, Vector3 Start, string Actor)>();
		foreach (string actor in new[] { "res://scenes/player/player.tscn", TestFactories.MinionScene, TestFactories.RatScene, TestFactories.WardenScene })
		{
			var body = CreateWalkerBody(root, actor, out var bodyBounds);
			// Actor origins differ; start the bottom of each authored collider at the same height above the floor.
			walkers.Add((body, RoomFootprint.TileCenter(bank + Vector2I.Left) + Vector3.Up * (.26f - bodyBounds.Position.Y), actor));
		}
		TestFactories.AddToSceneTree(root);
		try
		{
			var tree = root.GetTree();
			await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
			await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
			foreach (var (body, start, actor) in walkers)
			{
				using var hit = new KinematicCollision3D();
				AssertBool(body.TestMove(new Transform3D(Basis.Identity, start), Vector3.Right * Room.TileSize, hit)).OverrideFailureMessage(actor).IsTrue();
				AssertObject(hit.GetCollider()).OverrideFailureMessage(actor).IsSame(room.Room.GetNode("WalkingBarriers"));
				body.GlobalPosition = start;
				body.ResetPhysicsInterpolation();
			}
			// A sweep alone misses rounded bodies climbing a low curb during sustained MoveAndSlide.
			for (int frame = 0; frame < 90; frame++)
			{
				await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
				foreach (var (body, _, _) in walkers)
				{
					body.Velocity = new Vector3(8, body.IsOnFloor() ? 0 : body.Velocity.Y - .5f, 0);
					body.MoveAndSlide();
				}
			}
			foreach (var (body, start, actor) in walkers)
			{
				AssertFloat(body.GlobalPosition.X).OverrideFailureMessage($"{actor}: never walked toward the water").IsGreater(start.X + .5f);
				AssertFloat(body.GlobalPosition.X).OverrideFailureMessage(actor).IsLess(RoomFootprint.TileCenter(bank).X - Room.TileSize / 2f);
			}
			// The actor-only barrier stays out of projectile collision queries above the original low curb.
			var from = walkers[0].Start;
			var ray = PhysicsRayQueryParameters3D.Create(from + Vector3.Up * 1.5f, from + Vector3.Right * Room.TileSize + Vector3.Up * 1.5f, 19);
			AssertInt(root.GetWorld3D().DirectSpaceState.IntersectRay(ray).Count).IsEqual(0);
		}
		finally { root.Free(); }
	}

	/// <summary>
	/// Natural lake corners carve a diagonal dry headland: the hero walks smoothly across the corner tile's dry
	/// headland without falling or hitting a square box, then stops cleanly at the diagonal rocky shoreline.
	/// </summary>
	[TestCase]
	public async Task HeroWalksAcrossLakeCornerHeadlandAndStopsAtWater()
	{
		using var type = (RoomType)Load("lake_cavern").Duplicate();
		using var lake = (PoolStep)type.Steps.OfType<PoolStep>().Single().Duplicate();
		type.Steps = [lake];
		type.Interior = null;
		var room = RoomAssembler.Build(type, 523, new RoomAssemblyOptions { Look = TestFactories.Look("jungle") });
		var root = new Node3D();
		root.AddChild(room.Room);
		// North-west corner tile of the lake has its diagonal dry headland on (-X, -Z).
		var corner = room.Pits.OrderBy(tile => tile.X + tile.Y).First();
		var cornerCenter = RoomFootprint.TileCenter(corner);
		var body = CreateWalkerBody(root, "res://scenes/player/player.tscn", out var bodyBounds);
		// Start just outside the (-X, -Z) corner of the lake tile and walk diagonally toward the lake center.
		var outerCorner = cornerCenter + new Vector3(-Room.TileSize / 2f, 0, -Room.TileSize / 2f);
		var start = outerCorner + new Vector3(-.6f, .08f - bodyBounds.Position.Y, -.6f);
		body.GlobalPosition = start;
		TestFactories.AddToSceneTree(root);
		try
		{
			var tree = root.GetTree();
			var basin = BasinOutline(root, cornerCenter);
			float peakX = body.GlobalPosition.X;
			float peakZ = body.GlobalPosition.Z;
			float closest = float.PositiveInfinity;
			for (int frame = 0; frame < 60; frame++)
			{
				await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
				body.Velocity = new Vector3(5f, body.IsOnFloor() ? 0 : body.Velocity.Y - .5f, 5f);
				body.MoveAndSlide();
				peakX = Mathf.Max(peakX, body.GlobalPosition.X);
				peakZ = Mathf.Max(peakZ, body.GlobalPosition.Z);
				var at = new Vector2(body.GlobalPosition.X, body.GlobalPosition.Z);
				AssertBool(Geometry2D.IsPointInPolygon(at, basin)).OverrideFailureMessage("hero walked into the basin").IsFalse();
				closest = Mathf.Min(closest, CollisionOutlines.DistanceTo(basin, at));
				AssertFloat(body.GlobalPosition.Y).IsGreater(start.Y - .15f);
			}
			// Hero stepped well inside the corner tile's square bounding box (onto its dry diagonal headland), then slid
			// along the bank until its body met the water's edge, where the bank drops toward the water.
			AssertFloat(peakX).IsGreater(outerCorner.X + .35f);
			AssertFloat(peakZ).IsGreater(outerCorner.Z + .35f);
			AssertFloat(closest).IsLess(bodyBounds.Size.X / 2 + .15f);
		}
		finally { root.Free(); }
	}

	/// <summary>The XZ basin outline (`basin_outline` extras) of the shore piece nearest <paramref name="center"/>.</summary>
	private static Vector2[] BasinOutline(Node root, Vector3 center)
	{
		var piece = root.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>()
			.Where(mesh => mesh.Mesh?.HasMeta("extras") == true && mesh.Mesh.GetMeta("extras").AsGodotDictionary().ContainsKey("basin_outline"))
			.MinBy(mesh => mesh.GlobalPosition.DistanceTo(center));
		var outline = piece.Mesh.GetMeta("extras").AsGodotDictionary()["basin_outline"].AsGodotArray()[0].AsGodotArray();
		return outline.Select(point =>
		{
			var xz = point.AsGodotArray();
			var world = piece.GlobalTransform * new Vector3(xz[0].AsSingle(), 0, xz[1].AsSingle());
			return new Vector2(world.X, world.Z);
		}).ToArray();
	}

	private static CharacterBody3D CreateWalkerBody(Node3D root, string actorScene, out Aabb bodyBounds)
	{
		// Use the authored actor's body shape and mask, without starting its gameplay components.
		var prototype = TestFactories.Load<PackedScene>(actorScene).Instantiate<CharacterBody3D>();
		var body = new CharacterBody3D { CollisionMask = prototype.CollisionMask, CollisionLayer = 0 };
		var shape = (CollisionShape3D)prototype.GetNode<CollisionShape3D>("CollisionShape3D").Duplicate();
		bodyBounds = shape.Transform * shape.Shape.GetDebugMesh().GetAabb();
		body.AddChild(shape);
		prototype.Free();
		root.AddChild(body);
		return body;
	}

	private static void AssertWaterTerrain(RoomBlueprint room)
	{
		AssertBool(room.IsAcceptable).IsTrue();
		AssertString(RoomAssemblyTest.FloorCoverage(room)).IsEmpty();
		foreach (var pit in room.Pits)
		{
			AssertBool(room.IsFloor(pit)).IsFalse();
			AssertBool(room.IsReachable(RoomBlueprint.XZ(RoomFootprint.TileCenter(pit)))).IsFalse();
		}
		var floor = room.Room.FloorGridMap;
		AssertBool(floor.GetUsedCells().Any(cell => floor.MeshLibrary.GetItemName(floor.GetCellItem(cell)).StartsWith("floor_water_"))).IsFalse();
	}
}