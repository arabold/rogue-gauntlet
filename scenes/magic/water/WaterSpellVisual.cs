using Godot;

/// <summary>Configures a composed ice or water effect without owning gameplay state.</summary>
public partial class WaterSpellVisual : VisualEffectInstance, IGuardVisual, IAreaSpellVisual
{
	[Export] public CrystalField Crystals { get; set; }
	[Export] public HailstormVisual Hailstorm { get; set; }
	[Export] public bool Area { get; set; }
	[Export] public float AreaRadiusAtUnitScale { get; set; } = 4.375f;
	/// <summary>
	/// Moves the crystal ring out to the gameplay radius at its authored crystal size instead of scaling the whole
	/// visual, so a wall stays the same height however large its ring is.
	/// </summary>
	[Export] public bool RingAtRadius { get; set; }
	[Export] public float CrystalRadiusInset { get; set; } = .35f;
	[Export] public float WallRiseDelay { get; set; }
	[Export] public Node3D[] RingScalers { get; set; } = [];
	public float PreviewRadius { get; private set; }
	public bool ConfigureGuard(int level, ulong cosmeticSeed)
	{
		if (Area || Timeline?.Sustained != true || Crystals == null) return false;
		ConfigureLevel(level); return true;
	}
	public void FlashGuard() { }
	public void ConfigureLevel(int level)
	{
		int tier = Mathf.Clamp(level, 1, SpellLevels.Max);
		Crystals?.ConfigureLevel(tier);
		Hailstorm?.ConfigureLevel(tier);
	}
	/// <summary>Configures the level and sizes an area visual to its gameplay radius, before it enters the tree.</summary>
	public bool ConfigureArea(int level, float radius)
	{
		if (!Area || Timeline == null || !float.IsFinite(radius) || radius <= 0 || !float.IsFinite(AreaRadiusAtUnitScale) || AreaRadiusAtUnitScale <= 0) return false;
		ConfigureLevel(level);
		PreviewRadius = radius;
		if (RingAtRadius)
		{
			if (Crystals != null)
			{
				float crystalRadius = Mathf.Max(.5f, radius - CrystalRadiusInset);
				Crystals.Radius = Crystals.InnerRadius = crystalRadius;
			}
			if (RingScalers != null)
			{
				float ratio = radius / AreaRadiusAtUnitScale;
				foreach (var scaler in RingScalers)
					if (scaler != null) scaler.Scale = new Vector3(ratio, 1f, ratio);
			}
		}
		else
		{
			float h = radius / AreaRadiusAtUnitScale;
			float v = Hailstorm != null ? h : Mathf.Clamp(Mathf.Lerp(1f, h, .35f), .95f, 1.45f);
			Scale = new Vector3(h, v, h);
		}
		return true;
	}
	public void SetAreaVisibility(AreaVisibility visibility) => SetVisibility(visibility);
	/// <summary>A ring raised at the radius takes hold of the whole area once its crystals or barrier stand.</summary>
	public override AreaFront Front => RingAtRadius ? AreaFront.Instant with { Delay = Crystals?.RiseSeconds ?? WallRiseDelay } : base.Front;
	public override void SetVisibility(AreaVisibility visibility)
	{
		base.SetVisibility(visibility);
		Crystals?.SetVisibility(visibility);
	}
}