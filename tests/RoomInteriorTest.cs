namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Rooms with an interior are furnished the way real rooms are: things by the walls, a few centerpieces, and the middle
/// kept as a walkway, never an empty field. Pools, grates and rugs count. Their interior never cuts a large body off:
/// whatever floor a 0.9 m body reached from the room's widest clearing before the interior pass, it still reaches after,
/// apart from where a new piece stands. Rooms without an interior (arenas, yards, passages) keep their open floor.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class RoomInteriorTest
{
	/// <summary>Widest clearing a furnished room keeps: a central walkway at most 13 m across.</summary>
	private const float WidestWalkway = 6.5f;
	private const ulong Seeds = 6;

	[TestCase]
	public void FurnishedRoomsKeepAWalkwayNotAFieldAndNeverCutLargeBodiesOff()
	{
		var failures = new List<string>();
		foreach (var (type, _) in DebugCatalog.Resources<RoomType>("res://scenes/levels/rooms/room_types"))
		{
			if (type.Interior == null) continue;
			// The same room without its interior: the pass runs last on its own stream, so everything before it matches.
			var bare = (RoomType)type.Duplicate();
			bare.Interior = null;
			for (ulong seed = 1; seed <= Seeds; seed++)
			{
				var options = new RoomAssemblyOptions { Look = type.Looks[0] };
				var before = RoomAssembler.Build(bare, seed, options);
				var after = RoomAssembler.Build(type, seed, options);
				var (point, clearance) = ClearingField.Measure(after).Widest();
				if (clearance > WidestWalkway)
					failures.Add($"{type.Id} seed {seed}: a clearing of {clearance:F1} m around {point}");
				int cut = CutOffCells(before, after);
				if (cut > 0) failures.Add($"{type.Id} seed {seed}: the interior cuts a {InteriorFill.BruteRadius} m body off from {cut} cells");
				before.Room.Free();
				after.Room.Free();
			}
		}
		AssertThat(failures).OverrideFailureMessage(string.Join("\n", failures)).IsEmpty();
	}

	/// <summary>Cells a large body reached before the interior pass but not after, away from every interior piece.</summary>
	private static int CutOffCells(RoomBlueprint before, RoomBlueprint after)
	{
		var start = ClearingField.Measure(before).Widest().Point;
		var reachedBefore = before.Grid.Reachable([start], radius: InteriorFill.BruteRadius);
		var reachedAfter = after.Grid.Reachable([start], radius: InteriorFill.BruteRadius);
		var interior = after.Pieces.Skip(before.Pieces.Count)
			.Select(piece => RoomBlueprint.XZ(piece.Envelope).Grow(InteriorFill.BruteRadius + after.Grid.CellSize)).ToList();
		int cut = 0;
		for (int index = 0; index < reachedBefore.Length; index++)
		{
			if (!reachedBefore[index] || reachedAfter[index]) continue;
			var center = after.Grid.CellCenter(after.Grid.CellOf(index));
			if (!interior.Any(area => area.HasPoint(center))) cut++;
		}
		return cut;
	}
}
