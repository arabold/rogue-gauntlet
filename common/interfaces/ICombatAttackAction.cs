using Godot;

public interface ICombatAttackAction : IPlayerAction
{
	bool TryPrepare(Player player, out PreparedAttack attack);
	bool StartPrepared(Player player, PreparedAttack attack, ActorActionLease lease = default);
	string CooldownKey { get; }
	/// <summary>
	/// Seconds left of a recharge the action keeps outside its slot (a class move's, which is the hero's): the slot waits it out
	/// and shows it after any cancel or reassignment, so neither refunds it. 0 for an action whose slot alone times it.
	/// </summary>
	double RechargeRemaining => 0;
	/// <summary>Whether the action may cut any attack's recovery short, as the class move does: a way out must answer at once.</summary>
	bool CutsRecovery => false;
	/// <summary>The full length of that recharge, for the HUD's sweep.</summary>
	double RechargeTotal => 0;
}