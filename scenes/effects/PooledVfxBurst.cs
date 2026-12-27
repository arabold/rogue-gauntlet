using Godot;
using System.Collections.Generic;

/// <summary>
/// A <see cref="TimedEffect"/> burst of shaders, lights and an optional "main"/"open" animation. Duplicates shader
/// materials per instance, takes its colors from its own exports or a <see cref="Tint"/>, keeps its lights shadow-free,
/// and replays its animation and lights on every spawn. The exports color every material and light at ready, so a
/// variant scene that inherits another (the parry sparks) overrides only them. A tint lasts one use: the next spawn
/// starts from the exports again.
/// </summary>
[GlobalClass]
public partial class PooledVfxBurst : TimedEffect
{
	private static readonly StringName PrimaryColorKey = "primary_color";
	private static readonly StringName SecondaryColorKey = "secondary_color";

	[Export] public Color PrimaryColor { get; set; } = Colors.White;
	[Export] public Color SecondaryColor { get; set; } = Colors.White;
	[Export] public Color LightColor { get; set; } = Colors.White;
	[Export] public float LightPeakEnergy { get; set; } = 0f;
	/// <summary>
	/// Turns about the blow's direction, in degrees, from which a melee contact draws one per burst and never the same twice
	/// in a row, so claws rake from changing sides. Empty shows the burst always as authored.
	/// </summary>
	[Export] public float[] Rolls { get; set; } = [];

	private readonly List<ShaderMaterial> _materials = [];
	private readonly List<(OmniLight3D Light, float BaseEnergy)> _lights = [];
	private AnimationPlayer _anim;
	private StringName _clip;
	private bool _tinted;

	public override void _Ready()
	{
		CollectChildren(this);
		_clip = _anim == null ? null : _anim.HasAnimation("main") ? "main" : _anim.HasAnimation("open") ? "open" : null;
		ApplyPalette(PrimaryColor, SecondaryColor, LightColor);
		base._Ready();
		Replay();
	}

	public override void OnSpawnedFromPool()
	{
		if (_tinted) ApplyPalette(PrimaryColor, SecondaryColor, LightColor);
		_tinted = false;
		base.OnSpawnedFromPool();
		Replay();
	}

	public override void OnDespawnedToPool()
	{
		base.OnDespawnedToPool();
		_anim?.Stop();
		foreach (var (light, _) in _lights) light.LightEnergy = 0f;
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
		foreach (var (light, _) in _lights) light.LightColor = lightColor;
	}

	private void CollectChildren(Node root)
	{
		foreach (Node child in root.GetChildren())
		{
			if (child is AnimationPlayer anim) _anim ??= anim;
			else if (child is GeometryInstance3D { MaterialOverride: ShaderMaterial material } geometry)
			{
				var copy = (ShaderMaterial)material.Duplicate();
				geometry.MaterialOverride = copy;
				_materials.Add(copy);
			}
			else if (child is OmniLight3D light)
			{
				light.ShadowEnabled = false;
				_lights.Add((light, LightPeakEnergy > 0f ? LightPeakEnergy : light.LightEnergy));
			}
			CollectChildren(child);
		}
	}

	/// <summary>Restores the lights' peak energy and replays the animation from its start.</summary>
	private void Replay()
	{
		foreach (var (light, baseEnergy) in _lights) light.LightEnergy = baseEnergy;
		if (_clip == null) return;
		_anim.Play(_clip);
		_anim.Seek(0.0, true);
	}
}