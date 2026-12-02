using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

[GlobalClass]
public partial class GameNarrator : Node
{
	private readonly Dictionary<string, (string DisguisedName, string TrueName)> _pendingReveals = new();
	// How often each lasting condition has landed again, which picks its next worsening line.
	private readonly Dictionary<StatusCondition, int> _worsenings = new();

	public override void _EnterTree()
	{
		base._EnterTree();
		SetProcess(false);
		this.SubscribeUntilExit(
			SignalBus.Instance,
			bus =>
			{
				bus.ItemConsumed += OnItemConsumed;
				bus.ItemIdentityRevealed += OnItemIdentityRevealed;
				bus.ItemEquipped += OnItemEquipped;
				bus.ItemUnequipped += OnItemUnequipped;
				bus.ItemDropped += OnItemDropped;
				bus.ItemPickedUp += OnItemPickedUp;
				bus.ItemStolen += OnItemStolen;
				bus.ThiefEscaped += OnThiefEscaped;
				bus.XpRewarded += OnXpRewarded;
				bus.PlayerLeveledUp += OnPlayerLeveledUp;
				bus.PlayerDeath += OnPlayerDeath;
				bus.LevelLoaded += OnLevelLoaded;
				bus.PlayerStatusMessage += OnPlayerStatusMessage;
				bus.PlayerBuffApplied += OnPlayerBuffApplied;
				bus.PlayerBuffRefreshed += OnPlayerBuffRefreshed;
				bus.PlayerBuffEnded += OnPlayerBuffEnded;
			},
			bus =>
			{
				bus.ItemConsumed -= OnItemConsumed;
				bus.ItemIdentityRevealed -= OnItemIdentityRevealed;
				bus.ItemEquipped -= OnItemEquipped;
				bus.ItemUnequipped -= OnItemUnequipped;
				bus.ItemDropped -= OnItemDropped;
				bus.ItemPickedUp -= OnItemPickedUp;
				bus.ItemStolen -= OnItemStolen;
				bus.ThiefEscaped -= OnThiefEscaped;
				bus.XpRewarded -= OnXpRewarded;
				bus.PlayerLeveledUp -= OnPlayerLeveledUp;
				bus.PlayerDeath -= OnPlayerDeath;
				bus.LevelLoaded -= OnLevelLoaded;
				bus.PlayerStatusMessage -= OnPlayerStatusMessage;
				bus.PlayerBuffApplied -= OnPlayerBuffApplied;
				bus.PlayerBuffRefreshed -= OnPlayerBuffRefreshed;
				bus.PlayerBuffEnded -= OnPlayerBuffEnded;
			});
	}

	public void FlushPendingReveals()
	{
		if (_pendingReveals.Count == 0)
		{
			return;
		}

		foreach (var (_, (disguisedName, trueName)) in _pendingReveals)
		{
			AnnounceReveal(disguisedName, trueName);
		}

		_pendingReveals.Clear();
	}

	private void OnItemIdentityRevealed(string typeId, string disguisedName, string trueName, string source)
	{
		if (string.IsNullOrEmpty(typeId))
		{
			return;
		}

		// Don't announce if the disguise was already identical to the true name
		if (string.Equals(disguisedName, trueName, StringComparison.OrdinalIgnoreCase))
		{
			return;
		}

		if (_pendingReveals.Count == 0 && IsInsideTree())
		{
			Callable.From(FlushPendingReveals).CallDeferred();
		}

		_pendingReveals[typeId] = (disguisedName, trueName);
	}

	private void OnItemConsumed(Player player, ConsumableItem item)
	{
		if (item == null)
		{
			return;
		}

		string verb = item switch
		{
			Scroll => "Read",
			FoodItem => "Ate",
			_ when item.TypeId?.StartsWith("potion.", StringComparison.OrdinalIgnoreCase) == true
				|| item.AnimationId == "drink_potion" => "Drank",
			_ => "Used"
		};

		// If this consumption just revealed the item's identity, announce the disguised
		// action first, followed immediately by the identification reveal.
		string finalName;
		if (item.TypeId != null && _pendingReveals.Remove(item.TypeId, out var reveal))
		{
			GameLog.Player($"{verb} [b]{reveal.DisguisedName}[/b]", LogSeverity.Info);
			AnnounceReveal(reveal.DisguisedName, reveal.TrueName);
			finalName = reveal.TrueName;
		}
		else
		{
			finalName = ItemIdentity.ResolveDisplayName(item);
			GameLog.Player($"{verb} [b]{finalName}[/b]", LogSeverity.Info);
		}

		if (item is FoodItem { IsPoisoned: true })
		{
			GameLog.Player($"Ulch - that [b]{finalName}[/b] was tainted!", LogSeverity.Warning);
		}
	}

	private void AnnounceReveal(string disguisedName, string trueName)
	{
		GameLog.Player($"[b]{disguisedName}[/b] is [b]{trueName}[/b]", LogSeverity.Discovery);
	}

	private void OnItemEquipped(Player player, EquipableItem item)
	{
		if (item == null)
		{
			return;
		}

		string verb = item switch
		{
			_ when item.ValidSlots.HasFlag(ValidSlots.WeaponHand) => "Wielded",
			_ when item.ValidSlots.HasFlag(ValidSlots.LeftRing)
				|| item.ValidSlots.HasFlag(ValidSlots.RightRing)
				|| item.ValidSlots.HasFlag(ValidSlots.Neck) => "Put on",
			_ => "Equipped"
		};

		string name = ItemIdentity.ResolveDisplayName(item);
		GameLog.Player($"{verb} [b]{name}[/b]", LogSeverity.Equipment);
		if (item.IsCursed)
		{
			GameLog.Player(DescribeCurseEffect(item), LogSeverity.Warning);
		}
	}

	private static string DescribeCurseEffect(EquipableItem item)
	{
		StatModifier primary = item.CurseModifiers.FirstOrDefault();
		return primary?.Stat switch
		{
			StatType.Strength => "A dark curse saps your strength — you suddenly feel weak and exhausted.",
			StatType.Dexterity => "A dark curse stiffens your hands — you suddenly feel clumsy and awkward.",
			StatType.Vitality or StatType.MaxHealth => "A dark curse drains your vitality — you suddenly feel frail and hollow.",
			StatType.Intelligence or StatType.MaxMana => "A dark curse clouds your thoughts — your mind feels dull and drained.",
			StatType.Speed or StatType.DodgeDistance => "A dark curse drags at your limbs — you suddenly feel sluggish and exhausted.",
			StatType.MinDamage or StatType.MaxDamage or StatType.CritChance => "A dark curse numbs your grip — your strikes feel hesitant and weak.",
			StatType.Armor => "A dark curse weakens your defenses — you feel dangerously exposed.",
			_ => "A malevolent chill grips you — you suddenly feel weak and exhausted.",
		};
	}

	private void OnItemUnequipped(Player player, EquipableItem item)
	{
		if (item == null)
		{
			return;
		}

		string name = ItemIdentity.ResolveDisplayName(item);
		GameLog.Player($"Unequipped [b]{name}[/b]", LogSeverity.Equipment);
	}

	private void OnItemDropped(Player player, Item item, int quantity)
	{
		if (item == null || quantity <= 0)
		{
			return;
		}

		string name = ItemIdentity.ResolveDisplayName(item);
		string text = quantity > 1 ? $"Dropped [b]{quantity} {name}[/b]" : $"Dropped [b]{name}[/b]";
		GameLog.Player(text, LogSeverity.ItemPickup);
	}

	private void OnItemStolen(Player player, Item item, int quantity, string thief)
	{
		if (item == null || quantity <= 0) return;
		GameLog.Player($"The {thief} stole your [b]{Stack(item, quantity)}[/b]!", LogSeverity.Warning);
	}

	private void OnThiefEscaped(Item item, int quantity, string thief)
	{
		if (item == null || quantity <= 0) return;
		GameLog.Player($"The {thief} got away with your [b]{Stack(item, quantity)}[/b].", LogSeverity.Warning);
	}

	private static string Stack(Item item, int quantity)
	{
		string name = ItemIdentity.ResolveDisplayName(item);
		return quantity > 1 ? $"{quantity} {name}" : name;
	}

	private void OnItemPickedUp(Player player, Item item, int quantity)
	{
		if (item == null || quantity <= 0)
		{
			return;
		}

		string name = ItemIdentity.ResolveDisplayName(item);
		if (item is Gold || string.Equals(name, "Gold", StringComparison.OrdinalIgnoreCase))
		{
			GameLog.Player($"Picked up [b]{quantity} Gold[/b]", LogSeverity.Gold);
			return;
		}

		string text = quantity > 1 ? $"Picked up [b]{quantity} {name}[/b]" : $"Picked up [b]{name}[/b]";
		GameLog.Player(text, LogSeverity.ItemPickup);
	}

	private void OnXpRewarded(int xp)
	{
		if (xp <= 0)
		{
			return;
		}

		GameLog.Player($"Gained [b]{xp} XP[/b]", LogSeverity.Experience);
	}

	private void OnPlayerLeveledUp(int level) => GameLog.Player($"Reached [b]level {level}[/b]", LogSeverity.Experience);

	private void OnLevelLoaded(Level level)
	{
		_worsenings.Clear();
		if (level != null && GameSession.Instance?.IsRestoringSavedFloor != true)
		{
			GameLog.Player($"You reached [b]floor level {level.Depth}[/b]", LogSeverity.Info);
		}
	}

	private void OnPlayerStatusMessage(string message, int severity)
	{
		GameLog.Player(message, (LogSeverity)severity);
	}

	private void OnPlayerBuffRefreshed(Buff buff)
	{
		if (buff?.Condition is { } condition)
		{
			AnnounceWorsening(condition);
		}
	}

	private void OnPlayerBuffApplied(Buff buff, bool hadCondition, bool escalated)
	{
		if (buff == null)
		{
			return;
		}

		if (buff.Condition is { } condition)
		{
			if (!hadCondition)
			{
				AnnounceConditionStarted(buff, condition, escalated);
				return;
			}

			if (AnnounceWorsening(condition))
			{
				return;
			}
		}

		if (buff is TimeScaleBuff { TimeScale: < 1f })
		{
			GameLog.Player("Your limbs feel heavy and sluggish.", LogSeverity.Warning);
			return;
		}

		if (buff is HealingBuff { CuresAfflictions: true })
		{
			GameLog.Player("A warm glow suffuses you. You feel better.", LogSeverity.Info);
			return;
		}

		if (buff is StatModifierBuff { Duration: > 0f, Modifiers.Length: > 0 } statBuff)
		{
			StatModifier primary = statBuff.Modifiers[0];
			if (primary.Value < 0f)
			{
				GameLog.Player("Your muscles go limp — you suddenly feel weak and exhausted.", LogSeverity.Warning);
				return;
			}

			string message = primary.Stat switch
			{
				StatType.Strength => "Your muscles surge with power!",
				StatType.Dexterity => "You feel nimble and light on your feet.",
				StatType.Vitality or StatType.MaxHealth => "Vigorous energy courses through your body.",
				StatType.Intelligence or StatType.MaxMana => "Your mind feels sharp and clear.",
				StatType.Speed => "You feel a sudden burst of speed!",
				StatType.Armor => "A protective ward settles over you.",
				StatType.MinDamage or StatType.MaxDamage or StatType.CritChance => "Fierce battle fury fills your veins!",
				_ => "",
			};
			if (message.Length > 0)
			{
				GameLog.Player(message, LogSeverity.Info);
			}
		}
	}

	private void OnPlayerBuffEnded(Buff buff)
	{
		if (buff == null)
		{
			return;
		}

		if (buff.Condition is { } condition)
		{
			_worsenings.Remove(condition);
			Announce(condition.EndMessage, LogSeverity.Info);
			return;
		}

		if (buff is TimeScaleBuff { TimeScale: < 1f })
		{
			GameLog.Player("You feel yourself speed up.", LogSeverity.Info);
			return;
		}

		if (buff is StatModifierBuff { Duration: > 0f, Modifiers.Length: > 0 } statBuff)
		{
			StatModifier primary = statBuff.Modifiers[0];
			string message = primary.Value < 0f
				? "Your strength returns."
				: primary.Stat switch
				{
					StatType.Strength => "Your surge of strength fades.",
					StatType.Dexterity => "Your heightened agility fades.",
					StatType.Vitality or StatType.MaxHealth => "Your extra vigor fades.",
					StatType.Intelligence or StatType.MaxMana => "Your mental clarity subsides.",
					StatType.Speed => "Your burst of speed wears off.",
					StatType.Armor => "Your protective ward dissipates.",
					StatType.MinDamage or StatType.MaxDamage or StatType.CritChance => "Your battle fury subsides.",
					_ => "",
				};
			if (message.Length > 0)
			{
				GameLog.Player(message, LogSeverity.Info);
			}
		}
	}

	/// <summary>
	/// Speaks <paramref name="condition"/>'s start, or its deepen line when an escalating buff grew into it. Venom has its own
	/// start line, since it depends on the buff rather than the condition it imposes.
	/// </summary>
	private void AnnounceConditionStarted(Buff buff, StatusCondition condition, bool escalated)
	{
		_worsenings.Remove(condition);
		string message = buff.Name?.Contains("Venom", StringComparison.OrdinalIgnoreCase) == true
			? "You feel sick as venom courses through your veins."
			: escalated && !string.IsNullOrEmpty(condition.DeepenMessage) ? condition.DeepenMessage : condition.StartMessage;
		Announce(message, Severity(condition));
	}

	/// <summary>
	/// Speaks the next of <paramref name="condition"/>'s worsening lines as it lands again while it lasts, the last one
	/// repeating. False, and silent, for a condition without any.
	/// </summary>
	private bool AnnounceWorsening(StatusCondition condition)
	{
		string[] lines = condition.WorsenMessages;
		if (lines == null || lines.Length == 0)
		{
			return false;
		}

		_worsenings.TryGetValue(condition, out int count);
		_worsenings[condition] = count + 1;
		Announce(lines[Math.Min(count, lines.Length - 1)], Severity(condition));
		return true;
	}

	private static LogSeverity Severity(StatusCondition condition) => condition.Harmful ? LogSeverity.Warning : LogSeverity.Info;

	/// <summary>Logs <paramref name="message"/> to the player unless it is empty: a condition without a line stays silent.</summary>
	private static void Announce(string message, LogSeverity severity)
	{
		if (!string.IsNullOrEmpty(message))
		{
			GameLog.Player(message, severity);
		}
	}

	private void OnPlayerDeath(Player player)
	{
		_worsenings.Clear();
		GameLog.Player("[b]You died[/b]", LogSeverity.Error);
	}
}