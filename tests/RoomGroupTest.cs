namespace RogueGauntlet.Tests;

using System.Linq;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

[TestSuite, RequireGodotRuntime]
public class RoomGroupTest
{
	[TestCase]
	public void ValidateCatchesBadIndicesCyclesDepthOverflowAndRealmMismatches()
	{
		var barracks = TestFactories.Load<RoomType>("res://scenes/levels/rooms/room_types/barracks.tres");

		var emptyGroup = new RoomGroup { Id = "empty" };
		AssertArray(emptyGroup.Validate()).IsNotEmpty();

		var badRoot = new RoomGroup
		{
			Id = "bad_root",
			Members = [new RoomGroupMember { AttachToIndex = 0 }],
		};
		AssertArray(badRoot.Validate()).IsNotEmpty();

		var forwardAttach = new RoomGroup
		{
			Id = "forward",
			Members =
			[
				new RoomGroupMember { AttachToIndex = -1 },
				new RoomGroupMember { AttachToIndex = 1 },
			],
		};
		AssertArray(forwardAttach.Validate()).IsNotEmpty();

		var cyclic = new RoomGroup { Id = "cycle" };
		cyclic.Members = [new RoomGroupMember { AttachToIndex = -1, Options = [cyclic] }];
		AssertArray(cyclic.Validate()).IsNotEmpty();

		var depth3 = new RoomGroup
		{
			Id = "d3",
			Members =
			[
				new RoomGroupMember
				{
					AttachToIndex = -1,
					Options =
					[
						new RoomGroup
						{
							Id = "d2",
							Members =
							[
								new RoomGroupMember
								{
									AttachToIndex = -1,
									Options =
									[
										new RoomGroup
										{
											Id = "d1",
											Members =
											[
												new RoomGroupMember
												{
													AttachToIndex = -1,
													Options = [new RoomGroup { Id = "d0", Members = [new RoomGroupMember { AttachToIndex = -1, Options = [barracks] }] }],
												},
											],
										},
									],
								},
							],
						},
					],
				},
			],
		};
		AssertArray(depth3.Validate()).IsNotEmpty();

		var realmMismatch = new RoomGroup
		{
			Id = "mismatch",
			Looks = [TestFactories.Look("sewer")],
			Members = [new RoomGroupMember { AttachToIndex = -1, Options = [barracks] }],
		};
		AssertArray(realmMismatch.Validate()).IsNotEmpty();

		var bossExit = TestFactories.Load<RoomGroup>("res://scenes/levels/rooms/room_groups/boss_exit.tres");
		AssertArray(bossExit.Validate()).IsEmpty();
	}

	[TestCase]
	public void BossExitGroupAssemblesAtomicLockedExitClusterInEveryRealm()
	{
		var pool = TestFactories.RoomPool();
		var bossExit = TestFactories.Load<RoomGroup>("res://scenes/levels/rooms/room_groups/boss_exit.tres");

		foreach (var realm in TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath).Realms)
		{
			var realmPool = pool.ForRealm(realm);
			for (ulong seed = 1; seed <= 2; seed++)
			{
				using var rng = new RandomNumberGenerator { Seed = seed * 1009 };
				var cluster = realmPool.CreateFrom(bossExit, rng);
				try
				{
					string label = $"{realm.Id} seed {seed}";
					AssertInt(cluster.Members.Count).OverrideFailureMessage(label).IsEqual(2);

					var boss = cluster.Members[0];
					var exit = cluster.Members[1];
					AssertString(boss.SlotId).IsEqual("boss");
					AssertObject(boss.Room.Type).OverrideFailureMessage(label).IsSame(realm.GatekeeperRoom);
					AssertBool(boss.MustTraverse).IsTrue();
					AssertBool(boss.ReserveAccess).IsFalse();

					AssertString(exit.SlotId).IsEqual("exit");
					AssertBool(exit.MustTraverse).IsFalse();
					AssertBool(exit.ReserveAccess).IsTrue();
					// The boss room's way out is the only door between them, and the way in has one too.
					AssertInt(exit.Room.Doors.Count).OverrideFailureMessage($"{label}: a second door behind the way out").IsEqual(0);
					AssertInt(boss.Room.Doors.Count).OverrideFailureMessage($"{label}: a doorway without a door").IsEqual(2);
					AssertBool(boss.Room.Doors[boss.Room.WayOut.Value].Secret?.IsSecret != true).IsTrue();
					AssertInt(exit.Room.Map.Tiles.Length > 0 ? 1 : 0).IsEqual(1);

					// Exactly one 1-tile Corridor bridge with sealed perpendicular walls connects Boss and Exit.
					int bridgeTiles = 0;
					for (int x = 0; x < cluster.Map.Width; x++)
					for (int z = 0; z < cluster.Map.Height; z++)
					{
						if (cluster.Map.IsCorridor(x, z)) bridgeTiles++;
					}
					AssertInt(bridgeTiles).OverrideFailureMessage($"{label}: expected 1-tile bridge").IsEqual(1);

					// Only Boss carries external doorways into the cluster; Exit has none.
					var external = cluster.GetExternalConnectors();
					AssertInt(external.Count).OverrideFailureMessage($"{label}: Boss needs >=1 external doorway").IsGreaterEqual(1);
					foreach (var (connTile, _) in external)
					{
						var localInExit = connTile - exit.Offset;
						bool insideExit = exit.Room.Map.IsWithinBounds(localInExit.X, localInExit.Y)
							&& exit.Room.Map.IsConnector(localInExit.X, localInExit.Y);
						AssertBool(insideExit).OverrideFailureMessage($"{label}: Exit must not expose external connectors").IsFalse();
					}

					// 4 quarter turns preserve cluster dimensions and external connector count.
					int beforeCount = external.Count;
					var beforeSize = new Vector2I(cluster.Map.Width, cluster.Map.Height);
					cluster.Rotate(4);
					AssertBool(new Vector2I(cluster.Map.Width, cluster.Map.Height) == beforeSize).IsTrue();
					AssertInt(cluster.GetExternalConnectors().Count).IsEqual(beforeCount);
				}
				finally
				{
					var rooms = cluster.Members.Select(m => m.Room).ToArray();
					cluster.Free();
					foreach (var room in rooms)
						AssertBool(GodotObject.IsInstanceValid(room)).IsFalse();
				}
			}
		}
	}

	/// <summary>
	/// Every gatekeeper's room stays open for the bodies that fight in it: most of the floor a walker
	/// reaches also clears the largest gatekeeper's body. Its type allows no pockets, so none of it is cut off either.
	/// </summary>
	[TestCase]
	public void GatekeepersRoomsStayOpenForLargeBodies()
	{
		float body = 0;
		var realms = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath).Realms.Where(realm => realm.Encounters?.GatekeeperScene != null).ToList();
		foreach (var realm in realms)
		{
			var gatekeeper = realm.Encounters.GatekeeperScene.Instantiate<EnemyBase>();
			body = Mathf.Max(body, gatekeeper.BodyRadius);
			gatekeeper.Free();
		}
		foreach (var realm in realms)
		for (ulong seed = 1; seed <= 2; seed++)
		{
			var blueprint = RoomAssembler.Build((RoomType)realm.GatekeeperRoom, seed, new RoomAssemblyOptions { Look = realm.Look });
			try
			{
				var reached = blueprint.ReachableFromDoorways();
				var measured = MeasureClearance(blueprint, body);
				int reachable = reached.Count(cell => cell);
				int roomy = Enumerable.Range(0, reached.Length).Count(index => reached[index] && measured.ClearanceAt(measured.CellOf(index)) >= body);
				AssertFloat(roomy / (float)reachable).OverrideFailureMessage($"{realm.GatekeeperRoom.Id} seed {seed}: {roomy}/{reachable} cells clear a {body:0.##} body").IsGreaterEqual(.6f);
			}
			finally { blueprint.Room.Free(); }
		}
	}

	/// <summary>
	/// The finished room's clearance out to <paramref name="radius"/>, measured like the floor's navigation measures it:
	/// its floor, its walls and every solid body standing in it. Laid out like the blueprint's own grid, cell for cell.
	/// </summary>
	private static ClearanceGrid MeasureClearance(RoomBlueprint blueprint, float radius)
	{
		var grid = new ClearanceGrid(blueprint.Interior.Grow(Room.TileSize), radius);
		for (int x = -1; x <= blueprint.Footprint.Width; x++)
		for (int z = -1; z <= blueprint.Footprint.Length; z++)
		{
			var tile = new Vector2I(x, z);
			var area = RoomFootprint.TileArea(RoomFootprint.TileCenter(tile));
			if (blueprint.IsFloor(tile)) grid.AddFloor(area);
			else grid.AddObstacle(area);
		}
		var room = blueprint.Room;
		foreach (var outline in CollisionOutlines.FromGridMap(room.WallGridMap, Transform3D.Identity)) grid.AddObstacle(outline);
		foreach (var child in room.GetChildren().OfType<Node3D>().Where(child => child is not GridMap))
		foreach (var outline in CollisionOutlines.FromStaticBodies(child, child.Transform, ignoreSecretDisguises: true)) grid.AddObstacle(outline);
		return grid;
	}
}