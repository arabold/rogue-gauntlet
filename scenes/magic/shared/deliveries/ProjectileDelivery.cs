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

	/// <summary>Seconds between launches in a volley.</summary>
	[Export] public float ShotInterval { get; set; }

	public override bool CanShow(Node visual) => visual is Projectile;
	public override bool IsValidLevel(int level) => base.IsValidLevel(level) && float.IsFinite(ProjectileSpeed) && ProjectileSpeed > 0
		&& float.IsFinite(ShotInterval) && ShotInterval >= 0;

	protected override void Shoot(TargetedVolley volley, int index, Vector3 start, Vector3 landing, Node3D target, float damageScale)
	{
		var definition = volley.Definition;
		var projectile = ScenePool.Spawn<Projectile>(volley.VisualScene, volley.Group);
		projectile.EffectRoot = volley.Group; projectile.Element = definition.Element;
		float effectScale = projectile.ConfigureSpellVisual(volley.Level);
		if (SplashOnImpact || target == null)
			projectile.ConfigureSplash(SplashOnImpact ? definition.HitRadius : 0, definition.SplashDamageScale, effectScale);
		else projectile.RestrictToTarget(target, effectScale);
		AttackStats shotHit = volley.Hit.Scaled(damageScale);
		Vector3 displacement = landing + Vector3.Up - start;
		// A splash is escaped like any spell area, not dodged through, but a raised guard still holds it.
		projectile.Initialize(start, displacement.Normalized(), ProjectileSpeed, displacement.Length() + .5f, shotHit,
			volley.Cast.Caster, areaDefenseTraits: AttackDefenseTraits.Guardable, randomSeed: volley.Cast.Random.Randi(),
			parentExecution: volley.Cast.Parent, payload: volley.Payload, launchDelay: index * ShotInterval,
			credit: volley.Cast.Credit);
		// The spell's entries, not a weapon's default poise; the projectile's splash carries none.
		projectile.Impact = new AttackImpact(0, 0);
		if (definition.Ground != null)
		{
			float groundY = volley.Cast.Origin.Y;
			projectile.OnBurst = hitPos => volley.SpawnGround(hitPos with { Y = groundY });
		}
	}
}
