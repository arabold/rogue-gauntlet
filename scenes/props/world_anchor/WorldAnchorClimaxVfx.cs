using System;
using Godot;

/// <summary>
/// AAA climax presentation for shattering the World-Anchor: cyan-gold contact flash, expanding floor rune shockwave,
/// flying crystal shards, subtle volumetric light column, swirling spark motes, and 20 analytic curved dual-tone
/// (cyan + golden hearth-light) plasma ribbons coiling cleanly around the multi-story capstan and hero before surging skyward.
/// </summary>
[GlobalClass]
public partial class WorldAnchorClimaxVfx : Node3D
{
	private struct WispProfile
	{
		public float Phase;
		public float Direction;
		public float OrbitRadius;
		public float VerticalWave;
		public float BaseHeight;
		public float Speed;
		public float AscentDelay;
		public bool TargetsHero;
	}

	private const int RibbonSamples = 36;
	private const float RibbonWindowSeconds = 0.88f;

	private static readonly StringName ShaderParamProgress = "progress";
	private static readonly StringName ShaderParamEffectFade = "effect_fade";
	private static readonly StringName ShaderParamNoise = "noise_texture";
	private static readonly StringName ShaderParamColorRamp = "color_ramp";
	private static readonly StringName ShaderParamBrightness = "brightness";
	private static readonly StringName ShaderParamTwistSpeed = "twist_speed";
	private static readonly StringName ShaderParamRiseSpeed = "rise_speed";

	[Export] public Color FlashColor { get; set; } = Colors.White;
	[Export] public Color WispCoreColor { get; set; } = Colors.White;
	[Export] public Color WispTrailColor { get; set; } = Colors.White;
	[Export] public OmniLight3D FlashLight { get; set; }
	[Export] public GpuParticles3D ShardBurst { get; set; }
	[Export] public GpuParticles3D VortexSparks { get; set; }
	[Export] public Shader WispRibbonShader { get; set; }
	[Export] public Shader VortexColumnShader { get; set; }
	[Export] public Shader RuneRingShader { get; set; }
	[Export] public Texture2D NoiseTexture { get; set; }
	[Export] public Texture2D ColorRamp { get; set; }
	[Export] public Texture2D GoldColorRamp { get; set; }
	[Export] public Texture2D HeadFlareTexture { get; set; }
	[Export(PropertyHint.Range, "8,28,1")] public int WispCount { get; set; } = 20;
	[Export(PropertyHint.Range, "1.5,8,0.1")] public float DurationSeconds { get; set; } = 4.5f;

	public bool IsPlaying { get; private set; }

	private WispProfile[] _wispProfiles = [];
	private WispRibbonRig _ribbonRig;
	private FacetedDebrisBurst _debrisBurst;
	private Func<int, float, Vector3> _sampleWispPos;
	private Action<int, OmniLight3D, float> _updateWispLight;
	private MeshInstance3D _flashOrb;
	private StandardMaterial3D _flashOrbMat;
	private MeshInstance3D _runeRing;
	private ShaderMaterial _runeRingMat;
	private MeshInstance3D _innerColumn;
	private ShaderMaterial _innerColumnMat;
	private MeshInstance3D _outerColumn;
	private ShaderMaterial _outerColumnMat;
	private Tween _flashTween;
	private Tween _columnTween;
	private Node3D _hero;
	private Vector3 _originLocal;
	private Vector3 _heroLocalCache;
	private float _elapsed;

	public override void _Ready()
	{
		SetProcess(false);
		_sampleWispPos = SampleWispPosition;
		_updateWispLight = UpdateWispLight;
		BuildFlashMeshes();
		BuildVortexColumns();
		BuildWisps();
		BuildDebrisBurst();
		if (FlashLight != null)
		{
			FlashLight.LightEnergy = 0f;
			FlashLight.Visible = false;
		}
	}

	/// <summary>Starts the contact flash, rune wave, column glow, sparks, and spiraling analytic wisp ribbons.</summary>
	public void PlayRelease(Vector3 burstLocalOrigin, Node3D hero = null)
	{
		_originLocal = burstLocalOrigin;
		_hero = hero;
		_elapsed = 0f;
		IsPlaying = true;
		SetProcess(true);

		PlayContactFlash(burstLocalOrigin);
		PlayVortexColumns();
		SpawnShatterChunks(burstLocalOrigin);

		if (ShardBurst != null)
		{
			ShardBurst.Position = burstLocalOrigin;
			ShardBurst.Restart();
			ShardBurst.Emitting = true;
		}
		if (VortexSparks != null)
		{
			VortexSparks.Position = Vector3.Up * 2.4f;
			VortexSparks.Restart();
			VortexSparks.Emitting = true;
		}

		_ribbonRig?.SetActive(true, burstLocalOrigin);
	}

	public override void _Process(double delta)
	{
		if (!IsPlaying)
		{
			return;
		}

		float dt = (float)delta;
		_elapsed += dt;
		UpdateShatterChunks(dt);
		if (_elapsed >= DurationSeconds)
		{
			StopAll();
			return;
		}

		_heroLocalCache = GodotObject.IsInstanceValid(_hero)
			? ToLocal(_hero.GlobalPosition) + Vector3.Up * 1.0f
			: new Vector3(0f, 1.0f, 5.4f);

		float t = _elapsed / DurationSeconds;
		float fadeIn = Mathf.Clamp(_elapsed / 0.14f, 0f, 1f);
		float fadeOut = t < 0.76f ? 1f : Mathf.Clamp((1f - t) / 0.24f, 0f, 1f);
		float alpha = fadeIn * fadeOut;

		Camera3D cam = GetViewport()?.GetCamera3D();
		Vector3 camLocal = cam != null && GodotObject.IsInstanceValid(cam)
			? ToLocal(cam.GlobalPosition)
			: new Vector3(0f, 5f, 10f);

		_ribbonRig?.Update(camLocal, _elapsed, alpha, _sampleWispPos, _updateWispLight);
	}

	private Vector3 SampleWispPosition(int index, float sampleTime) =>
		sampleTime <= 0.002f ? _originLocal : EvaluateWispPosition(in _wispProfiles[index], _heroLocalCache, sampleTime);

	private void UpdateWispLight(int index, OmniLight3D light, float alpha)
	{
		float lightRamp = Mathf.Clamp(_elapsed / 0.45f, 0f, 1f);
		float pulse = 2.6f + Mathf.Sin(_elapsed * 7.5f + _wispProfiles[index].Phase) * 1.0f;
		light.LightEnergy = pulse * alpha * lightRamp;
	}

	private Vector3 EvaluateWispPosition(in WispProfile wisp, Vector3 heroLocal, float sampleElapsed)
	{
		float progress = Mathf.Clamp(sampleElapsed / DurationSeconds, 0f, 1f);
		float burstBlend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp(progress / 0.18f, 0f, 1f));
		float riseT = Mathf.Clamp((progress - 0.62f - wisp.AscentDelay) / 0.38f, 0f, 1f);
		float riseBlend = Mathf.SmoothStep(0f, 1f, riseT);

		float angle = wisp.Phase + wisp.Direction * (sampleElapsed * wisp.Speed + riseBlend * riseBlend * 7.5f);
		float radialSway = Mathf.Sin(progress * Mathf.Tau * 2.5f + wisp.Phase) * 0.85f;
		float orbitRadius = Mathf.Lerp(0.45f, wisp.OrbitRadius + radialSway, burstBlend);
		float radius = Mathf.Lerp(orbitRadius, 1.1f, riseBlend);

		Vector3 anchorCenter = new(0f, wisp.BaseHeight, 0f);
		Vector3 center = wisp.TargetsHero ? anchorCenter.Lerp(heroLocal with { Y = wisp.BaseHeight }, 0.38f) : anchorCenter;

		float verticalSwirl = Mathf.Sin(sampleElapsed * wisp.VerticalWave + wisp.Phase) * 1.85f * (1f - riseBlend * 0.65f);
		float baseY = Mathf.Lerp(_originLocal.Y, center.Y + progress * 7.2f, burstBlend) + verticalSwirl * burstBlend;
		float soarY = riseBlend * riseBlend * 14.5f;
		float y = Mathf.Max(1.0f, baseY + soarY);

		Vector3 swirlPos = new(
			center.X + Mathf.Cos(angle) * radius,
			y,
			center.Z + Mathf.Sin(angle) * radius);
		return _originLocal.Lerp(swirlPos, burstBlend);
	}

	private void PlayContactFlash(Vector3 origin)
	{
		_flashTween?.Kill();
		_flashTween = CreateTween().SetParallel(true);

		if (FlashLight != null)
		{
			FlashLight.Position = origin + Vector3.Up * 0.45f;
			FlashLight.LightColor = FlashColor;
			FlashLight.LightEnergy = 0f;
			FlashLight.Visible = true;
			Tween lightSeq = CreateTween();
			lightSeq.TweenProperty(FlashLight, "light_energy", 1.15f, 0.03f);
			lightSeq.TweenInterval(0.03);
			lightSeq.TweenProperty(FlashLight, "light_energy", 0.30f, 0.14f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
			lightSeq.TweenProperty(FlashLight, "light_energy", 0f, Mathf.Max(0.35f, DurationSeconds - 0.5f));
			lightSeq.TweenCallback(Callable.From(() =>
			{
				if (GodotObject.IsInstanceValid(FlashLight)) FlashLight.Visible = false;
			}));
		}

		if (_flashOrb != null && _flashOrbMat != null)
		{
			_flashOrb.Position = origin;
			_flashOrb.Scale = Vector3.One * 0.20f;
			_flashOrb.Visible = true;
			Color orbStart = FlashColor;
			orbStart.A = 0.45f;
			_flashOrbMat.AlbedoColor = orbStart;
			_flashTween.TweenProperty(_flashOrb, "scale", Vector3.One * 0.72f, 0.14f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
			Color orbClear = FlashColor;
			orbClear.A = 0f;
			_flashTween.TweenProperty(_flashOrbMat, "albedo_color", orbClear, 0.16f);
		}

		if (_runeRing != null && _runeRingMat != null)
		{
			_runeRing.Position = new Vector3(0f, 0.12f, 0f);
			_runeRing.Visible = true;
			_runeRingMat.SetShaderParameter(ShaderParamProgress, 0f);
			_runeRingMat.SetShaderParameter(ShaderParamEffectFade, 1f);
			_flashTween.TweenMethod(Callable.From<float>(p =>
			{
				_runeRingMat?.SetShaderParameter(ShaderParamProgress, p);
			}), 0f, 1f, 0.95f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		}
	}

	private void PlayVortexColumns()
	{
		_columnTween?.Kill();
		_columnTween = CreateTween();
		if (_innerColumn == null || _outerColumn == null)
		{
			return;
		}

		_innerColumn.Visible = true;
		_outerColumn.Visible = true;
		_innerColumnMat.SetShaderParameter(ShaderParamEffectFade, 0f);
		_outerColumnMat.SetShaderParameter(ShaderParamEffectFade, 0f);

		_columnTween.TweenMethod(Callable.From<float>(v =>
		{
			_innerColumnMat.SetShaderParameter(ShaderParamEffectFade, v);
			_outerColumnMat.SetShaderParameter(ShaderParamEffectFade, v * 0.62f);
		}), 0f, 0.45f, 0.45f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		_columnTween.TweenInterval(Mathf.Max(0.4f, DurationSeconds - 1.55f));
		_columnTween.TweenMethod(Callable.From<float>(v =>
		{
			_innerColumnMat.SetShaderParameter(ShaderParamEffectFade, v);
			_outerColumnMat.SetShaderParameter(ShaderParamEffectFade, v * 0.62f);
		}), 0.45f, 0f, 1.0f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
	}

	private void SpawnShatterChunks(Vector3 origin)
	{
		if (_debrisBurst == null)
		{
			return;
		}

		_debrisBurst.BeginBurst();
		var rng = new RandomNumberGenerator { Seed = 0xA4C0725u };
		for (int i = 0; i < _debrisBurst.Count; i++)
		{
			bool cameraWard = (i & 1) == 0;
			float yaw = cameraWard
				? rng.RandfRange(-0.15f, Mathf.Pi * 0.52f)
				: i * (Mathf.Tau / _debrisBurst.Count) + rng.RandfRange(-0.22f, 0.22f);
			float horiz = rng.RandfRange(2.4f, 5.6f);
			float up = rng.RandfRange(3.0f, 6.8f);
			float scale = rng.RandfRange(0.85f, 1.38f);
			Vector3 spawnOffset = new(
				rng.RandfRange(-0.34f, 0.38f),
				rng.RandfRange(-0.22f, 0.42f),
				rng.RandfRange(-0.20f, 0.34f));

			_debrisBurst.ConfigurePiece(i, new FacetedDebrisBurst.SpawnPiece
			{
				Position = origin + spawnOffset,
				Rotation = new Vector3(rng.RandfRange(0f, Mathf.Tau), rng.RandfRange(0f, Mathf.Tau), rng.RandfRange(0f, Mathf.Tau)),
				Velocity = new Vector3(Mathf.Sin(yaw) * horiz, up, Mathf.Cos(yaw) * horiz + (cameraWard ? 0.65f : 0f)),
				AngularVelocity = new Vector3(rng.RandfRange(-9f, 9f), rng.RandfRange(-9f, 9f), rng.RandfRange(-9f, 9f)),
				Scale = scale,
				FloorHeight = 0.25f,
				MaterialIndex = i % 3 == 0 ? 0 : 1,
			});
		}
	}

	private void UpdateShatterChunks(float dt)
	{
		if (_debrisBurst == null)
		{
			return;
		}

		const float chunkLife = 1.65f;
		if (_elapsed >= chunkLife)
		{
			_debrisBurst.Hide();
			return;
		}

		float alpha = _elapsed < 1.05f ? 1f : Mathf.Clamp((chunkLife - _elapsed) / (chunkLife - 1.05f), 0f, 1f);
		_debrisBurst.Update(dt, _elapsed, alpha);
	}

	private void StopAll()
	{
		IsPlaying = false;
		SetProcess(false);
		_debrisBurst?.Hide();
		_ribbonRig?.SetActive(false);
		if (_flashOrb != null) _flashOrb.Visible = false;
		if (_runeRing != null) _runeRing.Visible = false;
		if (_innerColumn != null) _innerColumn.Visible = false;
		if (_outerColumn != null) _outerColumn.Visible = false;
		if (VortexSparks != null) VortexSparks.Emitting = false;
	}

	private void BuildFlashMeshes()
	{
		_flashOrbMat = WispRibbonRig.CreateAdditiveBillboardMaterial(FlashColor, HeadFlareTexture);
		_flashOrb = new MeshInstance3D
		{
			Name = "FlashOrb",
			Visible = false,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			MaterialOverride = _flashOrbMat,
			Mesh = new QuadMesh { Size = new Vector2(0.85f, 0.85f) },
		};
		AddChild(_flashOrb);

		if (RuneRingShader != null)
		{
			_runeRingMat = new ShaderMaterial { Shader = RuneRingShader };
			_runeRingMat.SetShaderParameter(ShaderParamColorRamp, ColorRamp);
			_runeRingMat.SetShaderParameter(ShaderParamBrightness, 2.8f);
			_runeRing = new MeshInstance3D
			{
				Name = "RuneRing",
				Visible = false,
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
				MaterialOverride = _runeRingMat,
				RotationDegrees = new Vector3(-90f, 0f, 0f),
				Mesh = new QuadMesh { Size = new Vector2(18.5f, 18.5f) },
			};
			AddChild(_runeRing);
		}
	}

	private void BuildVortexColumns()
	{
		if (VortexColumnShader == null)
		{
			return;
		}

		_innerColumnMat = new ShaderMaterial { Shader = VortexColumnShader };
		_innerColumnMat.SetShaderParameter(ShaderParamNoise, NoiseTexture);
		_innerColumnMat.SetShaderParameter(ShaderParamColorRamp, ColorRamp);
		_innerColumnMat.SetShaderParameter(ShaderParamBrightness, 0.45f);
		_innerColumnMat.SetShaderParameter(ShaderParamEffectFade, 0f);
		_innerColumn = new MeshInstance3D
		{
			Name = "InnerVortexColumn",
			Visible = false,
			Position = Vector3.Up * 11.5f,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			MaterialOverride = _innerColumnMat,
			Mesh = new CylinderMesh
			{
				TopRadius = 3.0f,
				BottomRadius = 1.4f,
				Height = 22.0f,
				RadialSegments = 24,
				Rings = 6,
				CapTop = false,
				CapBottom = false,
			},
		};
		AddChild(_innerColumn);

		_outerColumnMat = new ShaderMaterial { Shader = VortexColumnShader };
		_outerColumnMat.SetShaderParameter(ShaderParamNoise, NoiseTexture);
		_outerColumnMat.SetShaderParameter(ShaderParamColorRamp, ColorRamp);
		_outerColumnMat.SetShaderParameter(ShaderParamBrightness, 0.25f);
		_outerColumnMat.SetShaderParameter(ShaderParamTwistSpeed, -0.42f);
		_outerColumnMat.SetShaderParameter(ShaderParamRiseSpeed, 0.58f);
		_outerColumnMat.SetShaderParameter(ShaderParamEffectFade, 0f);
		_outerColumn = new MeshInstance3D
		{
			Name = "OuterVortexColumn",
			Visible = false,
			Position = Vector3.Up * 12.2f,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			MaterialOverride = _outerColumnMat,
			Mesh = new CylinderMesh
			{
				TopRadius = 5.8f,
				BottomRadius = 2.5f,
				Height = 24.0f,
				RadialSegments = 24,
				Rings = 6,
				CapTop = false,
				CapBottom = false,
			},
		};
		AddChild(_outerColumn);
	}

	private void BuildWisps()
	{
		if (WispRibbonShader == null)
		{
			return;
		}

		int count = Mathf.Max(8, WispCount);
		_wispProfiles = new WispProfile[count];
		var configs = new WispRibbonRig.SlotConfig[count];

		for (int i = 0; i < count; i++)
		{
			OmniLight3D light = null;
			if (i < 3)
			{
				light = new OmniLight3D
				{
					Name = $"WispLight_{i}",
					Visible = false,
					LightColor = WispTrailColor,
					LightEnergy = 4.2f,
					OmniRange = 14.0f,
				};
			}

			_wispProfiles[i] = new WispProfile
			{
				Phase = i * (Mathf.Tau / count),
				Direction = i % 2 == 0 ? 1f : -1f,
				OrbitRadius = 4.65f + (i % 5) * 0.45f,
				VerticalWave = 2.7f + (i % 3) * 0.85f,
				BaseHeight = 2.0f + (i % 4) * 1.85f,
				Speed = 3.6f + (i % 5) * 0.48f,
				AscentDelay = (i % 4) * 0.04f,
				TargetsHero = i % 3 == 0,
			};
			configs[i] = new WispRibbonRig.SlotConfig(
				phaseSeed: (float)i / count,
				width: 0.24f + (i % 3) * 0.05f,
				isGold: i % 2 == 1,
				light: light);
		}

		_ribbonRig = new WispRibbonRig(
			this,
			WispRibbonShader,
			NoiseTexture,
			ColorRamp,
			GoldColorRamp,
			HeadFlareTexture,
			WispCoreColor,
			new Vector2(0.32f, 0.32f),
			cyanBrightness: 2.35f,
			goldBrightness: 2.15f,
			headStartScale: 0.12f,
			samples: RibbonSamples,
			ribbonWindowSeconds: RibbonWindowSeconds,
			namePrefix: "Wisp",
			configs);
	}

	private void BuildDebrisBurst()
	{
		(Vector3, int)[] shapeSpecs =
		[
			(new Vector3(0.26f, 0.34f, 0.22f), 101),
			(new Vector3(0.22f, 0.28f, 0.24f), 202),
			(new Vector3(0.22f, 0.34f, 0.22f), 303),
			(new Vector3(0.30f, 0.24f, 0.24f), 404),
		];
		StandardMaterial3D[] materials =
		[
			CreateChunkMaterial(WispCoreColor),
			CreateChunkMaterial(WispTrailColor),
		];
		_debrisBurst = new FacetedDebrisBurst(
			this,
			count: 16,
			shapeSpecs,
			materials,
			gravity: 15.5f,
			bounceFactor: 0.36f,
			horizDamping: 0.72f,
			angularDamping: 0.65f,
			settleThreshold: 0f,
			namePrefix: "ShatterChunk",
			shadowCasting: GeometryInstance3D.ShadowCastingSetting.Off);
	}

	private static StandardMaterial3D CreateChunkMaterial(Color tint) => new()
	{
		Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
		AlbedoColor = tint,
		EmissionEnabled = true,
		Emission = tint,
		EmissionEnergyMultiplier = 2.6f,
		Roughness = 0.28f,
	};
}