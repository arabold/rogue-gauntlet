using Godot;

/// <summary>The one gameplay reader of exploration, for world presentation. Supports generated content and level-runtime
/// spawns; an initializing level stays concealed, while standalone previews and a level without discovery show everything.</summary>
public sealed class ExplorationVisibility
{
	private readonly Level _level;
	public bool HasLevelContext => _level != null;
	/// <summary>The level's exploration, for readers that wait on <see cref="FloorDiscovery.GroundForgotten"/>; null without one.</summary>
	public FloorDiscovery Discovery => _level?.Discovery;
	public ExplorationVisibility(Node context) => _level = context.GetAncestorOrNull<Level>();
	public bool IsRevealed(Vector3 worldPosition) => _level?.Discovery?.IsRevealedAt(worldPosition) ?? true;
	public bool IsRevealed(Door door) => door != null && (_level?.Discovery?.IsDoorRevealed(door) ?? true);

	/// <summary>Whether the level's hero senses every monster on it (<see cref="FloorDiscovery.HeroSensesMonsters"/>).</summary>
	public bool SensesMonsters => _level?.Discovery?.HeroSensesMonsters == true;
}