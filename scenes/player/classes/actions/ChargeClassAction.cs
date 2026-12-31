using Godot;

/// <summary>
/// A class move that rushes ahead where the hero faces, striking everything before them once with a share of a normal hit
/// and throwing it aside: the Knight's shield charge. It takes the damage of the weapon in hand but not its speed, so
/// neither a heavy weapon nor heavy armor shortens it, and it needs no shield. Changing gear does not end it.
/// <see cref="ClassAction.Duration"/> is the first stage's; a stage that rushes farther takes longer at the same speed.
/// </summary>
[Tool]
[GlobalClass]
public partial class ChargeClassAction : ClassAction
{
	/// <summary>The rush at each stage; the last one serves every later stage.</summary>
	[Export] public AttackDefinition[] AttackByStage { get; set; } = [];
	/// <summary>Damage as a share of a normal hit with the weapon in hand.</summary>
	[Export(PropertyHint.Range, "0,3,0.05")] public float DamageScale { get; set; } = 0.5f;

	private AttackDefinition AttackAt(int stage) =>
		AttackByStage is { Length: > 0 } attacks ? attacks[Mathf.Clamp(stage, 1, attacks.Length) - 1] : null;

	public override float ReachAt(int stage) => AttackAt(stage)?.TravelDistance ?? 0;

	public override bool TryPrepare(Player player, out PreparedAttack attack)
	{
		attack = null;
		int stage = StageAt(player.Stats.XpLevel);
		float first = ReachAt(1);
		if (first <= 0) return false;
		float duration = Duration * ReachAt(stage) / first;
		if (!player.AttackController.TryPrepareAttack(AttackAt(stage), "", duration, out attack)) return false;
		attack = attack with { DamageScale = DamageScale, Credit = DamageCredit.Of(player, MeansId) };
		return true;
	}

	public override bool StartPrepared(Player player, PreparedAttack attack, ActorActionLease lease) =>
		player.AttackController.StartPreparedCharge(attack, lease);
}