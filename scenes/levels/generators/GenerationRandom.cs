using Godot;
using System;
using System.Text;

/// <summary>
/// Derives repeatable, independent streams without touching Godot's global RNG.
/// Source keys make lazy rewards independent of the order sources are activated.
/// Output stability is required within a build, not across generator changes.
/// </summary>
public static class GenerationRandom
{
	public const string Layout = "layout";
	public const string Monsters = "monsters";
	public const string Items = "items";
	public const string Arrangements = "arrangements";
	public const string Decoration = "decoration";
	public const string Loot = "loot";
	/// <summary>The run's fountain schedule (keyed by the run seed) and each floor's fountain placement.</summary>
	public const string Fountains = "fountains";
	/// <summary>The run's schedule of floor plans it meets only once, keyed by the run seed.</summary>
	public const string UniqueFloors = "unique-floor";
	/// <summary>The run's schedule of trap gauntlets, keyed by the run seed.</summary>
	public const string Gauntlets = "gauntlets";
	/// <summary>Each realm's schedule of its floors' content, such as headline rooms, keyed by the run seed.</summary>
	public const string RealmContent = "realm-content";
	/// <summary>The run's deal of the floors a rare monster may appear on, keyed by the run seed, the monster and the depth.</summary>
	public const string MonsterRuns = "monster-runs";
	/// <summary>The run's gear deal: the order each tier's equipment debuts in, keyed by the run seed and the piece.</summary>
	public const string LootDebuts = "loot-debuts";
	/// <summary>The run's owed finds (<see cref="LootPityProfile"/>), keyed by the run seed, the need and the depth or bag.</summary>
	public const string LootPity = "loot-pity";
	/// <summary>The run's Unique set and the depths its pieces lie on, keyed by the run seed; and each piece's spot and roll.</summary>
	public const string UniqueSets = "unique-sets";
	/// <summary>Rolls made during play without a stable source (enchanting, summons), keyed by a saved counter.</summary>
	public const string GameplayLoot = "gameplay-loot";
	/// <summary>Presentation-only rolls, such as where a drop lands, kept apart so they never shift gameplay streams.</summary>
	public const string Cosmetic = "cosmetic";

	/// <summary>Hashes length-delimited inputs using FNV-1a, independently of process hash seeds.</summary>
	public static ulong DeriveSeed(ulong levelSeed, string domain, string sourceId = "")
	{
		ArgumentNullException.ThrowIfNull(domain);
		ArgumentNullException.ThrowIfNull(sourceId);
		ulong hash = 14695981039346656037UL;
		AddNumber(ref hash, levelSeed);
		foreach (string part in new[] { domain, sourceId })
		{
			byte[] bytes = Encoding.UTF8.GetBytes(part);
			AddNumber(ref hash, (ulong)bytes.Length);
			foreach (byte value in bytes)
			{
				hash = unchecked((hash ^ value) * 1099511628211UL);
			}
		}
		return hash;
	}

	/// <summary>
	/// A well-mixed key for ordering content by a seed without a generator: <see cref="DeriveSeed"/> run through the
	/// SplitMix64 finalizer, since FNV-1a alone barely changes the order of keys that differ only in their last bytes.
	/// </summary>
	public static ulong OrderKey(ulong levelSeed, string domain, string sourceId)
	{
		ulong z = DeriveSeed(levelSeed, domain, sourceId);
		z = unchecked((z ^ (z >> 30)) * 0xbf58476d1ce4e5b9UL);
		z = unchecked((z ^ (z >> 27)) * 0x94d049bb133111ebUL);
		return z ^ (z >> 31);
	}

	public static RandomNumberGenerator Create(ulong levelSeed, string domain, string sourceId = "")
	{
		return new RandomNumberGenerator { Seed = DeriveSeed(levelSeed, domain, sourceId) };
	}

	/// <summary>In-place Fisher-Yates shuffle using <paramref name="rng"/>.</summary>
	public static void Shuffle<T>(System.Collections.Generic.IList<T> items, RandomNumberGenerator rng)
	{
		for (int index = items.Count - 1; index > 0; index--)
		{
			int other = rng.RandiRange(0, index);
			(items[index], items[other]) = (items[other], items[index]);
		}
	}

	private static void AddNumber(ref ulong hash, ulong value)
	{
		for (int i = 0; i < 8; i++)
		{
			hash = unchecked((hash ^ (byte)value) * 1099511628211UL);
			value >>= 8;
		}
	}
}