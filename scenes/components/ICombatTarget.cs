/// <summary>What attacks and spells need to know of an enemy before they pick or reach it.</summary>
public interface ICombatTarget
{
	/// <summary>Horizontal radius of its body: contacts measure to this edge, so a big target is reached from farther.</summary>
	float BodyRadius { get; }
	/// <summary>
	/// It lies in wait unnoticed: aim-assist and seeking spells pass it over (<see cref="AttackController.IsTargetable"/>),
	/// so neither gives it away. Blows, straight shots and blasts still hit it.
	/// </summary>
	bool IsConcealed { get; }
	/// <summary>Automatic aim takes it only when nothing else qualifies. A hero who aims at it hits it all the same.</summary>
	bool IsLastResort => false;
}