/// <summary>An actor that can receive actor-neutral timed effects.</summary>
public interface IBuffTarget
{
	HealthComponent Health { get; }
	BuffController Buffs { get; }
	HurtBoxComponent HurtBox => null;
	IStatModifierTarget Modifiers { get; }
	/// <summary>Whether nothing can put it in <paramref name="state"/>. Only monsters are ever immune (<see cref="MonsterDefinition.IsImmuneTo"/>).</summary>
	bool IsImmuneTo(ActorState state) => false;
}
