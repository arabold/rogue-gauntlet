using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Actions on the player character: restoring or killing them, switching their loot magnet, putting any status look
/// from <see cref="ConditionDirectory"/> on them until it is switched off, and making them the hero the balance model
/// expects on the world's floor (<see cref="UpgradeToMatchFloor"/>), so a floor reached by a debug jump plays as it was sized to.
/// </summary>
[GlobalClass]
public partial class HeroTool : DebugTool
{
	private static readonly StatType[] Attributes = [StatType.Strength, StatType.Dexterity, StatType.Vitality, StatType.Intelligence];

	/// <summary>Folder whose looks the Statuses submenu lists, so a new look shows up without a menu edit.</summary>
	[Export] public string ConditionDirectory { get; set; } = "res://scenes/buffs/conditions/";

	/// <summary>The balance model's expected level and potion attributes per depth, which <see cref="UpgradeToMatchFloor"/> applies.</summary>
	[Export] public ExpectedHeroProfile ExpectedHero { get; set; }

	/// <summary>Rolls the pieces <see cref="UpgradeToMatchFloor"/> hands out, as dungeon loot is rolled.</summary>
	[Export] public ItemCreationPolicy CreationPolicy { get; set; }

	/// <summary>Folders whose weapons and armor <see cref="UpgradeToMatchFloor"/> picks from, so new gear counts without a code change.</summary>
	[Export] public string[] GearDirectories { get; set; } = ["res://scenes/items/weapons/", "res://scenes/items/armor/"];

	/// <summary>
	/// What a look does while the Statuses submenu holds it on the hero, its rules with it: frozen and the other holds
	/// stop the hero, chilled slows them, a mark makes them Vulnerable. A look without an entry shows alone, as burning
	/// and poison do, since damage held until switched off would kill the hero.
	/// </summary>
	[Export] public LastingEffect[] StatusEffects { get; set; } = [];

	/// <summary>Hero takes incoming contacts without losing health or poise.</summary>
	[Export]
	public bool Invulnerable
	{
		get => Menu?.Player?.HurtBoxComponent?.Invulnerable ?? _invulnerable;
		set
		{
			_invulnerable = value;
			if (Menu?.Player?.HurtBoxComponent is { } hurtBox) hurtBox.Invulnerable = value;
			if (value) Menu?.NoteRunChanged();
		}
	}

	/// <summary>Hero spells cast without checking or spending mana.</summary>
	[Export]
	public bool UnlimitedMana
	{
		get => Menu?.Player?.ManaComponent?.Unlimited ?? _unlimitedMana;
		set
		{
			_unlimitedMana = value;
			if (Menu?.Player?.ManaComponent is { } mana) mana.Unlimited = value;
			if (value) Menu?.NoteRunChanged();
		}
	}

	private bool _invulnerable, _unlimitedMana;
	private int _lootMagnetId, _upgradeId, _invulnerableId, _unlimitedManaId;
	private PopupMenu _statusMenu;

	protected internal override void OnAttached()
	{
		if (Menu?.Player is not { } player) return;
		if (_invulnerable && player.HurtBoxComponent is { } hurtBox) hurtBox.Invulnerable = true;
		if (_unlimitedMana && player.ManaComponent is { } mana) mana.Unlimited = true;
	}

	protected override void BuildMenu(PopupMenu menu)
	{
		AddAction(menu, "Restore health", Reset);
		AddAction(menu, "Kill player", Kill);
		_invulnerableId = AddToggle(menu, "Invulnerable", () => Invulnerable, enabled => Invulnerable = enabled);
		_unlimitedManaId = AddToggle(menu, "Unlimited mana", () => UnlimitedMana, enabled => UnlimitedMana = enabled);
		_lootMagnetId = AddToggle(menu, "Loot magnet", () => Menu?.Player?.InventoryController.AttractsLoot ?? false, SetLootMagnet);
		menu.AddSeparator();
		_upgradeId = AddAction(menu, "Upgrade to match floor", () => UpgradeToMatchFloor());
		var looks = DebugCatalog.Resources<StatusCondition>(ConditionDirectory);
		if (looks.Count == 0) return;
		_statusMenu = AddSubmenu(menu, "Statuses", "StatusMenu");
		foreach (var (look, path) in looks)
		{
			string label = string.IsNullOrEmpty(look.ResourceName) ? path.GetFile().GetBaseName() : look.ResourceName;
			AddToggle(_statusMenu, label, () => HasStatus(look), enabled => SetStatus(look, enabled));
			_statusMenu.SetItemTooltip(_statusMenu.ItemCount - 1, path);
		}
		_statusMenu.AddSeparator();
		AddAction(_statusMenu, "Clear all", ClearStatuses);
	}

	protected override void OnRefresh()
	{
		bool noPlayer = Menu?.Player == null;
		SetDisabled(Popup, _invulnerableId, noPlayer);
		SetDisabled(Popup, _unlimitedManaId, noPlayer);
		SetDisabled(Popup, _lootMagnetId, noPlayer);
		SetDisabled(Popup, _upgradeId, noPlayer || Menu.DebugWorld?.Place == null || ExpectedHero == null || CreationPolicy == null);
		if (_statusMenu == null) return;
		for (int index = 0; index < _statusMenu.ItemCount; index++) _statusMenu.SetItemDisabled(index, noPlayer);
	}

	/// <summary>Lets the player pull nearby loot in, or leaves loot where it lies until they walk onto it.</summary>
	public void SetLootMagnet(bool enabled)
	{
		if (Menu?.Player is { } player) player.InventoryController.AttractsLoot = enabled;
		Menu?.NoteRunChanged();
	}

	/// <summary>Whether this tool holds <paramref name="look"/> on the player; the same look from a monster or item does not count.</summary>
	public bool HasStatus(StatusCondition look) =>
		Menu?.Player?.BuffController.ActiveBuffs.Any(active => ReferenceEquals(active.Source, this) && active.Effect.Look == look) == true;

	/// <summary>
	/// Holds <paramref name="look"/> on the player until switched off, through its <see cref="StatusEffects"/> entry when it
	/// has one, else the look alone. Other sources of the look are left alone.
	/// </summary>
	public void SetStatus(StatusCondition look, bool enabled)
	{
		if (look == null || Menu?.Player?.BuffController is not { } statuses) return;
		Menu.NoteRunChanged();
		if (StatusEffects.FirstOrDefault(effect => effect?.Look == look) is { } held) statuses.Hold(held, this, enabled);
		else statuses.HoldLook(look, this, enabled);
	}

	/// <summary>Takes every status this tool holds off the player.</summary>
	public void ClearStatuses() => Menu?.Player?.BuffController.RemoveStatuses(this);

	/// <summary>
	/// Makes the hero the balance model's expected hero on the world's floor (an arena's <see cref="DebugArena.Depth"/>),
	/// in level and attributes and in worn gear, at full health and mana. The levels, potions and gear the hero had are
	/// replaced, not added to, so it also steps a hero down for a shallower floor. Better gear is then the Items tool's.
	/// </summary>
	public bool UpgradeToMatchFloor()
	{
		Player player = Menu?.Player;
		CharacterClass heroClass = player?.Class ?? CharacterCatalog.LoadDefault()?.DefaultClass;
		if (player?.Inventory == null || Menu.DebugWorld?.Place is not { } place || ExpectedHero == null
			|| CreationPolicy == null || heroClass == null)
		{
			GD.PushWarning("Upgrade to match floor needs a player on a floor, an expected hero, a creation policy and a class.");
			return false;
		}
		// Worn gear is held to its requirements after the whole step, not on the way through level 1.
		using (player.Inventory.DeferChanges())
		{
			MatchStats(player.Stats, heroClass, place.Depth);
			EquipFloorGear(player, place);
		}
		Reset();
		return true;
	}

	/// <summary>
	/// The hero's class at level 1, taken to the expected level on <paramref name="depth"/> with the class's growth, plus
	/// the points of every attribute the expected hero has drunk from attribute potions by then. A hero without a run's
	/// class (a harness) takes the catalog's default class.
	/// </summary>
	private void MatchStats(PlayerStats stats, CharacterClass heroClass, uint depth)
	{
		stats.SetLevel(1);
		heroClass.ApplyToStats(stats);
		stats.SetLevel(ExpectedHero.LevelAt(depth));
		float points = ExpectedHero.AttributePointsAt(depth);
		foreach (StatType attribute in Attributes)
		{
			stats.RaiseAttribute(attribute, points);
		}
	}

	/// <summary>
	/// Replaces every uncursed weapon and armor piece the hero wears with the best usable piece of the same kind (a
	/// weapon's class, attack style and hands, an armor piece's slots and weight) that can drop by <paramref name="place"/>'s
	/// depth, given the hero's upgraded attributes. Each is Normal quality and uncursed, rolled on the floor as dungeon
	/// loot is, and a wand or staff keeps its crystal: the gear the balance model sizes the floor against, without the
	/// bonuses found gear adds or the run's Unique set. Replaced pieces are discarded; a cursed one stays, as does a piece whose kind has no
	/// usable tier to offer.
	/// </summary>
	private void EquipFloorGear(Player player, FloorPlace place)
	{
		int tier = NewestTier(place);
		var catalog = GearDirectories.SelectMany(DebugCatalog.Resources<EquipableItem>).Select(entry => entry.Resource)
			.Where(piece => piece.Quality != ItemQuality.Unique).ToList();
		var worn = player.Inventory.EquippedItems.Where(pair => pair.Value?.Item is Weapon or Armor)
			.DistinctBy(pair => pair.Value).ToList();
		var replacing = worn.Select(pair => pair.Value.Item)
			.Where(item => item is EquipableItem { IsCursed: false })
			.ToHashSet<object>(ReferenceEqualityComparer.Instance);
		PlayerStats targetStats = player.Stats.CopyWithoutModifiers(replacing);
		Weapon mainWeapon = player.Inventory.EquippedWeapon;
		foreach (var (slot, entry) in worn)
		{
			var piece = (EquipableItem)entry.Item;
			if (piece.IsCursed)
			{
				continue;
			}
			bool pairedOffhand = slot == EquipmentSlot.ShieldHand && piece is Weapon offhand
				&& PlayerStats.IsEligibleMeleePair(mainWeapon, offhand);
			if (FloorPiece(catalog, piece, tier, targetStats, pairedOffhand) is not { } definition)
			{
				GD.PushWarning($"No usable piece like {piece.Name} up to tier {tier}; kept it.");
				continue;
			}
			EquipmentSlot hand = piece is Weapon { IsTwoHanded: true } ? EquipmentSlot.WeaponHand : slot;
			Replace(player, entry, hand, Roll(definition, place, piece));
		}
	}

	/// <summary>The newest gear tier whose band has begun by <paramref name="place"/>'s depth.</summary>
	private static int NewestTier(FloorPlace place)
	{
		int newest = 1;
		for (int tier = 1; tier <= place.Atlas.GearTiers; tier++)
		{
			if (place.Atlas.GearBand(tier) is { X: > 0 } band && band.X <= place.Depth) newest = tier;
		}
		return newest;
	}

	/// <summary>
	/// The best usable piece up to <paramref name="tier"/> of the same kind as <paramref name="worn"/>: the highest
	/// armor, paired off-hand hit contribution (when <paramref name="pairedOffhand"/> holds), or damage per second (<see cref="EquipableItem.KnownRating"/>) the
	/// hero meets requirements for, breaking ties by resistance or per-hit damage, tier, and keeping the worn item's
	/// base definition on an exact tie.
	/// </summary>
	private static EquipableItem FloorPiece(IEnumerable<EquipableItem> catalog, EquipableItem worn, int tier, PlayerStats stats, bool pairedOffhand = false)
	{
		var candidates = catalog.Where(piece => piece.Tier <= tier && !piece.AlwaysCursed && piece.RollTable != null
			&& piece.GetType() == worn.GetType() && IsSameKind(piece, worn) && stats.MeetsRequirements(piece));
		return worn switch
		{
			Armor => candidates.OfType<Armor>()
				.OrderByDescending(armor => armor.ArmorPoints)
				.ThenByDescending(armor => armor.BaseResistance)
				.ThenByDescending(armor => armor.Tier)
				.ThenByDescending(armor => armor.ResourcePath == worn.DefinitionPath ? 1 : 0)
				.FirstOrDefault(),
			Weapon when pairedOffhand => candidates.OfType<Weapon>()
				.OrderByDescending(WeaponOffhandHit)
				.ThenByDescending(weapon => weapon.KnownRating)
				.ThenByDescending(weapon => weapon.Tier)
				.ThenByDescending(weapon => weapon.ResourcePath == worn.DefinitionPath ? 1 : 0)
				.FirstOrDefault(),
			Weapon => candidates.OfType<Weapon>()
				.OrderByDescending(weapon => weapon.KnownRating)
				.ThenByDescending(WeaponAverageHit)
				.ThenByDescending(weapon => weapon.Tier)
				.ThenByDescending(weapon => weapon.ResourcePath == worn.DefinitionPath ? 1 : 0)
				.FirstOrDefault(),
			_ => null,
		};
	}

	private static float WeaponAverageHit(Weapon weapon) =>
		(weapon.DamageMin + weapon.DamageMax) * 0.5f * (1f + weapon.BaseElementalDamage);

	private static float WeaponOffhandHit(Weapon weapon) =>
		WeaponAverageHit(weapon) * weapon.OffhandDamageScale;

	private static bool IsSameKind(EquipableItem piece, EquipableItem worn) => (piece, worn) switch
	{
		(Weapon a, Weapon b) => a.AttackStyle == b.AttackStyle && a.IsTwoHanded == b.IsTwoHanded,
		(Armor a, Armor b) => a.ValidSlots == b.ValidSlots && a.Weight == b.Weight,
		_ => false,
	};

	/// <summary>A Normal, uncursed copy of <paramref name="definition"/> rolled on <paramref name="place"/>, from a stream of its own.</summary>
	private EquipableItem Roll(EquipableItem definition, FloorPlace place, EquipableItem worn)
	{
		var piece = (EquipableItem)ItemFactory.Create(definition);
		using var rng = GenerationRandom.Create(place.RunSeed, "debug.hero.gear", $"{place.Depth}:{definition.ResourcePath}");
		LootRoller.ApplyRoll(piece, place, rng, CreationPolicy, ItemQuality.Normal, cursed: false);
		if (piece is MagicStaff staff && worn is MagicStaff { Crystal: { } crystal } && staff.Accepts(crystal))
		{
			staff.Crystal = crystal;
		}
		return piece;
	}

	/// <summary>Picks <paramref name="piece"/> up, wears it in <paramref name="hand"/> and discards <paramref name="worn"/>; changes nothing when it cannot.</summary>
	private static void Replace(Player player, InventoryItemSlot worn, EquipmentSlot hand, EquipableItem piece)
	{
		if (!player.InventoryController.PickupItem(piece))
		{
			GD.PushWarning($"{piece.Name} does not fit in the backpack; kept {worn.Item.Name}.");
			return;
		}
		InventoryItemSlot entry = player.Inventory.Items.First(slot => ReferenceEquals(slot.Item, piece));
		ItemOperationResult equipped = player.InventoryController.TryEquip(entry, hand);
		if (!equipped.Success)
		{
			player.Inventory.RemoveItem(entry, entry.Quantity);
			GD.PushWarning($"Could not wear {piece.Name} ({equipped.Failure}); kept {worn.Item.Name}.");
			return;
		}
		player.Inventory.RemoveItem(worn, worn.Quantity);
	}

	/// <summary>
	/// Returns the player to a fresh stance: full health, mana and poise, no action, motion or stagger, and a guard or
	/// dodge needing a fresh press.
	/// </summary>
	public void Reset()
	{
		Player player = Menu?.Player;
		if (player == null)
		{
			return;
		}

		Menu.NoteRunChanged();
		player.ActionGate.ResetForSimulation();
		player.AttackController.CancelAttack();
		player.MovementComponent.Stop();
		player.MovementComponent.Push(Vector3.Zero, 0);
		player.HealthComponent.SetHealth(player.Stats.MaxHealth, player.Stats.MaxHealth);
		player.ManaComponent.SetMana(player.Stats.MaxMana, player.Stats.MaxMana);
		player.Stats.Health = player.HealthComponent.CurrentHealth;
		player.Stats.Mana = player.ManaComponent.CurrentMana;
		player.HurtBoxComponent.Poise?.Restore();
		player.InputController.RequireFreshInput();
		if (player.GetNode<AnimationTree>("AnimationTree").Get("parameters/playback").AsGodotObject() is AnimationNodeStateMachinePlayback playback)
		{
			playback.Start("Idle");
		}
	}

	/// <summary>Kills the player through its health, as lethal damage would.</summary>
	public void Kill()
	{
		Menu?.NoteRunChanged();
		Kill(Menu?.Player?.HealthComponent);
	}
}
