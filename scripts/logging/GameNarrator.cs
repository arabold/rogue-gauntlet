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
				bus.ItemAttributesLearned += OnItemAttributesLearned;
				bus.ItemUnequipped += OnItemUnequipped;
				bus.EquipmentRequirementChanged += OnEquipmentRequirementChanged;
				bus.ItemDropped += OnItemDropped;
				bus.ItemPickedUp += OnItemPickedUp;
				bus.ItemStolen += OnItemStolen;
				bus.ThiefEscaped += OnThiefEscaped;
				bus.MonsterDefeated += OnMonsterDefeated;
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
				bus.ItemAttributesLearned -= OnItemAttributesLearned;
				bus.ItemUnequipped -= OnItemUnequipped;
				bus.EquipmentRequirementChanged -= OnEquipmentRequirementChanged;
				bus.ItemDropped -= OnItemDropped;
				bus.ItemPickedUp -= OnItemPickedUp;
				bus.ItemStolen -= OnItemStolen;
				bus.ThiefEscaped -= OnThiefEscaped;
				bus.MonsterDefeated -= OnMonsterDefeated;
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
			FoodItem { IsDrink: true } => "Drank",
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
			GameLog.Player($"Ugh — that [b]{finalName}[/b] was tainted!", LogSeverity.Warning);
		}
	}

	private void AnnounceReveal(string disguisedName, string trueName)
	{
		GameLog.Player($"[b]{disguisedName}[/b] is [b]{trueName}[/b]", LogSeverity.Discovery);
	}

	/// <summary>
	/// A worn item the hero came to handle, or one it cannot: what it asks for and the word that fits its first missing
	/// attribute, too heavy for Strength, too unwieldy for Dexterity, beyond the hero's skill for Intelligence.
	/// </summary>
	private void OnEquipmentRequirementChanged(Player player, EquipableItem item, bool met)
	{
		if (item == null) return;
		string name = ItemIdentity.ResolveDisplayName(item);
		if (met)
		{
			GameLog.Player($"You can handle [b]{name}[/b] now", LogSeverity.Equipment);
			return;
		}
		RequirementShortfall[] shortfalls = player?.Stats?.Shortfalls(item) ?? [];
		if (shortfalls.Length == 0) return;
		string verdict = shortfalls[0].Attribute switch
		{
			StatType.Strength => "is too heavy for you",
			StatType.Dexterity => "is too unwieldy for you",
			_ => "is beyond your skill",
		};
		string needs = string.Join(" and ", shortfalls.Select(s => $"{s.Required} {AttributeName(s.Attribute)}"));
		GameLog.Player($"[b]{name}[/b] {verdict}: it needs {needs}", LogSeverity.Warning);
	}

	private static string AttributeName(StatType attribute) => attribute switch
	{
		StatType.Strength => "Strength",
		StatType.Dexterity => "Dexterity",
		StatType.Intelligence => "Intelligence",
		_ => attribute.ToString(),
	};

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

	/// <summary>Wearing an item taught its hidden numbers: the log names it, and its tooltip now shows them.</summary>
	private void OnItemAttributesLearned(Player player, EquipableItem item)
	{
		if (item == null) return;
		GameLog.Player($"You know your [b]{ItemIdentity.ResolveDisplayName(item)}[/b] well now", LogSeverity.Discovery);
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
		if (item is Backpack pack)
		{
			GameLog.Player($"[b]{name}[/b] now holds {pack.Capacity} items.", LogSeverity.ItemPickup);
			return;
		}
		if (item is Gold || string.Equals(name, "Gold", StringComparison.OrdinalIgnoreCase))
		{
			GameLog.Player($"Picked up [b]{quantity} Gold[/b]", LogSeverity.Gold);
			return;
		}

		string text = quantity > 1 ? $"Picked up [b]{quantity} {name}[/b]" : $"Picked up [b]{name}[/b]";
		GameLog.Player(text, LogSeverity.ItemPickup);
	}

	/// <summary>
	/// A kill is said as Rogue says it ("you have defeated the orc"), without the experience it paid: the XP bar shows
	/// that, and a horde of one kind coalesces into one repeating line.
	/// </summary>
	private void OnMonsterDefeated(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return;
		}

		GameLog.Player($"Defeated {Definite(name)}", LogSeverity.Experience);
	}

	/// <summary>A monster's name with its article: a named one ("The Minotaur") keeps its own, any other gets "the".</summary>
	private static string Definite(string name) =>
		name.StartsWith("The ", StringComparison.Ordinal) ? $"[b]{name}[/b]" : $"the [b]{name}[/b]";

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

	private void OnPlayerBuffRefreshed(LastingEffect buff)
	{
		if (buff?.Look is { } condition)
		{
			AnnounceWorsening(condition);
		}
	}

	/// <summary>
	/// Speaks the effect's start line, its own or its look's. A look the hero already shows from another source only
	/// worsens.
	/// </summary>
	private void OnPlayerBuffApplied(LastingEffect buff, bool hadCondition)
	{
		if (buff == null)
		{
			return;
		}

		if (buff.Look is { } condition)
		{
			if (hadCondition)
			{
				AnnounceWorsening(condition);
				return;
			}
			_worsenings.Remove(condition);
		}
		Announce(buff.StartLine, Severity(buff.Look));
	}

	private void OnPlayerBuffEnded(LastingEffect buff)
	{
		if (buff == null)
		{
			return;
		}

		if (buff.Look is { } condition)
		{
			_worsenings.Remove(condition);
		}
		Announce(buff.EndLine, LogSeverity.Info);
	}

	/// <summary>
	/// Speaks the next of <paramref name="condition"/>'s worsening lines as it lands again while it lasts, the last one
	/// repeating. Silent for a condition without any.
	/// </summary>
	private void AnnounceWorsening(StatusCondition condition)
	{
		string[] lines = condition.WorsenMessages;
		if (lines == null || lines.Length == 0)
		{
			return;
		}

		_worsenings.TryGetValue(condition, out int count);
		_worsenings[condition] = count + 1;
		Announce(lines[Math.Min(count, lines.Length - 1)], Severity(condition));
	}

	/// <summary>A warning for an affliction's look, otherwise news.</summary>
	private static LogSeverity Severity(StatusCondition condition) => condition?.Harmful == true ? LogSeverity.Warning : LogSeverity.Info;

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