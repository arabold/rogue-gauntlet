namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>What a run recorded, added up over its floors and put into the words of its end screen.</summary>
[TestSuite]
[RequireGodotRuntime]
public class RunSummaryTest
{
	private const string Rat = "rat";
	private const string Dagger = "res://scenes/items/weapons/dagger.tres";
	private const string Fireball = "res://scenes/magic/spells/fireball.tres";

	/// <summary>Adding a floor to an empty record gives that floor, so no statistic is left out of a run's total.</summary>
	[TestCase]
	public void ATotalLeavesNoStatisticOut()
	{
		var floor = new FloorStatistics();
		foreach (var property in typeof(FloorStatistics).GetProperties()
			.Where(property => property.Name is not (nameof(FloorStatistics.EnteredRoomIds) or nameof(FloorStatistics.OpenedSecretIds))))
			switch (property.GetValue(floor))
			{
				case int: property.SetValue(floor, 7); break;
				case float: property.SetValue(floor, 0.5f); break;
				case double: property.SetValue(floor, 7d); break;
				case Dictionary<string, DamageTally> tallies: tallies["a"] = new() { Hits = 1, Total = 2, Max = 3, Kills = 4 }; break;
				case Dictionary<string, UseTally> uses: uses["a"] = new() { Definition = "d", Uses = 1, Landed = 2, Hits = 6, Total = 3, Max = 4, Kills = 5 }; break;
				case Dictionary<string, int> counts: counts["a"] = 7; break;
				default: AssertBool(false).OverrideFailureMessage($"Fill {property.Name} here").IsTrue(); break;
			}
		var run = new RunStatistics { Floors = { [3] = floor } };
		AssertString(Json(run.Total())).IsEqual(Json(floor));

		run.Floors[4] = new FloorStatistics
		{
			LowestHealth = 0.3f, LevelOnArrival = 8, LevelOnDeparture = 9, GoldFound = 5,
			MonsterDealt = { ["a"] = new() { Hits = 1, Total = 1, Max = 9 } },
		};
		var total = run.Total();
		AssertObject((total.LowestHealth, total.LevelOnArrival, total.LevelOnDeparture, total.GoldFound)).IsEqual((0.3f, 7, 9, 12));
		AssertObject((total.MonsterDealt["a"].Hits, total.MonsterDealt["a"].Max, floor.MonsterDealt["a"].Hits)).IsEqual((2, 9f, 1));
	}

	private static string Json(FloorStatistics floor) => System.Text.Json.JsonSerializer.Serialize(floor);

	/// <summary>
	/// The favorites are what was used most, a weapon as its share of the attacks, however many weapons each swung; two weapons of a kind apart; a monster and its summoned form are one foe;
	/// nests are not monsters slain.
	/// </summary>
	[TestCase]
	public void ASummaryNamesFavoritesAndTheDeadliestFoe()
	{
		var first = new FloorStatistics
		{
			Seconds = 100, Distance = 1609.344, Attacks = 8, AttacksLanded = 5, GoldFound = 30, GoldSold = 20, GoldRecovered = 9, Secrets = 2, SecretsFound = 1,
			MonsterDealt = { [Rat] = new() { Kills = 3, Total = 90, Max = 60 }, ["res://scenes/levels/encounters/bone_nest.tscn"] = new() { Kills = 1, Total = 1200 } },
			MonsterTaken = { [Rat] = new() { Total = 50 }, ["skeleton_minion"] = new() { Total = 30 }, ["skeleton_summoned"] = new() { Total = 30 } },
			Weapons = { ["one"] = new() { Definition = Dagger, Uses = 3 }, ["two"] = new() { Definition = Dagger, Uses = 2, Max = 40 } },
			Spells = { [Fireball] = new() { Uses = 1, Max = 60 } },
		};
		var run = new RunStatistics { Floors = { [1] = first, [2] = new() { Seconds = 247, Weapons = { ["one"] = new() { Definition = Dagger, Uses = 3 } } } } };
		var summary = RunSummary.Of(run);
		var lines = summary.Combat.Concat(summary.Journey).ToDictionary(line => line.Caption, line => line.Value);
		AssertString(lines["Monsters slain"]).IsEqual("3");
		AssertString(lines["Deadliest foe"]).IsEqual("Skeleton Minion");
		AssertString(lines["Damage dealt"]).IsEqual("1,290");
		AssertString(lines["Hardest hit"]).IsEqual("60");
		AssertString(lines["Attacks landed"]).IsEqual("62%");
		AssertString(lines["Favorite weapon"]).IsEqual("Dagger · 75%");
		AssertString(lines["Favorite spell"]).IsEqual("Fireball · 1 cast");
		AssertString(lines["Longest floor"]).IsEqual("Depth 2 · 4:07");
		AssertString(lines["Distance"]).IsEqual("1.0 miles");
		AssertString(lines["Gold earned"]).IsEqual("50");
		AssertString(lines["Secrets found"]).IsEqual("1 of 2");
		AssertBool(lines.ContainsKey("Chests opened") || lines.ContainsKey("Attacks dodged")).IsFalse();
		AssertString(summary.Cause).IsEmpty();
	}

	/// <summary>The killer is named with how they did it.</summary>
	[TestCase]
	public void TheCauseOfDeathReadsAsASentence()
	{
		RunSummary Of(DamageCause cause, string source, string means = "", bool lasting = false, DamageElement element = DamageElement.None) =>
			RunSummary.Of(new RunStatistics
			{
				Death = new() { Cause = cause, SourceId = source, MeansId = means, ByLastingEffect = lasting, Element = element },
			});
		AssertString(Of(DamageCause.Monster, Rat).Cause).IsEqual("Slain by a Plague Rat");
		AssertString(Of(DamageCause.Monster, "imp", Fireball).Cause).IsEqual("Slain by an Imp's Fireball");
		AssertString(Of(DamageCause.Monster, "imp", lasting: true, element: DamageElement.Fire).Cause).IsEqual("Slain by an Imp's flames");
		AssertString(Of(DamageCause.Curse, "restlessdead").Cause).IsEqual("Killed by the curse of Restless Dead");
		AssertString(Of(DamageCause.Unknown, "").Cause).IsEmpty();
		AssertString(Of(DamageCause.Trap, "res://scenes/props/traps/pressure_plate_spikes.tscn").Cause).IsEqual("Killed by a Spike Trap");
	}

	/// <summary>Names the run noted are used as they are, without looking for a definition, and forms sharing one are one foe.</summary>
	[TestCase]
	public void NotedMonsterNamesNeedNoDefinition()
	{
		var summary = RunSummary.Of(new RunStatistics
		{
			MonsterNames = { ["gone"] = "Old Ogre", ["gone_raised"] = "Old Ogre", ["other"] = "Newt" },
			Floors = { [1] = new() { MonsterTaken = { ["other"] = new() { Total = 50 }, ["gone"] = new() { Total = 30 }, ["gone_raised"] = new() { Total = 30 } } } },
			Death = new() { Cause = DamageCause.Monster, SourceId = "gone_raised" },
		});
		AssertString(summary.Combat.Single(line => line.Caption == "Deadliest foe").Value).IsEqual("Old Ogre");
		AssertString(summary.Cause).IsEqual("Slain by an Old Ogre");
	}

	/// <summary>A monster's definition is found by its ID alone, so its file must be named for it.</summary>
	[TestCase]
	public void EveryMonsterIsFoundByItsId()
	{
		var found = ResourceCacheGuard.LoadProtected(() => ResourceFiles.Under("res://scenes/enemies", "_definition.tres")
			.Select(path => (Path: path, Name: path[(path.LastIndexOf('/') + 1)..].Replace("_definition.tres", "")))
			.Select(file => (file.Path, file.Name, StatisticsNames.Monster(file.Name)?.Id)).ToList());
		foreach (var (path, name, id) in found) AssertString(id).OverrideFailureMessage($"{path} is not named for its Id").IsEqual(name);
		AssertInt(found.Count).IsGreater(40);
	}
}
