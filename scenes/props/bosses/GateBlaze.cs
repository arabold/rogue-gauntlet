using Godot;

/// <summary>
/// The fire a gatekeeper steps out of: it creeps up from the ground, erupts in a wall of flames, burns down and frees
/// itself. Purely visual.
/// </summary>
[GlobalClass]
public partial class GateBlaze : Node3D
{
	/// <summary>Burns from the start, thicker and thicker until the eruption.</summary>
	[Export] public GpuParticles3D[] Kindling { get; set; } = [];
	/// <summary>One-shot flames and embers of the eruption.</summary>
	[Export] public GpuParticles3D[] Eruption { get; set; } = [];
	[Export] public OmniLight3D Light { get; set; }
	[Export] public FlickerProfile Flicker { get; set; }
	[Export(PropertyHint.Range, "0,20,0.1")] public float KindledEnergy { get; set; } = 1.5f;
	[Export(PropertyHint.Range, "0,20,0.1")] public float EruptionEnergy { get; set; } = 6f;
	/// <summary>How long the kindled fire burns on after the eruption.</summary>
	[Export(PropertyHint.Range, "0,10,0.1,suffix:s")] public float BurnSeconds { get; set; } = 1.6f;

	[Export] public SoundCueProfile KindleCue { get; set; }
	[Export] public SoundCueProfile EruptionCue { get; set; }

	private float _age, _kindleSeconds = 1, _sinceEruption = -1, _dying = -1;

	public void Kindle(float seconds)
	{
		_kindleSeconds = Mathf.Max(.05f, seconds);
		foreach (var fire in Kindling)
		{
			fire.AmountRatio = .15f;
			fire.Restart();
		}
		if (KindleCue != null) SignalBus.EmitWorldSoundEmitted(KindleCue, this, GlobalPosition);
	}

	public void Erupt()
	{
		_sinceEruption = 0;
		foreach (var burst in Eruption) burst.Restart();
		if (EruptionCue != null) SignalBus.EmitWorldSoundEmitted(EruptionCue, this, GlobalPosition);
	}

	/// <summary>Lets the fire burn down; it is gone a few seconds later.</summary>
	public void Die()
	{
		if (_dying >= 0) return;
		_dying = 0;
		foreach (var fire in Kindling) fire.Emitting = false;
	}

	public override void _Process(double delta)
	{
		float step = (float)delta;
		_age += step;
		float gathered = Mathf.Min(1, _age / _kindleSeconds);
		if (_dying < 0)
			foreach (var fire in Kindling) fire.AmountRatio = Mathf.Lerp(.15f, 1, gathered);
		float energy = KindledEnergy * gathered * gathered;
		if (_sinceEruption >= 0)
		{
			_sinceEruption += step;
			energy += (EruptionEnergy - KindledEnergy) * Mathf.Exp(-_sinceEruption * 1.6f);
			if (_sinceEruption >= BurnSeconds) Die();
		}
		if (_dying >= 0)
		{
			_dying += step;
			energy *= Mathf.Max(0, 1 - _dying / 1.2f);
			if (_dying > 5) QueueFree();
		}
		EffectLight.Apply(Light, energy, 1, false, Flicker, _age);
	}
}
