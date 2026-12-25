using System.Linq;
using Godot;

/// <summary>
/// The fight a gatekeeper floor is built around: <see cref="ArenaDoors"/> hold the doors of the gatekeeper's room until it
/// dies. Generation already placed every encounter from the floor's <see cref="EncounterPlan"/>; this only reads it.
/// Cleared IDs own persistence.
/// </summary>
public partial class RealmEncounterController : Node
{
	public string GatekeeperId { get; private set; } = "";
	private ArenaDoors _doors;

	public void Initialize(Level level, EncounterPlan plan)
	{
		if (plan.GatekeeperId == null) return;
		GatekeeperId = plan.GatekeeperId;
		if (level.Run.IsCleared(GatekeeperId)) return;
		var errors = MonsterSceneValidator.ValidateScene(plan.Gatekeeper, out _);
		var spawn = level.Floor.GatekeeperSpawn;
		if (errors.Length > 0 || spawn == null)
		{
			// Sealing its room would trap the hero with nothing to kill.
			GD.PushError("The gatekeeper could not be placed, so its room stays open. " + string.Join("; ", errors));
			return;
		}
		// Only a debug floor profile builds a gatekeeper's floor without its room.
		var room = level.Floor.Rooms.FirstOrDefault(region => region.WayOut != null);
		if (room == null) return;
		_doors = new ArenaDoors { Name = "ArenaDoors" };
		AddChild(_doors);
		_doors.Initialize(level.Floor, room, plan.Definition.GatekeeperName);
		this.SubscribeUntilExit(spawn, s => s.Spawned += OnGatekeeperSpawned, s => s.Spawned -= OnGatekeeperSpawned);
	}

	private void OnGatekeeperSpawned(Node3D node)
	{
		if (node is EnemyBase enemy)
		{
			this.SubscribeUntilExit(enemy.HealthComponent, h => h.Died += _doors.Release, h => h.Died -= _doors.Release);
		}
	}
}