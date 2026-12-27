using Godot;

/// <summary>
/// Subtle floor-projected contact shadow under an actor, sized from its <see cref="BodyShape"/>
/// and hidden when invisible or faded out on death.
/// </summary>
[GlobalClass]
public partial class ContactShadowComponent : MeshInstance3D
{
	private static readonly StringName VisibilityScaleParam = "visibility_scale";

	private bool _enabled = true;
	private float _visibilityScale = 1f;
	private Tween _fade;

	/// <summary>Whether the contact shadow is shown when the actor is visible.</summary>
	[Export]
	public bool Enabled
	{
		get => _enabled;
		set
		{
			_enabled = value;
			if (IsNodeReady())
			{
				UpdateVisibility();
			}
		}
	}

	/// <summary>Actor collision shape used to size the shadow disc.</summary>
	[Export] public CollisionShape3D BodyShape { get; set; }

	/// <summary>Optional health component used to fade out the shadow on death.</summary>
	[Export] public HealthComponent Health { get; set; }

	/// <summary>Optional invisibility component used to hide the shadow while cloaked.</summary>
	[Export] public InvisibilityComponent Invisibility { get; set; }

	/// <summary>Optional actor whose shadow hides while hidden from the hero (invisible or concealed); its owner assigns it.</summary>
	public IHideable Subject { get; set; }

	/// <summary>Multiplier applied to the resolved body radius.</summary>
	[Export(PropertyHint.Range, "0.5,3,0.05")] public float RadiusScale { get; set; } = 1.35f;

	/// <summary>Base radius used when no supported <see cref="BodyShape"/> is assigned.</summary>
	[Export(PropertyHint.Range, "0.1,3,0.05")] public float FallbackRadius { get; set; } = 0.55f;

	/// <summary>Explicit final radius in metres when positive, bypassing shape measurement.</summary>
	[Export(PropertyHint.Range, "0,5,0.05")] public float RadiusOverride { get; set; }

	/// <summary>Fade-out duration in seconds after <see cref="HealthComponent.Died"/>.</summary>
	[Export(PropertyHint.Range, "0,2,0.05")] public float DeathFadeSeconds { get; set; } = 0.45f;

	public override void _Ready()
	{
		CastShadow = ShadowCastingSetting.Off;
		Layers = VisualHelper.EffectsRenderLayer;

		float resolvedRadius = VisualHelper.HorizontalRadius(BodyShape, includeBox: true);
		float radius = RadiusOverride > 0f ? RadiusOverride : (resolvedRadius > 0f ? resolvedRadius : FallbackRadius) * RadiusScale;
		float diameter = Mathf.Max(0.1f, radius * 2f);
		Scale = new Vector3(diameter, 1f, diameter);
		SetVisibilityScale(1f);

		if (Invisibility != null)
		{
			this.SubscribeUntilExit(
				Invisibility,
				source => source.Changed += UpdateVisibility,
				source => source.Changed -= UpdateVisibility);
		}

		if (Subject != null)
		{
			this.SubscribeUntilExit(
				Subject,
				source => source.HiddenChanged += UpdateVisibility,
				source => source.HiddenChanged -= UpdateVisibility);
		}

		if (Health != null)
		{
			this.SubscribeUntilExit(
				Health,
				source =>
				{
					source.Died += OnDied;
					source.HealthChanged += OnHealthChanged;
				},
				source =>
				{
					source.Died -= OnDied;
					source.HealthChanged -= OnHealthChanged;
				});
		}

		UpdateVisibility();
	}

	private void UpdateVisibility() =>
		Visible = _enabled && _visibilityScale > 0.001f && !(Invisibility?.IsInvisible ?? false) && Subject?.IsHiddenFromHero != true;

	private void OnDied()
	{
		StopFade();

		if (DeathFadeSeconds <= 0f)
		{
			SetVisibilityScale(0f);
			return;
		}

		_fade = CreateTween();
		_fade.SetTrans(Tween.TransitionType.Sine);
		_fade.SetEase(Tween.EaseType.Out);
		_fade.TweenMethod(Callable.From<float>(SetVisibilityScale), _visibilityScale, 0f, DeathFadeSeconds);
	}

	private void OnHealthChanged(float currentHealth, float _)
	{
		if (currentHealth <= 0f)
		{
			return;
		}

		StopFade();

		if (!Mathf.IsEqualApprox(_visibilityScale, 1f))
		{
			SetVisibilityScale(1f);
		}
	}

	private void StopFade()
	{
		if (IsInstanceValid(_fade))
		{
			_fade.Kill();
			_fade = null;
		}
	}

	private void SetVisibilityScale(float value)
	{
		_visibilityScale = value;
		if (IsInstanceValid(this))
		{
			SetInstanceShaderParameter(VisibilityScaleParam, value);
			UpdateVisibility();
		}
	}
}