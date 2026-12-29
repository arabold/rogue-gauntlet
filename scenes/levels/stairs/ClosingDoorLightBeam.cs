using System.Collections.Generic;
using Godot;

/// <summary>
/// One-time Depth 1 effect spawned above the arrival stairs on a fresh run's descent: a bright shaft and projected
/// floor rectangle pour down from the open Garrison gate and smoothly narrow to a slit before snapping shut as the
/// doors seal overhead. Advances strictly on simulated frame delta (<see cref="_Process"/>).
/// </summary>
[GlobalClass]
public partial class ClosingDoorLightBeam : Node3D
{
	private const int ProjectorSize = 64;
	private static readonly StringName OpenAmountParam = "open_amount";

	[Export] public MeshInstance3D[] ShaftMeshes { get; set; } = [];
	[Export] public MeshInstance3D FloorPatch { get; set; }
	[Export] public SpotLight3D DoorSpotLight { get; set; }
	[Export] public MeshInstance3D LeftDoorLeaf { get; set; }
	[Export] public MeshInstance3D RightDoorLeaf { get; set; }
	[Export(PropertyHint.Range, "0.05,4,0.05,suffix:s")] public float HoldSeconds { get; set; } = 1.65f;
	[Export(PropertyHint.Range, "0.1,5,0.05,suffix:s")] public float CloseSeconds { get; set; } = 1.5f;
	[Export(PropertyHint.Range, "0.05,0.45,0.01")] public float OpenProjectorHalfWidth { get; set; } = 0.20f;
	[Export(PropertyHint.Range, "0.1,2.0,0.02")] public float LeafHalfWidth { get; set; } = 0.60f;
	[Export(PropertyHint.Range, "0.02,1.0,0.01")] public float OpenLeafHalfGap { get; set; } = 0.26f;
	[Export(PropertyHint.Range, "0,1,0.02")] public float ShakeStrength { get; set; } = 0.14f;
	[Export(PropertyHint.Range, "1,40,1")] public float ShakeRadius { get; set; } = 24f;
	[Export] public AudioStream CloseCreakSound { get; set; }
	[Export] public AudioStream CloseSlamSound { get; set; }
	[Export(PropertyHint.Range, "-36,6,0.5")] public float SoundGainDb { get; set; } = -2f;
	[Export] public AudioStreamPlayer CloseSoundPlayer { get; set; }

	public float OpenAmount { get; private set; } = 1f;
	public bool HasClosed { get; private set; }

	private readonly List<ShaderMaterial> _materials = [];
	private float _baseSpotEnergy = 7.2f;
	private double _elapsed;
	private bool _closeSoundStarted;

	public override void _Ready()
	{
		foreach (MeshInstance3D shaft in ShaftMeshes)
		{
			RegisterMaterial(shaft);
		}
		RegisterMaterial(FloorPatch);

		if (DoorSpotLight != null)
		{
			_baseSpotEnergy = DoorSpotLight.LightEnergy;
			DoorSpotLight.LightProjector = CreateOpenProjectorTexture();
		}
		ApplyOpenAmount(1f);
	}

	public override void _Process(double delta)
	{
		if (HasClosed)
		{
			return;
		}

		_elapsed += delta;
		if (_elapsed <= HoldSeconds)
		{
			return;
		}

		if (!_closeSoundStarted)
		{
			_closeSoundStarted = true;
			if (CloseSoundPlayer != null && CloseCreakSound != null)
			{
				CloseSoundPlayer.Stream = CloseCreakSound;
				CloseSoundPlayer.VolumeDb = SoundGainDb;
				CloseSoundPlayer.Play();
			}
		}

		float closeProgress = Mathf.Clamp((float)((_elapsed - HoldSeconds) / Mathf.Max(0.05f, CloseSeconds)), 0f, 1f);
		// Quadratic ease-in gives the closing double doors weight as they gather speed and snap shut.
		float amount = 1f - closeProgress * closeProgress;
		ApplyOpenAmount(amount);

		if (closeProgress >= 1f)
		{
			HasClosed = true;
			ApplyOpenAmount(0f);
			if (DoorSpotLight != null)
			{
				DoorSpotLight.Visible = false;
			}
			CloseSoundPlayer?.Stop();
			if (CloseSlamSound != null && GetParent() is Node parent)
			{
				var slam = new AudioStreamPlayer
				{
					Stream = CloseSlamSound,
					VolumeDb = SoundGainDb,
				};
				parent.AddChild(slam);
				slam.Finished += slam.QueueFree;
				slam.Play();
			}
			if (ShakeStrength > 0f)
			{
				var impulse = new CameraImpulseRequest(ShakeStrength, ShakeRadius, GlobalPosition, 0.02f, 0.06f, 0.25f);
				SignalBus.EmitCameraImpulseRequested(in impulse);
			}
			SetProcess(false);
			QueueFree();
		}
	}

	private void RegisterMaterial(MeshInstance3D meshInstance)
	{
		if (meshInstance?.Mesh == null)
		{
			return;
		}

		Material source = meshInstance.GetActiveMaterial(0);
		if (source is ShaderMaterial shaderMat)
		{
			var local = (ShaderMaterial)shaderMat.Duplicate();
			meshInstance.MaterialOverride = local;
			_materials.Add(local);
		}
	}

	private void ApplyOpenAmount(float amount)
	{
		OpenAmount = amount;
		foreach (ShaderMaterial mat in _materials)
		{
			mat.SetShaderParameter(OpenAmountParam, amount);
		}
		float leafCenterX = LeafHalfWidth + OpenLeafHalfGap * amount;
		if (LeftDoorLeaf != null)
		{
			Vector3 pos = LeftDoorLeaf.Position;
			pos.X = -leafCenterX;
			LeftDoorLeaf.Position = pos;
		}
		if (RightDoorLeaf != null)
		{
			Vector3 pos = RightDoorLeaf.Position;
			pos.X = leafCenterX;
			RightDoorLeaf.Position = pos;
		}
		if (DoorSpotLight != null)
		{
			DoorSpotLight.LightEnergy = _baseSpotEnergy * Mathf.SmoothStep(0f, 0.12f, amount) * Mathf.Lerp(0.35f, 1.0f, amount);
			DoorSpotLight.Visible = amount > 0.001f;
		}
	}

	private ImageTexture CreateOpenProjectorTexture()
	{
		Image img = Image.CreateEmpty(ProjectorSize, ProjectorSize, false, Image.Format.Rgba8);
		float halfW = OpenProjectorHalfWidth;
		float featherX = Mathf.Max(0.015f, halfW * 0.25f);
		float invMax = 1f / (ProjectorSize - 1);
		for (int y = 0; y < ProjectorSize; y++)
		{
			float v = y * invMax;
			float my = Mathf.SmoothStep(0.14f, 0.24f, v) * (1f - Mathf.SmoothStep(0.82f, 0.92f, v));
			for (int x = 0; x < ProjectorSize; x++)
			{
				float u = x * invMax;
				float mx = 1f - Mathf.SmoothStep(Mathf.Max(0f, halfW - featherX), halfW, Mathf.Abs(u - 0.5f));
				float lum = mx * my;
				img.SetPixel(x, y, new Color(lum, lum, lum, 1f));
			}
		}
		return ImageTexture.CreateFromImage(img);
	}
}