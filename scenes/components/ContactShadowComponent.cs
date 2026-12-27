using Godot;

/// <summary>
/// Subtle floor-projected contact shadow under an actor, sized from its <see cref="BodyShape"/>, hidden while the actor
/// is and faded out on death.
/// </summary>
[GlobalClass]
public partial class ContactShadowComponent : MeshInstance3D
{
	private static readonly StringName VisibilityScale = "visibility_scale";
	/// <summary>Radius under a body whose shape has none to measure.</summary>
	private const float FallbackRadius = 0.55f;
	private const float DeathFadeSeconds = 0.45f;

	/// <summary>Whether the contact shadow is shown while the actor is visible.</summary>
	[Export]
	public bool Enabled
	{
		get;
		set
		{
			field = value;
			if (IsNodeReady()) UpdateVisibility();
		}
	} = true;

	/// <summary>Actor collision shape used to size the shadow disc.</summary>
	[Export] public CollisionShape3D BodyShape { get; set; }

	/// <summary>Optional: the shadow fades out when this health runs out, and back in on a revival.</summary>
	[Export] public HealthComponent Health { get; set; }

	/// <summary>Optional: hides the shadow of an actor without a <see cref="Subject"/>, such as the hero.</summary>
	[Export] public InvisibilityComponent Invisibility { get; set; }

	/// <summary>Optional actor whose shadow hides while hidden from the hero (invisible or concealed); its owner assigns it.</summary>
	public IHideable Subject { get; set; }

	/// <summary>Shadow radius as a multiple of the body's.</summary>
	[Export(PropertyHint.Range, "0.5,3,0.05")] public float RadiusScale { get; set; } = 1.35f;

	private bool _dead;
	private Tween _fade;

	public override void _Ready()
	{
		float body = VisualHelper.HorizontalRadius(BodyShape, includeBox: true);
		float diameter = (body > 0f ? body : FallbackRadius) * RadiusScale * 2f;
		Scale = new Vector3(diameter, 1f, diameter);

		if (Invisibility != null)
			this.SubscribeUntilExit(Invisibility, i => i.Changed += UpdateVisibility, i => i.Changed -= UpdateVisibility);
		if (Subject != null)
			this.SubscribeUntilExit(Subject, s => s.HiddenChanged += UpdateVisibility, s => s.HiddenChanged -= UpdateVisibility);
		if (Health != null)
			this.SubscribeUntilExit(Health, h => h.HealthChanged += OnHealthChanged, h => h.HealthChanged -= OnHealthChanged);
		UpdateVisibility();
	}

	private void UpdateVisibility() =>
		Visible = Enabled && Invisibility?.IsInvisible != true && Subject?.IsHiddenFromHero != true;

	private void OnHealthChanged(float currentHealth, float _)
	{
		bool dead = currentHealth <= 0f;
		if (dead == _dead) return;
		_dead = dead;
		_fade?.Kill();
		_fade = CreateTween();
		_fade.TweenMethod(Callable.From<float>(value => SetInstanceShaderParameter(VisibilityScale, value)),
			dead ? 1f : 0f, dead ? 0f : 1f, DeathFadeSeconds);
	}
}