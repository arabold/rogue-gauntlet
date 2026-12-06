using Godot;

/// <summary>Configures an authored fire visual and delegates its motion to scene components.</summary>
public partial class FireSpellVisual : VisualEffectInstance, IAreaSpellVisual, IGuardVisual, IFallingStrikeVisual
{
	[Export] public FireBurstMotion Burst { get; set; }
	[Export] public FireSweepMotion Sweep { get; set; }
	[Export] public FireGuardMotion Guard { get; set; }
	[Export] public FallingMeteorVisual Meteor { get; set; }
	[Export] public float AreaRadiusAtUnitScale { get; set; } = 4.375f;
	[Export] public float[] AreaRadii { get; set; } = [4.8f, 5.8f, 7f, 8.2f, 9.5f];
	public float PreviewRadius { get; private set; }
	public AreaVisibility Visibility { get; private set; }
	public bool Cosmetic { get; set; }

	/// <summary>Applies a tier before entering the tree, without changing shared materials.</summary>
	public void ConfigureLevel(int level)
	{
		int tier = Mathf.Clamp(level, 1, SpellLevels.Max), index = tier - 1;
		float scale = Guard != null ? 1f : index switch { 0 => .85f, 1 => 1.05f, 2 => 1.25f, 3 => 1.45f, _ => 1.65f };
		if ((Burst != null || Sweep != null) && index < AreaRadii.Length && AreaRadiusAtUnitScale > 0)
		{
			PreviewRadius = AreaRadii[index];
			scale = Sweep != null ? 1f : PreviewRadius / AreaRadiusAtUnitScale;
		}
		Scale = Vector3.One * scale;
		Burst?.ConfigureLevel(tier); Sweep?.ConfigureLevel(tier); Guard?.ConfigureLevel(tier);
	}
	/// <summary>Configures Fire Serpent's level and gameplay sweep radius before entering the tree.</summary>
	public void ConfigureSweep(int level, float radius)
	{
		ConfigureLevel(level);
		PreviewRadius = radius;
		Sweep?.ConfigureArea(level, radius);
	}
	public override void SetVisibility(AreaVisibility visibility)
	{
		Visibility = visibility; base.SetVisibility(visibility);
	}
	/// <summary>Configure a flame burst to the combat definition's radius before entering the tree.</summary>
	public bool ConfigureArea(int level, float radius)
	{
		if (Burst == null || Timeline == null || Burst.Timeline != Timeline || Timeline.Sustained
			|| !float.IsFinite(Timeline.Duration) || Timeline.Duration <= 0 || AreaRadii == null
			|| !float.IsFinite(AreaRadiusAtUnitScale) || AreaRadiusAtUnitScale <= 0 || !float.IsFinite(radius) || radius <= 0
			|| Burst.Ribbons is not { Length: > 0 } || System.Array.Exists(Burst.Ribbons, ribbon => ribbon?.MaterialOverride is not ShaderMaterial)
			|| Timeline.Surfaces is not { Length: > 0 } || System.Array.Exists(Timeline.Surfaces, surface => surface?.MaterialOverride is not ShaderMaterial)
			|| Timeline.Lights == null || System.Array.Exists(Timeline.Lights, light => light == null)
			|| Timeline.Emitters == null || System.Array.Exists(Timeline.Emitters, emitter => emitter?.MaterialOverride is not ShaderMaterial)) return false;
		ConfigureLevel(level);
		PreviewRadius = radius;
		float horizontal = radius / AreaRadiusAtUnitScale;
		Scale = new Vector3(horizontal, 1f, horizontal);
		return true;
	}
	public void SetAreaVisibility(AreaVisibility visibility) => SetVisibility(visibility);
	/// <summary>A meteor falls; the other fire visuals do not.</summary>
	public bool CanFall => Meteor?.Fall != null && Timeline != null;
	/// <summary>Drops the meteor, its wave's falls staggered slightly, clipped to the area it shows in.</summary>
	public double Drop(Node parent, Vector3 floor, in FallingStrike strike)
	{
		ConfigureLevel(strike.Level); StartDelay = strike.Delay + strike.Index * .035f; Cosmetic = strike.Cosmetic;
		if (strike.Cosmetic) Scale *= .55f;
		parent.AddChild(this); GlobalPosition = floor;
		SetVisibility(strike.Visibility);
		return StartDelay + Meteor.Fall.FlightTime;
	}
	public override AreaFront Front => Burst?.Timeline != null ? Burst.Front : base.Front;
	/// <summary>Shows feedback for a guard reflection when the scene supplies it.</summary>
	public void Flash() => Guard?.Flash();
	public bool ConfigureGuard(int level, ulong cosmeticSeed)
	{
		if (Guard == null || Timeline?.Sustained != true) return false;
		ConfigureLevel(level); return true;
	}
	public void FlashGuard() => Flash();
}
