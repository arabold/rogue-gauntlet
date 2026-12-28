using Godot;

/// <summary>Visual category of a floating combat number; each has its own color (<see cref="GamePalette"/>) and size.</summary>
public enum DamageNumberKind { Damage, HeroLoss, Critical, Emphasized, Defended, Evaded }

/// <summary>
/// One floating combat number above a hit actor: it pops in, rises while drifting sideways on screen, fades
/// out and returns to the scene pool. Presentation only; it never affects damage.
/// </summary>
[GlobalClass]
public partial class DamageNumber : Node3D, IPooledNode
{
	[Export] public Label3D Label { get; set; }
	[Export] public float Lifetime { get; set; } = 0.9f;
	[Export] public float RiseHeight { get; set; } = 1.2f;
	/// <summary>Start scale relative to the final size, settling over <see cref="PopDuration"/>.</summary>
	[Export] public float PopScale { get; set; } = 1.5f;
	[Export] public float PopDuration { get; set; } = 0.12f;
	/// <summary>Share of the lifetime spent fully visible before fading out.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float FadeStart { get; set; } = 0.55f;

	[ExportGroup("Sizes")]
	[Export] public float CriticalScale { get; set; } = 1.45f;
	[Export] public float EmphasizedScale { get; set; } = 1.2f;
	[Export] public float MutedScale { get; set; } = 0.85f;

	private double _age;
	private Vector3 _start;
	private Vector3 _drift;
	private float _scale = 1;
	private Color _color;

	/// <summary>
	/// The number or word a resolved contact shows, or false when it shows nothing (filtered and harmless contacts).
	/// Damage shows as <see cref="Points"/>; a hit with the Vulnerable bonus or on a
	/// weakness reads Vulnerable orange; an element the defender is weak to or resists names itself after the number
	/// ("12 Weak"), and a resisted hit reads muted unless it was critical.
	/// </summary>
	public static bool TryDescribe(DamageOutcome outcome, float amount, DamageEmphasis emphasis, out string text, out DamageNumberKind kind)
	{
		string points = Points(amount);
		(text, kind) = outcome switch
		{
			DamageOutcome.Damaged => (Elemental(points, emphasis), (emphasis & DamageEmphasis.Critical) != 0 ? DamageNumberKind.Critical
				: (emphasis & DamageEmphasis.Resisted) != 0 ? DamageNumberKind.Defended
				: emphasis != DamageEmphasis.None ? DamageNumberKind.Emphasized : DamageNumberKind.Damage),
			DamageOutcome.GuardBroken => (amount > 0 ? points : "Break", DamageNumberKind.Damage),
			DamageOutcome.Blocked => (amount > 0 ? points : "Block", DamageNumberKind.Defended),
			DamageOutcome.Absorbed => ("0", DamageNumberKind.Defended),
			DamageOutcome.Invulnerable => ("Immune", DamageNumberKind.Defended),
			DamageOutcome.Dodged => ("Dodge", DamageNumberKind.Evaded),
			DamageOutcome.Parried => ("Parry", DamageNumberKind.Evaded),
			_ => (null, DamageNumberKind.Damage)
		};
		return text != null;
	}

	/// <summary>
	/// Damage as every number shows it, over heroes and monsters alike. Health is counted in fractions, so this rounds to
	/// whole points and shows at least 1 for damage that was done.
	/// </summary>
	public static string Points(float amount) => Mathf.Max(1, Mathf.RoundToInt(amount)).ToString();

	private static string Elemental(string points, DamageEmphasis emphasis) =>
		(emphasis & DamageEmphasis.Weak) != 0 ? $"{points} Weak"
		: (emphasis & DamageEmphasis.Resisted) != 0 ? $"{points} Resisted" : points;

	public override void _Ready() => SetProcess(false);

	public void OnSpawnedFromPool() => _age = 0;

	public void OnDespawnedToPool() => SetProcess(false);

	/// <summary>Start the number at <paramref name="position"/>; it drifts by <paramref name="drift"/> over its lifetime.</summary>
	public void Play(string text, DamageNumberKind kind, Vector3 position, Vector3 drift)
	{
		(_color, _scale) = kind switch
		{
			DamageNumberKind.HeroLoss => (GamePalette.FeedError, 1f),
			DamageNumberKind.Critical => (GamePalette.NumberCritical, CriticalScale),
			DamageNumberKind.Emphasized => (GamePalette.NumberVulnerable, EmphasizedScale),
			DamageNumberKind.Defended => (GamePalette.NumberDefended, MutedScale),
			DamageNumberKind.Evaded => (GamePalette.NumberEvaded, MutedScale),
			_ => (GamePalette.NumberDamage, 1f)
		};
		Label.Text = text;
		_start = position;
		_drift = drift;
		_age = 0;
		Apply();
		ResetPhysicsInterpolation();
		SetProcess(true);
	}

	public override void _Process(double delta)
	{
		_age += delta;
		if (_age < Lifetime)
		{
			Apply();
			return;
		}
		SetProcess(false);
		if (ScenePool.IsTracked(this)) ScenePool.Despawn(this);
		else QueueFree();
	}

	private void Apply()
	{
		float t = Mathf.Clamp((float)(_age / Lifetime), 0, 1);
		// Ease out: fast at first, settling as it fades.
		float rise = 1 - (1 - t) * (1 - t);
		GlobalPosition = _start + Vector3.Up * (RiseHeight * rise) + _drift * rise;
		float pop = PopDuration > 0 ? Mathf.Clamp((float)_age / PopDuration, 0, 1) : 1;
		Label.Scale = Vector3.One * (_scale * Mathf.Lerp(PopScale, 1, pop));
		float alpha = t <= FadeStart ? 1 : 1 - (t - FadeStart) / Mathf.Max(0.0001f, 1 - FadeStart);
		Label.Modulate = _color with { A = alpha };
		Label.OutlineModulate = Label.OutlineModulate with { A = alpha };
	}
}