using Godot;

/// <summary>
/// Shots flown as projectiles, which resolve their own contact: a shot at a monster is restricted to it, and a splashing
/// one (<see cref="FanDelivery.SplashOnImpact"/>) or a fan shot without a monster bursts on whatever it touches first.
/// </summary>
[GlobalClass]
public partial class ProjectileDelivery : FanDelivery
{
	/// <summary>Flight speed in m/s.</summary>
	[Export] public float ProjectileSpeed { get; set; } = 25f;

	/// <summary>Whether level advances enlarge the projectile's burst and visual layers; off keeps the authored scale.</summary>
	[Export] public bool ScaleVisualByLevel { get; set; } = true;

	/// <summary>Per-level scale of the projectile's visual layers; levels past the last keep the largest look.</summary>
	private static readonly float[] LevelVisualScales = [.9f, 1.12f, 1.38f, 1.65f, 1.95f];
	private static readonly NodePath[] LayerPaths = ["Pivot/Core", "Pivot/FlameCrown", "Pivot/FlameWake", "Pivot/OuterFlames", "Pivot/SmokeWake", "Pivot/Embers", "Pivot/Light"];

	public override bool CanShow(Node visual) => visual is Projectile;
	public override bool IsValidLevel(int level) => base.IsValidLevel(level) && float.IsFinite(ProjectileSpeed) && ProjectileSpeed > 0;

	protected override void Shoot(TargetedVolley volley, Vector3 start, Vector3 landing, Node3D target, float damageScale)
	{
		var definition = volley.Definition;
		int level = volley.Level;
		var projectile = volley.VisualScene.Instantiate<Projectile>();
		volley.Group.AddChild(projectile); projectile.EffectRoot = volley.Group; projectile.Element = definition.Element;
		float effectScale = ScaleVisualByLevel ? 1.0f + .28f * (level - 1) : 1.0f;
		if (SplashOnImpact || target == null)
			projectile.ConfigureSplash(SplashOnImpact ? definition.HitRadius : 0, definition.SplashDamageScale, effectScale);
		else projectile.RestrictToTarget(target, effectScale);
		AttackStats shotHit = Mathf.IsEqualApprox(damageScale, 1f) ? volley.Hit : volley.Hit.Scaled(damageScale);
		Vector3 displacement = landing + Vector3.Up - start;
		// A splash is escaped like any spell area, not dodged through, but a raised guard still holds it.
		projectile.Initialize(start, displacement.Normalized(), ProjectileSpeed, displacement.Length() + .5f, shotHit,
			volley.Cast.Caster, areaDefenseTraits: AttackDefenseTraits.Guardable, randomSeed: volley.Cast.Random.Randi(),
			parentExecution: volley.Cast.Parent, payload: volley.Payload);
		// The spell's entries, not a weapon's default poise; the projectile's splash carries none.
		projectile.Impact = new AttackImpact(0, 0);
		if (definition.Ground != null)
		{
			float groundY = volley.Cast.Origin.Y;
			projectile.OnBurst = hitPos => volley.SpawnGround(hitPos with { Y = groundY });
		}
		if (ScaleVisualByLevel) ConfigureVisual(projectile, level);
	}

	/// <summary>Scales only the projectile's visual layers for <paramref name="level"/>, leaving its collision shape unchanged.</summary>
	private static void ConfigureVisual(Projectile projectile, int level)
	{
		int tier = Mathf.Clamp(level, 1, LevelVisualScales.Length);
		float scale = LevelVisualScales[tier - 1];
		foreach (var path in LayerPaths)
			if (projectile.GetNodeOrNull<Node3D>(path) is { } visual) visual.Scale = Vector3.One * scale;
	}
}
