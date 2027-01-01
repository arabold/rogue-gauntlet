using Godot;

/// <summary>
/// The fight a gatekeeper floor is built around: <see cref="ArenaDoors"/> hold the doors of the gatekeeper's room until it
/// dies, and a gatekeeper with an entrance of its own makes it once they shut (<see cref="GatekeeperEntrance"/>), its
/// company with it. Once its death has played out, <see cref="WayOutOpening"/> shows the way on. Generation already placed
/// every encounter from the floor's <see cref="EncounterPlan"/>; this only reads it. Cleared IDs own persistence.
/// </summary>
public partial class RealmEncounterController : Node
{
	public string GatekeeperId { get; private set; } = "";
	/// <summary>The cutscene awaiting the hero; null for a gatekeeper that simply stands in its room.</summary>
	public GatekeeperEntrance Entrance { get; private set; }
	/// <summary>The cutscene that opens the way out once the gatekeeper is dead.</summary>
	public WayOutOpening Opening { get; private set; }
	private Level _level;
	private ArenaDoors _doors;
	private bool _inBattle;
	private EnemyBase _gatekeeper;

	public void Initialize(Level level, EncounterPlan plan)
	{
		if (plan.GatekeeperId == null) return;
		_level = level;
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
		if (level.Floor.GatekeeperRoom is not { WayOut: not null } room) return;
		_doors = new ArenaDoors { Name = "ArenaDoors" };
		AddChild(_doors);
		_doors.Initialize(level.Floor, room, plan.Definition.GatekeeperName);
		// Whether its company waits for an entrance shows once the gatekeeper is there.
		foreach (var member in level.Floor.GatekeeperCompany) member.SpawnOnStart = false;
		this.SubscribeUntilExit(spawn, s => s.Spawned += OnGatekeeperSpawned, s => s.Spawned -= OnGatekeeperSpawned);
	}

	private void OnGatekeeperSpawned(Node3D node)
	{
		if (node is not EnemyBase enemy) return;
		_gatekeeper = enemy;
		_doors.HeroSealedIn += BeginBattle;
		this.SubscribeUntilExit(enemy.HealthComponent, h => h.Died += OnGatekeeperDied, h => h.Died -= OnGatekeeperDied);
		Opening = _level.WayOutOpeningScene.Instantiate<WayOutOpening>();
		AddChild(Opening);
		Opening.Prepare(_level, _level.Floor.GatekeeperRoom.WayOut);
		enemy.DeathComponent.PlayedOut += Opening.Play;
		if (enemy.EnemyBehaviorComponent.SpawnAnimation is { IsAvailable: true })
		{
			Entrance = _level.GatekeeperEntranceScene.Instantiate<GatekeeperEntrance>();
			AddChild(Entrance);
			Entrance.Prepare(_level, enemy, _level.Floor.GatekeeperCompany);
			_doors.HeroSealedIn += Entrance.Play;
			return;
		}
		foreach (var member in _level.Floor.GatekeeperCompany) member.Spawn(animate: false);
	}

	/// <summary>Floor generation places the boss offstage. The door closing commits the fight, even on a skipped entrance.</summary>
	private void BeginBattle()
	{
		if (_inBattle) return;
		_inBattle = true;
		SignalBus.EmitBossEncounterChanged(_level, true, _gatekeeper.Definition.BossMusic);
		_level.Lighting?.BeginBattle(_level.Floor.Encounter.Definition.BattleLook);
	}

	private void OnGatekeeperDied()
	{
		_doors.HeroSealedIn -= BeginBattle;
		_doors.Release();
		EndBattle();
	}

	private void EndBattle()
	{
		if (!_inBattle) return;
		_inBattle = false;
		SignalBus.EmitBossEncounterChanged(_level, false, null);
		_level.Lighting?.EndBattle();
	}

	public override void _ExitTree() => EndBattle();
}
