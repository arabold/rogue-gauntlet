using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Visual diagnostics shared by gameplay and debug worlds, and the switch that hides the interface for recording
/// footage. The interface is every <see cref="CanvasItem"/> in the <see cref="InterfaceGroup"/> group: the HUD, which
/// carries this menu, and the harness panels.
/// </summary>
[GlobalClass]
public partial class VisualEffectsTool : DebugTool
{
	/// <summary>The group of on-screen interface that <see cref="InterfaceHidden"/> hides.</summary>
	public static readonly StringName InterfaceGroup = "interface";
	private static readonly StringName ToggleInterfaceAction = "debug_toggle_interface";

	private int _ssaoId, _blurId;
	private readonly List<int> _effectIds = [];
	/// <summary>The interface this tool hid: only these come back, so a panel hidden for its own reasons stays hidden.</summary>
	private readonly List<CanvasItem> _hiddenInterface = [];

	/// <summary>
	/// Whether the interface is hidden, this menu with it, so <c>debug_toggle_interface</c> (F1) brings it back. It lasts
	/// for the session, across floors, until switched off.
	/// </summary>
	public bool InterfaceHidden
	{
		get => GameDebug.InterfaceHidden;
		set
		{
			GameDebug.InterfaceHidden = value;
			ApplyInterface();
		}
	}

	/// <summary>A scene loaded while the interface is hidden starts hidden, once all of its interface is in the tree.</summary>
	protected internal override void OnAttached()
	{
		if (InterfaceHidden) Callable.From(ApplyInterface).CallDeferred();
	}

	/// <summary>The hotkey works in debug builds only, where the menu shows, and while the menu is hidden with the HUD.</summary>
	public override void _UnhandledInput(InputEvent @event)
	{
		if (Menu?.Visible != true || !@event.IsActionPressed(ToggleInterfaceAction)) return;
		InterfaceHidden = !InterfaceHidden;
		GetViewport().SetInputAsHandled();
	}

	private void ApplyInterface()
	{
		if (!InterfaceHidden)
		{
			foreach (CanvasItem item in _hiddenInterface.Where(IsInstanceValid)) item.Visible = true;
			_hiddenInterface.Clear();
			return;
		}
		foreach (CanvasItem item in GetTree().GetNodesInGroup(InterfaceGroup).OfType<CanvasItem>().Where(item => item.Visible))
		{
			item.Visible = false;
			_hiddenInterface.Add(item);
		}
	}

	protected override void BuildMenu(PopupMenu menu)
	{
		AddToggle(menu, "Hide interface (F1)", () => InterfaceHidden, value => InterfaceHidden = value);
		menu.AddSeparator();
		AddToggle(menu, "Door x-ray", () => GameDebug.DoorXrayEnabled, value => SetXray(() => GameDebug.DoorXrayEnabled = value));
		AddToggle(menu, "Monster x-ray", () => GameDebug.MonsterXrayEnabled, value => SetXray(() => GameDebug.MonsterXrayEnabled = value));
		AddToggle(menu, "Loot x-ray", () => GameDebug.LootXrayEnabled, value => SetXray(() => GameDebug.LootXrayEnabled = value));
		menu.AddSeparator();
		AddEffectToggle(menu, "Atmospheric fog", EnvironmentalEffect.Fog);
		_ssaoId = AddToggle(menu, "Ambient occlusion", () => Menu?.DebugWorld?.Lighting?.Environment?.SsaoEnabled == true,
			value => { if (Menu?.DebugWorld?.Lighting?.Environment is { } environment) environment.SsaoEnabled = value; });
		_blurId = AddToggle(menu, "Focus blur", () => Menu?.FocusBlur?.Visible == true,
			value => { if (Menu?.FocusBlur is { } blur) blur.Visible = value; });
		menu.AddSeparator();
		AddEffectToggle(menu, "Surface marks", EnvironmentalEffect.SurfaceMarks);
		AddEffectToggle(menu, "Drips and splashes", EnvironmentalEffect.Drips);
		AddEffectToggle(menu, "Dust and glimmer", EnvironmentalEffect.Dust);
		AddEffectToggle(menu, "Wind (banners and plants)", EnvironmentalEffect.Wind);
		AddEffectToggle(menu, "Reflections", EnvironmentalEffect.Reflections);
	}

	private void AddEffectToggle(PopupMenu menu, string label, EnvironmentalEffect effect)
	{
		int id = AddToggle(menu, label, () => Menu?.DebugWorld?.Lighting?.IsEffectEnabled(effect) == true,
			value =>
			{
				if (Menu?.DebugWorld?.Lighting is not { } lighting) return;
				lighting.DisabledEffects = value ? lighting.DisabledEffects & ~effect : lighting.DisabledEffects | effect;
			});
		_effectIds.Add(id);
	}

	protected override void OnRefresh()
	{
		foreach (int id in _effectIds) SetDisabled(Popup, id, Menu?.DebugWorld?.Lighting == null);
		SetDisabled(Popup, _ssaoId, Menu?.DebugWorld?.Lighting?.Environment == null);
		SetDisabled(Popup, _blurId, Menu?.FocusBlur == null);
	}

	private static void SetXray(Action change)
	{
		change();
		SignalBus.EmitXraySettingsChanged();
	}
}