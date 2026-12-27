using System.Linq;
using Godot;

/// <summary>
/// Where in a landmark its gatekeeper's entrance begins, such as the foot of a throne or the mouth of a gate. Everything
/// that moves with the entrance belongs under it, so the cutscene can keep it running while the game is paused.
/// </summary>
[GlobalClass]
public partial class EntranceStage : Node3D
{
	/// <summary>The <see cref="MonsterDefinition.Id"/> of the only monster whose entrance this landmark is built for.</summary>
	[Export] public string Gatekeeper { get; set; } = "";
	/// <summary>Metres in front of the stage until steps down from it reach the floor.</summary>
	[Export(PropertyHint.Range, "0,10,0.1,suffix:m")] public float StepsDepth { get; set; }
	/// <summary>Chains that hold the gatekeeper here, one for each of its wrists.</summary>
	[Export] public HangingChain[] Chains { get; set; } = [];

	/// <summary>The rock the gatekeeper breaks out of here, if any.</summary>
	[Export] public BreakableWall Wall { get; set; }

	/// <summary>How far from its landmark a gatekeeper may stand.</summary>
	private const float Reach = 10f;
	private static readonly StringName Group = "entrance_stage";

	/// <summary>The one built for <paramref name="actor"/>, if it stands at that landmark, or null.</summary>
	public static EntranceStage Near(EnemyBase actor) => actor.GetTree().GetNodesInGroup(Group).OfType<EntranceStage>()
		.Where(stage => stage.Gatekeeper == actor.Definition?.Id && stage.GlobalPosition.HorizontalDistanceTo(actor.GlobalPosition) < Reach)
		.MinBy(stage => stage.GlobalPosition.HorizontalDistanceTo(actor.GlobalPosition));

	public override void _EnterTree() => AddToGroup(Group);
}
