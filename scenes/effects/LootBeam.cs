using Godot;

/// <summary>How desirable a piece of loot is, and so how tall and bright its <see cref="LootBeam"/> stands.</summary>
public enum LootBeamTier
{
	Everyday,
	Treasure,
	Unique,
}

/// <summary>
/// What marks dropped loot: a shaft of light from the floor up past the walls, so it shows behind them and across a room,
/// over a soft pool with a few rising sparkles. All of it takes one <see cref="BeamColor"/>, resolved from the item's
/// quality or type by <see cref="LootVisuals"/>. It lights nothing around it: the item itself catches the world's
/// <see cref="WorldLighting.InteractiveLight"/>, so a floor full of loot costs no lights.
/// </summary>
[GlobalClass]
public partial class LootBeam : Node3D
{
	private static readonly StringName TintParameter = "tint";
	private static readonly StringName StrengthParameter = "strength";

	[Export] public GeometryInstance3D Beam { get; set; }
	[Export] public GeometryInstance3D Glow { get; set; }
	[Export] public GpuParticles3D Sparks { get; set; }

	[ExportGroup("Tiers")]
	[Export] public LootBeamProfile Everyday { get; set; }
	[Export] public LootBeamProfile Treasure { get; set; }
	/// <summary>The one big jump in height, kept for Uniques so that it stays special.</summary>
	[Export] public LootBeamProfile Unique { get; set; }
	[ExportGroup("")]

	[Export]
	public Color BeamColor
	{
		get;
		set
		{
			field = value;
			if (IsNodeReady()) ApplyLook();
		}
	} = Colors.White;

	/// <summary>How much it stands out, from everyday finds to a Unique.</summary>
	[Export]
	public LootBeamTier Tier
	{
		get;
		set
		{
			field = value;
			if (IsNodeReady()) ApplyLook();
		}
	} = LootBeamTier.Treasure;

	public override void _Ready() => ApplyLook();

	/// <summary>Suppress all rendering and particle emission until the owning loot is discovered.</summary>
	public void SetActive(bool active)
	{
		Visible = active;
		if (Sparks != null && Sparks.Emitting != active) Sparks.Emitting = active;
	}

	private void ApplyLook()
	{
		foreach (var part in new[] { Beam, Glow, Sparks })
			part?.SetInstanceShaderParameter(TintParameter, BeamColor);
		var profile = Tier switch
		{
			LootBeamTier.Everyday => Everyday,
			LootBeamTier.Unique => Unique,
			_ => Treasure,
		};
		if (profile == null) return;
		foreach (var part in new[] { Beam, Glow })
			part?.SetInstanceShaderParameter(StrengthParameter, profile.Strength);
		if (Beam != null) Beam.Scale = new Vector3(profile.Width, profile.Height, profile.Width);
		if (Sparks != null) Sparks.AmountRatio = profile.Sparkles;
	}
}
