using System;
using System.Collections.Generic;

/// <summary>Everything recorded on one depth of a run, under stable IDs that screens turn into names.</summary>
public sealed class FloorStatistics
{
	/// <summary>The key of the bare hands in <see cref="Weapons"/>.</summary>
	public const string Unarmed = "unarmed";
	/// <summary>The key in <see cref="OtherTaken"/> of damage no source was credited with.</summary>
	public const string UnknownSource = "unknown";

	/// <summary>Damage the hero dealt, by <see cref="MonsterDefinition.Id"/>; a nest goes by its scene path.</summary>
	public Dictionary<string, DamageTally> MonsterDealt { get; set; } = [];
	/// <summary>Damage monsters dealt the hero, by <see cref="MonsterDefinition.Id"/>.</summary>
	public Dictionary<string, DamageTally> MonsterTaken { get; set; } = [];
	/// <summary>Damage the hero took from anything else, by <see cref="DamageCredit.SourceId"/>: traps, curses, potions, themselves.</summary>
	public Dictionary<string, DamageTally> OtherTaken { get; set; } = [];

	/// <summary>Weapon attacks by <see cref="Item.InstanceId"/>, so two of a kind stay apart, or <see cref="Unarmed"/>.</summary>
	public Dictionary<string, UseTally> Weapons { get; set; } = [];
	/// <summary>Spells cast from crystals, by definition path. A scroll's spell counts as the item used.</summary>
	public Dictionary<string, UseTally> Spells { get; set; } = [];
	/// <summary>The class's own move (<see cref="ClassAction.MeansId"/>).</summary>
	public Dictionary<string, UseTally> ClassMoves { get; set; } = [];

	/// <summary>
	/// Weapon attacks that reached their contact moment, those at nothing included. Not the sum of <see cref="Weapons"/>:
	/// a swing with a weapon in each hand uses both, but is one attack.
	/// </summary>
	public int Attacks { get; set; }
	/// <summary>Of those <see cref="Attacks"/>, the ones that hit at least one monster or nest.</summary>
	public int AttacksLanded { get; set; }

	public int Dodges { get; set; }
	/// <summary>Dodges that started while a monster nearby was attacking or a monster's shot was in flight.</summary>
	public int DodgesThreatened { get; set; }
	/// <summary>Threatened dodges after which none of those attacks hurt the hero.</summary>
	public int DodgesSuccessful { get; set; }
	/// <summary>Dodges that evaded a contact inside the perfect window.</summary>
	public int DodgesPerfect { get; set; }

	/// <summary>The hero's hits that struck critically.</summary>
	public int CriticalHits { get; set; }
	/// <summary>Hits on the hero that a guard stopped, a broken one included; ticks are left out.</summary>
	public int HitsBlocked { get; set; }
	public int HitsParried { get; set; }
	/// <summary>Hits on the hero that a ward soaked up whole.</summary>
	public int HitsAbsorbed { get; set; }

	/// <summary>The hero's lowest health as a share of the maximum; 0 where they died.</summary>
	public float LowestHealth { get; set; } = 1;
	/// <summary>Times the hero fell below <see cref="RunStatisticsObserver.CloseCallHealth"/> and lived.</summary>
	public int CloseCalls { get; set; }
	/// <summary>Seconds the hero could not act: frozen, webbed, stunned or staggered.</summary>
	public double SecondsHeld { get; set; }

	/// <summary>Health given back by food, potions, fountains, spells and blows, not by growing stronger.</summary>
	public double HealthRestored { get; set; }
	public int HealingItemsUsed { get; set; }

	/// <summary>Items eaten, drunk or read, by definition path.</summary>
	public Dictionary<string, int> ItemsUsed { get; set; } = [];
	/// <summary>Items taken from the floor or a shop, without gold and what the hero dropped before.</summary>
	public int ItemsAcquired { get; set; }
	/// <summary>Hidden item types whose identity came out here.</summary>
	public int ItemsIdentified { get; set; }
	public int Chests { get; set; }
	public int ChestsOpened { get; set; }

	public int Rooms { get; set; }
	public int RoomsEntered { get; set; }
	/// <summary>Which rooms <see cref="RoomsEntered"/> counts, so coming back adds none; a floor keeps its room ids.</summary>
	public HashSet<int> EnteredRoomIds { get; set; } = [];

	/// <summary>The hero's level on first arriving; 0 before they have.</summary>
	public int LevelOnArrival { get; set; }
	/// <summary>The hero's level when last there.</summary>
	public int LevelOnDeparture { get; set; }

	public int GoldFound { get; set; }
	public int GoldSold { get; set; }
	public int GoldSpent { get; set; }
	public int GoldStolen { get; set; }
	/// <summary>Stolen gold taken back from its thief, which is not earned twice.</summary>
	public int GoldRecovered { get; set; }

	/// <summary>Secret doors on the floor; those not found were missed.</summary>
	public int Secrets { get; set; }
	public int SecretsFound { get; set; }
	public int SecretsOpened { get; set; }
	/// <summary>Which doors <see cref="SecretsOpened"/> counts, by <see cref="Door.ConnectionId"/>, so opening one again adds none.</summary>
	public HashSet<string> OpenedSecretIds { get; set; } = [];

	/// <summary>Seconds of unpaused play, without loading.</summary>
	public double Seconds { get; set; }
	/// <summary>Of those, the seconds shortly after a hit between the hero and a monster.</summary>
	public double SecondsInCombat { get; set; }
	/// <summary>Meters the hero covered on their own feet: no pushes, no teleports.</summary>
	public double Distance { get; set; }

	/// <summary>
	/// Adds a later floor's record to this one: counts add up, extremes stay extremes. Room and door IDs mean
	/// nothing across floors, so a sum has none.
	/// </summary>
	public void Add(FloorStatistics floor)
	{
		Merge(MonsterDealt, floor.MonsterDealt);
		Merge(MonsterTaken, floor.MonsterTaken);
		Merge(OtherTaken, floor.OtherTaken);
		Merge(Weapons, floor.Weapons);
		Merge(Spells, floor.Spells);
		Merge(ClassMoves, floor.ClassMoves);
		foreach (var (item, count) in floor.ItemsUsed) ItemsUsed[item] = ItemsUsed.GetValueOrDefault(item) + count;
		Attacks += floor.Attacks;
		AttacksLanded += floor.AttacksLanded;
		Dodges += floor.Dodges;
		DodgesThreatened += floor.DodgesThreatened;
		DodgesSuccessful += floor.DodgesSuccessful;
		DodgesPerfect += floor.DodgesPerfect;
		CriticalHits += floor.CriticalHits;
		HitsBlocked += floor.HitsBlocked;
		HitsParried += floor.HitsParried;
		HitsAbsorbed += floor.HitsAbsorbed;
		LowestHealth = Math.Min(LowestHealth, floor.LowestHealth);
		CloseCalls += floor.CloseCalls;
		SecondsHeld += floor.SecondsHeld;
		HealthRestored += floor.HealthRestored;
		HealingItemsUsed += floor.HealingItemsUsed;
		ItemsAcquired += floor.ItemsAcquired;
		ItemsIdentified += floor.ItemsIdentified;
		Chests += floor.Chests;
		ChestsOpened += floor.ChestsOpened;
		Rooms += floor.Rooms;
		RoomsEntered += floor.RoomsEntered;
		if (LevelOnArrival == 0) LevelOnArrival = floor.LevelOnArrival;
		LevelOnDeparture = Math.Max(LevelOnDeparture, floor.LevelOnDeparture);
		GoldFound += floor.GoldFound;
		GoldSold += floor.GoldSold;
		GoldSpent += floor.GoldSpent;
		GoldStolen += floor.GoldStolen;
		GoldRecovered += floor.GoldRecovered;
		Secrets += floor.Secrets;
		SecretsFound += floor.SecretsFound;
		SecretsOpened += floor.SecretsOpened;
		Seconds += floor.Seconds;
		SecondsInCombat += floor.SecondsInCombat;
		Distance += floor.Distance;
	}

	/// <summary>The tally under <paramref name="id"/>, started when there is none yet.</summary>
	public static T Entry<T>(Dictionary<string, T> tallies, string id) where T : new()
	{
		if (!tallies.TryGetValue(id, out var tally)) tallies[id] = tally = new T();
		return tally;
	}

	private static void Merge<T>(Dictionary<string, T> sums, Dictionary<string, T> tallies) where T : DamageTally, new()
	{
		foreach (var (id, tally) in tallies) Entry(sums, id).Add(tally);
	}
}

/// <summary>Health lost to one source, or by one kind of monster: what really went, without overkill.</summary>
public class DamageTally
{
	/// <summary>Hits that took health. Ticks of a burn, venom or field only add to <see cref="Total"/>, or they would drag the average down.</summary>
	public int Hits { get; set; }
	public double Total { get; set; }
	/// <summary>The largest single hit.</summary>
	public float Max { get; set; }
	public int Kills { get; set; }

	public void Add(float healthLost, bool isTick, bool lethal)
	{
		Total += healthLost;
		if (lethal) Kills++;
		if (isTick) return;
		Hits++;
		if (healthLost > Max) Max = healthLost;
	}

	public virtual void Add(DamageTally other)
	{
		Hits += other.Hits;
		Total += other.Total;
		Max = Math.Max(Max, other.Max);
		Kills += other.Kills;
	}
}

/// <summary>How often the hero used one weapon, spell or class move, and the damage it did.</summary>
public sealed class UseTally : DamageTally
{
	/// <summary>The definition of a weapon, which is counted per instance; empty for spells and class moves, whose key names them.</summary>
	public string Definition { get; set; } = "";
	/// <summary>Attacks that reached their contact moment, or casts that released.</summary>
	public int Uses { get; set; }
	/// <summary>Uses that hit at least one monster or nest.</summary>
	public int Landed { get; set; }

	public override void Add(DamageTally other)
	{
		base.Add(other);
		if (other is not UseTally use) return;
		if (Definition.Length == 0) Definition = use.Definition;
		Uses += use.Uses;
		Landed += use.Landed;
	}
}
