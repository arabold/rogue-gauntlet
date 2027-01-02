using System.Collections.Generic;
using Godot;

/// <summary>The kinds of loot a <see cref="LootPityPick"/> can ask a pool for.</summary>
public enum LootKind { Any, MeleeWeapon, Crossbow, MagicWeapon, OffHand, BodyArmor, Helmet, Ring, Amulet }

/// <summary>
/// One thing a <see cref="LootPityNeed"/> can bring: a kind of item, drawn from a loot pool by the pool's own weights,
/// placements and gear bands, so a scheduled find is as varied as a random one. Gear comes only from what the hero's class
/// favors (<see cref="FloorPlace.SuitsHero"/>): a find the hero is owed should be one it can use.
/// </summary>
[Tool, GlobalClass]
public partial class LootPityPick : Resource
{
	[Export] public LootPool Pool { get; set; }
	/// <summary>The kind of equipment to draw; <see cref="LootKind.Any"/> takes everything in the pool.</summary>
	[Export] public LootKind Kind { get; set; }
	/// <summary>The hidden type to draw, such as <c>potion.healing</c>; empty takes every type.</summary>
	[Export] public string TypeId { get; set; } = "";
	/// <summary>The one item to draw, for kinds nothing else tells apart, such as bolts; null takes every item.</summary>
	[Export] public Item Item { get; set; }

	public bool Matches(Item item) => IsOfKind(item) && (string.IsNullOrEmpty(TypeId) || item.HiddenType?.TypeId == TypeId)
		&& (Item == null || item.DefinitionPath == Item.DefinitionPath);

	/// <summary>Whether the pool holds anything that matches and suits the hero at <paramref name="place"/>.</summary>
	public bool IsAvailableAt(FloorPlace place) => Pool.Candidates(place, item => IsDueAt(item, place)).Count > 0;

	/// <summary>Creates one drop of this kind for a floor it <see cref="IsAvailableAt"/>.</summary>
	public IReadOnlyList<ItemQuantity> Roll(ItemCreationPolicy policy, FloorPlace place, RandomNumberGenerator rng, string sourceId) =>
		Pool.Draw(place, 1, false, rng, item => IsDueAt(item, place))[0].CreateDrop(policy, place, rng, sourceId, 0);

	private bool IsDueAt(Item item, FloorPlace place) => Matches(item) && place.SuitsHero(item);

	private bool IsOfKind(Item item) => Kind switch
	{
		LootKind.Any => item != null,
		LootKind.MeleeWeapon => item is Weapon and not RangedWeapon,
		LootKind.Crossbow => item is RangedWeapon and not MagicStaff,
		LootKind.MagicWeapon => item is MagicStaff,
		LootKind.OffHand => item is Armor { ValidSlots: ValidSlots.ShieldHand },
		LootKind.BodyArmor => item is Armor { ValidSlots: ValidSlots.Chest },
		LootKind.Helmet => item is Armor { ValidSlots: ValidSlots.Head },
		LootKind.Ring => item is EquipableItem { ValidSlots: ValidSlots.LeftRing | ValidSlots.RightRing },
		LootKind.Amulet => item is EquipableItem { ValidSlots: ValidSlots.Neck },
		_ => false,
	};
}
