using Godot;
using Godot.Collections;
using System.Collections.Generic;

public partial class ActionManager : Node
{
	public const int PrimarySlotIndex = -1;
	public const int SecondarySlotIndex = -2;
	public const int ClassActionSlotIndex = -3;

	[Export] public ActionSlot PrimaryAttackSlot { get; set; }
	[Export] public ActionSlot SecondaryTechniqueSlot { get; set; }
	[Export] public ActionSlot ClassActionSlot { get; set; }

	public int ActionSlotCount => _quickItemSlots.Count;
	/// <summary>
	/// The running item use's id for the AnimationTree. Combat actions (weapon attacks, unarmed strikes, techniques
	/// and spell casts) have none: they pose through <see cref="CombatAnimationComponent"/> on their contact clock.
	/// </summary>
	public string CurrentAnimationId => (_currentAction as ConsumableItem)?.AnimationId;
	public bool IsBusy
	{
		get
		{
			if (_player?.ActionGate?.IsBusy == true) return true;
			if (PrimaryAttackSlot?.IsDelayed == true || PrimaryAttackSlot?.IsPerformingAction == true) return true;
			if (SecondaryTechniqueSlot?.IsDelayed == true || SecondaryTechniqueSlot?.IsPerformingAction == true) return true;
			if (ClassActionSlot?.IsDelayed == true || ClassActionSlot?.IsPerformingAction == true) return true;
			if (_quickItemSlots != null)
			{
				for (int i = 0; i < _quickItemSlots.Count; i++)
				{
					var slot = _quickItemSlots[i];
					if (slot.IsDelayed || slot.IsPerformingAction) return true;
				}
			}
			return false;
		}
	}

	private Player _player;
	private readonly List<ActionSlot> _quickItemSlots = new();
	private IPlayerAction _currentAction;
	private ActionSlot _currentSlot;

	public override void _Ready()
	{
		_player = GetParent<Player>();

		// Wire or create dedicated primary slot
		PrimaryAttackSlot ??= GetNodeOrNull<ActionSlot>("PrimaryAttackSlot");
		if (PrimaryAttackSlot == null)
		{
			PrimaryAttackSlot = new ActionSlot { Name = "PrimaryAttackSlot", ActionKind = ActorActionKind.PrimaryAttack };
			AddChild(PrimaryAttackSlot);
		}
		PrimaryAttackSlot.ActionKind = ActorActionKind.PrimaryAttack;
		PrimaryAttackSlot.SlotIndex = PrimarySlotIndex;
		PrimaryAttackSlot.PerformAction += () => OnActionPerformed(PrimaryAttackSlot);
		PrimaryAttackSlot.ActionPerformed += () => OnActionCompleted(PrimaryAttackSlot);

		// Wire or create dedicated secondary technique slot
		SecondaryTechniqueSlot ??= GetNodeOrNull<ActionSlot>("SecondaryTechniqueSlot");
		if (SecondaryTechniqueSlot == null)
		{
			SecondaryTechniqueSlot = new ActionSlot { Name = "SecondaryTechniqueSlot", ActionKind = ActorActionKind.SecondaryTechnique };
			AddChild(SecondaryTechniqueSlot);
		}
		SecondaryTechniqueSlot.ActionKind = ActorActionKind.SecondaryTechnique;
		SecondaryTechniqueSlot.SlotIndex = SecondarySlotIndex;
		SecondaryTechniqueSlot.PerformAction += () => OnActionPerformed(SecondaryTechniqueSlot);
		SecondaryTechniqueSlot.ActionPerformed += () => OnActionCompleted(SecondaryTechniqueSlot);

		// Wire the class's own move
		ClassActionSlot ??= GetNodeOrNull<ActionSlot>("ClassActionSlot");
		if (ClassActionSlot == null)
		{
			ClassActionSlot = new ActionSlot { Name = "ClassActionSlot", ActionKind = ActorActionKind.ClassAction };
			AddChild(ClassActionSlot);
		}
		ClassActionSlot.ActionKind = ActorActionKind.ClassAction;
		ClassActionSlot.SlotIndex = ClassActionSlotIndex;
		ClassActionSlot.PerformAction += () => OnActionPerformed(ClassActionSlot);
		ClassActionSlot.ActionPerformed += () => OnActionCompleted(ClassActionSlot);

		// An empty weapon hand punches and has the bare hands' heavy attack.
		AssignPrimary(UnarmedAttackAction.Instance, null);
		AssignSecondary(new MartialTechniqueAction(null), null);

		// Quick item slots (ActionSlot_1 .. ActionSlot_4)
		_quickItemSlots.Clear();
		for (int i = 1; i <= 4; i++)
		{
			var slot = GetNodeOrNull<ActionSlot>($"ActionSlot_{i}");
			if (slot != null)
			{
				slot.ActionKind = ActorActionKind.ItemUse;
				_quickItemSlots.Add(slot);
			}
		}

		if (_quickItemSlots.Count == 0)
		{
			foreach (var child in GetChildren())
			{
				if (child is ActionSlot slot && slot != PrimaryAttackSlot && slot != SecondaryTechniqueSlot && slot != ClassActionSlot)
				{
					slot.ActionKind = ActorActionKind.ItemUse;
					_quickItemSlots.Add(slot);
					if (_quickItemSlots.Count == 4) break;
				}
			}
		}

		while (_quickItemSlots.Count < 4)
		{
			var newSlot = new ActionSlot { Name = $"ActionSlot_{_quickItemSlots.Count + 1}", ActionKind = ActorActionKind.ItemUse };
			AddChild(newSlot);
			_quickItemSlots.Add(newSlot);
		}

		for (int i = 0; i < _quickItemSlots.Count; i++)
		{
			var actionSlot = _quickItemSlots[i];
			actionSlot.PerformAction += () => OnActionPerformed(actionSlot);
			actionSlot.ActionPerformed += () => OnActionCompleted(actionSlot);
		}
	}

	public ActionSlot GetActionSlot(int slotIndex)
	{
		if (slotIndex == PrimarySlotIndex) return PrimaryAttackSlot;
		if (slotIndex == SecondarySlotIndex) return SecondaryTechniqueSlot;
		if (slotIndex == ClassActionSlotIndex) return ClassActionSlot;
		if (slotIndex < 0 || slotIndex >= _quickItemSlots.Count) return null;
		return _quickItemSlots[slotIndex];
	}

	public IPlayerAction GetAction(int slotIndex) => GetActionSlot(slotIndex)?.AssignedAction;

	/// <summary>
	/// Assigns a quick slot's action, preview and shown quantity, then notifies the HUD once with the complete state.
	/// </summary>
	public void AssignAction(int slotIndex, IPlayerAction action, PackedScene previewScene, int quantity = 1)
	{
		if (slotIndex < 0 || slotIndex >= _quickItemSlots.Count)
		{
			GD.PushError("Invalid slot index");
			return;
		}

		ActionSlot slot = _quickItemSlots[slotIndex];
		slot.AssignAction(slotIndex, action, previewScene);
		slot.SetQuantity(quantity);
		SignalBus.EmitPlayerActionSlotChanged(slotIndex, slot);
	}

	public void AssignPrimary(ICombatAttackAction action, PackedScene previewScene)
	{
		PrimaryAttackSlot?.AssignAction(PrimarySlotIndex, action as IPlayerAction, previewScene);
		SignalBus.EmitPlayerActionSlotChanged(PrimarySlotIndex, PrimaryAttackSlot);
	}

	/// <summary>Assigns a combat slot; handing it the action it already holds keeps that action's run and cooldown.</summary>
	private void AssignCombatSlot(ActionSlot slot, int slotIndex, ICombatAttackAction action, PackedScene previewScene)
	{
		if (action == null || !ReferenceEquals(slot?.AssignedAction, action) || slot.PreviewScene != previewScene)
			slot?.AssignAction(slotIndex, action as IPlayerAction, previewScene);
		SignalBus.EmitPlayerActionSlotChanged(slotIndex, slot);
	}

	public void AssignSecondary(ICombatAttackAction action, PackedScene previewScene) =>
		AssignCombatSlot(SecondaryTechniqueSlot, SecondarySlotIndex, action, previewScene);

	public void AssignClassAction(ICombatAttackAction action, PackedScene previewScene)
	{
		// An off-hand wand's cast hands over to the other hand like any weapon attack; only the class's move runs to its end.
		ClassActionSlot.ActionKind = action is SpellCastAction ? ActorActionKind.SecondaryTechnique : ActorActionKind.ClassAction;
		AssignCombatSlot(ClassActionSlot, ClassActionSlotIndex, action, previewScene);
	}

	/// <summary>Has the class slot take up its action's recharge again, after a save restored it.</summary>
	public void ResumeClassRecharge()
	{
		ClassActionSlot.AssignAction(ClassActionSlotIndex, ClassActionSlot.AssignedAction, ClassActionSlot.PreviewScene);
		SignalBus.EmitPlayerActionSlotChanged(ClassActionSlotIndex, ClassActionSlot);
	}

	public bool TryPerformPrimary()
	{
		if (_player == null || _player.IsDead || _player.IsHit) return false;
		return PrimaryAttackSlot?.TryPerformAction(_player) == true;
	}

	/// <summary>
	/// Cancel the current primary step's recovery into the next step of the weapon's combo, or a shot's recovery into the
	/// next plain shot while the crossbow is still raised (<see cref="AttackController.CanRefire"/>).
	/// </summary>
	public bool TryChainPrimary()
	{
		var attack = _player?.AttackController;
		if (_player == null || _player.IsDead || _player.IsHit || attack == null || !(attack.CanChainPrimary || attack.CanRefire)) return false;
		return PrimaryAttackSlot?.TryPerformAction(_player, chain: true) == true;
	}

	private bool TryPerformCombatSlot(ActionSlot slot)
	{
		if (_player == null || _player.IsDead || _player.IsHit || slot?.AssignedAction == null) return false;
		return slot.TryPerformAction(_player);
	}

	public bool TryPerformSecondary() => TryPerformCombatSlot(SecondaryTechniqueSlot);

	/// <summary>Performs the class's own move (L).</summary>
	public bool TryPerformClassAction() => TryPerformCombatSlot(ClassActionSlot);

	public void ClearActions()
	{
		for (int i = 0; i < ActionSlotCount; i++)
		{
			AssignAction(i, null, null);
		}
	}

	public void TryPerformAction(int slotIndex)
	{
		if (IsBusy || _player.AttackController.IsAttacking || _player.IsDead || _player.IsHit || slotIndex < 0 || slotIndex >= _quickItemSlots.Count) return;

		_quickItemSlots[slotIndex].TryPerformAction(_player);
	}

	private void OnActionPerformed(ActionSlot actionSlot)
	{
		_currentSlot = actionSlot;
		_currentAction = actionSlot.AssignedAction;
	}

	private void OnActionCompleted(ActionSlot slot)
	{
		if (_currentSlot != slot) return;
		_currentSlot = null;
		_currentAction = null;
	}
}