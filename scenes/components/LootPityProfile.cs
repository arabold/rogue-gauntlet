using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The finds a run is owed, so that bad luck with the random loot cannot starve it. <see cref="Schedule"/> replays the
/// needs' chances from the first floor down, from the run seed and the starting gear, so a floor's finds do not depend on
/// what the hero opened, took or missed, and nothing needs saving.
/// </summary>
[Tool, GlobalClass]
public partial class LootPityProfile : Resource
{
	/// <summary>In order of urgency: where a floor has no room for every find, later needs wait for the next floor and go first there.</summary>
	[Export] public LootPityNeed[] Needs { get; set; } = [];
	/// <summary>The most finds one floor holds. Keep it within the floor's fewest loose items, whose places they take.</summary>
	[Export(PropertyHint.Range, "1,10")] public int MaxPerFloor { get; set; } = 3;

	/// <summary>The finds due on the floor at <paramref name="place"/>, most urgent first.</summary>
	public IReadOnlyList<LootPityPick> DueAt(FloorPlace place) => Schedule(place).LastOrDefault() ?? [];

	/// <summary>The finds due on each floor from the first down to <paramref name="last"/>.</summary>
	public IEnumerable<IReadOnlyList<LootPityPick>> Schedule(FloorPlace last)
	{
		if (last == null) yield break;
		var tracks = Needs.Select(need => new Track(need, last.RunSeed)).ToList();
		for (uint depth = 1; depth <= last.Depth; depth++)
		{
			var place = depth == last.Depth ? last : last.Atlas.Place(depth, last.RunSeed, last.StartingGear);
			var due = new List<LootPityPick>();
			foreach (var track in tracks.OrderByDescending(track => track.FloorsWaited))
				if (track.TryFind(place, due.Count < MaxPerFloor) is { } pick) due.Add(pick);
			yield return due;
		}
	}

	public string[] Validate()
	{
		var errors = new List<string>();
		string name = string.IsNullOrEmpty(ResourcePath) ? nameof(LootPityProfile) : ResourcePath;
		if (Needs.Any(need => need == null || need.Picks.Length == 0 || need.Picks.Any(pick => !IsDrawable(pick))))
			errors.Add($"{name}: every need lists picks, each matching something in its pool.");
		if (Needs.Where(need => need != null).GroupBy(need => need.Id).Any(group => group.Key == "" || group.Count() > 1))
			errors.Add($"{name}: every need has an id of its own.");
		return errors.ToArray();

		static bool IsDrawable(LootPityPick pick) =>
			pick?.Pool?.Items.Any(entry => LootTableItem.CanRoll(entry) && pick.Matches(entry.Item)) == true;
	}

	/// <summary>One need followed down a run: the floors since its last find and the bag its finds are dealt from.</summary>
	private sealed class Track(LootPityNeed need, ulong runSeed)
	{
		/// <summary>Absorbs float rounding, so steps that add up to 1 make a find certain.</summary>
		private const float Certain = 1f - 1e-4f;

		private readonly List<LootPityPick> _bag = [];
		private int _bags;
		private float _chance = need.StartChance;

		/// <summary>How many floors the owed find has been put off, so that others cannot put it off for good.</summary>
		public int FloorsWaited { get; private set; }

		/// <summary>Rolls the need on the next floor. A find the floor has no room or no item for stays owed to the one after.</summary>
		public LootPityPick TryFind(FloorPlace place, bool hasRoom)
		{
			using var rng = GenerationRandom.Create(runSeed, GenerationRandom.LootPity, $"{need.Id}:{place.Depth}");
			bool owed = _chance >= Certain || rng.Randf() < _chance;
			_chance = owed ? 1f : _chance + need.ChancePerMiss;
			if (!owed) return null;
			if (!hasRoom || Deal(place) is not { } pick)
			{
				FloorsWaited++;
				return null;
			}
			FloorsWaited = 0;
			_chance = need.StartChance;
			return pick;
		}

		/// <summary>
		/// Takes the bag's first pick the floor can offer, leaving the ones before it for a later floor, and opens another
		/// bag when none is left that it can.
		/// </summary>
		private LootPityPick Deal(FloorPlace place)
		{
			bool IsOffered(LootPityPick pick) => pick.IsAvailableAt(place);
			if (!_bag.Exists(IsOffered))
			{
				if (!need.Picks.Any(IsOffered)) return null;
				LootPityPick[] refill = [.. need.Picks];
				using var rng = GenerationRandom.Create(runSeed, GenerationRandom.LootPity, $"{need.Id}:bag:{_bags++}");
				GenerationRandom.Shuffle(refill, rng);
				_bag.AddRange(refill);
			}
			var dealt = _bag.Find(IsOffered);
			_bag.Remove(dealt);
			return dealt;
		}
	}
}
