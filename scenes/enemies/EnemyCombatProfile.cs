using Godot;

/// <summary>
/// How a monster fights: positioning, engagement tactics, defense, an optional flank and low-health retreat, and the
/// actions it chooses from. The first offensive attack or spell is the primary action: movement strategies close to its range and
/// wait for its attack slot, while every other eligible action (a rush, a support spell) can still fire.
/// </summary>
[Tool]
[GlobalClass]
public partial class EnemyCombatProfile : Resource
{
	[ExportGroup("Tactics")]
	[Export] public EnemyTacticalStrategy TacticalStrategy { get; set; }
	[Export] public EnemyMovementStrategy MovementStrategy { get; set; }
	/// <summary>Optional: close in from a bearing behind the target rather than straight on, whatever the movement strategy.</summary>
	[Export] public FlankStrategy Flank { get; set; }
	[Export] public EnemyDefenseStrategy DefenseStrategy { get; set; }
	[Export] public EnemyRetreatCondition RetreatCondition { get; set; }
	[ExportGroup("Actions")]
	/// <summary>Actions in authored order; monster-only actions can live here as sub-resources.</summary>
	[Export] public Godot.Collections.Array<MonsterAction> Actions { get; set; } = [];
	/// <summary>Weight factor for repeating the action that started last, so a monster varies its moves.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float RepeatWeightMultiplier { get; set; } = 0.5f;
	[ExportGroup("Phases")]
	/// <summary>
	/// Turning speed per health phase (index 0 is full health), scaling the actor's movement turn rate: a boss that grows
	/// harder to flank as it weakens. Phases past the list, and actors without phases, keep the last entry or 1.
	/// </summary>
	[Export] public float[] TurnRateByPhase { get; set; } = [];

	/// <summary>The turn-rate factor for <paramref name="phase"/>.</summary>
	public float TurnRateScale(int phase) => PhaseScale(TurnRateByPhase, phase);

	/// <summary>
	/// Action cooldowns per health phase (index 0 is full health), scaling each action's <see cref="MonsterAction.Cooldown"/>
	/// as it starts: a gatekeeper that attacks faster as it weakens, without a second copy of its actions. Phases past
	/// the list, and actors without phases, keep the last entry or 1.
	/// </summary>
	[Export] public float[] CooldownByPhase { get; set; } = [];

	/// <summary>The cooldown factor for <paramref name="phase"/>.</summary>
	public float CooldownScale(int phase) => PhaseScale(CooldownByPhase, phase);

	/// <summary>The entry for <paramref name="phase"/>: phases past the list keep its last entry, and an empty list is 1.</summary>
	private static float PhaseScale(float[] byPhase, int phase) => byPhase.Length == 0 ? 1 : byPhase[System.Math.Clamp(phase, 0, byPhase.Length - 1)];

	/// <summary>The first offensive attack or spell, which sets the engagement range and attack slot for movement.</summary>
	public MonsterAction PrimaryOffense
	{
		get
		{
			foreach (var action in Actions)
				if (IsPrimaryCandidate(action)) return action;
			return null;
		}
	}

	/// <summary>Whether a monster standing <paramref name="distance"/> from its target is beyond its primary action's reach.</summary>
	public bool IsOutsidePrimaryReach(float distance) => PrimaryOffense is not { } primary || distance > primary.EffectiveMaximumRange;

	/// <summary>Only an offensive attack or spell can anchor engagement; a dash has no reach or slot of its own.</summary>
	public static bool IsPrimaryCandidate(MonsterAction action) => action is MonsterTimedAction { IsOffensive: true };

	public void Validate(MonsterValidationContext context)
	{
		context.Check(MonsterValidationContext.IsProbability(RepeatWeightMultiplier),
			"RepeatWeightMultiplier must lie between 0 and 1.");
		CheckPhaseScales(context, TurnRateByPhase, nameof(TurnRateByPhase));
		CheckPhaseScales(context, CooldownByPhase, nameof(CooldownByPhase));
		if (context.Check(TacticalStrategy != null, "TacticalStrategy: assign an engagement priority strategy."))
			TacticalStrategy.Validate(context);
		if (context.Check(MovementStrategy != null, "MovementStrategy: assign a positioning strategy."))
			MovementStrategy.Validate(context, this);
		Flank?.Validate(context, this);
		DefenseStrategy?.Validate(context);
		RetreatCondition?.Validate(context);
		var seen = new System.Collections.Generic.HashSet<MonsterAction>();
		for (int index = 0; index < Actions.Count; index++)
		{
			var action = Actions[index];
			if (!context.Check(action != null, $"Actions[{index}] is empty.")) continue;
			context.Check(seen.Add(action), $"Actions: '{action.Label}' is listed more than once.");
			using (context.Scope($"Actions[{index}] '{action.Label}'")) action.Validate(context);
		}
	}

	private static void CheckPhaseScales(MonsterValidationContext context, float[] byPhase, string name) =>
		context.Check(System.Array.TrueForAll(byPhase, MonsterValidationContext.IsPositive) && byPhase.Length <= context.PhaseCount + 1,
			$"{name} needs positive factors and at most one per health phase.");
}
