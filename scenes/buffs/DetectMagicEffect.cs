using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The hero senses the magic around them: every weapon, armor, jewel and crystal they carry, and every one lying within
/// <see cref="Reach"/>, shows whether it is cursed (a curse with its penalty and aura, else "Uncursed"); the spell a crystal,
/// wand or staff holds is learned for the run, as socketing or wielding it would teach; and Magic and Rare gear glows with
/// the element its affixes serve (<see cref="SensedMagicAuraRule"/>). Nothing else is identified: affixes and the types of
/// potions, scrolls and jewelry stay hidden, which keeps the scroll of identify the way to read an item whole.
/// </summary>
[Tool]
[GlobalClass]
public partial class DetectMagicEffect : Effect
{
	/// <summary>A reach at least this long senses the whole floor.</summary>
	public const float WholeFloor = 500;

	/// <summary>
	/// Metres around the hero it senses lying items; 0 senses only what the hero carries, and <see cref="WholeFloor"/> or
	/// more every item on the floor.
	/// </summary>
	[Export(PropertyHint.Range, "0,500,1,or_greater,suffix:m")] public float Reach { get; set; }

	public override float Amount => Reach;

	protected override bool IsValidAmount(float amount) => float.IsFinite(amount) && amount >= 0;

	protected override bool Apply(IBuffTarget target, in EffectContext context)
	{
		if (target is not Player player) return false;
		var sensed = player.Inventory.Items.Select(entry => entry.Item).Concat(LyingItems(player)).OfType<ICursable>().ToList();
		// Spells first, so the reveal lines name the items as the hero knew them, before any curse leads their names.
		RunState run = ItemIdentity.RunFor(player.GetAncestorOrNull<Level>());
		foreach (var item in sensed.OfType<Item>().Where(item => item.HiddenType is SpellCrystal)) run?.IdentifyItemType(item, IdentificationSource.Sense);
		foreach (var item in sensed) Sense(item);
		int cursed = sensed.Count(item => item.IsCursed);
		SignalBus.EmitPlayerStatusMessage(cursed == 0 ? "You sense no curses."
			: $"You sense {cursed} cursed item{(cursed == 1 ? "" : "s")}.", cursed == 0 ? LogSeverity.Info : LogSeverity.Warning);
		return true;
	}

	/// <summary>Reveals the curse status, and marks Magic and Rare gear's magic as sensed; jewelry hides its type, so only its curse shows.</summary>
	private static void Sense(ICursable item)
	{
		item.RevealCurseStatus();
		if (item is EquipableItem { Quality: >= ItemQuality.Magic } gear and not IIdentifiable) gear.MagicSensed = true;
	}

	/// <summary>The items lying uncollected within reach of <paramref name="player"/>.</summary>
	private IEnumerable<Item> LyingItems(Player player)
	{
		if (Reach <= 0) return [];
		float reachSquared = Reach * Reach;
		return player.GetTree().GetNodesInGroup(LootableItem.Group).OfType<LootableItem>()
			.Where(pickup => pickup.IsLying && pickup.Item != null
				&& (Reach >= WholeFloor || pickup.GlobalPosition.DistanceSquaredTo(player.GlobalPosition) <= reachSquared))
			.Select(pickup => pickup.Item);
	}

	public override string Describe(int level = 0, AttackStats hit = default, int hits = 1) => Reach <= 0
		? "Senses curses, spells and magic in what you carry"
		: Reach >= WholeFloor ? "Senses curses, spells and magic in what you carry and everywhere on this floor"
		: $"Senses curses, spells and magic in what you carry and within {Reach:0} m";
}