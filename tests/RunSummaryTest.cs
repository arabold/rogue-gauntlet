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
		foreach (var property in typeof(FloorStatistics).GetProperties().Where(property => property.Name != nameof(FloorStatistics.EnteredRoomIds)))
			switch (property.GetValue(floor))
			{
				case int: property.SetValue(floor, 7); break;
				case float: property.SetValue(floor, 0.5f); break;
				case double: property.SetValue(floor, 7d); break;
				case Dictionary<string, DamageTally> tallies: tallies["a"] = new() { Hits = 1, Total = 2, Max = 3, Kills = 4 }; break;
				case Dictionary<string, UseTally> uses: uses["a"] = new() { Definition = "d", Uses = 1, Landed = 2, Damage = 3, Max = 4, Kills = 5 }; break;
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
	/// The favorites are what was used most, two weapons of a kind apart; a monster and its summoned form are one foe;
	/// nests are not monsters slain.
	/// </summary>
	[TestCase]
	public void ASummaryNamesFavoritesAndTheDeadliestFoe()
	{
		var first = new FloorStatistics
		{
			Seconds = 100, Distance = 1609.344, Attacks = 8, AttacksLanded = 5, GoldFound = 30, GoldSold = 20, GoldRecovered = 9, Secrets = 2, SecretsFound = 1,
			MonsterDealt = { [Rat] = new() { Kills = 3, Total = 90 }, ["res://scenes/levels/encounters/bone_nest.tscn"] = new() { Kills = 1, Total = 1200 } },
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

	/// <summary>The killer is named with how they did it, and whoever did most of the damage before, if someone else.</summary>
	[TestCase]
	public void TheCauseOfDeathReadsAsASentence()
	{
		RunSummary Of(DamageCause cause, string source, string means = "", bool lasting = false, DamageElement element = DamageElement.None, string helper = null)
		{
			var recent = new List<DamageShare> { new() { Cause = cause, SourceId = source, Damage = 20 } };
			if (helper != null) recent.Insert(0, new() { Cause = DamageCause.Monster, SourceId = helper, Damage = 60 });
			return RunSummary.Of(new RunStatistics
			{
				Death = new() { Cause = cause, SourceId = source, MeansId = means, ByLastingEffect = lasting, Element = element, Recent = recent },
			});
		}
		AssertString(Of(DamageCause.Monster, Rat).Cause).IsEqual("Slain by a Plague Rat");
		AssertString(Of(DamageCause.Monster, "imp", Fireball).Cause).IsEqual("Slain by an Imp's Fireball");
		AssertString(Of(DamageCause.Monster, "imp", lasting: true, element: DamageElement.Fire).Cause).IsEqual("Slain by an Imp's flames");
		AssertString(Of(DamageCause.Curse, "restlessdead").Cause).IsEqual("Killed by the curse of Restless Dead");
		AssertString(Of(DamageCause.Unknown, "").Cause).IsEmpty();
		var trap = Of(DamageCause.Trap, "res://scenes/props/traps/pressure_plate_spikes.tscn", helper: "orc_captain");
		AssertString(trap.Cause).IsEqual("Killed by a Spike Trap");
		AssertString(trap.Contribution).IsEqual("75% of the last damage came from an Orc Captain");
		AssertString(Of(DamageCause.Monster, Rat, helper: Rat).Contribution).IsEmpty();
	}

	/// <summary>A monster's definition is found by its ID alone, so its file must be named for it.</summary>
	[TestCase]
	public void EveryMonsterIsFoundByItsId()
	{
		int found = 0;
		foreach (string folder in Godot.ResourceLoader.ListDirectory("res://scenes/enemies").Where(entry => entry.EndsWith('/')))
			foreach (string file in Godot.ResourceLoader.ListDirectory($"res://scenes/enemies/{folder}").Where(entry => entry.EndsWith("_definition.tres")))
			{
				string id = file.Replace("_definition.tres", "");
				AssertString(StatisticsNames.Monster(id)?.Id).OverrideFailureMessage($"{file} is not named for its Id").IsEqual(id);
				found++;
			}
		AssertInt(found).IsGreater(40);
	}
}
