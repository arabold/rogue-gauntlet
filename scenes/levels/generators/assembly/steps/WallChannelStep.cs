using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Fountains spaced evenly along a long wall, joined by a channel that runs before them and drains a tile beyond the outermost.
/// The channel keeps to the tiles beside the wall, so the middle of the room stays plain floor.
/// </summary>
[Tool, GlobalClass]
public partial class WallChannelStep : ChannelStep
{
	/// <summary>Tiles of wall per fountain.</summary>
	private const int Spacing = 3;

	public override int Furnish(RoomBlueprint room, RandomNumberGenerator rng)
	{
		if (!Suits(room)) return 0;
		int count = 0, limit = Limit(room);
		// Corner tiles stay free for fire bowls, and a lone tile between two doorways is no place for a fountain.
		var runs = room.WallRuns.Where(run => run.Length >= 3 && run.Outward.X != 0).ToList();
		Shuffle(runs, rng);
		foreach (var run in runs)
		{
			int first = 1, span = run.Length - 2;
			int wanted = Mathf.Max(1, Mathf.RoundToInt((float)span / Spacing));
			var fed = new List<int>();
			for (int k = 0; k < wanted && count < limit; k++)
			{
				int index = first + Mathf.FloorToInt((k + .5f) * span / wanted);
				var plan = Next(room, rng, out var choice);
				if (!TryFeed(room, choice, plan, run, index)) continue;
				fed.Add(index);
				count++;
			}
			if (fed.Count == 0) continue;
			int from = Mathf.Max(first, fed.Min() - 1), to = Mathf.Min(first + span - 1, fed.Max() + 1);
			foreach (int start in fed)
			{
				for (int index = start; index < to && IsOpen(room, run.TileAt(index + 1)); index++) Link(room, run.TileAt(index), run.TileAt(index + 1));
				for (int index = start; index > from && IsOpen(room, run.TileAt(index - 1)); index--) Link(room, run.TileAt(index), run.TileAt(index - 1));
			}
		}
		return count;
	}
}