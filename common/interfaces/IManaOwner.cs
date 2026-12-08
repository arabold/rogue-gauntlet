/// <summary>An actor with a mana pool its own attacks can refill, such as the hero's missiles (<see cref="AttackDefinition.ManaOnHit"/>).</summary>
public interface IManaOwner
{
	ManaComponent Mana { get; }
}
