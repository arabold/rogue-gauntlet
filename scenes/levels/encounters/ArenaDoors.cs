using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The doors of a gatekeeper's room. A way in slams shut the moment the hero is through it and stays sealed until the
/// gatekeeper dies; from then on it is an ordinary door. Until the hero goes in it never stands open either: it falls shut
/// once they walk away, so nobody shoots in from the hallway. The way out is sealed from the start and opens in a cutscene
/// of its own (<see cref="WayOutOpening"/>). Nothing is saved: a run resumed in mid-fight starts
/// outside with the way in unsealed, and one resumed after the fight finds ordinary doors.
/// </summary>
public partial class ArenaDoors : Node
{
	/// <summary>A way in has just slammed shut behind the hero.</summary>
	[Signal] public delegate void HeroSealedInEventHandler();

	/// <summary>How far past a way in the hero's middle must be for the shut door to miss their body.</summary>
	private const float ClearOfDoor = 1f;
	/// <summary>How far a hero who stays outside walks from an open way in before it falls shut.</summary>
	private const float ShutDistance = 4.5f;
	/// <summary>A monster this close still stands in the doorway and holds it open.</summary>
	private const float DoorwayReach = 1.5f;

	private GeneratedFloor _floor;
	private RoomRegion _room;
	private List<Door> _waysIn;
	private PlayerLookup _lookup;

	/// <summary>Takes over the doors of <paramref name="room"/> until its gatekeeper is dead; <paramref name="gatekeeper"/> names who must fall.</summary>
	public void Initialize(GeneratedFloor floor, RoomRegion room, string gatekeeper)
	{
		_floor = floor;
		_room = room;
		_waysIn = room.Doors.Where(door => door != room.WayOut).ToList();
		room.WayOut.Seal($"Sealed until {gatekeeper} falls");
	}

	/// <summary>The gatekeeper is dead: the ways in are ordinary doors again.</summary>
	public void Release()
	{
		SetPhysicsProcess(false);
		foreach (var door in _waysIn) door.Unseal();
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_lookup.Find(this, delta) is Player { IsDead: false } hero) GuardWaysIn(hero.GlobalPosition);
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
				EmitSignalHeroSealedIn();
			}
			else if (door.IsOpen && hero.HorizontalDistanceTo(door.GlobalPosition) >= ShutDistance && !IsHeldOpen(door))
			{
				door.Shut();
			}
		}
	}

	private bool IsHeldOpen(Door door) => GetTree().GetNodesInGroup(CombatAllegiance.EnemyGroup).OfType<Node3D>()
		.Any(enemy => enemy.GlobalPosition.HorizontalDistanceTo(door.GlobalPosition) < DoorwayReach);
}
