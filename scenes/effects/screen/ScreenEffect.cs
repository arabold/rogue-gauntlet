using Godot;

/// <summary>
/// Full-screen post-process overlay driven by a single 0..1 <see cref="Intensity"/>.
/// The authored scene supplies the visual (a <see cref="Surface"/> with a screen-reading shader whose
/// <c>intensity</c> uniform this component drives); gameplay sources such as potions, curses or health
/// only fade the intensity in and out and never touch shader details.
/// Instances belong on a <see cref="CanvasLayer"/> that draws above the 3D world but below the HUD
/// (see <c>screen_effects.tscn</c>). Each effect scene carries its own <see cref="BackBufferCopy"/> so
/// stacked effects read the output of the effects drawn before them.
/// </summary>
[GlobalClass]
public partial class ScreenEffect : Control
{
	private static readonly StringName IntensityParameter = "intensity";
	private static readonly StringName MotionParameter = "motion";

	private float _intensity;
	private float _motion = 1f;
	private Tween _fade;
	private Tween _stilling;

	/// <summary>Full-rect surface whose <see cref="ShaderMaterial"/> renders the effect. Required.</summary>
	[Export] public ColorRect Surface { get; set; }

	/// <summary>Effect strength. At zero the effect is hidden so it costs nothing.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")]
	public float Intensity
	{
		get => _intensity;
		set
		{
			_intensity = Mathf.Clamp(value, 0f, 1f);
			ApplyIntensity();
		}
	}

	/// <summary>
	/// How much the effect moves, scaling its shader's <c>motion</c> uniform (the near-death heartbeat). Zero holds the
	/// look still at its current intensity. Shaders without the uniform ignore it.
	/// </summary>
	[Export(PropertyHint.Range, "0,1,0.01")]
	public float Motion
	{
		get => _motion;
		set
		{
			_motion = Mathf.Clamp(value, 0f, 1f);
			EffectMaterial?.SetShaderParameter(MotionParameter, _motion);
		}
	}

	/// <summary>Shader material of the surface; per-instance because the scene marks it local to scene.</summary>
	protected ShaderMaterial EffectMaterial => Surface?.Material as ShaderMaterial;

	public override void _Ready()
	{
		if (EffectMaterial == null)
		{
			GD.PushError($"{Name}: {nameof(ScreenEffect)} requires a {nameof(Surface)} with a ShaderMaterial.");
		}

		ApplyIntensity();
		Motion = _motion;
	}

	/// <summary>
	/// Fades <see cref="Motion"/> out over <paramref name="duration"/>, keeping the effect's look. Runs while the game is
	/// paused, since shader time keeps running then.
	/// </summary>
	public void StopMotion(float duration)
	{
		_stilling?.Kill();
		_stilling = CreateTween().SetPauseMode(Tween.TweenPauseMode.Process);
		_stilling.TweenProperty(this, PropertyName.Motion.ToString(), 0f, Mathf.Max(duration, 0f));
	}

	/// <summary>Undoes <see cref="StopMotion"/> at once.</summary>
	public void ResumeMotion()
	{
		_stilling?.Kill();
		Motion = 1f;
	}

	/// <summary>Smoothly animates <see cref="Intensity"/> to <paramref name="target"/>, replacing any running fade.</summary>
	public void FadeTo(float target, float duration)
	{
		_fade?.Kill();
		if (duration <= 0f)
		{
			Intensity = target;
			return;
		}

		_fade = CreateTween();
		_fade.TweenProperty(this, PropertyName.Intensity.ToString(), Mathf.Clamp(target, 0f, 1f), duration);
	}

	/// <summary>
	/// Plays a one-shot flash: ramps <see cref="Intensity"/> to <paramref name="peak"/> over <paramref name="fadeIn"/>,
	/// holds for <paramref name="hold"/>, then fades back to zero over <paramref name="fadeOut"/>. Runs even while the
	/// scene tree is paused so inventory actions still show their feedback.
	/// </summary>
	public void Pulse(float fadeIn, float hold, float fadeOut, float peak = 1f)
	{
		_fade?.Kill();
		peak = Mathf.Clamp(peak, 0f, 1f);
		if (fadeIn <= 0f && hold <= 0f && fadeOut <= 0f)
		{
			Intensity = 0f;
			return;
		}

		_fade = CreateTween().SetPauseMode(Tween.TweenPauseMode.Process);
		if (fadeIn > 0f)
		{
			_fade.TweenProperty(this, PropertyName.Intensity.ToString(), peak, fadeIn);
		}
		else
		{
			Intensity = peak;
		}

		if (hold > 0f)
		{
			_fade.TweenInterval(hold);
		}

		_fade.TweenProperty(this, PropertyName.Intensity.ToString(), 0f, Mathf.Max(fadeOut, 0f));
	}

	private void ApplyIntensity()
	{
		bool visible = _intensity > 0f;
		Visible = visible;
		if (Surface != null)
		{
			Surface.Visible = visible;
		}
		EffectMaterial?.SetShaderParameter(IntensityParameter, _intensity);
	}
}