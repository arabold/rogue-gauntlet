using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// A family of whole floor tiles with a narrow run of liquid let into them (`asset-studio/tiles/channels.py`), and which
/// piece each tile of a network takes. Channels are floor like any other: actors walk across them, but nothing stands on
/// them. A <see cref="ChannelStep"/> plans the network; <see cref="FloorStyle"/> lays it with the floor.
/// Authored pieces open to +X and -X (straight, crossing), +X (end), +X and +Z (corner), or +X, -X and -Z (tee).
/// </summary>
[Tool, GlobalClass]
public partial class FloorChannel : Resource
{
	/// <summary>Half the width of the channel with its kerbs, which furniture stays off.</summary>
	public const float HalfWidth = .62f;

	[Export] public MeshLibrary Library { get; set; }
	[Export] public string[] Straight { get; set; } = [];
	/// <summary>A straight piece under a grate, where a path leads across.</summary>
	[Export] public string Crossing { get; set; } = "";
	/// <summary>A round drain the channel runs into.</summary>
	[Export] public string End { get; set; } = "";
	[Export] public string Corner { get; set; } = "";
	[Export] public string Tee { get; set; } = "";

	private static readonly Vector2I East = new(1, 0), West = new(-1, 0), South = new(0, 1), North = new(0, -1);

	public string[] Validate() => Library == null
		? ["Floor channel: assign the floor library."]
		: Straight.Concat([Crossing, End, Corner, Tee]).DefaultIfEmpty("").Where(item => Library.FindItemByName(item) < 0)
			.Select(item => $"Floor channel: '{item}' is not in the floor library.")
			.Concat(Straight.Length == 0 ? ["Floor channel: assign a straight piece."] : []).ToArray();

	/// <summary>The piece and quarter-turn orientation for a tile open to <paramref name="arms"/>, one to three sides.</summary>
	public (string Item, int Orientation) Piece(IReadOnlySet<Vector2I> arms, bool grated, RandomNumberGenerator rng)
	{
		var (item, authored) = arms.Count switch
		{
			1 => (End, new[] { East }),
			2 when arms.Contains(-arms.First()) => (grated ? Crossing : Straight[rng.RandiRange(0, Straight.Length - 1)], new[] { East, West }),
			2 => (Corner, new[] { East, South }),
			_ => (Tee, new[] { East, West, North }),
		};
		for (int turn = 0; turn < 4; turn++)
		{
			if (arms.SetEquals(authored)) return (item, GridTurns.Upright[turn]);
			// A quarter turn about +Y carries +X to -Z.
			authored = authored.Select(arm => new Vector2I(arm.Y, -arm.X)).ToArray();
		}
		return (Tee, GridTurns.Turn0);
	}
}