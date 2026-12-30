using System;
using Godot;

/// <summary>
/// Shared dual-tone (cyan and gold) analytic plasma ribbon + billboard flare + carrier light rig used by
/// <see cref="WorldAnchorClimaxVfx"/> and <see cref="CutsceneStage"/>.
/// </summary>
public sealed class WispRibbonRig
{
	public readonly struct SlotConfig
	{
		public readonly float PhaseSeed;
		public readonly float Width;
		public readonly bool IsGold;
		public readonly OmniLight3D Light;

		public SlotConfig(float phaseSeed, float width, bool isGold, OmniLight3D light = null)
		{
			PhaseSeed = phaseSeed;
			Width = width;
			IsGold = isGold;
			Light = light;
		}
	}

	private struct WispSlot
	{
		public Node3D Carrier;
		public OmniLight3D Light;
		public float PhaseSeed;
		public float Width;
		public bool IsGold;
	}

	private static readonly StringName ShaderParamNoise = "noise_texture";
	private static readonly StringName ShaderParamColorRamp = "color_ramp";
	private static readonly StringName ShaderParamBrightness = "brightness";

	private readonly int _samples;
	private readonly float _ribbonWindowSeconds;
	private readonly float _dtStep;
	private readonly float[] _widthProfile;
	private readonly Vector3[] _samplePts;
	private readonly WispSlot[] _slots;
	private readonly ImmediateMesh _cyanMesh;
	private readonly ImmediateMesh _goldMesh;
	private readonly MeshInstance3D _cyanNode;
	private readonly MeshInstance3D _goldNode;
	private readonly StandardMaterial3D _flareMaterial;
	private readonly Color _flareBaseColor;
	private float _lastFlareAlpha = -1f;

	public WispRibbonRig(
		Node3D parent,
		Shader ribbonShader,
		Texture2D noiseTexture,
		Texture2D cyanRamp,
		Texture2D goldRamp,
		Texture2D flareTexture,
		Color flareBaseColor,
		Vector2 flareSize,
		float cyanBrightness,
		float goldBrightness,
		float headStartScale,
		int samples,
		float ribbonWindowSeconds,
		string namePrefix,
		SlotConfig[] configs)
	{
		_samples = Mathf.Max(2, samples);
		_ribbonWindowSeconds = ribbonWindowSeconds;
		_dtStep = ribbonWindowSeconds / (_samples - 1);
		_samplePts = new Vector3[_samples];
		_widthProfile = new float[_samples];
		for (int s = 0; s < _samples; s++)
		{
			float u = (float)s / (_samples - 1);
			_widthProfile[s] = u < 0.14f
				? Mathf.Lerp(headStartScale, 1.0f, u / 0.14f)
				: Mathf.Pow(Mathf.Clamp(1.0f - (u - 0.14f) / 0.86f, 0f, 1f), 0.85f);
		}

		_cyanMesh = new ImmediateMesh();
		_cyanNode = BuildBatchNode(parent, _cyanMesh, $"{namePrefix}CyanRibbons", ribbonShader, noiseTexture, cyanRamp ?? goldRamp, cyanBrightness);
		_goldMesh = new ImmediateMesh();
		_goldNode = BuildBatchNode(parent, _goldMesh, $"{namePrefix}GoldRibbons", ribbonShader, noiseTexture, goldRamp ?? cyanRamp, goldBrightness);

		_flareBaseColor = flareBaseColor;
		_flareMaterial = CreateAdditiveBillboardMaterial(flareBaseColor, flareTexture);
		var flareMesh = new QuadMesh { Size = flareSize };

		_slots = new WispSlot[configs.Length];
		for (int i = 0; i < configs.Length; i++)
		{
			ref readonly SlotConfig cfg = ref configs[i];
			var carrier = new Node3D { Name = $"{namePrefix}Carrier_{i}", Visible = false };
			carrier.AddChild(new MeshInstance3D
			{
				Name = $"{namePrefix}Flare_{i}",
				Mesh = flareMesh,
				MaterialOverride = _flareMaterial,
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			});
			if (cfg.Light != null)
			{
				carrier.AddChild(cfg.Light);
			}
			parent.AddChild(carrier);

			_slots[i] = new WispSlot
			{
				Carrier = carrier,
				Light = cfg.Light,
				PhaseSeed = cfg.PhaseSeed,
				Width = cfg.Width,
				IsGold = cfg.IsGold,
			};
		}
	}

	/// <summary>Creates a Mobile-safe additive billboard flare material.</summary>
	public static StandardMaterial3D CreateAdditiveBillboardMaterial(Color color, Texture2D texture) => new()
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

	/// <summary>Shows or hides all ribbon meshes, carrier flares, and carrier lights.</summary>
	public void SetActive(bool active, Vector3? resetCarrierPos = null)
	{
		if (!active)
		{
			_cyanMesh.ClearSurfaces();
			_goldMesh.ClearSurfaces();
		}
		if (_cyanNode != null) _cyanNode.Visible = active;
		if (_goldNode != null) _goldNode.Visible = active;

		if (active)
		{
			_flareMaterial.AlbedoColor = _flareBaseColor;
			_lastFlareAlpha = _flareBaseColor.A;
		}

		for (int i = 0; i < _slots.Length; i++)
		{
			ref WispSlot slot = ref _slots[i];
			if (GodotObject.IsInstanceValid(slot.Carrier))
			{
				slot.Carrier.Visible = active;
				if (resetCarrierPos.HasValue)
				{
					slot.Carrier.Position = resetCarrierPos.Value;
				}
			}
			if (GodotObject.IsInstanceValid(slot.Light))
			{
				slot.Light.Visible = active;
				slot.Light.LightEnergy = 0f;
			}
		}
	}

	/// <summary>Rebuilds both ribbon batches and updates carrier positions, flare alpha, and carrier lights.</summary>
	public void Update(
		Vector3 camLocal,
		float elapsed,
		float alpha,
		Func<int, float, Vector3> samplePosition,
		Action<int, OmniLight3D, float> updateLight = null)
	{
		_cyanMesh.ClearSurfaces();
		_goldMesh.ClearSurfaces();

		if (alpha <= 0.002f)
		{
			return;
		}

		if (Mathf.Abs(alpha - _lastFlareAlpha) > 0.001f)
		{
			_lastFlareAlpha = alpha;
			Color core = _flareBaseColor;
			core.A *= alpha;
			_flareMaterial.AlbedoColor = core;
		}

		EmitBatch(_cyanMesh, isGoldBatch: false, camLocal, elapsed, alpha, samplePosition, updateLight);
		EmitBatch(_goldMesh, isGoldBatch: true, camLocal, elapsed, alpha, samplePosition, updateLight);
	}

	private void EmitBatch(
		ImmediateMesh mesh,
		bool isGoldBatch,
		Vector3 camLocal,
		float elapsed,
		float alpha,
		Func<int, float, Vector3> samplePosition,
		Action<int, OmniLight3D, float> updateLight)
	{
		mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);

		for (int i = 0; i < _slots.Length; i++)
		{
			ref WispSlot slot = ref _slots[i];
			if (slot.IsGold != isGoldBatch)
			{
				continue;
			}

			for (int s = 0; s < _samples; s++)
			{
				float sampleTime = Mathf.Max(0f, elapsed - s * _dtStep);
				_samplePts[s] = samplePosition(i, sampleTime);
			}

			slot.Carrier.Position = _samplePts[0];
			if (slot.Light != null && updateLight != null)
			{
				updateLight(i, slot.Light, alpha);
			}

			Color vertColor = Colors.White;
			vertColor.R = slot.PhaseSeed;
			vertColor.A = alpha;
			mesh.SurfaceSetColor(vertColor);

			Vector3 prevLeft = Vector3.Zero;
			Vector3 prevRight = Vector3.Zero;
			float prevU = 0f;

			for (int s = 0; s < _samples; s++)
			{
				Vector3 p = _samplePts[s];
				Vector3 tangent = s == 0
					? _samplePts[1] - p
					: s == _samples - 1
						? p - _samplePts[s - 1]
						: _samplePts[s + 1] - _samplePts[s - 1];

				Vector3 side = tangent.Cross(camLocal - p);
				side = side.LengthSquared() < 0.00001f ? Vector3.Right : side.Normalized();

				float halfWidth = slot.Width * _widthProfile[s];
				Vector3 left = p + side * halfWidth;
				Vector3 right = p - side * halfWidth;
				float u = (float)s / (_samples - 1);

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

	private static MeshInstance3D BuildBatchNode(
		Node3D parent,
		ImmediateMesh mesh,
		string name,
		Shader shader,
		Texture2D noise,
		Texture2D ramp,
		float brightness)
	{
		var mat = new ShaderMaterial { Shader = shader };
		mat.SetShaderParameter(ShaderParamNoise, noise);
		mat.SetShaderParameter(ShaderParamColorRamp, ramp);
		mat.SetShaderParameter(ShaderParamBrightness, brightness);

		var node = new MeshInstance3D
		{
			Name = name,
			Visible = false,
			Mesh = mesh,
			MaterialOverride = mat,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		};
		parent.AddChild(node);
		return node;
	}
}