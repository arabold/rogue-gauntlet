using Godot;

/// <summary>
/// Central switch for noisy runtime diagnostics that are useful while debugging but costly during combat.
/// </summary>
public static class GameDebug
{
	public static bool CombatLogsEnabled { get; set; } = false;
	public static bool AiLogsEnabled { get; set; } = false;
	public static bool SpellLightsEnabled { get; set; } = true;

	/// <summary>
	/// See-through-wall x-ray silhouettes. Each is a play/accessibility aid, on by
	/// default and toggleable from the in-game debug menu. The silhouettes still only
	/// render where occluded and (for monsters/loot) only in discovered rooms.
	/// </summary>
	public static bool DoorXrayEnabled { get; set; } = true;
	public static bool MonsterXrayEnabled { get; set; } = true;
	public static bool LootXrayEnabled { get; set; } = true;

	/// <summary>Whether walls that hide the hero are cut down to a stub (<see cref="WallCutaway"/>).</summary>
	public static bool WallCutawayEnabled
	{
		get;
		set
		{
			if (field == value) return;
			field = value;
			SurfaceFinishMaterials.ReshadeAll();
		}
	} = true;

	/// <summary>
	/// Hides the on-screen interface for recording footage (<see cref="VisualEffectsTool.InterfaceHidden"/>). Kept here
	/// because a floor change reloads the scene, and a recording should stay clean across the stairs.
	/// </summary>
	public static bool InterfaceHidden { get; set; }

	public static void Combat(string message)
	{
		if (CombatLogsEnabled)
		{
			GD.Print(message);
		}
	}

	public static void Ai(string message)
	{
		if (AiLogsEnabled)
		{
			GD.Print(message);
		}
	}
}
