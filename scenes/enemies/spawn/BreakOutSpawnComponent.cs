using Godot;

/// <summary>
/// Breaks out of the <see cref="BreakableWall"/> of its stage: the rock shakes harder and harder and bursts, and the
/// monster walks out of the dust to where it stands and strikes the ground. It is never seen inside the rock.
/// </summary>
[GlobalClass]
public partial class BreakOutSpawnComponent : StagedSpawnComponent
{
	[ExportGroup("Rumble")]
	[Export(PropertyHint.Range, "0,5,0.05,suffix:s")] public float RumbleSeconds { get; set; } = 1.3f;
	/// <summary>Each knock from inside, harder than the one before.</summary>
	[Export] public float[] Knocks { get; set; } = [.05f, .5f, .85f, 1.1f];
	[Export] public CameraShakeProfile KnockShake { get; set; }
	/// <summary>The burst sounds from the flying rocks.</summary>
	[Export] public SoundCueProfile KnockCue { get; set; }
	[Export] public CameraShakeProfile BurstShake { get; set; }
	/// <summary>The dust has this long to fill the view before the monster shows in it.</summary>
	[Export(PropertyHint.Range, "0,2,0.05,suffix:s")] public float HiddenSeconds { get; set; } = .45f;

	protected override float OpeningSeconds => RumbleSeconds + HiddenSeconds;

	public override void Begin()
	{
		base.Begin();
		Stage.Wall.Raise();
		Model.Visible = false;
	}

	protected override void Open()
	{
		for (int i = 0; i < Knocks.Length; i++)
		{
			if (!Reaches(Knocks[i])) continue;
			KnockShake?.EmitAt(GlobalPosition);
			KnockCue?.EmitFrom(this);
			Stage.Wall.ShedDust(i, (i + 1f) / Knocks.Length);
		}
		if (Reaches(RumbleSeconds))
		{
			Stage.Wall.Break();
			BurstShake?.EmitAt(GlobalPosition);
		}
		if (Elapsed >= RumbleSeconds) return;
		float sinceKnock = 1;
		foreach (float knock in Knocks)
			if (Elapsed >= knock) sinceKnock = Elapsed - knock;
		Stage.Wall.Shake(Mathf.Exp(-sinceKnock * 5) * (.4f + .6f * Elapsed / RumbleSeconds), Elapsed);
	}

	public override void Finish()
	{
		if (IsInstanceValid(Stage)) Stage.Wall.Open();
		base.Finish();
	}
}
