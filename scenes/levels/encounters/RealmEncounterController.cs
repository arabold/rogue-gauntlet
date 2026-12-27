using Godot;

/// <summary>
/// A realm floor's descent objective: on a gatekeeper floor the exit stays sealed until the gatekeeper dies. Generation
/// already placed every encounter from the floor's <see cref="EncounterPlan"/>; this only reads it. Cleared IDs own persistence.
/// </summary>
public partial class RealmEncounterController : Node
{
	public bool DescentUnlocked { get; private set; } = true;
	public string GatekeeperId { get; private set; } = "";
	private Label3D _objective;
	private bool _isAnchorGoal;

	public void Initialize(Level level, EncounterPlan plan)
	{
		if (plan.GatekeeperId == null) return;
		GatekeeperId = plan.GatekeeperId;
		DescentUnlocked = level.Run.IsCleared(GatekeeperId);
		Node3D goal = level.Floor.Goal;
		_isAnchorGoal = goal is WorldAnchor;
		string name = plan.Definition.GatekeeperName;
		if (goal != null)
		{
			if (goal is LevelTransitionTrigger trigger)
			{
				trigger.RejectedWalkDirection = Vector3.Forward;
			}
			string unlockedText = _isAnchorGoal ? $"{name} defeated — World-Anchor unsealed" : $"{name} defeated — descent open";
			string lockedText = _isAnchorGoal ? $"Defeat {name} to unseal the World-Anchor" : $"Defeat {name} to descend";
			_objective = new WorldLabel3D { Text = DescentUnlocked ? unlockedText : lockedText, Position = Vector3.Up * 4,
				Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
				NoDepthTest = true, RenderPriority = FloatingLabel.LabelRenderPriority, Layers = VisualHelper.InterfaceRenderLayer,
				Modulate = new Color(1, .72f, .25f) };
			_objective.AddChild(new ConstantScreenSize3D { Target = _objective });
			goal.AddChild(_objective);
		}
		var bossErrors = MonsterSceneValidator.ValidateScene(plan.Gatekeeper, out _);
		if (bossErrors.Length > 0)
		{
			DescentUnlocked = false;
			if (_objective != null) _objective.Text = "Invalid gatekeeper configuration — descent locked";
			GD.PushError("Invalid gatekeeper scene: " + string.Join("; ", bossErrors));
			return;
		}
		var spawn = level.Floor.GatekeeperSpawn;
		if (spawn == null)
		{
			GD.PushError("Gatekeeper could not be placed; descent remains locked.");
			return;
		}
		this.SubscribeUntilExit(spawn, s => s.Spawned += OnGatekeeperSpawned, s => s.Spawned -= OnGatekeeperSpawned);
	}

	private void OnGatekeeperSpawned(Node3D node)
	{
		if (node is EnemyBase enemy)
		{
			this.SubscribeUntilExit(enemy.HealthComponent, h => h.Died += Unlock, h => h.Died -= Unlock);
		}
	}

	private void Unlock()
	{
		DescentUnlocked = true;
		if (GodotObject.IsInstanceValid(_objective))
		{
			_objective.Text = _isAnchorGoal ? "World-Anchor unsealed" : "Descent open";
		}
	}
}
