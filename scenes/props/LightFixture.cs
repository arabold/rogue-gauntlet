using Godot;
using System.Linq;

/// <summary>
/// A lighting fixture prop (candles, torches, braziers, hearths) with authored flame effect
/// and light, toggleable via <see cref="IsLit"/> both in the Godot Editor Inspector and at runtime.
/// </summary>
[Tool, GlobalClass]
public partial class LightFixture : Node3D
{
	private bool _isLit = true;
	private (VisualInstance3D Visual, uint Layers)[] _flameVisuals;

	/// <summary>Whether this fixture is currently lit.</summary>
	[Export]
	public bool IsLit
	{
		get => _isLit;
		set
		{
			_isLit = value;
			if (IsNodeReady())
			{
				UpdateLitState();
			}
		}
	}

	/// <summary>Parent node holding the flame particles or single particle system.</summary>
	[Export]
	public Node3D Flame { get; set; }

	/// <summary>Flickering or steady omni light for this fixture.</summary>
	[Export]
	public OmniLight3D Light { get; set; }

	/// <summary>Optional component managing dark level visibility.</summary>
	[Export]
	public EnvironmentalLightComponent EnvironmentalLight { get; set; }

	/// <summary>Maximum shadow fade distance applied on the Mobile renderer; 0 keeps the light's authored distance.</summary>
	[Export(PropertyHint.Range, "0,60,0.5,or_greater,suffix:m")]
	public float MobileShadowFadeCap { get; set; } = 22f;

	/// <summary>
	/// Whether the flame is out of view while its light stays, as on a wall that is cut away. It works on render layers,
	/// since visibility belongs to <see cref="IsLit"/> and the exploration gate and world-space particles ignore scale.
	/// </summary>
	public bool FlameHidden
	{
		get;
		set
		{
			if (field == value || Flame == null) return;
			field = value;
			_flameVisuals ??= [.. Flame.FindChildren("*", "", true, false).Append(Flame).OfType<VisualInstance3D>()
				.Select(visual => (visual, visual.Layers))];
			foreach (var (visual, layers) in _flameVisuals)
				if (IsInstanceValid(visual)) visual.Layers = value ? 0 : layers;
		}
	}

	public override void _Ready()
	{
		if (!Engine.IsEditorHint() && VisualHelper.IsMobileRenderer && MobileShadowFadeCap > 0f && Light != null && Light.ShadowEnabled)
		{
			Light.DistanceFadeEnabled = true;
			Light.DistanceFadeShadow = Mathf.Min(Light.DistanceFadeShadow, MobileShadowFadeCap);
		}
		UpdateLitState();
	}

	private void UpdateLitState()
	{
		if (EnvironmentalLight != null)
		{
			EnvironmentalLight.SetAuthoredLit(_isLit);
		}
		else
		{
			if (Flame != null)
			{
				Flame.Visible = _isLit;
			}

			if (Light != null)
			{
				Light.Visible = _isLit;
			}
		}

		if (Flame != null)
		{
			SetParticlesEmitting(Flame, _isLit && Flame.Visible);
		}
	}

	private static void SetParticlesEmitting(Node node, bool emitting)
	{
		if (node is GpuParticles3D particles)
		{
			particles.Emitting = emitting;
		}

		foreach (Node child in node.GetChildren())
		{
			SetParticlesEmitting(child, emitting);
		}
	}
}
