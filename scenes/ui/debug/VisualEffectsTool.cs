using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Visual diagnostics shared by gameplay and debug worlds, the frame rate limit, and the switch that hides the interface
/// for recording footage. The interface is every <see cref="CanvasItem"/> in the <see cref="InterfaceGroup"/> group (the
/// HUD, which carries this menu, and the harness panels) and the interface drawn in the world on
/// <see cref="VisualHelper.InterfaceRenderLayer"/> (prompts, monster names and health bars, notices), which the cameras
/// stop drawing. Damage numbers stay: they are part of the action.
/// </summary>
[GlobalClass]
public partial class VisualEffectsTool : DebugTool
{
	/// <summary>The group of on-screen interface that <see cref="InterfaceHidden"/> hides.</summary>
	public static readonly StringName InterfaceGroup = "interface";
	private static readonly StringName ToggleInterfaceAction = "debug_toggle_interface";
	/// <summary>
	/// The limits the menu offers to try how the game plays and drains power at each rate; 0 is none, which VSync holds
	/// to the display's refresh rate. One lasts for the session; a restart brings back the project's
	/// <c>application/run/max_fps</c>: the display's rate on desktop, 60 on phones.
	/// </summary>
	private static readonly int[] FrameRateLimits = [30, 60, 90, 120, 0];

	private int _ssaoId, _blurId;
	private readonly List<int> _effectIds = [];
	/// <summary>The interface this tool hid: only these come back, so a panel hidden for its own reasons stays hidden.</summary>
	private readonly List<CanvasItem> _hiddenInterface = [];
	/// <summary>The cameras this tool stopped drawing world labels in; only these draw them again.</summary>
	private readonly List<Camera3D> _labelCameras = [];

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
			foreach (Camera3D camera in _labelCameras.Where(IsInstanceValid)) camera.CullMask |= VisualHelper.InterfaceRenderLayer;
			_labelCameras.Clear();
			return;
		}
		foreach (CanvasItem item in GetTree().GetNodesInGroup(InterfaceGroup).OfType<CanvasItem>().Where(item => item.Visible))
		{
			item.Visible = false;
			_hiddenInterface.Add(item);
		}
		// A layer the camera skips hides every label on it, those spawned later and those that show themselves again
		// (a prompt on focus, a nameplate once the floor is revealed) included.
		foreach (Camera3D camera in GetTree().Root.FindChildren("*", nameof(Camera3D), true, false).OfType<Camera3D>()
			.Where(camera => (camera.CullMask & VisualHelper.InterfaceRenderLayer) != 0))
		{
			camera.CullMask &= ~VisualHelper.InterfaceRenderLayer;
			_labelCameras.Add(camera);
		}
	}

	protected override void BuildMenu(PopupMenu menu)
	{
		AddToggle(menu, "Hide interface (F1)", () => InterfaceHidden, value => InterfaceHidden = value);
		menu.AddSeparator();
		AddToggle(menu, "Door x-ray", () => GameDebug.DoorXrayEnabled, value => SetXray(() => GameDebug.DoorXrayEnabled = value));
		AddToggle(menu, "Monster x-ray", () => GameDebug.MonsterXrayEnabled, value => SetXray(() => GameDebug.MonsterXrayEnabled = value));
		AddToggle(menu, "Loot x-ray", () => GameDebug.LootXrayEnabled, value => SetXray(() => GameDebug.LootXrayEnabled = value));
		AddToggle(menu, "Wall cutaway", () => GameDebug.WallCutawayEnabled, value => GameDebug.WallCutawayEnabled = value);
		menu.AddSeparator();
		AddEffectToggle(menu, "Overhead light", EnvironmentalEffect.OverheadLight);
		AddEffectToggle(menu, "Monster light", EnvironmentalEffect.MonsterLight);
		AddEffectToggle(menu, "Interactive light", EnvironmentalEffect.InteractiveLight);
		AddEffectToggle(menu, "Atmospheric fog", EnvironmentalEffect.Fog);
		AddEffectToggle(menu, "Color grade", EnvironmentalEffect.ColorGrade);
		_ssaoId = AddToggle(menu, "Ambient occlusion", () => Menu?.DebugWorld?.Lighting?.Environment?.SsaoEnabled == true,
			value => { if (Menu?.DebugWorld?.Lighting?.Environment is { } environment) environment.SsaoEnabled = value; });
		_blurId = AddToggle(menu, "Focus blur", () => Menu?.FocusBlur is { Visible: true, Intensity: > 0f },
			value => { if (Menu?.FocusBlur is { } blur) blur.Intensity = value ? 0.5f : 0f; });
		menu.AddSeparator();
		AddEffectToggle(menu, "Surface detail (grain, damp, metal)", EnvironmentalEffect.SurfaceDetail);
		AddEffectToggle(menu, "Surface marks", EnvironmentalEffect.SurfaceMarks);
		AddEffectToggle(menu, "Smoke and vapor", EnvironmentalEffect.Smoke);
		AddEffectToggle(menu, "Drips and splashes", EnvironmentalEffect.Drips);
		AddEffectToggle(menu, "Dust and glimmer", EnvironmentalEffect.Dust);
		AddEffectToggle(menu, "Wind (banners and plants)", EnvironmentalEffect.Wind);
		AddEffectToggle(menu, "Reflections", EnvironmentalEffect.Reflections);
		// Temporary, until a test on a phone settles which of these builds ship (SurfaceShaderComparison).
		PopupMenu surfaceShader = AddSubmenu(menu, "Surface shader (comparing)");
		AddShaderOption(surfaceShader, "Lambert diffuse", SurfaceShaderOption.Lambert);
		AddShaderOption(surfaceShader, "Grain read by level of detail", SurfaceShaderOption.LodSampling);
		AddShaderOption(surfaceShader, "Lower precision", SurfaceShaderOption.RelaxedPrecision);
		menu.AddSeparator();
		PopupMenu frameRates = AddSubmenu(menu, "Frame rate limit");
		foreach (int limit in FrameRateLimits)
		{
			AddRadio(frameRates, limit == 0 ? "Display rate" : $"{limit} FPS", () => Engine.MaxFps == limit, () => Engine.MaxFps = limit);
		}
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

	private void AddShaderOption(PopupMenu menu, string label, SurfaceShaderOption option) =>
		AddToggle(menu, label, () => SurfaceShaderComparison.Options.HasFlag(option),
			value => SurfaceShaderComparison.Options = value ? SurfaceShaderComparison.Options | option : SurfaceShaderComparison.Options & ~option);

	protected override void OnRefresh()
	{
		foreach (int id in _effectIds) SetDisabled(Popup, id, Menu?.DebugWorld?.Lighting == null);
		SetDisabled(Popup, _ssaoId, Menu?.DebugWorld?.Lighting?.Environment == null);
		SetDisabled(Popup, _blurId, Menu?.FocusBlur == null);
	}

	internal static void SetAllXrays(bool enabled) => SetXray(() =>
	{
		GameDebug.DoorXrayEnabled = enabled;
		GameDebug.MonsterXrayEnabled = enabled;
		GameDebug.LootXrayEnabled = enabled;
	});

	private static void SetXray(Action change)
	{
		change();
		SignalBus.EmitXraySettingsChanged();
	}
}