using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The finds a run is owed: healing, attribute potions, useful scrolls and varied gear, so that bad luck with the random loot cannot starve
/// a run. <see cref="DueAt"/> replays the needs' chances from the first floor down, from the run seed alone, so a floor's
/// finds do not depend on what the hero opened, took or missed, and nothing needs saving. The finds take the place of
/// some of the floor's loose items; all other loot stays random. Stateless: the floor's place is passed in.
/// </summary>
[Tool, GlobalClass]
public partial class LootPityProfile : Resource
{
	/// <summary>In order of urgency: where a floor has no room for every find, later needs wait for the next floor.</summary>
	[Export] public LootPityNeed[] Needs { get; set; } = [];
	/// <summary>The most finds one floor holds. Keep it within the floor's fewest loose items, or some find no spot.</summary>
	[Export(PropertyHint.Range, "1,10")] public int MaxPerFloor { get; set; } = 3;

	/// <summary>The finds due on the floor at <paramref name="place"/>, in the order of <see cref="Needs"/>.</summary>
	public List<LootPityPick> DueAt(FloorPlace place)
	{
		var due = new List<LootPityPick>();
		if (place == null) return due;
		var tracks = Needs.Select(need => new Track(need, place.RunSeed)).ToList();
		for (uint depth = 1; depth <= place.Depth; depth++)
		{
			var here = depth == place.Depth ? place : place.Atlas.Place(depth, place.RunSeed, place.StartingGear);
			due.Clear();
			foreach (var track in tracks)
				if (track.TryFind(here, due.Count < MaxPerFloor) is { } pick) due.Add(pick);
		}
		return due;
	}

	public string[] Validate()
	{
		var errors = new List<string>();
		string name = string.IsNullOrEmpty(ResourcePath) ? nameof(LootPityProfile) : ResourcePath;
		if (Needs.Any(need => need == null || need.Picks.Length == 0 || need.Picks.Any(pick => pick?.Pool == null)))
			errors.Add($"{name}: every need lists picks, each with a pool.");
		if (Needs.Where(need => need != null).GroupBy(need => need.Id).Any(group => group.Key == "" || group.Count() > 1))
			errors.Add($"{name}: every need has an id of its own.");
		return errors.ToArray();
	}

	/// <summary>One need followed down a run: the floors since its last find and the bag its finds are dealt from.</summary>
	private sealed class Track(LootPityNeed need, ulong runSeed)
	{
		/// <summary>Absorbs float rounding, so steps that add up to 1 make a find certain.</summary>
		private const float Certain = 1f - 1e-4f;

		private readonly List<LootPityPick> _bag = [];
		private int _bags;
		private int _misses;
		private bool _owed;

		/// <summary>Rolls the need on the next floor. A find the floor has no room or no item for stays owed to the one after.</summary>
		public LootPityPick TryFind(FloorPlace place, bool hasRoom)
		{
			using var rng = GenerationRandom.Create(runSeed, GenerationRandom.LootPity, $"{need.Id}:{place.Depth}");
			float chance = need.ChanceAfter(_misses);
			_owed |= chance >= Certain || rng.Randf() < chance;
			if (!_owed) _misses++;
			if (!_owed || !hasRoom || Deal(place) is not { } pick) return null;
			_owed = false;
			_misses = 0;
			return pick;
		}

		/// <summary>
		/// Takes the bag's first pick the floor can offer, leaving the ones before it for a later floor, and opens another
		/// bag when none is left that it can.
		/// </summary>
		private LootPityPick Deal(FloorPlace place)
		{
			int index = _bag.FindIndex(pick => pick.IsAvailableAt(place));
			if (index < 0)
			{
				if (!need.Picks.Any(pick => pick.IsAvailableAt(place))) return null;
				var refill = need.Picks.ToList();
				using var rng = GenerationRandom.Create(runSeed, GenerationRandom.LootPity, $"{need.Id}:bag:{_bags++}");
				GenerationRandom.Shuffle(refill, rng);
				_bag.AddRange(refill);
				index = _bag.FindIndex(pick => pick.IsAvailableAt(place));
			}
			var dealt = _bag[index];
			_bag.RemoveAt(index);
			return dealt;
		}
	}
}
