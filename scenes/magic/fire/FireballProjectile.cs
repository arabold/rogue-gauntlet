using Godot;

/// <summary>Hero Fireball. Only the artwork grows, leaving the flight path and contact shape unchanged.</summary>
public partial class FireballProjectile : Projectile
{
	[Export] public Node3D Flames { get; set; }
	[Export] public GpuParticles3D Sparks { get; set; }
	[Export] public FlickeringLight Glow { get; set; }
	/// <summary>Local X follows the wake. Keep the two cross-section axes equal for a round core.</summary>
	[Export] public Vector3[] FlameScaleByLevel { get; set; } =
	[
		Vector3.One, new(1.2f, 1.1f, 1.1f), new(1.3f, 1.15f, 1.15f),
		new(1.45f, 1.25f, 1.25f), new(1.6f, 1.3f, 1.3f)
	];
	[Export] public float MaxImpactScale { get; set; } = 1.15f;

	private Vector3 _baseScale;
	private int _baseAmount;
	private float _baseRange, _baseEnergy;
	private ParticleProcessMaterial _baseSpray, _spray;

	/// <summary>Keep the authored first tier intact. Broaden the ember spray as the wake lengthens.</summary>
	public override float ConfigureSpellVisual(int level)
	{
		float power = (Mathf.Clamp(level, 1, SpellLevels.Max) - 1f) / (SpellLevels.Max - 1);
		// A pooled shot may return at any tier. Always scale from its authored appearance.
		if (_baseSpray == null)
		{
			_baseScale = Flames.Scale;
			_baseAmount = Sparks.Amount;
			_baseRange = Glow.OmniRange;
			_baseEnergy = Glow.Energy;
			_baseSpray = (ParticleProcessMaterial)Sparks.ProcessMaterial;
			_spray = (ParticleProcessMaterial)_baseSpray.Duplicate();
			Sparks.ProcessMaterial = _spray;
		}

		if (FlameScaleByLevel.Length > 0) Flames.Scale = _baseScale * FlameScaleByLevel[Mathf.Min(level, FlameScaleByLevel.Length) - 1];
		Sparks.Amount = Mathf.RoundToInt(_baseAmount * (1f + .6f * power));
		_spray.EmissionSphereRadius = _baseSpray.EmissionSphereRadius * (1f + .5f * power);
		_spray.Spread = _baseSpray.Spread + 14f * power;
		_spray.InitialVelocityMax = _baseSpray.InitialVelocityMax * (1f + .5f * power);
		Glow.OmniRange = _baseRange * 1f + .12f * power;
		Glow.Energy = _baseEnergy * 1f + .18f * power;
		return Mathf.Lerp(1f, MaxImpactScale, power);
	}
}