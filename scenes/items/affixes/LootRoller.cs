using Godot;
using System.Linq;

/// <summary>
/// Turns a shared equipable definition into a rolled loot instance: a duplicate carrying a quality from the floor's odds,
/// its Poor or Superior adjective, a base-stat scale inside the quality's band and, for Magic and Rare, affixes from the
/// definition's <see cref="EquipmentRollTable"/>, then possibly a hidden curse. Scale, affix count, affixes and curse all
/// lean with the floor's depth, so the same item rolls weak where it first drops and strong deep down. Everything is
/// rolled here, once, at creation; nothing rolls later.
/// Fixed creation copies authored state without randomizing it.
/// </summary>
public static class LootRoller
{
	/// <summary>
	/// Rolls a created instance from one RNG in a fixed order: quality, adjective, scale, affix count, affixes, curse variant, family,
	/// the item's own intrinsic roll (a spell weapon's spell), then a Rare's own name.
	/// A Unique definition stays Unique and rolls as on the run's last floor wherever it is found: the hero grows into it.
	/// A forced <paramref name="quality"/> or <paramref name="cursed"/> skips that draw, which the debug spawner uses.
	/// Harmful types are always cursed, Magic, Rare and Unique numbers start hidden (their named properties show), and every rolled
	/// item starts with an unknown curse status.
	/// </summary>
	public static void ApplyRoll(EquipableItem instance, FloorPlace place, RandomNumberGenerator rng, ItemCreationPolicy policy,
		ItemQuality? quality = null, bool? cursed = null)
	{
		if (!instance.IsRuntimeInstance) { throw new System.InvalidOperationException("Cannot roll a shared definition."); }
		System.ArgumentNullException.ThrowIfNull(place);
		EquipmentRollTable table = instance.RollTable
			?? throw new System.InvalidOperationException($"{instance.Name} has no roll table.");
		QualityLadder ladder = policy.QualityLadder;
		if (instance.Quality == ItemQuality.Unique)
		{
			quality = ItemQuality.Unique;
			place = place.Atlas.Place(System.Math.Max(place.Depth, place.Atlas.LastDepth), place.RunSeed);
		}
		instance.Quality = quality ?? ladder.Roll(place, rng);
		instance.QualityAdjective = table.RollAdjective(instance.Quality, rng);
		instance.MagnitudeScale = ladder.RollScale(instance.Quality, place.Atlas.GearProgress(instance.Tier, place.Depth), rng);
		int count = ladder.RollAffixCount(instance.Quality, place, rng);
		instance.Affixes = new Godot.Collections.Array<RolledAffix>(
			count > 0 ? table.RollAffixes(place, count, rng, instance) : System.Array.Empty<RolledAffix>());
		instance.AttributesKnown = instance.Quality < ItemQuality.Magic;
		RollCurse(instance, place, rng, policy, cursed ?? (instance.AlwaysCursed ? true : null));
		instance.RollIntrinsic(place, rng);
		instance.RareName = instance.Quality == ItemQuality.Rare ? ladder.RareNames?.Roll(instance, rng) ?? "" : "";
	}

	/// <summary>
	/// Rolls crystal rarity over <c>{Normal, Magic, Rare}</c> from <see cref="ItemCreationPolicy.QualityLadder"/>
	/// (unless forced via <paramref name="quality"/>) and rolls a hidden curse.
	/// </summary>
	public static void RollCrystal(SpellCrystal instance, FloorPlace place, RandomNumberGenerator rng, ItemCreationPolicy policy,
		ItemQuality? quality = null, bool? cursed = null)
	{
		if (!instance.IsRuntimeInstance) { throw new System.InvalidOperationException("Cannot roll a shared definition."); }
		System.ArgumentNullException.ThrowIfNull(place);
		if (quality is { } forced && !SpellCrystal.IsAllowedQuality(forced))
			throw new System.ArgumentOutOfRangeException(nameof(quality), forced, "Crystals only roll Normal, Magic or Rare.");
		instance.Quality = quality ?? policy.QualityLadder.Roll(place, rng, SpellCrystal.IsAllowedQuality);
		RollCurse(instance, place, rng, policy, cursed);
	}

	/// <summary>Roll an absolute variant probability, then one compatible family in deterministic order.
	/// Forced true means ordinary, as used by the debug tools. Shop policies never need a family catalog.</summary>
	public static void RollCurse(ICursable item, FloorPlace place, RandomNumberGenerator rng, ItemCreationPolicy policy, bool? cursed = null)
	{
		item.Curse = null;
		item.IsBargain = false;
		item.CurseStatusKnown = false;
		if (cursed == false || CurseProfile.GearOf(item) == 0) return;
		float ordinary = policy.OrdinaryCurseChance, bargain = policy.BargainChance;
		if (!(ordinary >= 0 && bargain >= 0 && ordinary + bargain <= 1))
			throw new System.InvalidOperationException("Invalid curse probabilities.");
		bool forced = cursed == true || item is EquipableItem { AlwaysCursed: true };
		if (!forced && !policy.RollsCurses) return;
		var pool = place.Derived(policy, () =>
		{
			var profiles = policy.CurseProfiles;
			if (profiles.Any(p => p == null || !p.Valid) || profiles.Select(p => p.Id).Distinct().Count() != profiles.Length)
				throw new System.InvalidOperationException("Invalid or duplicate curse profiles.");
			return profiles.OrderBy(p => p.Id, System.StringComparer.Ordinal).ToArray();
		});
		var eligible = pool.Where(p => p.Accepts(item)).ToArray();
		if (eligible.Length == 0)
			throw new System.InvalidOperationException($"Missing or invalid curse weights for {CurseProfile.GearOf(item)}.");
		if (!forced)
		{
			float draw = rng.Randf();
			if (draw >= ordinary)
			{
				if (draw >= ordinary + bargain || place.Depth < place.Atlas.GearBand(policy.BargainFromTier).X) return;
				item.IsBargain = true;
			}
		}
		item.Curse = Weighted.Pick(eligible, p => p.Weight, rng) ?? eligible[0];
	}

	/// <summary>True when enchanting can still add an affix: the item has a roll table and fewer than Rare's maximum. A Unique
	/// is finished as found.</summary>
	public static bool CanEnchant(EquipableItem item, QualityLadder ladder) =>
		item?.RollTable != null && item.Quality != ItemQuality.Unique && (item.Affixes?.Count ?? 0) < (ladder?.Level(ItemQuality.Rare)?.MaxAffixes ?? 0);

	/// <summary>
	/// Scroll of Enchantment: adds one affix from the item's table eligible on the floor at <paramref name="place"/>, never stacking a
	/// family it already holds. The quality becomes Magic or Rare to match the new affix count, so the Poor or Superior adjective
	/// goes while the base scale stays; the item's attributes become known and ordinary curses are lifted. An item that becomes Rare
	/// rolls its own name.
	/// Spending a found scroll is not depth-fenced beyond affix eligibility. Returns false when nothing could be added.
	/// </summary>
	public static bool Enchant(EquipableItem item, FloorPlace place, RandomNumberGenerator rng, QualityLadder ladder)
	{
		if (item == null || place == null || ladder == null || rng == null || !CanEnchant(item, ladder))
		{
			return false;
		}

		if (!item.IsRuntimeInstance) { throw new System.InvalidOperationException("Cannot enchant a shared definition."); }

		var affixes = new Godot.Collections.Array<RolledAffix>(item.Affixes ?? new Godot.Collections.Array<RolledAffix>());
		RolledAffix added = item.RollTable.RollAdditional(place, affixes, rng, item);
		if (added == null)
		{
			return false;
		}

		affixes.Add(added);
		item.Affixes = affixes;
		item.QualityAdjective = "";
		item.RevealAttributes();
		if (item.IsBargain) item.RevealCurseStatus();
		else item.LiftCurse();
		item.Quality = affixes.Count > (ladder.Level(ItemQuality.Magic)?.MaxAffixes ?? 0) ? ItemQuality.Rare : ItemQuality.Magic;
		if (item.Quality == ItemQuality.Rare && string.IsNullOrEmpty(item.RareName)) item.RareName = ladder.RareNames?.Roll(item, rng) ?? "";
		return true;
	}
}