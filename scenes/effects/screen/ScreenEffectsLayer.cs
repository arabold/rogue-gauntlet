using Godot;
using Godot.Collections;
using System.Linq;

/// <summary>
/// Root of <c>screen_effects.tscn</c>: full-screen effects drawn above the 3D world and below the HUD.
/// The layer is the only adapter between the player and the effect drivers. The hosting scene (normally
/// <see cref="Main"/>) calls <see cref="Bind"/> when the player spawns, and the layer passes the player's
/// components to its authored drivers. Drivers therefore stay reusable and depend only on the component they observe.
/// </summary>
[GlobalClass]
public partial class ScreenEffectsLayer : CanvasLayer
{
	/// <summary>Effect whose remaining sight is centered on the bound player. Optional.</summary>
	[Export] public BlindnessScreenEffect Blindness { get; set; }

	[Export] public DarknessCurseDriver DarknessCurse { get; set; }

	/// <summary>Player-centered sight on unlit dark floors. Optional.</summary>
	[Export] public BlindnessScreenEffect Darkness { get; set; }
	[Export] public DarknessScreenEffectDriver DarknessDriver { get; set; }

	/// <summary>Drivers that observe the bound player's <see cref="HealthComponent"/>, e.g. near death.</summary>
	[Export] public Array<HealthScreenEffectDriver> HealthDrivers { get; set; } = [];

	/// <summary>Drivers that observe the bound player's <see cref="BuffController"/>, e.g. poison.</summary>
	[Export] public Array<StatusScreenEffectDriver> StatusDrivers { get; set; } = [];

	/// <summary>Drivers that observe the bound player's <see cref="PlayerInventoryController"/>, e.g. equipping cursed gear.</summary>
	[Export] public Array<CurseScreenEffectDriver> CurseDrivers { get; set; } = [];

	/// <summary>
	/// Fades out the motion of every effect on the layer over <paramref name="duration"/>, keeping its look: under the
	/// death screen the near-death red stays but its heartbeat stops. Effects whose shader has no motion are unaffected.
	/// </summary>
	public void StopMotion(float duration)
	{
		foreach (ScreenEffect effect in GetChildren().OfType<ScreenEffect>())
		{
			effect.StopMotion(duration);
		}
	}

	/// <summary>
	/// Injects <paramref name="player"/> as runtime context. Binding the same player again changes nothing; binding
	/// another player replaces the previous one, and every driver immediately syncs its effect to the new player's state.
	/// </summary>
	public void Bind(Player player)
	{
		if (Blindness != null)
		{
			Blindness.Focus = player;
		}

		if (Darkness != null)
		{
			Darkness.Focus = player;
		}

		if (DarknessCurse != null) DarknessCurse.Curses = player?.Curses;

		if (DarknessDriver != null)
		{
			DarknessDriver.Lighting = player?.Lighting;
		}

		foreach (HealthScreenEffectDriver driver in HealthDrivers)
		{
			if (driver != null)
			{
				driver.Health = player?.HealthComponent;
			}
		}

		foreach (StatusScreenEffectDriver driver in StatusDrivers)
		{
			if (driver != null)
			{
				driver.Buffs = player?.BuffController;
			}
		}

		foreach (CurseScreenEffectDriver driver in CurseDrivers)
		{
			if (driver != null)
			{
				driver.InventoryController = player?.InventoryController;
			}
		}
	}
}