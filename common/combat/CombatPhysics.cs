/// <summary>Cross-actor physics ordering; lower values run first.</summary>
public static class CombatPhysics
{
	public const int Input = -60;
	/// <summary>Pointer steering runs immediately after hardware input reads and before status modifiers.</summary>
	public const int PointerInput = -58;
	/// <summary>Status effects that distort raw input (e.g. confusion) before intent reads it.</summary>
	public const int InputModifier = -55;
	public const int Intent = -50;
	public const int Defense = -40;
	public const int Steering = -30;
	public const int Movement = -20;
	/// <summary>Animation and movement presentation sample the body after collision-resolved movement.</summary>
	public const int MovementPresentation = -10;
	/// <summary>Periodic damage resolves due ticks before condition expiry at the damage priority.</summary>
	public const int StatusDamage = -1;
	public const int Damage = 0;
	public const int Commit = 10;
	public const int Trace = 20;
}
