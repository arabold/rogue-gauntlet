using Godot;

/// <summary>What kind of thing caused a hit. <see cref="Unknown"/> is a hit nobody credited, a gap to close, never a guess.</summary>
public enum DamageCause { Unknown, Hero, Monster, Trap, Curse, Item }

/// <summary>
/// Who caused a hit and with what, as plain values: captured when an attack, cast or effect starts, so it stays true after
/// the attacker is freed, the weapon is swapped or the run is saved. <paramref name="SourceId"/> is the causer's stable ID
/// (<see cref="MonsterDefinition.Id"/>, a trap's scene, a curse's ID, an item's definition), <paramref name="MeansId"/> the
/// weapon, spell or cursed item it used, if any, and <paramref name="InstanceId"/> that very item
/// (<see cref="Item.InstanceId"/>). Whose side the hit is on is its faction, not its credit: a possessed monster stays the
/// monster it is.
/// </summary>
public readonly record struct DamageCredit(DamageCause Cause, string SourceId, string MeansId = "", string InstanceId = "")
{
	public const string HeroId = "hero";

	// An uncredited hit's default value never ran the constructor; its IDs read empty like any other missing one.
	public string SourceId { get => field ?? ""; init; } = SourceId;
	public string MeansId { get => field ?? ""; init; } = MeansId;
	public string InstanceId { get => field ?? ""; init; } = InstanceId;

	public bool IsKnown => Cause != DamageCause.Unknown;

	/// <summary>What <paramref name="actor"/> causes with <paramref name="meansId"/>; uncredited for anything but the hero, a monster or a trap.</summary>
	public static DamageCredit Of(Node actor, string meansId = "", string instanceId = "") => actor switch
	{
		Player => new(DamageCause.Hero, HeroId, meansId, instanceId),
		EnemyBase { Definition: { } definition } => new(DamageCause.Monster, definition.Id, meansId, instanceId),
		// A trap's hurting part can be a child of its scene, such as the spikes under a pressure plate.
		Trap trap => new(DamageCause.Trap, trap.SceneFilePath is { Length: > 0 } scene ? scene : trap.Owner?.SceneFilePath ?? "", meansId, instanceId),
		_ => default
	};

	/// <summary>What the hero does to themselves by using <paramref name="item"/>: a potion, food or a scroll.</summary>
	public static DamageCredit Of(Item item) => new(DamageCause.Item, item.DefinitionPath, InstanceId: item.InstanceId);

	/// <summary>What the curse on <paramref name="item"/> causes.</summary>
	public static DamageCredit OfCurse(EquipableItem item) => new(DamageCause.Curse, item.Curse.Id, item.DefinitionPath, item.InstanceId);
}