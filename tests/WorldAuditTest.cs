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
			TestFactories.Load<MobFactory>(TestFactories.EncounterCatalogPath),
			TestFactories.Load<ThreatProfile>(TestFactories.ThreatProfilePath));
		foreach (var finding in audit.Findings.Where(finding => finding.Kind != WorldFindingKind.Gap)) GD.Print(finding);
		AssertArray(audit.Gaps.Select(finding => finding.ToString()).ToArray()).IsEmpty();
	}

	/// <summary>
	/// Tiered loot whose bands drift from the atlas's gear bands is a gap, and a gear slot some depths cannot fill is a
	/// coverage finding: here helmets exist only at tier 1, so the second realm drops none.
	/// </summary>
	[TestCase]
	public void LootBandsFollowTheAtlasAndGearSlotsShowTheirCoverage()
	{
		var atlas = new WorldAtlas { Realms = [TestFactories.Realm("first", floors: 3), TestFactories.Realm("second", floors: 3)], GearOverlapFloors = 0 };
		LootTableItem Gear(int tier, ValidSlots slot)
		{
			var item = new EquipableItem { ValidSlots = slot };
			item.Set(EquipableItem.PropertyName.Tier, tier);
			return new LootTableItem { Item = item };
		}
		LootPool Pool(params Vector2I[] bands) => new()
		{
			Items = [Gear(1, ValidSlots.Head), Gear(1, ValidSlots.WeaponHand), Gear(2, ValidSlots.WeaponHand)],
			TierBands = new TierDepthBands { Bands = [.. bands] },
		};
		WorldAudit Audit(LootPool pool) => new(atlas, null, null, null, [pool], []);

		var matching = Audit(Pool(new Vector2I(1, 3), new Vector2I(4, 0)));
		AssertBool(matching.Gaps.Any(finding => finding.Subject.StartsWith("loot pool"))).IsFalse();
		AssertBool(matching.Findings.Any(finding => finding.Kind == WorldFindingKind.Coverage && finding.Subject == "helmets"
			&& finding.Message.Contains("4–6"))).IsTrue();
		AssertBool(matching.Findings.Any(finding => finding.Kind == WorldFindingKind.Coverage && finding.Subject == "weapons")).IsFalse();
		AssertBool(Audit(Pool(new Vector2I(1, 5), new Vector2I(6, 0))).Gaps.Any(finding => finding.Subject.StartsWith("loot pool"))).IsTrue();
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
			Id = look, Tag = TestFactories.RealmTag(look), Look = TestFactories.Look(look), FloorCount = 1, Corridors = corridors,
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