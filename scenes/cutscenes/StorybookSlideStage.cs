using Godot;

/// <summary>
/// Full-bleed 2.5D storybook chronicle presenter used by <see cref="CutscenePlayer"/>. Renders aspect-preserved
/// animated woodcut plates with smooth Ken Burns drift, deterministic 2D atmosphere effects, and seamless crossfades
/// both between plates and directly into or out of the live 3D stage.
/// </summary>
[GlobalClass]
public partial class StorybookSlideStage : Control
{
	private static readonly StringName ParamPlateTex = "plate_tex";
	private static readonly StringName ParamNoiseTex = "noise_tex";
	private static readonly StringName ParamViewportSize = "viewport_size";
	private static readonly StringName ParamTextureSize = "texture_size";
	private static readonly StringName ParamMood = "mood";
	private static readonly StringName ParamElapsed = "elapsed";
	private static readonly StringName ParamProgress = "progress";
	private static readonly StringName ParamOpacity = "opacity";
	private static readonly StringName ParamZoom = "zoom";
	private static readonly StringName ParamPan = "pan";

	[Export] public ColorRect Background { get; set; }
	[Export] public ColorRect BackPlate { get; set; }
	[Export] public ColorRect FrontPlate { get; set; }
	[Export] public StorybookAtmosphereLayer AtmosphereLayer { get; set; }
	[Export] public Shader SlideShader { get; set; }
	[Export] public Texture2D NoiseTexture { get; set; }

	public bool IsShowing { get; private set; }
	public bool IsFadingOut { get; private set; }
	public bool IsDippingToBlack { get; private set; }
	public float SlideElapsed => _slideElapsed;
	/// <summary>Moves the picture, but not the captions, by a share of its size.</summary>
	public Vector2 ShakeOffset { get; set; }

	private ShaderMaterial _backMaterial;
	private ShaderMaterial _frontMaterial;
	private StorybookSlideProfile _activeProfile;
	private float _slideDuration = 4.0f;
	private float _slideElapsed;
	private float _backElapsed;
	private Vector2 _frontPan;
	private Vector2 _backPan;
	private float _crossfadeDuration;
	private float _dipToBlackDuration;
	private float _fadeInDuration;
	private float _fadeOutElapsed;
	private float _fadeOutDuration;
	private float _fadeOutStartOpacity = 1f;
	private float _currentFrontOpacity = 1f;

	public override void _Ready()
	{
		_backMaterial = CreatePlateMaterial(BackPlate);
		_frontMaterial = CreatePlateMaterial(FrontPlate);
		HideStage(immediate: true);
	}

	/// <summary>Presents <paramref name="profile"/> over <paramref name="duration"/> seconds.</summary>
	public void ShowSlide(StorybookSlideProfile profile, float duration, bool crossfadeFromPrevious, bool fadeInOverStage = false)
	{
		if (profile?.Plate == null || FrontPlate == null)
		{
			GD.PushError($"{Name}: cannot show storybook slide without a FrontPlate and Plate texture.");
			return;
		}

		bool canTransitionFromPrevious = !fadeInOverStage && crossfadeFromPrevious && IsShowing && _backMaterial != null && _frontMaterial != null;
		bool doDipToBlack = canTransitionFromPrevious && profile.DipToBlackSeconds > 0.01f;
		bool doSlideCrossfade = canTransitionFromPrevious && !doDipToBlack && profile.CrossfadeSeconds > 0.01f;
		IsFadingOut = false;
		IsDippingToBlack = false;
		_dipToBlackDuration = 0f;
		_fadeOutDuration = 0f;
		_fadeOutElapsed = 0f;

		if (fadeInOverStage)
		{
			if (Background != null) Background.Visible = false;
			if (BackPlate != null) BackPlate.Visible = false;
			_crossfadeDuration = 0f;
			_fadeInDuration = 1.15f;
			_currentFrontOpacity = 0f;
		}
		else if (doDipToBlack)
		{
			if (Background != null) Background.Visible = true;
			SnapshotFrontToBack();
			_backElapsed = _slideElapsed;
			_dipToBlackDuration = Mathf.Min(profile.DipToBlackSeconds, Mathf.Max(0.05f, duration * 0.45f));
			_crossfadeDuration = 0f;
			_fadeInDuration = 0f;
			_currentFrontOpacity = 0f;
			IsDippingToBlack = true;
			if (BackPlate != null) BackPlate.Visible = true;
		}
		else if (doSlideCrossfade)
		{
			if (Background != null) Background.Visible = true;
			SnapshotFrontToBack();
			_backElapsed = _slideElapsed;
			_crossfadeDuration = Mathf.Min(profile.CrossfadeSeconds, Mathf.Max(0.05f, duration * 0.45f));
			_fadeInDuration = 0f;
			_currentFrontOpacity = 0f;
			if (BackPlate != null) BackPlate.Visible = true;
		}
		else
		{
			if (Background != null) Background.Visible = true;
			if (BackPlate != null) BackPlate.Visible = false;
			_crossfadeDuration = 0f;
			_fadeInDuration = 0f;
			_currentFrontOpacity = 1f;
		}

		_activeProfile = profile;
		_slideDuration = Mathf.Max(0.05f, duration);
		_slideElapsed = 0f;
		_frontPan = profile.StartPan;
		IsShowing = true;
		Visible = true;
		SetProcess(true);

		if (_frontMaterial != null)
		{
			_frontMaterial.SetShaderParameter(ParamPlateTex, profile.Plate);
			_frontMaterial.SetShaderParameter(ParamTextureSize, profile.Plate.GetSize());
			_frontMaterial.SetShaderParameter(ParamMood, (int)profile.Mood);
			_frontMaterial.SetShaderParameter(ParamElapsed, 0f);
			_frontMaterial.SetShaderParameter(ParamProgress, 0f);
			_frontMaterial.SetShaderParameter(ParamZoom, profile.StartZoom);
			_frontMaterial.SetShaderParameter(ParamPan, _frontPan + ShakeOffset);
			_frontMaterial.SetShaderParameter(ParamOpacity, _currentFrontOpacity);
			_frontMaterial.SetShaderParameter(ParamViewportSize, GetViewportRect().Size);
		}

		AtmosphereLayer?.Configure(profile.Mood);
		AtmosphereLayer?.SetState(0f, _currentFrontOpacity);
	}

	/// <summary>Cross-fades the current plate directly out over the live 3D stage below.</summary>
	public void FadeOutToStage(float duration = 1.15f)
	{
		if (!Visible || _activeProfile == null)
		{
			HideStage(immediate: true);
			return;
		}

		IsShowing = false;
		IsFadingOut = true;
		IsDippingToBlack = false;
		_dipToBlackDuration = 0f;
		if (Background != null) Background.Visible = false;
		if (BackPlate != null) BackPlate.Visible = false;
		_crossfadeDuration = 0f;
		_fadeInDuration = 0f;
		_fadeOutStartOpacity = _currentFrontOpacity;
		_fadeOutElapsed = 0f;
		_fadeOutDuration = Mathf.Max(0.05f, duration);
		SetProcess(true);
	}

	/// <summary>Stops processing and hides the slide stage.</summary>
	public void HideStage(bool immediate = false)
	{
		IsShowing = false;
		IsFadingOut = false;
		IsDippingToBlack = false;
		Visible = false;
		SetProcess(false);
		_activeProfile = null;
		_crossfadeDuration = 0f;
		_dipToBlackDuration = 0f;
		_fadeInDuration = 0f;
		_fadeOutDuration = 0f;
		_currentFrontOpacity = 0f;
		ShakeOffset = Vector2.Zero;
		if (Background != null) Background.Visible = false;
		if (BackPlate != null) BackPlate.Visible = false;
		AtmosphereLayer?.Clear();
	}

	public override void _Process(double delta)
	{
		if ((!IsShowing && !IsFadingOut) || _activeProfile == null)
		{
			return;
		}

		float dt = (float)delta;
		_slideElapsed += dt;
		_backElapsed += dt;

		Vector2 viewportSize = GetViewportRect().Size;
		float progress = Mathf.Clamp(_slideElapsed / _slideDuration, 0f, 1f);
		float eased = progress * progress * (3f - 2f * progress);

		float zoom = Mathf.Lerp(_activeProfile.StartZoom, _activeProfile.EndZoom, eased);
		_frontPan = _activeProfile.StartPan.Lerp(_activeProfile.EndPan, eased);

		if (_fadeInDuration > 0f)
		{
			_currentFrontOpacity = Mathf.Clamp(_slideElapsed / _fadeInDuration, 0f, 1f);
			if (_currentFrontOpacity >= 1f)
			{
				_fadeInDuration = 0f;
				if (Background != null) Background.Visible = true;
			}
		}
		else if (_dipToBlackDuration > 0f)
		{
			float half = _dipToBlackDuration * 0.5f;
			if (_slideElapsed < half)
			{
				float backAlpha = 1f - Mathf.Clamp(_slideElapsed / half, 0f, 1f);
				_backMaterial?.SetShaderParameter(ParamOpacity, backAlpha);
				_currentFrontOpacity = 0f;
				if (BackPlate != null) BackPlate.Visible = true;
			}
			else
			{
				if (BackPlate != null) BackPlate.Visible = false;
				_currentFrontOpacity = Mathf.Clamp((_slideElapsed - half) / half, 0f, 1f);
			}

			if (_slideElapsed >= _dipToBlackDuration)
			{
				_dipToBlackDuration = 0f;
				IsDippingToBlack = false;
				_currentFrontOpacity = 1f;
				if (BackPlate != null) BackPlate.Visible = false;
			}
		}
		else if (_crossfadeDuration > 0f)
		{
			_currentFrontOpacity = Mathf.Clamp(_slideElapsed / _crossfadeDuration, 0f, 1f);
			if (_currentFrontOpacity >= 1f)
			{
				_crossfadeDuration = 0f;
				if (BackPlate != null) BackPlate.Visible = false;
			}
		}
		else if (IsFadingOut)
		{
			_fadeOutElapsed += dt;
			float fadeT = Mathf.Clamp(_fadeOutElapsed / _fadeOutDuration, 0f, 1f);
			_currentFrontOpacity = _fadeOutStartOpacity * (1f - fadeT);
			if (fadeT >= 1f)
			{
				HideStage(immediate: true);
				return;
			}
		}

		if (_frontMaterial != null)
		{
			_frontMaterial.SetShaderParameter(ParamViewportSize, viewportSize);
			_frontMaterial.SetShaderParameter(ParamElapsed, _slideElapsed);
			_frontMaterial.SetShaderParameter(ParamProgress, progress);
			_frontMaterial.SetShaderParameter(ParamZoom, zoom);
			_frontMaterial.SetShaderParameter(ParamPan, _frontPan + ShakeOffset);
			_frontMaterial.SetShaderParameter(ParamOpacity, _currentFrontOpacity);
		}

		float atmoOpacity = _currentFrontOpacity;
		if (_activeProfile.Mood == StorybookSlideMood.EndlessDark)
		{
			atmoOpacity *= 1f - Mathf.SmoothStep(0.45f, 0.86f, progress);
		}
		AtmosphereLayer?.SetState(_slideElapsed, atmoOpacity);

		if (_backMaterial != null && BackPlate != null && BackPlate.Visible)
		{
			_backMaterial.SetShaderParameter(ParamViewportSize, viewportSize);
			_backMaterial.SetShaderParameter(ParamElapsed, _backElapsed);
			_backMaterial.SetShaderParameter(ParamPan, _backPan + ShakeOffset);
		}
	}

	private ShaderMaterial CreatePlateMaterial(ColorRect plate)
	{
		if (plate == null || SlideShader == null)
		{
			return null;
		}

		var material = new ShaderMaterial { Shader = SlideShader };
		if (NoiseTexture != null)
		{
			material.SetShaderParameter(ParamNoiseTex, NoiseTexture);
		}
		plate.Material = material;
		return material;
	}

	private void SnapshotFrontToBack()
	{
		_backMaterial.SetShaderParameter(ParamPlateTex, _frontMaterial.GetShaderParameter(ParamPlateTex));
		_backMaterial.SetShaderParameter(ParamTextureSize, _frontMaterial.GetShaderParameter(ParamTextureSize));
		_backMaterial.SetShaderParameter(ParamMood, _frontMaterial.GetShaderParameter(ParamMood));
		_backMaterial.SetShaderParameter(ParamElapsed, _frontMaterial.GetShaderParameter(ParamElapsed));
		_backMaterial.SetShaderParameter(ParamProgress, _frontMaterial.GetShaderParameter(ParamProgress));
		_backMaterial.SetShaderParameter(ParamZoom, _frontMaterial.GetShaderParameter(ParamZoom));
		_backPan = _frontPan;
		_backMaterial.SetShaderParameter(ParamPan, _backPan + ShakeOffset);
		_backMaterial.SetShaderParameter(ParamViewportSize, GetViewportRect().Size);
		_backMaterial.SetShaderParameter(ParamOpacity, 1f);
	}
}