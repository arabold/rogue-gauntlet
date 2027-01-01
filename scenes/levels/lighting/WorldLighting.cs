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
	/// <summary>The realm's <see cref="ColorGrade"/> over the finished picture.</summary>
	ColorGrade = 512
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

	/// <summary>Whether the world's lights are out; debug changes last for this scene only.</summary>
	[Export]
	public bool IsDark
	{
		get;
		set
		{
			if (field == value) { return; }
			field = value;
			if (!IsNodeReady()) { return; }
			ApplyLighting();
			EmitSignal(SignalName.DarknessChanged, value);
		}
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

	/// <summary>The grade over this world's finished picture; none keeps the environment's own look. Darkness keeps it.</summary>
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

	/// <summary>Takes <paramref name="realm"/>'s fill and grade, or the shared look without a realm.</summary>
	public void ApplyRealm(Realm realm)
	{
		FillScale = realm?.FillScale ?? 1f;
		FillTint = realm?.FillTint ?? Colors.White;
		Grade = realm?.Grade;
	}

	public bool IsEffectEnabled(EnvironmentalEffect effect) => (DisabledEffects & effect) == 0;

	private float _normalOverhead;
	private Color _normalOverheadColor;
	private float _normalAmbient;
	private Color _normalAmbientColor;
	private Environment.ReflectionSource _normalReflections;
	private bool _normalFog;
	private bool _normalVolumetricFog;
	private bool _normalSsr;

	public override void _Ready()
	{
		// The editor shows the authored environment; only the running world owns and adjusts a copy.
		if (Engine.IsEditorHint()) return;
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
		}
		ApplyLighting();
	}

	private void ApplyLighting()
	{
		// Inspector edits in the editor must never write into the shared environment resource.
		if (Engine.IsEditorHint()) return;
		bool overhead = !IsDark && IsEffectEnabled(EnvironmentalEffect.OverheadLight);
		if (OverheadLight != null)
		{
			OverheadLight.Visible = overhead;
			OverheadLight.LightEnergy = _normalOverhead * FillScale;
			OverheadLight.LightColor = _normalOverheadColor * FillTint;
		}
		if (Environment != null)
		{
			Environment.AmbientLightEnergy = overhead ? _normalAmbient * FillScale : 0f;
			Environment.AmbientLightColor = _normalAmbientColor * FillTint;
			bool reflections = !IsDark && IsEffectEnabled(EnvironmentalEffect.Reflections);
			bool fog = !IsDark && IsEffectEnabled(EnvironmentalEffect.Fog);
			Environment.ReflectedLightSource = reflections ? _normalReflections : Environment.ReflectionSource.Disabled;
			Environment.SsrEnabled = reflections && _normalSsr;
			Environment.FogEnabled = fog && _normalFog;
			Environment.VolumetricFogEnabled = fog && _normalVolumetricFog;
			Environment.AdjustmentColorCorrection = IsEffectEnabled(EnvironmentalEffect.ColorGrade) ? Grade?.Texture : null;
		}
	}
}