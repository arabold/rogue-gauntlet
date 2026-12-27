using Godot;
using System;

public enum CurseFamily { Bloodthirst, Burden, Blight, Darkness, Backlash, Brittleness, Volatility, RestlessDead }

[Flags]
public enum CurseGear { Martial = 1, Armor = 2, Jewelry = 4, Magic = 8 }

/// <summary>One immutable family shared by ordinary bindings and bargains. Only the latter grant Benefit.</summary>
[Tool, GlobalClass]
public partial class CurseProfile : Resource
{
	[Export] public CurseFamily Family { get; set; }
	[Export] public CurseGear Gear { get; set; }
	[Export] public float Weight { get; set; } = 1;
	/// <summary>One sentence for the player's Notes when this binding takes hold.</summary>
	[Export] public string BindingMessage { get; set; } = "";
	[Export] public string DrawbackText { get; set; } = "";
	[Export] public string BenefitText { get; set; } = "";
	[Export] public float Drawback { get; set; }
	[Export] public float Benefit { get; set; }
	[Export] public int Count { get; set; }
	[Export] public float Seconds { get; set; }
	[Export] public float Radius { get; set; }
	[Export] public float ReturnHealth { get; set; }
	public string DisplayName => Family == CurseFamily.RestlessDead ? "Restless Dead" : Family.ToString();

	internal bool Valid => float.IsFinite(Weight) && Weight > 0 && float.IsFinite(Drawback) && Drawback > 0
		&& float.IsFinite(Benefit) && Benefit > 0 && Family switch
		{
			CurseFamily.Brittleness => Gear == CurseGear.Armor && Seconds > 0 && float.IsFinite(Seconds) && Count > 0 && Count * Drawback <= 1,
			CurseFamily.Volatility => Gear == CurseGear.Martial && Seconds > 0 && float.IsFinite(Seconds) && Count > 0 && Radius > 0 && float.IsFinite(Radius),
			CurseFamily.RestlessDead => Gear == (CurseGear.Martial | CurseGear.Jewelry) && Seconds > 0 && float.IsFinite(Seconds)
				&& Drawback <= 1 && ReturnHealth is > 0 and <= 1,
			_ => Enum.IsDefined(Family) && Gear != 0
		};

	public string Id => Family.ToString().ToLowerInvariant();

	public static CurseGear GearOf(ICursable item) => item switch
	{
		EquipableItem { Quality: ItemQuality.Unique } or PortableLightItem => 0,
		MagicStaff or SpellCrystal => CurseGear.Magic,
		Weapon => CurseGear.Martial,
		Armor => CurseGear.Armor,
		IdentifiableEquipableItem => CurseGear.Jewelry,
		_ => 0,
	};

	public bool Accepts(ICursable item) => (Gear & GearOf(item)) != 0
		&& (item is not EquipableItem { AlwaysCursed: true } || Family == CurseFamily.Darkness);
}