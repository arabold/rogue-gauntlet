using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Where one piece of content belongs and how often: the tags a floor must carry (a realm, a motif), the floors of the
/// realm it spans, its weight and the chance a run includes it at all. A room lists one placement per realm or role it
/// appears in, so adding a room is one file and no realm lists it. Questions it does not set stay open: no tags means any
/// floor, and a last floor of 0 means the realm's last.
/// </summary>
[Tool, GlobalClass]
public partial class PlacementProfile : Resource
{
	/// <summary>Tags the floor must all carry, such as a realm and a motif.</summary>
	[Export] public WorldTag[] Requires { get; set; } = [];
	/// <summary>The first floor of the realm it can appear on, from 1.</summary>
	[Export(PropertyHint.Range, "1,10")] public int FirstFloor { get; set; } = 1;
	/// <summary>The last floor of the realm it can appear on; 0 for the realm's last.</summary>
	[Export(PropertyHint.Range, "0,10")] public int LastFloor { get; set; }
	/// <summary>Ordinary rooms: multiplies the room's own weight. Headlines: the draw weight among a floor's candidates.</summary>
	[Export(PropertyHint.Range, "0.01,10,0.01")] public float Weight { get; set; } = 1f;
	/// <summary>The chance a run includes this placement at all, drawn once per run; 1 includes it in every run.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float RunChance { get; set; } = 1f;
	/// <summary>A headline candidate: the special room of at most one floor per run, never drawn as an ordinary room.</summary>
	[Export] public bool Headline { get; set; }

	/// <summary>
	/// Whether the content can appear at <paramref name="place"/> in its run: the floor carries every required tag, lies
	/// in the window, and the run includes the placement. The run's draw comes from its own stream keyed by
	/// <paramref name="key"/>, so every floor of a run agrees and adding content reshuffles nothing else.
	/// </summary>
	public bool Admits(FloorPlace place, string key) =>
		place != null && Requires.All(tag => tag != null && place.Tags.Contains(tag))
		&& place.Floor >= FirstFloor && place.Floor <= (LastFloor > 0 ? LastFloor : place.Realm.FloorCount)
		&& InRun(place.RunSeed, key);

	/// <summary>Whether the run of <paramref name="runSeed"/> includes this placement; always with a run chance of 1.</summary>
	public bool InRun(ulong runSeed, string key)
	{
		if (RunChance >= 1f) return true;
		if (RunChance <= 0f) return false;
		using var rng = GenerationRandom.Create(runSeed, GenerationRandom.RealmContent, $"placement:{key}");
		return rng.Randf() < RunChance;
	}

	public string[] Validate(string owner)
	{
		var errors = new List<string>();
		if (Requires.Any(tag => tag == null)) errors.Add($"{owner}: remove empty required tags.");
		if (FirstFloor < 1 || (LastFloor > 0 && LastFloor < FirstFloor)) errors.Add($"{owner}: a placement's window must start at floor 1 or later and not end before it starts.");
		if (!float.IsFinite(Weight) || Weight <= 0) errors.Add($"{owner}: a placement's weight must be positive.");
		if (!float.IsFinite(RunChance) || RunChance < 0 || RunChance > 1) errors.Add($"{owner}: a placement's run chance must be between zero and one.");
		return errors.ToArray();
	}
}