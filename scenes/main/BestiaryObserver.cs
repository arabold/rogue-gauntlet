using Godot;

/// <summary>Only the gameplay scene records sightings, and only in a saved run, never an unsaved playtest. The camera
/// and explored floor must both show the monster. A mapped room, a distant sensed outline or a sleeping ambush alone never
/// gives an entry away.</summary>
[GlobalClass]
public partial class BestiaryObserver : Node
{
	[Export] public Level Level { get; set; }
	private double _untilPoll;

	public override void _Ready() => SetPhysicsProcess(GameSession.Instance?.IsGameActive == true);

	public override void _PhysicsProcess(double delta)
	{
		_untilPoll -= delta;
		if (_untilPoll > 0 || LoadingScreen.Instance?.IsCovering == true) return;
		_untilPoll = 0.1;
		var camera = GetViewport().GetCamera3D();
		if (camera == null || Level.Discovery == null) return;

		var journal = BestiaryProgress.Current;
		foreach (Node node in GetTree().GetNodesInGroup(CombatAllegiance.EnemyGroup))
		{
			if (node is not EnemyBase enemy || !enemy.DefinitionValid || journal.HasSeen(enemy.Definition.BestiaryId)) continue;
			if (Level.IsAncestorOf(enemy) && CanSee(enemy, camera, Level.Discovery))
				journal.Discover(enemy.Definition.BestiaryId);
		}
	}

	private static bool CanSee(EnemyBase enemy, Camera3D camera, FloorDiscovery discovery) =>
		!enemy.IsHiddenFromHero && enemy.IsVisibleInTree() && !enemy.IsDead
		&& camera.IsPositionInFrustum(enemy.GlobalPosition) && discovery.IsRevealedAt(enemy.GlobalPosition);
}
