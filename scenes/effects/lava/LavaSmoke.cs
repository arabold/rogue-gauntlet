using Godot;

/// <summary>
/// Lets thin smoke curl up from open lava here and there: each of its few wisps fades in over a site in view, drifts up
/// for a while, fades out, rests and turns up elsewhere. The wisps are made once and moved, so a floor's size adds no cost.
/// </summary>
[GlobalClass]
public partial class LavaSmoke : LavaAmbience
{
	/// <summary>The wisp scene: a <see cref="PropSmoke"/> whose visual draws with the smoke wisp shader.</summary>
	[Export] public PackedScene Wisp { get; set; }
	/// <summary>Most wisps standing at once.</summary>
	[Export(PropertyHint.Range, "1,8,1")] public int Count { get; set; } = 4;
	/// <summary>How far apart wisps keep, so they never stand in one clump.</summary>
	[Export(PropertyHint.Range, "0,30,0.5,suffix:m")] public float Spacing { get; set; } = 6f;
	[ExportGroup("Timing")]
	/// <summary>Seconds a wisp stands, its fades included.</summary>
	[Export(PropertyHint.Range, "1,60,0.5,suffix:s")] public float MinDuration { get; set; } = 7f;
	[Export(PropertyHint.Range, "1,60,0.5,suffix:s")] public float MaxDuration { get; set; } = 12f;
	/// <summary>Seconds a wisp takes to appear, and again to thin out.</summary>
	[Export(PropertyHint.Range, "0.1,10,0.1,suffix:s")] public float Fade { get; set; } = 2.5f;
	/// <summary>Seconds a wisp rests before it turns up again.</summary>
	[Export(PropertyHint.Range, "0,60,0.5,suffix:s")] public float MinRest { get; set; } = 1f;
	[Export(PropertyHint.Range, "0,60,0.5,suffix:s")] public float MaxRest { get; set; } = 6f;

	private static readonly StringName Strength = "strength";

	private sealed class Plume(PropSmoke smoke, GeometryInstance3D visual)
	{
		public readonly PropSmoke Smoke = smoke;
		public readonly GeometryInstance3D Visual = visual;
		public float Age, Duration;
		public Cooldown Rest;
	}

	protected override string SeedKey => "basin-smoke";
	private Plume[] _plumes = [];

	public override void _Ready()
	{
		_plumes = new Plume[Count];
		for (int i = 0; i < Count; i++)
		{
			var node = Wisp?.Instantiate();
			if (node is not PropSmoke { Visual: GeometryInstance3D visual } smoke)
			{
				GD.PushError($"{Name}: assign a PropSmoke Wisp scene with a mesh Visual.");
				node?.Free();
				_plumes = [];
				SetProcess(false);
				return;
			}
			smoke.Visible = false;
			AddChild(smoke);
			_plumes[i] = new(smoke, visual);
			_plumes[i].Rest.Start(NextRest());
		}
	}

	public override void _Process(double delta)
	{
		if (Random == null || Sites.Count == 0) return;
		foreach (var plume in _plumes)
		{
			if (plume.Smoke.Visible) Burn(plume, (float)delta);
			else if (plume.Rest.Tick(delta)) Raise(plume);
		}
	}

	private void Raise(Plume plume)
	{
		if (!TryPickSite(out var site))
		{
			plume.Rest.Start(NextRest());
			return;
		}
		plume.Age = 0;
		plume.Duration = Random.RandfRange(MinDuration, MaxDuration);
		plume.Visual.SetInstanceShaderParameter(Strength, 0f);
		plume.Smoke.GlobalPosition = site;
		plume.Smoke.ResetPhysicsInterpolation();
		plume.Smoke.Visible = true;
	}

	private void Burn(Plume plume, float delta)
	{
		plume.Age += delta;
		if (plume.Age >= plume.Duration)
		{
			plume.Smoke.Visible = false;
			plume.Rest.Start(NextRest());
			return;
		}
		float edge = Mathf.Min(plume.Age, plume.Duration - plume.Age);
		plume.Visual.SetInstanceShaderParameter(Strength, Mathf.SmoothStep(0f, Mathf.Min(Fade, plume.Duration / 2), edge));
	}

	private float NextRest() => Random?.RandfRange(MinRest, MaxRest) ?? 0f;

	protected override bool Accepts(Vector3 site)
	{
		foreach (var plume in _plumes)
			if (plume.Smoke.Visible && (plume.Smoke.GlobalPosition - site).Xz().LengthSquared() < Spacing * Spacing) return false;
		return true;
	}
}
