using Godot;
using System.Collections.Generic;

/// <summary>
/// Pooled wrapper for short-lived shader/particle burst scenes. Duplicates shader materials per instance, takes its
/// colors from its own exports or a <see cref="Tint"/>, enforces shadow-free VFX lights, and despawns back to
/// <see cref="ScenePool"/>. The exports color every material and light at ready, so a variant scene that inherits
/// another (the parry sparks) overrides only them. A tint lasts one use: the next spawn starts from the exports again.
/// </summary>
[GlobalClass]
public partial class PooledVfxBurst : Node3D, IPooledNode
{
	private static readonly StringName PrimaryColorKey = "primary_color";
	private static readonly StringName SecondaryColorKey = "secondary_color";

	[Export] public float Duration { get; set; } = 0.55f;
	[Export] public Color PrimaryColor { get; set; } = Colors.White;
	[Export] public Color SecondaryColor { get; set; } = Colors.White;
	[Export] public Color LightColor { get; set; } = Colors.White;
	[Export] public float LightPeakEnergy { get; set; } = 0f;

	private readonly List<ShaderMaterial> _materials = [];
	private readonly List<GpuParticles3D> _particles = [];
	private readonly List<(OmniLight3D Light, float BaseEnergy)> _lights = [];
	private AnimationPlayer _anim;
	private StringName _clip;
	private float _age;
	private bool _active;
	private bool _tinted;

	public override void _Ready()
	{
		CollectChildren(this);
		_clip = _anim == null ? null : _anim.HasAnimation("main") ? "main" : _anim.HasAnimation("open") ? "open" : null;
		ApplyPalette(PrimaryColor, SecondaryColor, LightColor);
		RestartEffect();
	}

	public void OnSpawnedFromPool()
	{
		if (_tinted) ApplyPalette(PrimaryColor, SecondaryColor, LightColor);
		_tinted = false;
		RestartEffect();
	}

	public void OnDespawnedToPool()
	{
		_active = false;
		SetProcess(false);
		_anim?.Stop();
		foreach (var particles in _particles)
		{
			particles.Emitting = false;
		}
		foreach (var (light, _) in _lights)
		{
			light.LightEnergy = 0f;
		}
	}

	/// <summary>
	/// Colors this use from one key color, such as a spell's: a near-white core, the color itself as the halo, and a
	/// paler light.
	/// </summary>
	public void Tint(Color color)
	{
		ApplyPalette(color.Lerp(Colors.White, 0.75f), color, color.Lerp(Colors.White, 0.35f));
		_tinted = true;
	}

	/// <summary>Applies instance-local primary/secondary shader colors and accent light color.</summary>
	private void ApplyPalette(Color primary, Color secondary, Color lightColor)
	{
		foreach (var material in _materials)
		{
			material.SetShaderParameter(PrimaryColorKey, primary);
			material.SetShaderParameter(SecondaryColorKey, secondary);
		}
		foreach (var (light, _) in _lights)
		{
			light.LightColor = lightColor;
		}
	}

	public override void _Process(double delta)
	{
		if (!_active)
		{
			return;
		}

		_age += (float)delta;
		if (_age < Duration)
		{
			return;
		}

		_active = false;
		SetProcess(false);
		if (ScenePool.IsTracked(this))
		{
			ScenePool.Despawn(this);
		}
		else
		{
			QueueFree();
		}
	}

	private void CollectChildren(Node root)
	{
		foreach (Node child in root.GetChildren())
		{
			if (child is AnimationPlayer anim && _anim == null)
			{
				_anim = anim;
			}
			else if (child is GpuParticles3D particles)
			{
				_particles.Add(particles);
				if (particles.MaterialOverride is ShaderMaterial pMat)
				{
					var copy = (ShaderMaterial)pMat.Duplicate();
					particles.MaterialOverride = copy;
					_materials.Add(copy);
				}
			}
			else if (child is MeshInstance3D mesh)
			{
				if (mesh.MaterialOverride is ShaderMaterial mMat)
				{
					var copy = (ShaderMaterial)mMat.Duplicate();
					mesh.MaterialOverride = copy;
					_materials.Add(copy);
				}
			}
			else if (child is OmniLight3D light)
			{
				light.ShadowEnabled = false;
				float baseEnergy = LightPeakEnergy > 0f ? LightPeakEnergy : light.LightEnergy;
				_lights.Add((light, baseEnergy));
			}

			CollectChildren(child);
		}
	}

	private void RestartEffect()
	{
		_age = 0f;
		_active = true;
		SetProcess(true);
		foreach (var (light, baseEnergy) in _lights)
		{
			light.LightEnergy = baseEnergy;
		}
		if (_clip != null)
		{
			_anim.Play(_clip);
			_anim.Seek(0.0, true);
		}
		foreach (var particles in _particles)
		{
			particles.Restart();
			particles.Emitting = true;
		}
	}
}