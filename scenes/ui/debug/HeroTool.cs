using Godot;
using System.Linq;

/// <summary>
/// Actions on the player character: restoring or killing them, switching their loot magnet, and putting any status look
/// from <see cref="ConditionDirectory"/> on them until it is switched off.
/// </summary>
[GlobalClass]
public partial class HeroTool : DebugTool
{
	/// <summary>Folder whose looks the Statuses submenu lists, so a new look shows up without a menu edit.</summary>
	[Export] public string ConditionDirectory { get; set; } = "res://scenes/buffs/conditions/";

	/// <summary>
	/// What a look does while the Statuses submenu holds it on the hero, its rules with it: frozen and the other holds
	/// stop the hero, chilled slows them, a mark makes them Vulnerable. A look without an entry shows alone, as burning
	/// and poison do, since damage held until switched off would kill the hero.
	/// </summary>
	[Export] public LastingEffect[] StatusEffects { get; set; } = [];

	private int _lootMagnetId;
	private PopupMenu _statusMenu;

	protected override void BuildMenu(PopupMenu menu)
	{
		AddAction(menu, "Restore health", Reset);
		AddAction(menu, "Kill player", Kill);
		_lootMagnetId = AddToggle(menu, "Loot magnet", () => Menu?.Player?.InventoryController.AttractsLoot ?? false, SetLootMagnet);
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
		SetDisabled(Popup, _lootMagnetId, noPlayer);
		if (_statusMenu == null) return;
		for (int index = 0; index < _statusMenu.ItemCount; index++) _statusMenu.SetItemDisabled(index, noPlayer);
	}

	/// <summary>Lets the player pull nearby loot in, or leaves loot where it lies until they walk onto it.</summary>
	public void SetLootMagnet(bool enabled)
	{
		if (Menu?.Player is { } player) player.InventoryController.AttractsLoot = enabled;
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
		if (StatusEffects.FirstOrDefault(effect => effect?.Look == look) is { } held) statuses.Hold(held, this, enabled);
		else statuses.HoldLook(look, this, enabled);
	}

	/// <summary>Takes every status this tool holds off the player.</summary>
	public void ClearStatuses() => Menu?.Player?.BuffController.RemoveStatuses(this);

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

		player.ActionGate.ResetForSimulation();
		player.AttackController.CancelAttack();
		player.MovementComponent.Stop();
		player.MovementComponent.Push(Vector3.Zero, 0);
		player.HealthComponent.SetHealth(player.Stats.MaxHealth, player.Stats.MaxHealth);
		player.ManaComponent.SetMana(player.Stats.MaxMana, player.Stats.MaxMana);
		player.HurtBoxComponent.Poise?.Restore();
		player.InputController.RequireFreshDefenseInput();
		if (player.GetNode<AnimationTree>("AnimationTree").Get("parameters/playback").AsGodotObject() is AnimationNodeStateMachinePlayback playback)
		{
			playback.Start("Idle");
		}
	}

	/// <summary>Kills the player through its health, as lethal damage would.</summary>
	public void Kill() => Kill(Menu?.Player?.HealthComponent);
}
