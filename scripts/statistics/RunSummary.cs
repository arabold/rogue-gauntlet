using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

/// <summary>One line of a run's summary: "Attacks landed", "63%".</summary>
public readonly record struct StatisticLine(string Caption, string Value);

/// <summary>
/// An ended run in the words of its end screen: how it ended, how the hero fought and how far they came. Averages and
/// shares are worked out here from <see cref="RunStatistics"/>' totals. A line with nothing to tell, such as the favorite
/// spell of a hero who cast none, is left out.
/// </summary>
public sealed class RunSummary
{
	private const double MetersPerMile = 1609.344;

	/// <summary>Who killed the hero and how: "Slain by a Skeleton Archer". Empty for a hero who lived or an unknown cause.</summary>
	public string Cause { get; private init; } = "";
	/// <summary>What wore the hero down before, when most of it was someone else's work; empty otherwise.</summary>
	public string Contribution { get; private init; } = "";
	public IReadOnlyList<StatisticLine> Combat { get; private init; } = [];
	public IReadOnlyList<StatisticLine> Journey { get; private init; } = [];

	/// <summary>Sums <paramref name="run"/> up, loading the definitions it names.</summary>
	public static RunSummary Of(RunStatistics run) => ResourceCacheGuard.LoadProtected(() =>
	{
		FloorStatistics total = run.Total();
		return new RunSummary
		{
			Cause = CauseOf(run.Death), Contribution = ContributionTo(run.Death),
			Combat = [.. CombatLines(total)], Journey = [.. JourneyLines(run, total)],
		};
	});

	private static IEnumerable<StatisticLine> CombatLines(FloorStatistics total)
	{
		yield return new("Monsters slain", Count(total.MonsterDealt.Where(pair => !IsNest(pair.Key)).Sum(pair => pair.Value.Kills)));
		var foe = total.MonsterTaken.GroupBy(pair => StatisticsNames.MainForm(pair.Key))
			.Select(group => (Id: group.Key, Damage: group.Sum(pair => pair.Value.Total))).OrderByDescending(entry => entry.Damage).FirstOrDefault();
		if (foe.Damage > 0) yield return new("Deadliest foe", StatisticsNames.OfMonster(foe.Id));
		yield return new("Damage dealt", Count(total.MonsterDealt.Values.Sum(tally => tally.Total)));
		yield return new("Damage taken", Count(total.MonsterTaken.Values.Concat(total.OtherTaken.Values).Sum(tally => tally.Total)));
		float hardest = total.Weapons.Concat(total.Spells).Concat(total.ClassMoves).Select(pair => pair.Value.Max).DefaultIfEmpty().Max();
		if (hardest > 0) yield return new("Hardest hit", Count(hardest));
		if (total.Attacks > 0) yield return new("Attacks landed", Share(total.AttacksLanded, total.Attacks));
		if (total.DodgesThreatened > 0) yield return new("Attacks dodged", Share(total.DodgesSuccessful, total.DodgesThreatened));
	}

	private static IEnumerable<StatisticLine> JourneyLines(RunStatistics run, FloorStatistics total)
	{
		var weapon = total.Weapons.OrderByDescending(pair => pair.Value.Uses).FirstOrDefault();
		if (weapon.Value?.Uses > 0)
			yield return new("Favorite weapon", $"{WeaponName(weapon.Key, weapon.Value)} · {Share(weapon.Value.Uses, total.Weapons.Values.Sum(tally => tally.Uses))}");
		var spell = total.Spells.OrderByDescending(pair => pair.Value.Uses).FirstOrDefault();
		if (spell.Value?.Uses > 0) yield return new("Favorite spell", $"{StatisticsNames.OfDefinition(spell.Key)} · {Casts(spell.Value.Uses)}");
		if (run.Floors.Count > 1)
		{
			var (depth, longest) = run.Floors.MaxBy(pair => pair.Value.Seconds);
			yield return new("Longest floor", $"Depth {depth} · {Clock(longest.Seconds)}");
		}
		yield return new("Distance", Miles(total.Distance));
		yield return new("Gold earned", Count(total.GoldFound + total.GoldSold));
		if (total.Secrets > 0) yield return new("Secrets found", $"{total.SecretsFound} of {total.Secrets}");
		if (total.Chests > 0) yield return new("Chests opened", $"{total.ChestsOpened} of {total.Chests}");
	}

	private static string CauseOf(DeathReport death)
	{
		if (death == null || death.Cause == DamageCause.Unknown || death.SourceId.Length == 0) return "";
		string source = Phrase(death.Cause, death.SourceId);
		string means = death.MeansId.Length > 0 ? StatisticsNames.OfDefinition(death.MeansId)
			: !death.ByLastingEffect ? "" : death.Element switch
			{
				DamageElement.None => "poison",
				DamageElement.Fire => "flames",
				_ => "magic",
			};
		return death.Cause != DamageCause.Monster ? $"Killed by {source}" : means.Length > 0 ? $"Slain by {source}'s {means}" : $"Slain by {source}";
	}

	private static string ContributionTo(DeathReport death)
	{
		if (death?.Recent is not [{ } worst, _, ..] || (worst.Cause, worst.SourceId) == (death.Cause, death.SourceId)
			|| worst.Cause == DamageCause.Unknown || worst.SourceId.Length == 0) return "";
		return $"{Share(worst.Damage, death.Recent.Sum(share => share.Damage))} of the last damage came from {Phrase(worst.Cause, worst.SourceId)}";
	}

	/// <summary>A source of damage as a sentence names it: "an Orc Captain", "the curse of Volatility", "your own Fire Potion".</summary>
	private static string Phrase(DamageCause cause, string id)
	{
		if (cause == DamageCause.Hero) return "your own hand";
		string source = StatisticsNames.OfSource(cause, id);
		return cause switch
		{
			DamageCause.Curse => $"the curse of {source}",
			DamageCause.Item => $"your own {source}",
			_ => WithArticle(source),
		};
	}

	/// <summary>A weapon's tally is kept per item and names its definition; the bare hands have none.</summary>
	public static string WeaponName(string id, UseTally tally) => StatisticsNames.OfDefinition(tally.Definition.Length > 0 ? tally.Definition : id);

	/// <summary>A nest is recorded by its scene, a monster by its ID.</summary>
	private static bool IsNest(string id) => id.StartsWith("res://", StringComparison.Ordinal);

	/// <summary>"a Plague Rat", "an Imp"; a named monster ("The Minotaur") keeps its own article.</summary>
	private static string WithArticle(string name) => name.StartsWith("The ", StringComparison.Ordinal) ? $"the {name[4..]}"
		: $"{("AEIOU".Contains(name[0]) ? "an" : "a")} {name}";

	private static string Casts(int count) => count == 1 ? "1 cast" : $"{Count(count)} casts";

	public static string Count(double amount) => Math.Round(amount).ToString("N0", CultureInfo.InvariantCulture);

	public static string Share(double part, double whole) => whole > 0 ? $"{Math.Round(100 * part / whole):0}%" : "–";

	public static string Miles(double meters) => string.Create(CultureInfo.InvariantCulture, $"{meters / MetersPerMile:0.0} miles");

	/// <summary>Play time as the shortest clock that holds it: "4:07", or "1:04:07" from the first hour.</summary>
	public static string Clock(double seconds)
	{
		TimeSpan time = TimeSpan.FromSeconds(seconds);
		return time.TotalHours >= 1 ? time.ToString(@"h\:mm\:ss") : time.ToString(@"m\:ss");
	}
}
