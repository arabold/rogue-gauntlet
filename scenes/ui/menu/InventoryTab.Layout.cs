using Godot;
using System.Linq;

/// <summary>Where everything stands on the page, and how the focus moves between its niches.</summary>
public partial class InventoryTab
{
	private const float HeadingHeight = 44;

	private int PackColumns => List.Grid.Columns;

	/// <summary>
	/// Sizes the page between a phone's (800 pixels high) and a desktop's (1080): niches, gaps and the item box grow
	/// together.
	/// </summary>
	private void Arrange()
	{
		if (Size.X <= 0 || Size.Y <= 0) return;
		float room = Room;
		var layout = new ItemPageLayout(room);
		float slot = layout.Slot, between = Mathf.Lerp(140, 172, room), rowGap = Mathf.Lerp(92, 118, room), row = slot + rowGap;
		float dollWidth = slot * 2 + between, dollHeight = slot * 3 + rowGap * 2, dollTop = layout.Top + HeadingHeight;
		float left = layout.Place(List, Card, Size, dollWidth + layout.Gap);

		Niche.Place(left - 100, dollTop - 34, dollWidth + 200, dollHeight + 68);
		Hero.Place(left - 30, dollTop + Mathf.Lerp(10, 16, room), dollWidth + 60, dollHeight - Mathf.Lerp(4, 6, room));
		(GearSlotPanel Panel, float X, float Y)[] doll =
		[
			(HeadSlot, 0, 0), (ChestSlot, dollWidth - slot, 0), (NeckSlot, (dollWidth - slot) / 2, slot / 2),
			(MainHandSlot, 0, row), (OffHandSlot, dollWidth - slot, row),
			(RightRingSlot, 0, row * 2), (LeftRingSlot, dollWidth - slot, row * 2),
		];
		foreach ((GearSlotPanel panel, float x, float y) in doll) panel.Place(left + x, dollTop + y, slot, slot);
		float load = Mathf.Lerp(84, 98, room);
		LoadSlot.Place(left + (slot - load) / 2, dollTop + row - load - Mathf.Lerp(2, 6, room), load, load);
	}

	/// <summary>The worn niches row by row, as the focus walks them.</summary>
	private GearSlotPanel[][] DollRows => LoadSlot.Visible
		? [[HeadSlot, NeckSlot, ChestSlot], [LoadSlot], [MainHandSlot, OffHandSlot], [RightRingSlot, LeftRingSlot]]
		: [[HeadSlot, NeckSlot, ChestSlot], [MainHandSlot, OffHandSlot], [RightRingSlot, LeftRingSlot]];

	/// <summary>
	/// Leads the focus on from the selected niche: within the worn gear, within the pack, and across at the same height.
	/// While a scroll asks for its target it goes from one thing it can act on to the next.
	/// </summary>
	private void Route()
	{
		if (Player == null || _selected is not GearSlotPanel from || !IsInstanceValid(from)) return;
		if (_reading != null)
		{
			GearSlotPanel[] targets = [.. Targets];
			int at = System.Array.IndexOf(targets, from);
			if (at < 0) return;
			GearSlotPanel previous = targets[(at + targets.Length - 1) % targets.Length], next = targets[(at + 1) % targets.Length];
			Lead(from, previous, next, previous, next);
			return;
		}

		GearSlotPanel[] pack = [.. PackPanels.Where(panel => panel.Slot != null)];
		int place = System.Array.IndexOf(pack, from);
		if (place >= 0) RoutePack(pack, place);
		else RouteDoll(pack, from);
	}

	private void RoutePack(GearSlotPanel[] pack, int place)
	{
		GearSlotPanel At(int index) => pack.ElementAtOrDefault(index) ?? pack[place];
		int column = place % PackColumns;
		// The load niche hangs between two rows of worn gear, so the way across never leads there.
		GearSlotPanel[][] rows = [.. DollRows.Where(row => row[0] != LoadSlot)];
		int row = Mathf.Clamp(place / PackColumns - Mathf.RoundToInt(List.ScrolledRows), 0, rows.Length - 1);
		Lead(pack[place], column > 0 ? At(place - 1) : Solid(rows[row][^1]), column < PackColumns - 1 ? At(place + 1) : pack[place],
			At(place - PackColumns), At(place + PackColumns));
	}

	private void RouteDoll(GearSlotPanel[] pack, GearSlotPanel from)
	{
		GearSlotPanel[][] rows = DollRows;
		int row = System.Array.FindIndex(rows, candidates => candidates.Contains(from));
		if (row < 0) return;
		int column = System.Array.IndexOf(rows[row], from);
		float across = rows[row].Length > 1 ? column / (rows[row].Length - 1f) : 0;

		GearSlotPanel Beside(int step)
		{
			int to = Mathf.Clamp(row + step, 0, rows.Length - 1);
			// From the right side the load niche on the left is out of the way.
			if (rows[to][0] == LoadSlot && across > 0.4f) to += step;
			return Solid(rows[to][Mathf.RoundToInt(across * (rows[to].Length - 1))]);
		}

		bool last = column == rows[row].Length - 1 || from == MainHandSlot && OffHandSlot.Echo != null;
		int height = Mathf.RoundToInt(List.ScrolledRows) + System.Array.FindIndex(DollRows.Where(candidates => candidates[0] != LoadSlot).ToArray(), candidates => candidates.Contains(from) || from == LoadSlot && candidates[0] == MainHandSlot);
		GearSlotPanel right = !last ? rows[row][column + 1] : pack.Length > 0 ? pack[Mathf.Clamp(height * PackColumns, 0, pack.Length - 1)] : from;
		Lead(from, column > 0 ? rows[row][column - 1] : from, right, Beside(-1), Beside(1));
	}

	/// <summary>The off hand a two-handed weapon also fills stands for the main hand.</summary>
	private GearSlotPanel Solid(GearSlotPanel panel) => panel.Echo != null ? MainHandSlot : panel;

	private static void Lead(ItemSlotPanel from, ItemSlotPanel left, ItemSlotPanel right, ItemSlotPanel up, ItemSlotPanel down)
	{
		from.Button.FocusNeighborLeft = left.Button.GetPath();
		from.Button.FocusNeighborRight = right.Button.GetPath();
		from.Button.FocusNeighborTop = up.Button.GetPath();
		from.Button.FocusNeighborBottom = down.Button.GetPath();
	}
}