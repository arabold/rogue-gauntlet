using Godot;

/// <summary>Editor-authored effect categories used for independent visual diagnostics.</summary>
[System.Flags]
public enum EnvironmentalEffect
{
	None = 0,
	Fog = 1,
	SurfaceMarks = 2,
	Dust = 4,
	Drips = 8,
	Reflections = 16,
	Wind = 32,
	/// <summary>The straight-down light and ambient fill; without them only fixtures and the hero light a world.</summary>
	OverheadLight = 64,
	/// <summary>Grain, grit, damp sheen and metal on dungeon tiles; without them tiles draw as plain matte materials.</summary>
	SurfaceDetail = 128,
	/// <summary>Smoke and vapor rising from props (<see cref="PropSmoke"/>).</summary>
	Smoke = 256,
	/// <summary>The realm's <see cref="ColorGrade"/> over the finished picture, and the <see cref="WorldLighting.Tension"/> of a boss fight.</summary>
	ColorGrade = 512,
	/// <summary>The light only the hero and monsters receive (<see cref="WorldLighting.ActorLight"/>).</summary>
	ActorLight = 1024,
	/// <summary>The light only usable things receive (<see cref="WorldLighting.InteractiveLight"/>).</summary>
	InteractiveLight = 2048
}

/// <summary>
/// A world's shared illumination: an overhead light that carries most of the fill, so damp stone and metal glint under
/// it and props stand on their shadows, over a weak ambient that keeps walls and undersides readable. Darkness removes
/// both, with reflections and haze. The hero's light and fixtures respond to <see cref="DarknessChanged"/>.
/// </summary>
[Tool] // Exported by the tool Level script: a tool script's exports must be tool types in the editor.
[GlobalClass]
public partial class WorldLighting : WorldEnvironment
{
	[Signal] public delegate void DarknessChangedEventHandler(bool isDark);
	[Signal] public delegate void EffectsChangedEventHandler();

	/// <summary>Optional straight-down light: most of the world's fill, and the shadows beneath dungeon props.</summary>
	[Export] public DirectionalLight3D OverheadLight { get; set; }

	/// <summary>
	/// Optional light from beside the game camera that reaches only the hero (the player render layer) and monsters
	/// (<see cref="VisualHelper.MonsterLightRenderLayer"/>): it brings out their own colors and shape while the floor
	/// behind them keeps the realm's mood. Its authored energy is the same in every realm. Shadowless and absent from
	/// the fog, which would show it.
	/// </summary>
	[Export] public DirectionalLight3D ActorLight { get; set; }

	/// <summary>
	/// Optional light like the <see cref="ActorLight"/> that reaches only what the hero can use
	/// (<see cref="VisualHelper.InteractiveLightRenderLayer"/>): closed doors, unopened chests, fountains, shopkeepers and loot.
	/// Its authored energy is the same in every realm and stays below the actors', who matter more.
	/// </summary>
	[Export] public DirectionalLight3D InteractiveLight { get; set; }

	/// <summary>
	/// Whether the world's lights are out: because the world itself is dark, which is what setting this changes, or
	/// because a hero snuffs them (<see cref="Snuff"/>). Debug changes last for this scene only.
	/// </summary>
	[Export]
	public bool IsDark
	{
		get => _dark || _snuffed;
		set
		{
			if (_dark == value) { return; }
			bool was = IsDark;
			_dark = value;
			ApplyDarkness(was);
		}
	}

	private bool _dark, _snuffed;
	/// <summary>How much of the shared light is left while a hero snuffs it or lets it return.</summary>
	private float _remainingLight = 1f;
	private Tween _snuffTween;

	/// <summary>
	/// Puts out every light while a hero carries the Darkness curse, or lets them burn again. Flames go at once; the
	/// shared light follows over <paramref name="seconds"/>.
	/// </summary>
	public void Snuff(bool snuffed, float seconds)
	{
		if (_snuffed == snuffed) return;
		bool was = IsDark;
		_snuffed = snuffed;
		_snuffTween?.Kill();
		float target = snuffed ? 0f : 1f;
		if (seconds > 0f && IsInsideTree())
		{
			_snuffTween = CreateTween();
			_snuffTween.TweenMethod(Callable.From<float>(SetRemainingLight), _remainingLight, target, seconds);
		}
		else _remainingLight = target;
		ApplyDarkness(was);
	}

	private void SetRemainingLight(float light)
	{
		_remainingLight = light;
		ApplyLighting();
	}

	private void ApplyDarkness(bool was)
	{
		if (!IsNodeReady()) return;
		ApplyLighting();
		if (IsDark != was) EmitSignal(SignalName.DarknessChanged, IsDark);
	}

	/// <summary>Temporary world-local overrides; authored effects retain their individual settings.</summary>
	[Export]
	public EnvironmentalEffect DisabledEffects
	{
		get;
		set
		{
			if (field == value) return;
			field = value;
			if (!IsNodeReady()) return;
			ApplyLighting();
			EmitSignal(SignalName.EffectsChanged);
		}
	}

	/// <summary>
	/// Multiplies the shared fill, the overhead light and the environment's ambient light, for this world only, such
	/// as a realm of darker walls and floors. Darkness still removes it.
	/// </summary>
	[Export(PropertyHint.Range, "0,4,0.05,or_greater")]
	public float FillScale
	{
		get;
		set
		{
			if (field == value) return;
			field = value;
			if (!IsNodeReady()) return;
			ApplyLighting();
		}
	} = 1f;

	/// <summary>
	/// Multiplies the shared fill's color, the overhead light's and the environment's ambient, for this world only,
	/// such as a realm of earthen walls and floors that the cool dungeon fill leaves murky.
	/// </summary>
	[Export]
	public Color FillTint
	{
		get;
		set
		{
			if (field == value) return;
			field = value;
			if (!IsNodeReady()) return;
			ApplyLighting();
		}
	} = Colors.White;

	/// <summary>The grade over this world's finished picture; none keeps the environment's own look. Darkness goes
	/// without: a grade would tint the black and bleach what the hero's torch lights. A battle's contrast and color stay out of it too.</summary>
	[Export]
	public ColorGrade Grade
	{
		get;
		set
		{
			if (field == value) return;
			field = value;
			if (!IsNodeReady()) return;
			ApplyLighting();
		}
	}

	/// <summary>
	/// How far the world has drawn in around a battle, from its usual look (0) to all of it (1), as the
	/// battle's <see cref="BattleLook"/> describes. It moves plain environment settings, so a blend costs nothing.
	/// <see cref="BeginBattle"/> and <see cref="EndBattle"/> blend it.
	/// </summary>
	[Export(PropertyHint.Range, "0,1,0.05")]
	public float Tension
	{
		get;
		set
		{
			if (field == value) return;
			field = value;
			if (!IsNodeReady()) return;
			ApplyLighting();
			EmitSignalTensionChanged(value);
		}
	}

	/// <summary>Raised whenever <see cref="Tension"/> moves, for the fires that burn with it (<see cref="ArenaFire"/>).</summary>
	[Signal] public delegate void TensionChangedEventHandler(float tension);

	/// <summary>What <see cref="Tension"/> does to this world unless a battle brings a look of its own.</summary>
	[Export] public BattleLook DefaultBattleLook { get; set; } = new();
	private BattleLook _battleLook;
	private BattleLook BattleLook => _battleLook ?? DefaultBattleLook;

	private Tween _tensionTween;

	/// <summary>Draws the world in for a battle, by <paramref name="look"/> or the default one. It goes on through the pause of a boss's entrance.</summary>
	public void BeginBattle(BattleLook look = null)
	{
		_battleLook = look;
		EaseTension(1f, BattleLook.BuildSeconds);
	}

	/// <summary>Lets go after a battle, back to the world's usual look.</summary>
	public void EndBattle() => EaseTension(0f, BattleLook.ReleaseSeconds);

	private void EaseTension(float tension, float seconds)
	{
		_tensionTween?.Kill();
		if (!IsInsideTree()) return;
		_tensionTween = CreateTween().SetPauseMode(Tween.TweenPauseMode.Process).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
		_tensionTween.TweenProperty(this, nameof(Tension), tension, seconds);
	}

	/// <summary>Takes <paramref name="realm"/>'s fill and grade, or the shared look without a realm.</summary>
	public void ApplyRealm(Realm realm)
	{
		FillScale = realm?.FillScale ?? 1f;
		FillTint = realm?.FillTint ?? Colors.White;
		Grade = realm?.Grade;
		_tensionTween?.Kill();
		Tension = 0f;
		_battleLook = null;
	}

	public bool IsEffectEnabled(EnvironmentalEffect effect) => (DisabledEffects & effect) == 0;

	private float _normalActor;
	private float _normalInteractive;
	private float _normalOverhead;
	private Color _normalOverheadColor;
	private float _normalAmbient;
	private Color _normalAmbientColor;
	private Environment.ReflectionSource _normalReflections;
	private bool _normalFog;
	private bool _normalVolumetricFog;
	private bool _normalSsr;
	private float _normalContrast;
	private float _normalSaturation;

	public override void _Ready()
	{
		// The editor shows the authored environment; only the running world owns and adjusts a copy.
		if (Engine.IsEditorHint()) return;
		_normalActor = ActorLight?.LightEnergy ?? 0f;
		_normalInteractive = InteractiveLight?.LightEnergy ?? 0f;
		if (OverheadLight != null)
		{
			_normalOverhead = OverheadLight.LightEnergy;
			_normalOverheadColor = OverheadLight.LightColor;
		}
		if (Environment != null)
		{
			// Own a runtime copy so darkness never mutates the shared environment resource.
			Environment = (Environment)Environment.Duplicate();
			_normalAmbient = Environment.AmbientLightEnergy;
			_normalAmbientColor = Environment.AmbientLightColor;
			_normalReflections = Environment.ReflectedLightSource;
			_normalFog = Environment.FogEnabled;
			_normalVolumetricFog = Environment.VolumetricFogEnabled;
			_normalSsr = Environment.SsrEnabled;
			_normalContrast = Environment.AdjustmentContrast;
			_normalSaturation = Environment.AdjustmentSaturation;
		}
		ApplyLighting();
	}

	private void ApplyLighting()
	{
		// Inspector edits in the editor must never write into the shared environment resource.
		if (Engine.IsEditorHint()) return;
		float light = _dark ? 0f : _remainingLight;
		bool lit = light > 0f;
		bool overhead = lit && IsEffectEnabled(EnvironmentalEffect.OverheadLight);
		bool graded = lit && IsEffectEnabled(EnvironmentalEffect.ColorGrade);
		float tension = graded ? Tension : 0f;
		float fill = light * FillScale * Mathf.Lerp(1f, BattleLook.Fill, tension);
		Color tint = FillTint * Colors.White.Lerp(Grade?.Hue ?? Colors.White, BattleLook.Tint * tension);
		if (OverheadLight != null)
		{
			OverheadLight.Visible = overhead;
			OverheadLight.LightEnergy = _normalOverhead * fill;
			OverheadLight.LightColor = _normalOverheadColor * tint;
		}
		if (ActorLight != null)
		{
			ActorLight.Visible = lit && IsEffectEnabled(EnvironmentalEffect.ActorLight);
			ActorLight.LightEnergy = _normalActor * light;
		}
		if (InteractiveLight != null)
		{
			InteractiveLight.Visible = lit && IsEffectEnabled(EnvironmentalEffect.InteractiveLight);
			InteractiveLight.LightEnergy = _normalInteractive * light;
		}
		if (Environment != null)
		{
			Environment.AmbientLightEnergy = overhead ? _normalAmbient * fill : 0f;
			Environment.AmbientLightColor = _normalAmbientColor * tint;
			bool reflections = lit && IsEffectEnabled(EnvironmentalEffect.Reflections);
			bool fog = lit && IsEffectEnabled(EnvironmentalEffect.Fog);
			Environment.ReflectedLightSource = reflections ? _normalReflections : Environment.ReflectionSource.Disabled;
			Environment.SsrEnabled = reflections && _normalSsr;
			Environment.FogEnabled = fog && _normalFog;
			Environment.VolumetricFogEnabled = fog && _normalVolumetricFog;
			Environment.AdjustmentColorCorrection = graded ? Grade?.Texture : null;
			Environment.AdjustmentContrast = _normalContrast * Mathf.Lerp(1f, BattleLook.Contrast, tension);
			Environment.AdjustmentSaturation = _normalSaturation * Mathf.Lerp(1f, BattleLook.Saturation, tension);
		}
	}
}