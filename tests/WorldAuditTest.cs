namespace RogueGauntlet.Tests;

using System.Linq;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

/// <summary>
/// The world audit sweeps the authored world without generating floors: every realm floor can be built, and content no
/// floor can draw is listed.
/// </summary>
[TestSuite, RequireGodotRuntime]
public class WorldAuditTest
{
	/// <summary>
	/// Every realm floor of the shipped world has a plan, ordinary rooms, entrances and exits in its look, wall and floor
	/// styles for every room it can draw, and a valid pack pool; every loot pool offers something at every depth. Dead
	/// content and stand-ins are printed, not failed, until slice 3 of the world placement plan resolves them.
	/// </summary>
	[TestCase]
	public void TheShippedWorldHasNoGaps()
	{
		var audit = WorldAudit.OfShippedContent(TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath), TestFactories.RoomPool(),
			TestFactories.Load<MobFactory>("res://scenes/levels/encounters/sunken_garrison.tres"),
			TestFactories.Load<ThreatProfile>("res://scenes/levels/encounters/threat_profile.tres"));
		foreach (var finding in audit.Findings.Where(finding => finding.Kind != WorldFindingKind.Gap)) GD.Print(finding);
		AssertArray(audit.Gaps.Select(finding => finding.ToString()).ToArray()).IsEmpty();
	}

	/// <summary>
	/// A room drawn in a look it has no walls for is a gap, and a look the room is tagged for but never built in is dead, as
	/// is a wall style no build of the room can use.
	/// </summary>
	[TestCase]
	public void ARoomWithoutWallsForItsLookIsAGapAndAnUnusedLookIsDead()
	{
		var storage = (RoomType)TestFactories.Load<RoomType>("res://scenes/levels/rooms/room_types/storage.tres").Duplicate();
		storage.Looks = [TestFactories.Look("garrison"), TestFactories.Look("sewer"), TestFactories.Look("jungle")];
		var plan = TestFactories.Load<FloorProfile>("res://scenes/levels/generators/floor_profiles/cluster.tres");
		var corridors = TestFactories.Load<DungeonTileFactory>("res://scenes/levels/realms/garrison_corridors.tres");
		Realm RealmIn(string look) => new()
		{
			Id = look, Tag = new WorldTag { Id = look, Kind = WorldTagKind.Realm }, Look = TestFactories.Look(look), FloorCount = 1, Corridors = corridors,
			FloorPlans = [new FloorPlanChoice { Profile = plan }],
		};
		Realm garrison = RealmIn("garrison"), jungle = RealmIn("jungle");
		storage.Placements = [new PlacementProfile { Requires = [garrison.Tag] }, new PlacementProfile { Requires = [jungle.Tag] }];
		var pool = (RoomPool)TestFactories.RoomPool().Duplicate();
		pool.Rooms = [storage];
		var audit = new WorldAudit(new WorldAtlas { Realms = [garrison, jungle] }, pool, null, null, [], [storage]);
		string report = audit.Report();

		AssertBool(audit.Gaps.Any(finding => finding.Subject == storage.Id && finding.Message.Contains("jungle look")))
			.OverrideFailureMessage(report).IsTrue();
		AssertBool(audit.Gaps.Any(finding => finding.Message.Contains("garrison look"))).OverrideFailureMessage(report).IsFalse();
		AssertBool(audit.Findings.Any(finding => finding.Kind == WorldFindingKind.Dead && finding.Subject == storage.Id
			&& finding.Message.Contains("sewer look"))).OverrideFailureMessage(report).IsTrue();
		AssertBool(audit.Findings.Any(finding => finding.Kind == WorldFindingKind.Dead && finding.Subject == "slimy_walls"))
			.OverrideFailureMessage(report).IsTrue();
	}
}