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
	private struct WispState
	{
		public Node3D Carrier;
		public MeshInstance3D HeadFlare;
		public StandardMaterial3D HeadFlareMaterial;
		public OmniLight3D Light;
		public float Phase;
		public float PhaseSeed;
		public float Direction;
		public float OrbitRadius;
		public float VerticalWave;
		public float BaseHeight;
		public float Speed;
		public float Width;
		public float AscentDelay;
		public bool TargetsHero;
		public bool IsGold;
	}

	private const int RibbonSamples = 36;
	private const float RibbonWindowSeconds = 0.88f;

	private static readonly StringName ShaderParamProgress = "progress";
	private static readonly StringName ShaderParamEffectFade = "effect_fade";
	private static readonly StringName ShaderParamNoise = "noise_texture";
	private static readonly StringName ShaderParamColorRamp = "color_ramp";
	private static readonly StringName ShaderParamBrightness = "brightness";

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
	[Export(PropertyHint.Range, "1.5,8,0.1")] public float DurationSeconds { get; set; } = 3.9f;

	public bool IsPlaying { get; private set; }

	private WispState[] _wisps = [];
	private readonly Vector3[] _samplePts = new Vector3[RibbonSamples];
	private ImmediateMesh _cyanRibbonMesh;
	private ImmediateMesh _goldRibbonMesh;
	private MeshInstance3D _cyanRibbonsNode;
	private MeshInstance3D _goldRibbonsNode;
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
	private float _elapsed;

	public override void _Ready()
	{
		SetProcess(false);
		BuildFlashMeshes();
		BuildVortexColumns();
		BuildRibbonBatches();
		BuildWisps();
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

		for (int i = 0; i < _wisps.Length; i++)
		{
			ref WispState wisp = ref _wisps[i];
			wisp.Carrier.Visible = true;
			wisp.Carrier.Position = burstLocalOrigin;
			wisp.HeadFlareMaterial.AlbedoColor = WispCoreColor;
			if (wisp.Light != null)
			{
				wisp.Light.Visible = true;
				wisp.Light.LightEnergy = 3.2f;
			}
		}

		_cyanRibbonsNode.Visible = true;
		_goldRibbonsNode.Visible = true;
	}

	public override void _Process(double delta)
	{
		if (!IsPlaying)
		{
			return;
		}

		_elapsed += (float)delta;
		if (_elapsed >= DurationSeconds)
		{
			StopAll();
			return;
		}

		Vector3 heroLocal = GodotObject.IsInstanceValid(_hero)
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

		_cyanRibbonMesh.ClearSurfaces();
		_goldRibbonMesh.ClearSurfaces();

		EmitRibbonBatch(_cyanRibbonMesh, isGoldBatch: false, heroLocal, camLocal, alpha);
		EmitRibbonBatch(_goldRibbonMesh, isGoldBatch: true, heroLocal, camLocal, alpha);

		for (int i = 0; i < _wisps.Length; i++)
		{
			ref WispState wisp = ref _wisps[i];
			wisp.Carrier.Position = EvaluateWispPosition(in wisp, heroLocal, _elapsed);

			Color core = WispCoreColor;
			core.A *= alpha;
			wisp.HeadFlareMaterial.AlbedoColor = core;

			if (wisp.Light != null)
			{
				float pulse = 2.6f + Mathf.Sin(_elapsed * 7.5f + wisp.Phase) * 1.0f;
				wisp.Light.LightEnergy = pulse * alpha;
			}
		}
	}

	private void EmitRibbonBatch(ImmediateMesh mesh, bool isGoldBatch, Vector3 heroLocal, Vector3 camLocal, float alpha)
	{
		if (alpha <= 0.002f)
		{
			return;
		}

		mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
		float dtStep = RibbonWindowSeconds / (RibbonSamples - 1);

		for (int i = 0; i < _wisps.Length; i++)
		{
			ref WispState wisp = ref _wisps[i];
			if (wisp.IsGold != isGoldBatch)
			{
				continue;
			}

			for (int s = 0; s < RibbonSamples; s++)
			{
				float sampleTime = Mathf.Max(0f, _elapsed - s * dtStep);
				_samplePts[s] = sampleTime <= 0.002f
					? _originLocal
					: EvaluateWispPosition(in wisp, heroLocal, sampleTime);
			}

			Color vertColor = Colors.White;
			vertColor.R = wisp.PhaseSeed;
			vertColor.A = alpha;
			mesh.SurfaceSetColor(vertColor);

			Vector3 prevLeft = Vector3.Zero;
			Vector3 prevRight = Vector3.Zero;
			float prevU = 0f;

			for (int s = 0; s < RibbonSamples; s++)
			{
				Vector3 p = _samplePts[s];
				Vector3 tangent = s == 0
					? _samplePts[1] - p
					: s == RibbonSamples - 1
						? p - _samplePts[s - 1]
						: _samplePts[s + 1] - _samplePts[s - 1];

				Vector3 viewDir = camLocal - p;
				Vector3 side = tangent.Cross(viewDir);
				if (side.LengthSquared() < 0.00001f)
				{
					side = Vector3.Right;
				}
				else
				{
					side = side.Normalized();
				}

				float u = (float)s / (RibbonSamples - 1);
				float profile = u < 0.14f
					? Mathf.Lerp(0.12f, 1.0f, u / 0.14f)
					: Mathf.Pow(Mathf.Clamp(1.0f - (u - 0.14f) / 0.86f, 0f, 1f), 0.85f);
				float halfWidth = wisp.Width * profile;

				Vector3 left = p + side * halfWidth;
				Vector3 right = p - side * halfWidth;

				if (s > 0)
				{
					mesh.SurfaceSetUV(new Vector2(prevU, 0f));
					mesh.SurfaceAddVertex(prevLeft);
					mesh.SurfaceSetUV(new Vector2(prevU, 1f));
					mesh.SurfaceAddVertex(prevRight);
					mesh.SurfaceSetUV(new Vector2(u, 0f));
					mesh.SurfaceAddVertex(left);

					mesh.SurfaceSetUV(new Vector2(prevU, 1f));
					mesh.SurfaceAddVertex(prevRight);
					mesh.SurfaceSetUV(new Vector2(u, 1f));
					mesh.SurfaceAddVertex(right);
					mesh.SurfaceSetUV(new Vector2(u, 0f));
					mesh.SurfaceAddVertex(left);
				}

				prevLeft = left;
				prevRight = right;
				prevU = u;
			}
		}

		mesh.SurfaceEnd();
	}

	private Vector3 EvaluateWispPosition(in WispState wisp, Vector3 heroLocal, float sampleElapsed)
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
			lightSeq.TweenProperty(FlashLight, "light_energy", 14.0f, 0.04f);
			lightSeq.TweenInterval(0.08);
			lightSeq.TweenProperty(FlashLight, "light_energy", 2.8f, 0.55f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
			lightSeq.TweenProperty(FlashLight, "light_energy", 0f, Mathf.Max(0.5f, DurationSeconds - 0.8f));
			lightSeq.TweenCallback(Callable.From(() =>
			{
				if (GodotObject.IsInstanceValid(FlashLight)) FlashLight.Visible = false;
			}));
		}

		if (_flashOrb != null && _flashOrbMat != null)
		{
			_flashOrb.Position = origin;
			_flashOrb.Scale = Vector3.One * 0.4f;
			_flashOrb.Visible = true;
			_flashOrbMat.AlbedoColor = FlashColor;
			_flashTween.TweenProperty(_flashOrb, "scale", Vector3.One * 4.6f, 0.32f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
			Color orbClear = FlashColor;
			orbClear.A = 0f;
			_flashTween.TweenProperty(_flashOrbMat, "albedo_color", orbClear, 0.36f);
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

	private void StopAll()
	{
		IsPlaying = false;
		SetProcess(false);
		_cyanRibbonMesh.ClearSurfaces();
		_goldRibbonMesh.ClearSurfaces();
		_cyanRibbonsNode.Visible = false;
		_goldRibbonsNode.Visible = false;
		if (_flashOrb != null) _flashOrb.Visible = false;
		if (_runeRing != null) _runeRing.Visible = false;
		if (_innerColumn != null) _innerColumn.Visible = false;
		if (_outerColumn != null) _outerColumn.Visible = false;
		if (VortexSparks != null) VortexSparks.Emitting = false;
		for (int i = 0; i < _wisps.Length; i++)
		{
			_wisps[i].Carrier.Visible = false;
			if (_wisps[i].Light != null) _wisps[i].Light.Visible = false;
		}
	}

	private void BuildFlashMeshes()
	{
		_flashOrbMat = CreateAdditiveBillboardMaterial(FlashColor, HeadFlareTexture);
		_flashOrb = new MeshInstance3D
		{
			Name = "FlashOrb",
			Visible = false,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			MaterialOverride = _flashOrbMat,
			Mesh = new QuadMesh { Size = new Vector2(2.6f, 2.6f) },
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
		_outerColumnMat.SetShaderParameter("twist_speed", -0.42f);
		_outerColumnMat.SetShaderParameter("rise_speed", 0.58f);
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

	private void BuildRibbonBatches()
	{
		_cyanRibbonMesh = new ImmediateMesh();
		var cyanMat = new ShaderMaterial { Shader = WispRibbonShader };
		cyanMat.SetShaderParameter(ShaderParamNoise, NoiseTexture);
		cyanMat.SetShaderParameter(ShaderParamColorRamp, ColorRamp);
		cyanMat.SetShaderParameter(ShaderParamBrightness, 2.35f);

		_cyanRibbonsNode = new MeshInstance3D
		{
			Name = "CyanWispRibbons",
			Visible = false,
			Mesh = _cyanRibbonMesh,
			MaterialOverride = cyanMat,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		};
		AddChild(_cyanRibbonsNode);

		_goldRibbonMesh = new ImmediateMesh();
		var goldMat = new ShaderMaterial { Shader = WispRibbonShader };
		goldMat.SetShaderParameter(ShaderParamNoise, NoiseTexture);
		goldMat.SetShaderParameter(ShaderParamColorRamp, GoldColorRamp ?? ColorRamp);
		goldMat.SetShaderParameter(ShaderParamBrightness, 2.15f);

		_goldRibbonsNode = new MeshInstance3D
		{
			Name = "GoldWispRibbons",
			Visible = false,
			Mesh = _goldRibbonMesh,
			MaterialOverride = goldMat,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		};
		AddChild(_goldRibbonsNode);
	}

	private void BuildWisps()
	{
		int count = Mathf.Max(8, WispCount);
		_wisps = new WispState[count];
		var flareMesh = new QuadMesh { Size = new Vector2(0.32f, 0.32f) };

		for (int i = 0; i < count; i++)
		{
			var carrier = new Node3D { Name = $"WispCarrier_{i}", Visible = false };
			var flareMat = CreateAdditiveBillboardMaterial(WispCoreColor, HeadFlareTexture);
			var flare = new MeshInstance3D
			{
				Name = $"WispHeadFlare_{i}",
				Mesh = flareMesh,
				MaterialOverride = flareMat,
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			};
			carrier.AddChild(flare);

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
				carrier.AddChild(light);
			}

			AddChild(carrier);

			_wisps[i] = new WispState
			{
				Carrier = carrier,
				HeadFlare = flare,
				HeadFlareMaterial = flareMat,
				Light = light,
				Phase = i * (Mathf.Tau / count),
				PhaseSeed = (float)i / count,
				Direction = i % 2 == 0 ? 1f : -1f,
				OrbitRadius = 4.65f + (i % 5) * 0.45f,
				VerticalWave = 2.7f + (i % 3) * 0.85f,
				BaseHeight = 2.0f + (i % 4) * 1.85f,
				Speed = 3.6f + (i % 5) * 0.48f,
				Width = 0.24f + (i % 3) * 0.05f,
				AscentDelay = (i % 4) * 0.04f,
				TargetsHero = i % 3 == 0,
				IsGold = i % 2 == 1,
			};
		}
	}

	private static StandardMaterial3D CreateAdditiveBillboardMaterial(Color color, Texture2D texture) => new()
	{
		ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
		BlendMode = BaseMaterial3D.BlendModeEnum.Add,
		Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
		CullMode = BaseMaterial3D.CullModeEnum.Disabled,
		DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
		BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
		BillboardKeepScale = true,
		AlbedoColor = color,
		AlbedoTexture = texture,
	};
}
