/// <summary>An actor that can receive actor-neutral timed effects.</summary>
public interface IBuffTarget
{
	HealthComponent Health { get; }
	BuffController Buffs { get; }
	HurtBoxComponent HurtBox => null;
	IStatModifierTarget Modifiers { get; }
	/// <summary>Shrugs off the states that take an actor out of the fight (<see cref="StateEffect.Incapacitates"/>): bosses do.</summary>
	bool ResistsIncapacitation => false;
	/// <summary>Never cowers (<see cref="ActorState.Cowering"/>): brutes and bosses do not scare.</summary>
	bool ResistsFear => ResistsIncapacitation;
}
