using Godot;

/// <summary>
/// A class move that rushes ahead where the hero faces, striking everything before them once with a share of a normal hit
/// and throwing it aside: the Knight's shield charge. It takes the damage of the weapon in hand but not its speed, so
/// neither a heavy weapon nor heavy armor shortens it, and it needs no shield. Changing gear does not end it.
/// </summary>
[Tool]
[GlobalClass]
public partial class ChargeClassAction : ClassAction
{
	[Export] public AttackDefinition Attack { get; set; }
	/// <summary>Damage as a share of a normal hit with the weapon in hand.</summary>
	[Export(PropertyHint.Range, "0,3,0.05")] public float DamageScale { get; set; } = 0.5f;

	public override float ReachAt(int stage) => Attack?.TravelDistance ?? 0;

	public override bool TryPrepare(Player player, out PreparedAttack attack)
	{
		if (!player.AttackController.TryPrepareAttack(Attack, "", Duration, out attack)) return false;
		attack = attack with { DamageScale = DamageScale, Credit = DamageCredit.Of(player, MeansId) };
		return true;
	}

	public override bool StartPrepared(Player player, PreparedAttack attack, ActorActionLease lease) =>
		player.AttackController.StartPreparedCharge(attack, lease);
}