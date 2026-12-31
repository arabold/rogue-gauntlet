using Godot;

/// <summary>
/// A class move that casts a spell from no weapon, so swapping weapons never ends it: the Barbarian's rage, the Mage's
/// protective burst and the Rogue's smoke bomb. It casts at the level of the move's stage.
/// </summary>
[Tool]
[GlobalClass]
public partial class SpellClassAction : ClassAction
{
	[Export] public SpellDefinition Spell { get; set; }
	public override string MeansId => Spell?.ResourcePath ?? "";
	public override float ReachAt(int stage) => Spell?.Effect?.ReachAt(stage) ?? 0;

	public override bool TryPrepare(Player player, out PreparedAttack attack)
	{
		attack = null;
		if (Spell == null || !player.AttackController.TryPrepareAttack(Spell.Cast, "", Duration, out var cast)) return false;
		var power = new SpellPower(StageAt(player.Stats.XpLevel), player.Stats.ResolveAttack(player.Inventory?.EquippedWeapon));
		var context = new SpellCastContext(player, null, SpellTargetIntent.Self, power);
		if (!player.SpellCaster.TryPrepare(Spell, null, in context, out var release)) return false;
		attack = cast with { Spell = release };
		return true;
	}

	public override bool StartPrepared(Player player, PreparedAttack attack, ActorActionLease lease) =>
		player.AttackController.StartPreparedSpellCast(attack, null, lease);
}