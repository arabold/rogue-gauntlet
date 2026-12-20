using Godot;
using System.Collections.Generic;

/// <summary>
/// Owns instance-local shader fades and light timing for a composed visual scene. A scene spawned through
/// <see cref="ScenePool"/> returns there on completion and replays from the start on its next spawn.
/// </summary>
public partial class VisualEffectTimeline : Node, IPooledNode
{
	private static readonly StringName ProgressKey = "progress";
	private static readonly StringName EffectFadeKey = "effect_fade";
	private static readonly StringName WaveFrontKey = "wave_front";

	/// <summary>Meshes and trails whose material override the timeline fades; each gets its own copy.</summary>
	[Export] public GeometryInstance3D[] Surfaces { get; set; } = [];
	[Export] public OmniLight3D[] Lights { get; set; } = [];
	[Export] public GpuParticles3D[] Emitters { get; set; } = [];
	[Export] public float Duration { get; set; } = 1f;
	[Export] public float FadeIn { get; set; } = .08f;
	[Export] public float FadeOutStart { get; set; } = .65f;
	[Export] public bool Sustained { get; set; }
	/// <summary>The outward front its wave surfaces draw; unassigned for effects that do not travel.</summary>
	[Export] public WaveFront WaveFront { get; set; }
	/// <summary>Optional light brightness multiplier over progress. Values above 1 are an impact flash and only
	/// apply when <see cref="ImpactFlash"/> grants one, so dense effects never strobe.</summary>
	[Export] public Curve LightCurve { get; set; }
	/// <summary>Optional flicker on the timeline lights, such as a soft flame waver or a hard electric strobe.</summary>
	[Export] public FlickerProfile FlickerProfile { get; set; }
	/// <summary>Frees (or returns to the pool) the effect's root on completion; composed effects may keep their root until
	/// independently fading children finish.</summary>
	[Export] public bool FreeOnCompletion { get; set; } = true;
	/// <summary>Stop assigned particle emitters automatically once fade-out begins.</summary>
	[Export] public bool StopEmittersOnFadeOut { get; set; }
	public float StartDelay { get; set; }
	public float Elapsed { get; private set; }
	public float Progress { get; private set; }
	public float Opacity { get; private set; }
	public bool Started { get; private set; }
	/// <summary>The front its surfaces draw, which area contacts follow.</summary>
	public AreaFront Front => WaveFront.Of(WaveFront, this);
	/// <summary>
	/// Whether this is a one-shot burst the timeline can drive: a finite duration, assigned lights, and shader-driven
	/// emitters and surfaces, at least one surface when <paramref name="requireSurfaces"/>.
	/// </summary>
	public bool IsDrivableBurst(bool requireSurfaces) => !Sustained && float.IsFinite(Duration) && Duration > 0
		&& Surfaces != null && (!requireSurfaces || Surfaces.Length > 0)
		&& System.Array.TrueForAll(Surfaces, surface => surface?.MaterialOverride is ShaderMaterial)
		&& Lights != null && System.Array.TrueForAll(Lights, light => light != null)
		&& Emitters != null && System.Array.TrueForAll(Emitters, emitter => emitter?.MaterialOverride is ShaderMaterial);
	private ShaderMaterial[] _materials = [];
	private ShaderMaterial[] _particleMaterials = [];
	private bool[] _authoredEmitting = [];
	private float[] _lightEnergy = [];
	private readonly Dictionary<StringName, Variant> _shaderParameters = [];
	private float _delay, _lightMultiplier = 1f;
	private bool _flash, _emittersStoppedOnFadeOut;
	private float _flickerOffset;

	public override void _Ready()
	{
		ProcessPriority = -1;
		_flickerOffset = FlickerProfile.RandomOffset(this);
		_materials = new ShaderMaterial[Surfaces.Length];
		for (int i = 0; i < Surfaces.Length; i++)
		{
			if (Surfaces[i]?.MaterialOverride is not ShaderMaterial material)
			{ GD.PushError("Visual effect timeline requires shader materials on all assigned surfaces."); SetProcess(false); return; }
			_materials[i] = (ShaderMaterial)material.Duplicate();
			Surfaces[i].MaterialOverride = _materials[i];
			foreach (var (key, value) in _shaderParameters) _materials[i].SetShaderParameter(key, value);
		}
		_particleMaterials = new ShaderMaterial[Emitters.Length];
		for (int i = 0; i < Emitters.Length; i++)
		{
			if (Emitters[i]?.MaterialOverride is not ShaderMaterial material)
			{ GD.PushError("Visual effect timeline requires shader materials on all assigned emitters."); SetProcess(false); return; }
			_particleMaterials[i] = (ShaderMaterial)material.Duplicate();
			Emitters[i].MaterialOverride = _particleMaterials[i];
		}
		_authoredEmitting = new bool[Emitters.Length];
		for (int i = 0; i < Emitters.Length; i++)
		{
			_authoredEmitting[i] = Emitters[i].Emitting;
			if (StartDelay > 0) Emitters[i].Emitting = false;
		}
		_lightEnergy = new float[Lights.Length];
		for (int i = 0; i < Lights.Length; i++) _lightEnergy[i] = Lights[i].LightEnergy;
		SetVisual(0, 0);
	}

	/// <summary>
	/// Rewinds to the start, dark, so the reused effect plays again once its spawner has configured it: emitters return
	/// to their authored state, held back until the start when it is delayed.
	/// </summary>
	public void OnSpawnedFromPool()
	{
		if (_materials.Length != Surfaces.Length || _particleMaterials.Length != Emitters.Length) return;
		_delay = 0;
		Elapsed = Progress = Opacity = 0;
		Started = _flash = _emittersStoppedOnFadeOut = false;
		for (int i = 0; i < Emitters.Length; i++)
		{
			bool emitNow = _authoredEmitting[i] && StartDelay <= 0;
			if (emitNow) Emitters[i].Restart();
			Emitters[i].Emitting = emitNow;
		}
		SetVisual(0, 0);
		SetProcess(true);
	}

	public void OnDespawnedToPool()
	{
		foreach (var emitter in Emitters)
			if (IsInstanceValid(emitter)) emitter.Emitting = false;
	}

	/// <summary>Applies a cast-local boundary to every compatible shader surface.</summary>
	public void SetVisibility(AreaVisibility visibility)
	{
		foreach (var material in _materials) visibility.Apply(material);
		foreach (var material in _particleMaterials) visibility.Apply(material);
	}

	/// <summary>Sets a parameter on all duplicated surface shader materials, queuing until ready if called earlier.</summary>
	public void SetShaderParameter(StringName key, Variant value)
	{
		_shaderParameters[key] = value;
		foreach (var material in _materials) material?.SetShaderParameter(key, value);
	}

	private void SetVisual(float progress, float opacity)
	{
		float waveFront = WaveFront?.At(progress) ?? 0f;
		foreach (var material in _materials)
		{
			material.SetShaderParameter(ProgressKey, progress);
			material.SetShaderParameter(EffectFadeKey, opacity);
			if (WaveFront != null) material.SetShaderParameter(WaveFrontKey, waveFront);
		}
		foreach (var material in _particleMaterials) material.SetShaderParameter(EffectFadeKey, opacity);
		ApplyLights(opacity);
	}

	/// <summary>Adjusts accent brightness without changing the shared authored light.</summary>
	public void SetLightMultiplier(float multiplier)
	{
		_lightMultiplier = multiplier;
		if (_lightEnergy.Length == Lights.Length) ApplyLights(Opacity);
	}
	private void ApplyLights(float opacity)
	{
		float curve = LightCurve?.Sample(Progress) ?? 1f;
		for (int i = 0; i < Lights.Length; i++)
			EffectLight.Apply(Lights[i], _lightEnergy[i] * opacity * _lightMultiplier, curve, _flash, FlickerProfile, _flickerOffset + Elapsed + i);
	}

	public override void _Process(double delta)
	{
		_delay += (float)delta;
		if (_delay < StartDelay) return;
		// The starting frame only counts the part after the delay, so delayed effects stay on the schedule their
		// gameplay timing (such as a falling strike's damage) is derived from instead of starting a frame early.
		float step = Started ? (float)delta : _delay - StartDelay;
		if (!Started)
		{
			_flash = LightCurve != null && ImpactFlash.TryClaim();
			if (StartDelay > 0)
				for (int i = 0; i < Emitters.Length; i++)
					if (_authoredEmitting[i]) { Emitters[i].Restart(); Emitters[i].Emitting = true; }
		}
		Started = true;
		Elapsed += step;
		float previous = Progress;
		Progress = Mathf.Clamp(Elapsed / Mathf.Max(Duration, .001f), 0, 1);
		Opacity = Sustained ? Mathf.SmoothStep(0, Mathf.Max(FadeIn, .001f), Progress)
			: EffectEnvelope.Evaluate(Progress, Mathf.Max(FadeIn, .001f), Mathf.Clamp(FadeOutStart, 0, .999f));
		if (!Sustained || previous < 1) SetVisual(Progress, Opacity);
		else if (FlickerProfile != null) ApplyLights(Opacity);
		if (StopEmittersOnFadeOut && !_emittersStoppedOnFadeOut && Progress >= FadeOutStart)
		{
			_emittersStoppedOnFadeOut = true;
			for (int i = 0; i < Emitters.Length; i++)
				if (IsInstanceValid(Emitters[i])) Emitters[i].Emitting = false;
		}
		if (!Sustained && Progress >= 1)
		{
			SetProcess(false);
			if (FreeOnCompletion) ScenePool.Despawn(GetParent());
		}
	}
}
