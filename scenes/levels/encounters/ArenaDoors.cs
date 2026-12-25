using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The doors of a gatekeeper's room while it lives. The way out stays sealed until the gatekeeper dies, then swings open by
/// itself. A way in never stands open: it falls shut once the hero is clear of it, so nobody shoots in from the hallway,
/// and is sealed for as long as the hero is inside. Both follow from who is alive and where the hero stands, so nothing is
/// saved: a run resumed in mid-fight, or a hero who teleports out, can never be locked in or out.
/// </summary>
public partial class ArenaDoors : Node
{
	/// <summary>How far the hero is from a way in before it falls shut: never on top of them, and past a dodge's reach.</summary>
	private const float ShutDistance = 4.5f;
	/// <summary>A monster this close still stands in the doorway and holds it open.</summary>
	private const float DoorwayReach = 1.5f;
	private static readonly StringName PlayerGroup = "player", EnemyGroup = "enemy";

	private GeneratedFloor _floor;
	private RoomRegion _room;
	private List<Door> _waysIn;
	private Player _hero;

	/// <summary>Takes over the doors of <paramref name="room"/> until <see cref="Release"/>; <paramref name="gatekeeper"/> names who must fall.</summary>
	public void Initialize(GeneratedFloor floor, RoomRegion room, string gatekeeper)
	{
		_floor = floor;
		_room = room;
		_waysIn = room.Doors.Where(door => door != room.WayOut).ToList();
		room.WayOut.Seal($"Sealed until {gatekeeper} falls");
	}

	/// <summary>The gatekeeper is dead: every door opens for good.</summary>
	public void Release()
	{
		SetPhysicsProcess(false);
		foreach (var door in _waysIn) door.Unseal();
		_room.WayOut.Unseal();
		_room.WayOut.Open();
		SignalBus.EmitPlayerStatusMessage("The way out swings open.", LogSeverity.Discovery);
	}

	public override void _PhysicsProcess(double delta)
	{
		if (!IsInstanceValid(_hero)) _hero = GetTree().GetFirstNodeInGroup(PlayerGroup) as Player;
		if (_hero == null || _hero.IsDead || !_hero.IsInsideTree()) return;
		bool inside = _floor.RoomIdAt(_floor.Map.WorldToTile(_hero.GlobalPosition)) == _room.Id;
		foreach (var door in _waysIn)
		{
			if (!inside) door.Unseal();
			if (door.IsSealed || _hero.GlobalPosition.HorizontalDistanceTo(door.GlobalPosition) < ShutDistance) continue;
			if (door.IsOpen && IsHeldOpen(door)) continue;
			door.Shut();
			if (!inside) continue;
			door.Seal("Sealed");
			SignalBus.EmitPlayerStatusMessage("The door slams shut behind you!", LogSeverity.Warning);
		}
	}

	private bool IsHeldOpen(Door door) => GetTree().GetNodesInGroup(EnemyGroup).OfType<Node3D>()
		.Any(enemy => enemy.GlobalPosition.HorizontalDistanceTo(door.GlobalPosition) < DoorwayReach);
}
