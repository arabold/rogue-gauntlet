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

	public override bool CanShow(Node visual) => visual is Projectile;
	public override bool IsValidLevel(int level) => base.IsValidLevel(level) && float.IsFinite(ProjectileSpeed) && ProjectileSpeed > 0;

	protected override void Shoot(TargetedVolley volley, Vector3 start, Vector3 landing, Node3D target)
	{
		var definition = volley.Definition;
		int level = volley.Level;
		var projectile = volley.VisualScene.Instantiate<Projectile>();
		volley.Group.AddChild(projectile); projectile.EffectRoot = volley.Group; projectile.Element = definition.Element;
		float effectScale = 1.0f + .28f * (level - 1);
		if (SplashOnImpact || target == null)
			projectile.ConfigureSplash(SplashOnImpact ? definition.HitRadius : 0, definition.SplashDamageScale, effectScale);
		else projectile.RestrictToTarget(target, effectScale);
		Vector3 displacement = landing + Vector3.Up - start;
		// A splash is escaped like any spell area, not dodged through, but a raised guard still holds it.
		projectile.Initialize(start, displacement.Normalized(), ProjectileSpeed, displacement.Length() + .5f, volley.Hit,
			volley.Cast.Caster, areaDefenseTraits: AttackDefenseTraits.Guardable, randomSeed: volley.Cast.Random.Randi(),
			parentExecution: volley.Cast.Parent, payload: volley.Payload);
		// The spell's entries, not a weapon's default poise; the projectile's splash carries none.
		projectile.Impact = new AttackImpact(0, 0);
		FireballSpell.ConfigureProjectileVisual(projectile, level);
	}
}
