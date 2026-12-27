using Godot;

/// <summary>
/// Steps out of a blaze: fire gathers on the stage and erupts in a wall of flames, and the monster walks out of it to
/// where it stands and strikes the ground.
/// </summary>
[GlobalClass]
public partial class BlazeSpawnComponent : StagedSpawnComponent
{
	[ExportGroup("Blaze")]
	/// <summary>The fire, set on the stage.</summary>
	[Export] public PackedScene BlazeScene { get; set; }
	/// <summary>How long the fire gathers before it erupts.</summary>
	[Export(PropertyHint.Range, "0,5,0.05,suffix:s")] public float KindleSeconds { get; set; } = 1.3f;
	/// <summary>The flames have this long to fill the gate before the monster shows in them.</summary>
	[Export(PropertyHint.Range, "0,2,0.05,suffix:s")] public float HiddenSeconds { get; set; } = .4f;
	[Export] public CameraShakeProfile KindleShake { get; set; }
	[Export] public CameraShakeProfile EruptionShake { get; set; }

	private GateBlaze _blaze;

	protected override float OpeningSeconds => KindleSeconds + HiddenSeconds;

	public override void Begin()
	{
		base.Begin();
		Model.Visible = false;
	}

	protected override void Open()
	{
		if (_blaze == null)
		{
			_blaze = BlazeScene.Instantiate<GateBlaze>();
			Stage.AddChild(_blaze);
			_blaze.Kindle(KindleSeconds);
			KindleShake?.EmitAt(GlobalPosition);
		}
		if (Reaches(KindleSeconds))
		{
			_blaze.Erupt();
			EruptionShake?.EmitAt(GlobalPosition);
		}
	}

	public override void Finish()
	{
		// Cut short, the fire still burns down on its own.
		if (IsInstanceValid(_blaze)) _blaze.Die();
		_blaze = null;
		base.Finish();
	}
}
