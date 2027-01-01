using Godot;

/// <summary>
/// What a boss fight does to its world at full <see cref="WorldLighting.Tension"/>. By default the fill dims and leans to
/// the realm's own hue while contrast and color rise, a stronger version of the realm. An arena with a fire of its own
/// (<see cref="ArenaFire"/>) leaves the hue out, so the fight stands in light the rest of the room does not have.
/// </summary>
[Tool, GlobalClass]
public partial class BattleLook : Resource
{
	/// <summary>The share of the fill left; fixtures, lava and the hero's light keep burning and gain by it.</summary>
	[Export(PropertyHint.Range, "0.3,1,0.01")] public float Fill { get; set; } = .78f;
	/// <summary>How far the fill's color goes toward the realm's hue.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float Tint { get; set; } = .5f;
	/// <summary>Multiplies contrast.</summary>
	[Export(PropertyHint.Range, "1,1.5,0.01")] public float Contrast { get; set; } = 1.07f;
	/// <summary>Multiplies saturation.</summary>
	[Export(PropertyHint.Range, "1,1.5,0.01")] public float Saturation { get; set; } = 1.15f;
	/// <summary>Seconds the look takes to build as the battle starts.</summary>
	[Export(PropertyHint.Range, "0,10,0.1,suffix:s")] public float BuildSeconds { get; set; } = 2f;
	/// <summary>Seconds it takes to let go once the battle is over.</summary>
	[Export(PropertyHint.Range, "0,10,0.1,suffix:s")] public float ReleaseSeconds { get; set; } = 3.5f;
}
