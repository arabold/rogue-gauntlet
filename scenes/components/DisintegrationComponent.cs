using Godot;
using System.Linq;

/// <summary>
/// Takes a dead body apart once it has fallen: its surfaces dissolve, particles and a light play around it, and what is
/// left on the floor stays a moment longer. The scene places them where the death clip lays the body.
/// <see cref="DeathComponent"/> starts it and removes the monster when it ends.
/// </summary>
[GlobalClass]
public partial class DisintegrationComponent : Node3D
{
	/// <summary>The body is gone; what is left of it still lies there.</summary>
	[Signal] public delegate void DissolvedEventHandler();
	[Signal] public delegate void FinishedEventHandler();

	[Export] public Node3D Body { get; set; }
	/// <summary>Dissolves with its amount, from 0 (whole) to 1 (gone).</summary>
	[Export] public SurfaceAppearanceProfile Surface { get; set; }
	/// <summary>Seconds after death at which the body starts to go, long enough to fall first, and how long that takes.</summary>
	[Export(PropertyHint.Range, "0,5,0.05,suffix:s")] public float Delay { get; set; } = 1.8f;
	[Export(PropertyHint.Range, "0.1,10,0.05,suffix:s")] public float DissolveSeconds { get; set; } = 2f;

	[ExportGroup("Surroundings")]
	/// <summary>Play from the delay on.</summary>
	[Export] public GpuParticles3D[] Emitters { get; set; } = [];
	/// <summary>Share of the dissolving after which they stop.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float EmitUntil { get; set; } = .8f;
	/// <summary>Flares up with the dissolving and dies with it.</summary>
	[Export] public OmniLight3D Light { get; set; }
	[Export] public FlickerProfile Flicker { get; set; }

	[ExportGroup("Remains")]
	/// <summary>What lies on the floor afterwards; its shader's <see cref="RemainsParameter"/> runs from 0 to 1 and back.</summary>
	[Export] public MeshInstance3D Remains { get; set; }
	[Export] public StringName RemainsParameter { get; set; } = "opacity";
	/// <summary>How long they lie there once the body is gone, and how long they take to vanish.</summary>
	[Export(PropertyHint.Range, "0,20,0.1,suffix:s")] public float RemainSeconds { get; set; } = 2.5f;
	[Export(PropertyHint.Range, "0.1,5,0.1,suffix:s")] public float VanishSeconds { get; set; } = 1.2f;

	private SurfaceAppearanceController _surfaces;
	private ShaderMaterial _remains;
	private GpuParticles3D[] _carried = [];
	private float _elapsed, _lightEnergy;

	public override void _Ready()
	{
		Visible = false;
		SetProcess(false);
	}

	public void Begin() => SetProcess(true);

	public override void _Process(double delta)
	{
		_elapsed += (float)delta;
		float time = _elapsed - Delay;
		if (time < 0) return;
		if (_surfaces == null) Dissolve();
		float gone = Mathf.Min(1, time / DissolveSeconds);
		_surfaces.SetAmount(this, gone);
		// Fire the body carried itself, such as a burning blade's, dies down before there is nothing left to burn.
		if (gone >= .4f && _carried.Length > 0)
		{
			foreach (var emitter in _carried) emitter.Emitting = false;
			_carried = [];
		}
		if (gone >= 1 && Body.Visible)
		{
			Body.Visible = false;
			EmitSignalDissolved();
		}
		if (gone >= EmitUntil)
			foreach (var emitter in Emitters) emitter.Emitting = false;
		if (Light != null)
			EffectLight.Apply(Light, _lightEnergy * Mathf.SmoothStep(0, .2f, gone) * (1 - Mathf.SmoothStep(EmitUntil, 1.2f, time / DissolveSeconds)),
				1, false, Flicker, _elapsed);
		float vanishing = (time - DissolveSeconds - RemainSeconds) / VanishSeconds;
		_remains?.SetShaderParameter(RemainsParameter, Mathf.SmoothStep(.1f, 1, gone) * (1 - Mathf.SmoothStep(0, 1, vanishing)));
		if (vanishing < 1) return;
		SetProcess(false);
		EmitSignalFinished();
	}

	// The actor's own controller has shut down with its death, so the body gets one of its own.
	private void Dissolve()
	{
		Visible = true;
		if (Light != null) _lightEnergy = Light.LightEnergy;
		if (Remains != null) Remains.MaterialOverride = _remains = (ShaderMaterial)Remains.MaterialOverride.Duplicate();
		_surfaces = new SurfaceAppearanceController { Target = Body };
		AddChild(_surfaces);
		_surfaces.Acquire(this, "disintegration", Surface, 0);
		_carried = [.. Body.FindChildren("*", "GPUParticles3D", true, false).OfType<GpuParticles3D>()];
		foreach (var emitter in Emitters) emitter.Restart();
	}
}