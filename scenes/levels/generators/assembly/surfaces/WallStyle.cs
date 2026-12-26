using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// A room's wall family: weighted straight pieces (plain, cracked, broken, arched…), shared junction pieces, an
/// optional rhythm piece every few modules (pillared walls), occasional accents (windows, built-in shelves), and the
/// door or frame set into each doorway. Asymmetric pieces face into the room. Data only: new looks are new .tres files,
/// not new code.
/// </summary>
[Tool, GlobalClass]
public partial class WallStyle : Resource
{
	[Export] public string Id { get; set; } = "";
	[Export(PropertyHint.Range, "0.01,10,0.01")] public float Weight { get; set; } = 1;
	/// <summary>Looks this appears in; none means every look.</summary>
	[Export] public WorldTag[] Looks { get; set; } = [];
	/// <summary>Floor motifs this family needs, any one of them (<see cref="WorldTag.Suits"/>); none builds on every floor.</summary>
	[Export] public WorldTag[] Motifs { get; set; } = [];
	[Export] public MeshLibrary Library { get; set; }
	/// <summary>Plain straight pieces by weight; decorations may hang on these.</summary>
	[Export] public Godot.Collections.Dictionary<string, float> Straight { get; set; } = new() { ["wall"] = 1 };
	/// <summary>Whether decorations may hang in front of the corner and half pieces that end each run; off for
	/// families that dress those pieces (chains, slime, moss).</summary>
	[Export] public bool PlainEnds { get; set; } = true;
	/// <summary>Full-width frame set into doorways without a door, so an opening reads as a passage and the wall ends
	/// beside it are finished. An arch's jambs are solid; the way between them stays clear. Empty leaves openings bare.</summary>
	[Export] public string Opening { get; set; } = "wall_open_scaffold";
	/// <summary>The door set into doorways that get one (see <see cref="RoomType.DoorChance"/>), with its own frame in
	/// this family's look. Every style a room type with doors draws from needs one.</summary>
	[Export] public PackedScene DoorScene { get; set; }
	/// <summary>Rhythm piece placed every <see cref="PillarEvery"/> modules along each wall, centered on the run.</summary>
	[Export] public string Pillar { get; set; } = "";
	[Export(PropertyHint.Range, "0,6")] public int PillarEvery { get; set; }
	/// <summary>Occasional feature pieces by weight; decorations never hang on them.</summary>
	[Export] public Godot.Collections.Dictionary<string, float> Accents { get; set; } = [];
	[Export(PropertyHint.Range, "0,1,0.01")] public float AccentChance { get; set; }
	/// <summary>Straight pieces (such as breached walls) replaced with <see cref="FallbackStraight"/> on two-sided corridor partitions.</summary>
	[Export] public string[] ExteriorOnly { get; set; } = [];
	[ExportGroup("Structural Pieces")]
	[Export] public string Half { get; set; } = "wall_half";
	/// <summary>Half pieces by weight, dressed ones included, for the short runs between a floor's corridors; empty lays
	/// <see cref="Half"/> everywhere. Pieces here must be the same on both faces, and decorations hang on none but
	/// <see cref="Half"/> itself.</summary>
	[Export] public Godot.Collections.Dictionary<string, float> CorridorHalves { get; set; } = [];
	[Export] public string Short { get; set; } = "wall_junction_short";
	[Export] public string Corner { get; set; } = "wall_corner";
	[Export] public string TSplit { get; set; } = "wall_Tsplit";
	[Export] public string Crossing { get; set; } = "wall_crossing";
	/// <summary>
	/// The family's own piece for structural props that stand free of the walls (arcades, partitions, archways, columns),
	/// by <see cref="Placeable.Id"/>, so whatever divides a room is built of the same stone as its walls. A prop not
	/// listed keeps its own model. See <see cref="InStone"/>.
	/// </summary>
	[Export] public Godot.Collections.Dictionary<string, string> Structures { get; set; } = [];

	private readonly Dictionary<string, Prop> _structures = [];

	/// <summary>
	/// Primary opaque straight piece used for structural fallbacks, secret doors, and partition walls: the heaviest
	/// <see cref="Straight"/> piece that is not <see cref="ExteriorOnly"/>, the first by name among equals. Never the
	/// first key, since Godot saves a dictionary's keys sorted.
	/// </summary>
	public string FallbackStraight
	{
		get
		{
			var interior = Straight.Keys.Where(key => ExteriorOnly == null || Array.IndexOf(ExteriorOnly, key) < 0).ToArray();
			return (interior.Length > 0 ? interior : Straight.Keys.ToArray()).OrderByDescending(key => Straight[key])
				.ThenBy(key => key, StringComparer.Ordinal).FirstOrDefault() ?? "wall";
		}
	}

	/// <summary>Structural piece set passed to <see cref="BoundaryWallBuilder.Build"/> for this family.</summary>
	public BoundaryWallBuilder.WallPieces Pieces => new(FallbackStraight, Half, Short, Corner, TSplit, Crossing);

	/// <summary><paramref name="prop"/> as this family builds it (<see cref="Structures"/>), or the prop itself. The
	/// family's version keeps the prop's ID and placement rules, and is shared like any other definition.</summary>
	public Prop InStone(Prop prop)
	{
		if (prop == null || !Structures.TryGetValue(prop.Id, out string item)) return prop;
		if (_structures.TryGetValue(prop.Id, out var own)) return own;
		own = (Prop)prop.Duplicate();
		own.Scenes = [];
		own.Library = Library;
		own.Items = [item];
		own.QuarterTurns = 0;
		return _structures[prop.Id] = own;
	}

	/// <summary>Every library piece the family may lay: its straights, accents, structural pieces, structures, pillar and opening.</summary>
	public IEnumerable<string> PieceNames
	{
		get
		{
			var names = Straight.Keys.Concat(Accents.Keys).Concat(CorridorHalves.Keys).Concat([Half, Short, Corner, TSplit, Crossing]).Concat(ExteriorOnly ?? []).Concat(Structures.Values);
			if (PillarEvery > 0) names = names.Append(Pillar);
			return string.IsNullOrEmpty(Opening) ? names : names.Append(Opening);
		}
	}

	public virtual string[] Validate()
	{
		var errors = new List<string>();
		if (string.IsNullOrWhiteSpace(Id) || Library == null || Straight.Count == 0)
			return [$"Wall style {Id}: assign an ID, the wall library and straight pieces."];
		errors.AddRange(PieceNames.Where(name => Library.FindItemByName(name) < 0).Select(name => $"Wall style {Id}: '{name}' is not in the wall library."));
		if (Motifs.Any(motif => motif == null)) errors.Add($"Wall style {Id}: remove empty motif entries.");

		return errors.ToArray();
	}

	/// <summary>
	/// Builds the room's perimeter walls into its wall GridMap and records each edge's depth and decor support as
	/// measured from the pieces on it; accents and pillars drawn for a run end beside a corner give way to the half.
	/// </summary>
	public virtual bool Build(RoomBlueprint room, RandomNumberGenerator rng)
	{
		var pieces = new Dictionary<Vector3I, (Vector2I Tile, Vector2I Outward, string Item)>();
		foreach (var run in room.WallRuns)
		{
			int pillarPhase = PillarEvery > 0 ? (run.Length - 1) / 2 % PillarEvery : -1;
			for (int index = 0; index < run.Length; index++)
			{
				string edge = DrawEdge(rng);
				var tile = run.TileAt(index);
				string item = PillarEvery > 0 && index % PillarEvery == pillarPhase ? Pillar : edge;
				pieces[EdgeCell(tile, run.Outward)] = (tile, run.Outward, item);
			}
		}
		var footprint = room.Footprint;
		var grid = room.Room.WallGridMap;
		var itemIds = new Dictionary<string, int>();
		int FindItem(string name) => itemIds.TryGetValue(name, out int id) ? id : itemIds[name] = Library.FindItemByName(name);
		string fallback = FallbackStraight;
		if (!BoundaryWallBuilder.Build(
			grid,
			footprint.Tiles.Select(tile => (tile, (Vector3I)RoomFootprint.TileCenter(tile))),
			(tile, dx, dz) => !footprint.IsFloor(tile + new Vector2I(dx, dz)) && !room.IsDoorway(tile, new Vector2I(dx, dz)),
			(position, _) => FindItem(pieces.TryGetValue(position, out var piece) ? piece.Item : fallback),
			framedEdges: room.Room.FramedEdges,
			structural: Pieces)) return false;
		var measureCache = new Dictionary<int, (Aabb Bounds, Aabb UpperBounds, string Name)>();
		foreach (var (cell, piece) in pieces)
		{
			var edge = WallFootprints.MeasureEdge(grid, cell, -piece.Outward, Room.TileSize, measureCache);
			room.SetWall(piece.Tile, piece.Outward, edge.Face(IsPlain(edge.Item)));
		}
		return true;
	}

	/// <summary>
	/// Lays the plain straight piece on a perimeter edge whose own piece takes no decor (an accent, a pillar, a breached
	/// wall), for a fixture the room cannot do without, such as a gauntlet row's spout. It keeps the piece's facing, as the
	/// boundary fitter stands the plain piece wherever a variant does not fit, so it always fits. Walkability measured
	/// for the old piece stays, which only keeps later furniture further from it. True when the edge now takes decor.
	/// </summary>
	public bool LayPlain(RoomBlueprint room, Vector2I tile, Vector2I outward)
	{
		var grid = room.Room.WallGridMap;
		var cell = EdgeCell(tile, outward);
		int item = grid.GetCellItem(cell), plain = Library.FindItemByName(FallbackStraight);
		if (item < 0 || item == plain || room.DecorMounts(tile, outward).Length > 0) return false;
		grid.SetCellItem(cell, plain, grid.GetCellItemOrientation(cell));
		var edge = WallFootprints.MeasureEdge(grid, cell, -outward, Room.TileSize);
		room.SetWall(tile, outward, edge.Face(IsPlain(edge.Item)));
		return room.DecorMounts(tile, outward).Length > 0;
	}

	/// <summary>Whether decorations may hang in front of an edge's own piece (a library item): a plain straight piece
	/// (excluding exterior-only breached pieces), or a run end's half piece (-1: corners alone) when <see cref="PlainEnds"/>.</summary>
	public bool IsPlain(int item)
	{
		string name = item < 0 ? null : Library.GetItemName(item);
		if (name == null || name == Half || name == Short) return PlainEnds;
		if (ExteriorOnly != null && Array.IndexOf(ExteriorOnly, name) >= 0) return false;
		if (Straight.ContainsKey(name)) return !Accents.ContainsKey(name) && name != Pillar;
		return name == FallbackStraight;
	}

	/// <summary>
	/// One wall edge: an accent at <see cref="AccentChance"/>, else a straight piece. Both are drawn for every edge so a
	/// style change never reshuffles the rest of a run. When <paramref name="partitionOnly"/> is true (a two-sided wall
	/// separating walkable corridors), accents and breached straight pieces are suppressed for an opaque symmetric wall.
	/// </summary>
	public string DrawEdge(RandomNumberGenerator rng, bool partitionOnly = false)
	{
		bool accent = rng.Randf() < AccentChance && Accents.Count > 0;
		string straight = Weighted.Pick(Straight, rng);
		string accentItem = Accents.Count > 0 ? Weighted.Pick(Accents, rng) : null;
		if (!partitionOnly) return accent ? accentItem : straight;
		return ExteriorOnly != null && Array.IndexOf(ExteriorOnly, straight) >= 0 ? FallbackStraight : straight;
	}

	/// <summary>The wall cell centered on a tile's <paramref name="outward"/> edge.</summary>
	internal static Vector3I EdgeCell(Vector2I tile, Vector2I outward) =>
		(Vector3I)RoomFootprint.TileCenter(tile) + new Vector3I(outward.X, 0, outward.Y) * (Room.TileSize / 2);
}