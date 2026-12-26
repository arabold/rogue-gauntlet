using Godot;

/// <summary>
/// Gives the hero their class's move on L (<see cref="ClassAction"/>) and keeps its recharge. The recharge belongs to the
/// hero, not to the action slot: it is spent as the move starts, so neither cutting the move short nor changing gear
/// refunds it. Without an <see cref="Action"/>, L does nothing.
/// </summary>
[GlobalClass]
public partial class ClassActionComponent : Node, ICombatAttackAction
{
	/// <summary>The class's move; <see cref="Player"/> injects the run's class's.</summary>
	[Export] public ClassAction Action { get; set; }

	public float Delay => 0;
	public float PerformDuration => Action?.Duration ?? 0;
	public float CooldownDuration => Action?.Recharge ?? 0;
	public string CooldownKey => "class.action";
	public bool CutsRecovery => true;
	/// <summary>Seconds until the move is ready again, in game time.</summary>
	public double RechargeRemaining => _recharge.Remaining;
	public double RechargeTotal { get; private set; }
	private Cooldown _recharge;

	public override void _Ready() => SetProcess(RechargeRemaining > 0);

	public override void _Process(double delta)
	{
		if (_recharge.Tick(delta)) SetProcess(false);
	}

	public bool TryPrepare(Player player, out PreparedAttack attack)
	{
		attack = null;
		return RechargeRemaining <= 0 && Action?.TryPrepare(player, out attack) == true;
	}

	public bool StartPrepared(Player player, PreparedAttack attack, ActorActionLease lease = default)
	{
		if (Action?.StartPrepared(player, attack, lease) != true) return false;
		SpendRecharge((float)attack.Duration + Action.Recharge);
		return true;
	}

	/// <summary>Restores a saved run's recharge.</summary>
	public void RestoreRecharge(float remaining) => SpendRecharge(remaining);

	private void SpendRecharge(float seconds)
	{
		RechargeTotal = seconds;
		_recharge.Start(seconds);
		SetProcess(seconds > 0);
	}

	/// <summary>The move runs through <see cref="StartPrepared"/>; the action slot never performs it directly.</summary>
	public void PerformAction(Player player) { }
}