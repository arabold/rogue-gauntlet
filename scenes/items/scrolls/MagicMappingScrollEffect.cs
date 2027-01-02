using Godot;

/// <summary>
/// Puts the whole floor's layout on the hero's map (<see cref="FloorDiscovery.Map"/>): every room, corridor, door and
/// stair. It also ends forgetfulness, which would keep the map away. The world's fog stays, so rooms, their loot and what waits in them are still found by walking in.
/// </summary>
[Tool]
[GlobalClass]
public partial class MagicMappingScrollEffect : ScrollEffect
{
	public override void Apply(Player player)
	{
		FloorDiscovery discovery = player?.GetAncestorOrNull<Level>()?.Discovery;
		if (discovery == null) return;
		player.BuffController?.EndState(ActorState.Forgetful);
		discovery.Map();
		Announce();
	}
}