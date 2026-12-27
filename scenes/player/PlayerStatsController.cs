using Godot;
using System.Collections.Generic;

/// <summary>
/// Synchronizes player stat resources with runtime gameplay components: speed, armor, health and mana, gear too heavy to
/// move in, and news of worn items the hero comes to handle or no longer handles.
/// </summary>
public partial class PlayerStatsController : Node
{
	// Whether each worn item with requirements met them at the last check, to report only changes.
	private readonly Dictionary<EquipableItem, bool> _requirementsMet = [];
	private readonly HashSet<EquipableItem> _worn = [];
	private bool _requirementCheckQueued;
	private bool _overburdened;

	[Export] public Player Player { get; set; }
	[Export] public PlayerStats Stats { get; set; }
	[Export] public Inventory Inventory { get; set; }
	[Export] public MovementComponent MovementComponent { get; set; }
	[Export] public DodgeComponent DodgeComponent { get; set; }
	[Export] public HurtBoxComponent HurtBoxComponent { get; set; }
	[Export] public HealthComponent HealthComponent { get; set; }
	[Export] public ManaComponent ManaComponent { get; set; }
	/// <summary>Played on the hero when they gain a level; unassigned, a level-up shows no effect.</summary>
	[Export] public WorldEffectDefinition LevelUpEffect { get; set; }

	public override void _Ready()
	{
		Player ??= GetOwner<Player>();
		Stats ??= Player.Stats;
		Inventory ??= Player.Inventory;
		MovementComponent ??= Player.MovementComponent;
		DodgeComponent ??= Player.DodgeComponent;
		HurtBoxComponent ??= Player.HurtBoxComponent;
		HealthComponent ??= Player.HealthComponent;
		ManaComponent ??= Player.ManaComponent;
		// Read before the first sync, whose maximum may clamp the component's default and report it.
		float mana = Stats.Mana;

		this.SubscribeUntilExit(
			HealthComponent,
			healthComponent => healthComponent.HealthChanged += OnHealthChanged,
			healthComponent => healthComponent.HealthChanged -= OnHealthChanged);
		this.SubscribeUntilExit(
			ManaComponent,
			manaComponent => manaComponent.ManaChanged += OnManaChanged,
			manaComponent => manaComponent.ManaChanged -= OnManaChanged);
		this.SubscribeUntilExit(
			Stats,
			stats => stats.Changed += SyncStats,
			stats => stats.Changed -= SyncStats);
		this.SubscribeUntilExit(
			Stats,
			stats => stats.LeveledUp += OnLeveledUp,
			stats => stats.LeveledUp -= OnLeveledUp);
		this.SubscribeUntilExit(
			SignalBus.Instance,
			signalBus => signalBus.XpRewarded += OnXpRewarded,
			signalBus => signalBus.XpRewarded -= OnXpRewarded);

		SyncStats();
		RestoreMana(mana);
	}

	public void SyncStats()
	{
		MovementComponent.Speed = Stats.Speed;
		SyncOverburdened();
		if (DodgeComponent != null) DodgeComponent.DistanceScale = Stats.DodgeDistanceScale;
		HurtBoxComponent.Armor = Stats.Armor;
		foreach (var element in ResistanceRules.Elements) HurtBoxComponent.SetResistance(element, Stats.Resistance(element));
		float limit = Stats.RecoveryLimit;
		HealthComponent.SetHealth(Stats.Health, Stats.MaxHealth, limit);
		if (limit < 1 && Stats.Health > HealthComponent.RecoverableMaxHealth)
			Stats.Health = HealthComponent.CurrentHealth;
		// The component owns current mana; stats only set its limits (see RestoreMana).
		ManaComponent.MaxMana = Stats.MaxMana;
		ManaComponent.RegenPerSecond = Stats.ManaRegenPerSecond;

		SignalBus.EmitPlayerStatsChanged(Stats);
		if (!_requirementCheckQueued && Inventory != null)
		{
			// Checked once the change settles, so an item put on is announced before the news that the hero cannot handle it.
			_requirementCheckQueued = true;
			Callable.From(CheckRequirements).CallDeferred();
		}
	}

	/// <summary>
	/// Gear too heavy for the hero roots it as the Rooted state does: no walking or dodging, while turning, attacks,
	/// guards and items still work (<see cref="PlayerStats.IsOverburdened"/>).
	/// </summary>
	private void SyncOverburdened()
	{
		bool overburdened = Stats.IsOverburdened;
		MovementComponent.SetStatusSpeedFactor(this, overburdened ? 0 : 1);
		if (overburdened == _overburdened) return;
		_overburdened = overburdened;
		SignalBus.EmitPlayerStatusMessage(overburdened ? "Your gear is too heavy: you cannot move." : "Your gear no longer holds you in place.",
			overburdened ? LogSeverity.Warning : LogSeverity.Info);
	}

	/// <summary>
	/// Reports each worn item whose requirements the hero came to meet or to miss since the last check, and an item just
	/// put on that the hero cannot handle.
	/// </summary>
	private void CheckRequirements()
	{
		_requirementCheckQueued = false;
		if (!IsInsideTree()) return;
		_worn.Clear();
		foreach (InventoryItemSlot slot in Inventory.EquippedItems.Values)
		{
			if (slot?.Item is not EquipableItem item || !item.HasRequirements || !_worn.Add(item)) continue;
			bool met = Stats.MeetsRequirements(item);
			bool known = _requirementsMet.TryGetValue(item, out bool was);
			_requirementsMet[item] = met;
			if (known ? was != met : !met) SignalBus.EmitEquipmentRequirementChanged(Player, item, met);
		}
		if (_requirementsMet.Count == _worn.Count) return;
		foreach (EquipableItem item in new List<EquipableItem>(_requirementsMet.Keys))
			if (!_worn.Contains(item)) _requirementsMet.Remove(item);
	}

	private void OnHealthChanged(float health, float maxHealth)
	{
		// Only current health flows back from the component. Max health is derived from
		// stats (base + Vitality + modifiers) and pushed out by SyncStats; writing the
		// derived max back into BaseMaxHealth would re-add the derivation each sync and
		// inflate it without bound.
		Stats.Health = health;
	}

	/// <summary>
	/// Hands <paramref name="health"/> to the component after a load, once equipment and buffs have set the final maximum,
	/// and mirrors the clamped value back into <see cref="PlayerStats.Health"/>.
	/// </summary>
	public void RestoreHealth(float health)
	{
		HealthComponent.SetHealth(health, Stats.MaxHealth);
		Stats.Health = HealthComponent.CurrentHealth;
	}

	/// <summary>
	/// Hands <paramref name="mana"/> to the component, which owns current mana from then on and reports every change into
	/// <see cref="PlayerStats.Mana"/> for saving and the HUD. Runs at spawn and after a load, once the maximum is final.
	/// </summary>
	public void RestoreMana(float mana)
	{
		ManaComponent.SetMana(mana, Stats.MaxMana);
		// Copied even when nothing changed, since the component only reports changes.
		Stats.Mana = ManaComponent.CurrentMana;
	}

	// Like health, only the current value flows back; the maximum is derived from stats.
	private void OnManaChanged(float mana, float maxMana) => Stats.Mana = mana;

	private void OnXpRewarded(int xp)
	{
		Stats.AddXp(xp);
	}

	private void OnLeveledUp(int level)
	{
		if (LevelUpEffect != null) Player.WorldEffects?.PlayBurst(LevelUpEffect, (uint)level);
		SignalBus.EmitPlayerLeveledUp(level);
	}
}