using Godot;

/// <summary>An authored entrance replaces the fixed spawn timer. The behavior owns its clock and interruption.</summary>
[GlobalClass]
public abstract partial class SpawnAnimationComponent : Node3D
{
	[ExportGroup("Gatekeeper cutscene")]
	/// <summary>When a gatekeeper's company starts to arrive, counted from the start of its own entrance.</summary>
	[Export(PropertyHint.Range, "0,10,0.05,suffix:s")] public float CompanyDelay { get; set; } = .8f;
	/// <summary>Visible height of the shot, in metres.</summary>
	[Export(PropertyHint.Range, "6,30,0.5,suffix:m")] public float ShotSize { get; set; } = 13f;
	/// <summary>What the shot is centered on, from the monster's feet; -Z is the way it faces.</summary>
	[Export] public Vector3 ShotCenter { get; set; } = new(0, 1.4f, 0);

	/// <summary>Whether it can play where the monster stands; otherwise the monster arrives like any other.</summary>
	public virtual bool IsAvailable => true;
	/// <summary>The set piece it plays on once begun, which moves with it; null for one that needs none.</summary>
	public virtual Node Landmark => null;
	/// <summary>Position in this cast's batch, assigned before the actor enters the tree.</summary>
	internal int BatchIndex { get; set; }
	/// <summary>Origin of a summoned entrance. Standalone previews have no caster.</summary>
	internal Vector3? SummonerPosition { get; set; }
	public abstract void Begin();
	/// <summary>Returns true when the monster can start making decisions.</summary>
	public abstract bool Advance(double delta);
	public abstract void Finish();

	/// <summary>Plays one of the entrance's sounds where the monster arrives.</summary>
	protected void Sound(SoundCueProfile cue)
	{
		if (cue != null) SignalBus.EmitWorldSoundEmitted(cue, this, GlobalPosition);
	}
}