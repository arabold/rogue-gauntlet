using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The words a Rare item is named from: a first word any kind can take and a noun of the item's kind
/// (<see cref="EquipableItem.NameKind"/>), so a Rare reads as one of a kind, "Gloom Fang" for a sword or "Grave Loop" for
/// a ring, while its tooltip names the base below.
/// </summary>
[Tool]
[GlobalClass]
public partial class RareNameProfile : Resource
{
	[Export] public string[] FirstWords { get; set; } = [];
	/// <summary>Nouns by <see cref="EquipableItem.NameKind"/>; a kind without nouns rolls no name.</summary>
	[Export] public Godot.Collections.Dictionary<string, string[]> Nouns { get; set; } = new();

	/// <summary>A two-word name for <paramref name="item"/>; empty, drawing nothing, when its kind has no nouns.</summary>
	public string Roll(EquipableItem item, RandomNumberGenerator rng)
	{
		if (item == null || FirstWords.Length == 0 || !Nouns.TryGetValue(item.NameKind, out string[] nouns) || nouns.Length == 0) return "";
		string first = FirstWords[rng.RandiRange(0, FirstWords.Length - 1)];
		return $"{first} {nouns[rng.RandiRange(0, nouns.Length - 1)]}";
	}

	/// <summary>Authoring problems: a kind in <paramref name="kinds"/> without nouns, and a word both lists hold ("Bone Bone").</summary>
	public string[] Validate(IEnumerable<string> kinds)
	{
		var problems = new List<string>();
		foreach (string kind in kinds.Where(kind => !Nouns.TryGetValue(kind, out string[] nouns) || nouns.Length == 0))
			problems.Add($"Rare names have no nouns for {kind}.");
		foreach (string word in Nouns.Values.SelectMany(nouns => nouns).Intersect(FirstWords))
			problems.Add($"\"{word}\" is both a first word and a noun.");
		return [.. problems];
	}
}