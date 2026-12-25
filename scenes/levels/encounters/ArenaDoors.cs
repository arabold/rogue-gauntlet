using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The doors of a gatekeeper's room. A way in slams shut the moment the hero is through it and stays sealed until the
/// gatekeeper dies; from then on it is an ordinary door. Until the hero goes in it never stands open either: it falls shut
/// once they walk away, so nobody shoots in from the hallway. The way out stays sealed until the gatekeeper is dead and the
/// hero comes near, so they see its seal burst and its leaves swing. Nothing is saved: a run resumed in mid-fight starts
/// outside with the way in unsealed, and one resumed after the fight finds ordinary doors.
/// </summary>
public partial class ArenaDoors : Node
{
	/// <summary>How far past a way in the hero's middle must be for the shut door to miss their body.</summary>
	private const float ClearOfDoor = 1f;
	/// <summary>How far a hero who stays outside walks from an open way in before it falls shut.</summary>
	private const float ShutDistance = 4.5f;
	/// <summary>How near the hero comes to the way out before it opens: close enough to have all of it in view.</summary>
	private const float OpenDistance = 5f;
	/// <summary>The gatekeeper's fall has the stage for this long before the way out may open.</summary>
	private const float FallSeconds = 1.2f;
	/// <summary>From the bursting of the seal to the first movement of the leaves.</summary>
	private const float BurstSeconds = .35f;
	/// <summary>A monster this close still stands in the doorway and holds it open.</summary>
	private const float DoorwayReach = 1.5f;

	private GeneratedFloor _floor;
	private RoomRegion _room;
	private List<Door> _waysIn;
	private PlayerLookup _lookup;
	private bool _released;
	private Cooldown _wait;

	/// <summary>Takes over the doors of <paramref name="room"/> until its gatekeeper is dead; <paramref name="gatekeeper"/> names who must fall.</summary>
	public void Initialize(GeneratedFloor floor, RoomRegion room, string gatekeeper)
	{
		_floor = floor;
		_room = room;
		_waysIn = room.Doors.Where(door => door != room.WayOut).ToList();
		room.WayOut.Seal($"Sealed until {gatekeeper} falls");
	}

	/// <summary>The gatekeeper is dead: the ways in are ordinary doors again, and the way out awaits the hero.</summary>
	public void Release()
	{
		_released = true;
		_wait.Start(FallSeconds);
		foreach (var door in _waysIn) door.Unseal();
		SignalBus.EmitPlayerStatusMessage("Nothing holds the way out any longer.", LogSeverity.Discovery);
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_lookup.Find(this, delta) is not Player { IsDead: false } hero) return;
		if (_released) OpenWayOut(hero.GlobalPosition, delta);
		else GuardWaysIn(hero.GlobalPosition);
	}

	private void GuardWaysIn(Vector3 hero)
	{
		bool inside = _room.Tiles.Contains(_floor.Map.WorldToTile(hero));
		foreach (var door in _waysIn)
		{
			// Nothing in play takes the hero out of a sealed room; should anything ever, they must be able to return.
			if (!inside) door.Unseal();
			if (door.IsSealed) continue;
			if (inside)
			{
				// A door's front, +Z, faces its room.
				if (door.ToLocal(hero).Z < ClearOfDoor) continue;
				door.Seal("Sealed");
				SignalBus.EmitPlayerStatusMessage("The door slams shut behind you!", LogSeverity.Warning);
			}
			else if (door.IsOpen && hero.HorizontalDistanceTo(door.GlobalPosition) >= ShutDistance && !IsHeldOpen(door))
			{
				door.Shut();
			}
		}
	}

	private void OpenWayOut(Vector3 hero, double delta)
	{
		var door = _room.WayOut;
		if (!_wait.Tick(delta) || hero.HorizontalDistanceTo(door.GlobalPosition) > OpenDistance) return;
		if (door.IsSealed)
		{
			door.Unseal();
			_wait.Start(BurstSeconds);
			return;
		}
		door.Open();
		SetPhysicsProcess(false);
	}

	private bool IsHeldOpen(Door door) => GetTree().GetNodesInGroup(CombatAllegiance.EnemyGroup).OfType<Node3D>()
		.Any(enemy => enemy.GlobalPosition.HorizontalDistanceTo(door.GlobalPosition) < DoorwayReach);
}
