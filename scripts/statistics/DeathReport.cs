using System.Collections.Generic;

/// <summary>What killed the hero: the lethal hit, and what did the work leading up to it.</summary>
public sealed class DeathReport
{
	public DamageCause Cause { get; set; }
	/// <summary>Who dealt the lethal hit (<see cref="DamageCredit.SourceId"/>); empty when nobody was credited.</summary>
	public string SourceId { get; set; } = "";
	/// <summary>With what: a monster's spell or the cursed item (<see cref="DamageCredit.MeansId"/>); empty for a plain blow.</summary>
	public string MeansId { get; set; } = "";
	/// <summary>Whether a lasting effect finished the hero, such as the source's venom or burn, rather than its hit.</summary>
	public bool ByLastingEffect { get; set; }
	public DamageElement Element { get; set; }
	public uint Depth { get; set; }
	/// <summary>Healing items still in the pack.</summary>
	public int HealingItemsLeft { get; set; }
	/// <summary>Health lost in the last seconds by source, the lethal hit included, the largest share first.</summary>
	public List<DamageShare> Recent { get; set; } = [];
}

/// <summary>One source's share of the damage before a death.</summary>
public sealed class DamageShare
{
	public DamageCause Cause { get; set; }
	public string SourceId { get; set; } = "";
	public double Damage { get; set; }
}
