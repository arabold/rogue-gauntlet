/// <summary>Why the hero's gold changed.</summary>
public enum GoldReason
{
	/// <summary>Picked up in the dungeon.</summary>
	Found,
	/// <summary>Paid by a merchant for the hero's items.</summary>
	Sold,
	/// <summary>Paid to a merchant.</summary>
	Spent,
	/// <summary>Taken by a thief.</summary>
	Stolen,
	/// <summary>Taken back from a dead thief.</summary>
	Recovered,
}
