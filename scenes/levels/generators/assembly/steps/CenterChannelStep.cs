using Godot;

/// <summary>
/// A great fountain on the room's middle tile with a channel running from it toward each side. Each ends at a wall
/// fountain (<see cref="Outlets"/>) where one fits, else in a drain, and stops short of a doorway. Needs a room of odd
/// width and length, whose middle is a tile.
/// </summary>
[Tool, GlobalClass]
public partial class CenterChannelStep : ChannelStep
{
	/// <summary>Optional wall fountains at the channels' far ends.</summary>
	[Export] public Placeable[] Outlets { get; set; } = [];

	public CenterChannelStep() => MaximumCount = 1;

	public override int Furnish(RoomBlueprint room, RandomNumberGenerator rng)
	{
		// Another liquid's fountain already fills the middle, which settles a required one too.
		if (room.Channels.Count > 0) return MinimumCount;
		var footprint = room.Footprint;
		if (!Suits(room) || footprint.Width % 2 == 0 || footprint.Length % 2 == 0) return 0;
		var middle = new Vector2I(footprint.Width / 2, footprint.Length / 2);
		var plan = Next(room, rng, out var choice);
		if (!IsOpen(room, middle) || !TryPlace(room, choice, plan, new Transform3D(Basis.Identity, RoomFootprint.TileCenter(middle)))) return 0;
		foreach (var direction in new Vector2I[] { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) })
		{
			var last = middle;
			while (IsOpen(room, last + direction)) last += direction;
			if (room.IsDoorway(last, direction)) last -= direction;
			if (last == middle) continue;
			room.OpenChannel(Channel, middle + direction, -direction);
			for (var tile = middle + direction; tile != last; tile += direction) Link(room, tile, tile + direction);
			if (Outlets.Length == 0) continue;
			foreach (var run in room.WallRuns)
			{
				int index = run.Outward == direction ? run.IndexOf(last) : -1;
				if (index < 0) continue;
				var outlet = room.Pick(Outlets, rng);
				if (outlet != null) TryFeed(room, outlet, outlet.Compose(room, rng), run, index);
				break;
			}
		}
		return 1;
	}
}