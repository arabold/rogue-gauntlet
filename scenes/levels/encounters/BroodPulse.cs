using System.Collections.Generic;
using Godot;

/// <summary>
/// Makes a nest or an egg look alive: it breathes, and shivers, swells and glows with its <see cref="Excitement"/>. A nest
/// raises that before each release; a clutch of eggs twitches by itself now and then (<see cref="TwitchEvery"/>), the only
/// hint it gives.
/// </summary>
public partial class BroodPulse : Node
{
	private const float TwitchTime = .5f;

	/// <summary>What breathes, about its own origin on the floor.</summary>
	[Export] public Node3D Body { get; set; }
	/// <summary>Meshes whose emission brightens with the excitement.</summary>
	[Export] public Node3D Glow { get; set; }
	[Export(PropertyHint.Range, "0,0.2,0.005")] public float Breath { get; set; } = .025f;
	[Export(PropertyHint.Range, "0.5,10,0.1,suffix:s")] public float BreathTime { get; set; } = 3.2f;
	[Export(PropertyHint.Range, "0,0.4,0.01")] public float Swell { get; set; } = .12f;
	[Export(PropertyHint.Range, "0,0.2,0.005")] public float Shiver { get; set; } = .03f;
	/// <summary>Share of its authored glow it keeps at rest, so the shape inside still reads.</summary>
	[Export(PropertyHint.Range, "0,2,0.05")] public float RestGlow { get; set; } = 1;
	/// <summary>Share of its authored glow at full excitement.</summary>
	[Export(PropertyHint.Range, "1,8,0.1")] public float GlowBoost { get; set; } = 2.5f;
	/// <summary>Seconds between two twitches of its own; 0 for none.</summary>
	[Export(PropertyHint.Range, "0,20,0.1,suffix:s")] public float TwitchEvery { get; set; }

	/// <summary>Creatures asleep on it, whose clips quicken with the excitement.</summary>
	[Export] public AnimationPlayer[] Sleepers { get; set; } = [];

	/// <summary>From 0 at rest to 1 just before something comes out.</summary>
	public float Excitement { get; set; }

	private const float HeaveSeconds = .9f, SpentSeconds = 3f, HeaveDepth = .3f;

	private readonly List<(BaseMaterial3D Material, float Energy)> _glows = [];
	private const float SleeperHaste = 6;
	private float[] _sleepSpeeds = [];
	private float _time, _heave = 1000;
	private VisibleOnScreenNotifier3D _view;

	public override void _Ready()
	{
		if (Body == null)
		{
			SetProcess(false);
			return;
		}
		// Moved every frame rather than every physics tick.
		Body.PhysicsInterpolationMode = Node.PhysicsInterpolationModeEnum.Off;
		// Nothing moves while the camera looks elsewhere; the margin is for the swelling and the shadow.
		Body.AddChild(_view = new VisibleOnScreenNotifier3D { Aabb = Bounds(Body).Grow(1) });
		// Neighbours neither breathe nor twitch in step.
		_time = Mathf.PosMod(Body.GlobalPosition.X * 1.7f + Body.GlobalPosition.Z * 2.3f, 20);
		_sleepSpeeds = System.Array.ConvertAll(Sleepers, sleeper => sleeper.SpeedScale);
		if (Glow == null) return;
		// A heap of eggs shares one material, and so one copy of it.
		var copies = new Dictionary<Material, BaseMaterial3D>();
		foreach (var node in Glow.FindChildren("*", nameof(MeshInstance3D), true, false))
		{
			var mesh = (MeshInstance3D)node;
			for (int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
			{
				if (mesh.GetActiveMaterial(i) is not BaseMaterial3D { EmissionEnabled: true } shared) continue;
				if (!copies.TryGetValue(shared, out var own))
				{
					copies[shared] = own = (BaseMaterial3D)shared.Duplicate();
					_glows.Add((own, own.EmissionEnergyMultiplier));
				}
				mesh.SetSurfaceOverrideMaterial(i, own);
			}
		}
	}

	/// <summary>
	/// Throws something out: it clenches, whips up past its height and swings out, blazing for a moment, then hangs slack
	/// and dim until it has gathered itself again.
	/// </summary>
	public void Heave() => _heave = 0;

	/// <summary>Stops at its brightest, for a death that takes over the body.</summary>
	public void Hold()
	{
		Excitement = 1;
		Show();
		SetProcess(false);
	}

	public override void _Process(double delta)
	{
		_time += (float)delta;
		_heave += (float)delta;
		if (_view.IsOnScreen()) Show();
	}

	private static Aabb Bounds(Node3D body)
	{
		var bounds = new Aabb();
		var toBody = body.GlobalTransform.AffineInverse();
		foreach (var node in body.FindChildren("*", nameof(VisualInstance3D), true, false))
			if (node is VisualInstance3D visual) bounds = bounds.Merge(toBody * visual.GlobalTransform * visual.GetAabb());
		return bounds;
	}

	private void Show()
	{
		float kick = _heave < HeaveSeconds ? HeaveDepth * Mathf.Exp(-_heave * 5) * Mathf.Cos(_heave * 17) : 0;
		float flash = Mathf.Exp(-_heave * 6);
		// Emptied, it sags and darkens, and fills up again.
		float spent = _heave < SpentSeconds ? Mathf.SmoothStep(0, .25f, _heave) * (1 - Mathf.SmoothStep(.3f, 1, _heave / SpentSeconds)) : 0;
		float excitement = Mathf.Max(Excitement, Twitch());
		float breath = Mathf.Sin(_time * Mathf.Tau / BreathTime) * Breath;
		float swell = excitement * Swell, shiver = excitement * Shiver;
		Body.Scale = new Vector3(1 + swell + kick * .6f - breath * .6f + shiver * Mathf.Sin(_time * 31), 1 + breath + swell * .4f - kick - spent * .1f,
			1 + swell + kick * .6f - breath * .6f + shiver * Mathf.Sin(_time * 37 + 1));
		Body.Rotation = new Vector3(shiver * Mathf.Sin(_time * 29) + kick * .5f, 0, shiver * Mathf.Sin(_time * 23));
		for (int i = 0; i < Sleepers.Length; i++)
			Sleepers[i].SpeedScale = _sleepSpeeds[i] * (1 + SleeperHaste * Mathf.Max(excitement, flash));
		foreach (var (material, energy) in _glows)
			material.EmissionEnergyMultiplier = energy * (Mathf.Lerp(RestGlow, GlowBoost, excitement) * (1 - spent * .7f) + breath * 2 + flash * GlowBoost);
	}

	private float Twitch()
	{
		if (TwitchEvery <= 0) return 0;
		float into = Mathf.PosMod(_time, TwitchEvery);
		return into < TwitchTime ? Mathf.Sin(into / TwitchTime * Mathf.Pi) : 0;
	}
}
