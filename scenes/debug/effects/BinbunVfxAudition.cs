using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using static EffectPreviewControls;

/// <summary>
/// Interactive audition stage for the CC0 BinbunVFX shader packs under Rogue Gauntlet's real lighting, camera angle,
/// stone floor, and actor silhouettes.
/// </summary>
public partial class BinbunVfxAudition : Node3D, ILitWorld
{
	private enum EffectPlaybackMode
	{
		ControllerOneShot,
		EmitterSustained,
		ProjectileTravel,
		Beam,
	}

	private readonly record struct AuditionEntry(
		string Id,
		string Label,
		string ScenePath,
		Vector3 Position,
		Vector3 RotationDegrees,
		EffectPlaybackMode Mode);

	private static readonly AuditionEntry[] Entries =
	[
		// StylizedHitFX
		new("vfx_hit_01", "Hit · Hit 01", "res://assets/BinbunVFX_Vol2/StylizedHitFX/effects/hit/vfx_hit_01.tscn", new(1.6f, 1.0f, 0f), Vector3.Zero, EffectPlaybackMode.ControllerOneShot),
		new("vfx_hit_02", "Hit · Hit 02", "res://assets/BinbunVFX_Vol2/StylizedHitFX/effects/hit/vfx_hit_02.tscn", new(1.6f, 1.0f, 0f), Vector3.Zero, EffectPlaybackMode.ControllerOneShot),
		new("vfx_impact_01", "Hit · Impact 01", "res://assets/BinbunVFX_Vol2/StylizedHitFX/effects/impact/vfx_impact_01.tscn", new(1.6f, 1.0f, 0f), Vector3.Zero, EffectPlaybackMode.ControllerOneShot),
		new("vfx_impact_02", "Hit · Impact 02", "res://assets/BinbunVFX_Vol2/StylizedHitFX/effects/impact/vfx_impact_02.tscn", new(1.6f, 1.0f, 0f), Vector3.Zero, EffectPlaybackMode.ControllerOneShot),
		new("vfx_big_impact_01", "Hit · Big Impact 01", "res://assets/BinbunVFX_Vol2/StylizedHitFX/effects/big_impact/vfx_big_impact_01.tscn", new(1.6f, 0.8f, 0f), Vector3.Zero, EffectPlaybackMode.ControllerOneShot),
		new("vfx_big_impact_02", "Hit · Big Impact 02", "res://assets/BinbunVFX_Vol2/StylizedHitFX/effects/big_impact/vfx_big_impact_02.tscn", new(1.6f, 0.8f, 0f), Vector3.Zero, EffectPlaybackMode.ControllerOneShot),
		// BattleFX
		new("vfx_blank_slash", "Battle · Slash", "res://assets/BinbunVFX_Vol2/BattleFX/effects/slash/vfx_blank_slash.tscn", new(0.6f, 1.0f, 0f), Vector3.Zero, EffectPlaybackMode.EmitterSustained),
		new("vfx_blank_swing", "Battle · Swing", "res://assets/BinbunVFX_Vol2/BattleFX/effects/swing/vfx_blank_swing.tscn", new(-0.2f, 1.0f, 0f), Vector3.Zero, EffectPlaybackMode.ControllerOneShot),
		new("vfx_blank_claw", "Battle · Claw", "res://assets/BinbunVFX_Vol2/BattleFX/effects/claw/vfx_blank_claw.tscn", new(0.8f, 1.0f, 0f), Vector3.Zero, EffectPlaybackMode.ControllerOneShot),
		new("vfx_blank_charge", "Battle · Charge", "res://assets/BinbunVFX_Vol2/BattleFX/effects/charge/vfx_blank_charge.tscn", new(-1.6f, 1.0f, 0f), Vector3.Zero, EffectPlaybackMode.ControllerOneShot),
		new("vfx_blank_shield_01", "Battle · Shield / Ward", "res://assets/BinbunVFX_Vol2/BattleFX/effects/shield/vfx_blank_shield_01.tscn", new(-1.6f, 1.0f, 0f), Vector3.Zero, EffectPlaybackMode.EmitterSustained),
		// ElementalMagicFX (Fire)
		new("vfx_fire_cast_01", "Elemental · Fire Cast", "res://assets/BinbunVFX_Vol2/ElementalMagicFX/effects/cast/vfx_fire_cast_01.tscn", new(-0.9f, 1.1f, 0f), Vector3.Zero, EffectPlaybackMode.ControllerOneShot),
		new("vfx_fire_projectile_01", "Elemental · Fire Projectile", "res://assets/BinbunVFX_Vol2/ElementalMagicFX/effects/projectile/vfx_fire_projectile_01.tscn", new(-0.9f, 1.1f, 0f), Vector3.Zero, EffectPlaybackMode.ProjectileTravel),
		new("vfx_fire_area_01", "Elemental · Fire Area", "res://assets/BinbunVFX_Vol2/ElementalMagicFX/effects/area/vfx_fire_area_01.tscn", new(1.6f, 0.05f, 0f), Vector3.Zero, EffectPlaybackMode.EmitterSustained),
		// ElectricFX
		new("vfx_zap_lightning_01", "Electric · Zap Strike", "res://assets/BinbunVFX_Vol2/ElectricFX/effects/zap/vfx_zap_lightning_01.tscn", new(1.6f, 0.05f, 0f), Vector3.Zero, EffectPlaybackMode.ControllerOneShot),
		new("vfx_ball_lightning_01", "Electric · Ball Lightning", "res://assets/BinbunVFX_Vol2/ElectricFX/effects/ball/vfx_ball_lightning_01.tscn", new(-0.9f, 1.1f, 0f), Vector3.Zero, EffectPlaybackMode.ProjectileTravel),
		// DarkMagicFX
		new("vfx_evil_projectile_01", "Dark · Evil Projectile", "res://assets/BinbunVFX_Vol2/DarkMagicFX/effects/projectile/vfx_evil_projectile_01.tscn", new(-0.9f, 1.1f, 0f), Vector3.Zero, EffectPlaybackMode.ProjectileTravel),
		new("vfx_ball_evil_01", "Dark · Evil Ball", "res://assets/BinbunVFX_Vol2/DarkMagicFX/effects/ball/vfx_ball_evil_01.tscn", new(0.0f, 1.1f, 0f), Vector3.Zero, EffectPlaybackMode.EmitterSustained),
		new("vfx_evil_area_01", "Dark · Evil Area", "res://assets/BinbunVFX_Vol2/DarkMagicFX/effects/area/vfx_evil_area_01.tscn", new(1.6f, 0.05f, 0f), Vector3.Zero, EffectPlaybackMode.EmitterSustained),
		// Beam & Status
		new("base_beam_vfx", "Beam · Base Beam", "res://assets/BinbunVFX/beam_vfx/effects/base/base_beam_vfx.tscn", new(-0.9f, 1.1f, 0f), Vector3.Zero, EffectPlaybackMode.Beam),
		new("vfx_status_shatter", "Status · Shatter", "res://assets/BinbunVFX_Vol2/StatusFX/effects/status/vfx_status_shatter.tscn", new(1.6f, 1.0f, 0f), Vector3.Zero, EffectPlaybackMode.EmitterSustained),
	];

	private static readonly Vector3 ProjectileStart = new(-0.9f, 1.1f, 0f);
	private static readonly Vector3 ProjectileEnd = new(1.6f, 1.0f, 0f);
	private const float ProjectileTravelDuration = 0.85f;

	[Export] public Node3D Stage { get; set; }
	[Export] public Camera3D Camera { get; set; }
	[Export] public Container Controls { get; set; }
	[Export] public WorldLighting Lighting { get; set; }
	[Export] public Control UiPanel { get; set; }
	[Export] public PackedScene HeroScene { get; set; }
	[Export] public PackedScene TargetScene { get; set; }

	public int SelectedIndex { get; private set; }
	public int EffectCount => Entries.Length;

	private readonly List<AnimationPlayer> _actorAnimations = [];
	private Node3D _effectAnchor;
	private Marker3D _beamEndPoint;
	private Node3D _activeEffect;
	private OptionButton _effectChoice;
	private CheckBox _loopCheck;
	private CheckBox _darkCheck;
	private HSlider _scaleSlider;
	private Label _scaleLabel;
	private Label _statusLabel;
	private bool _autoLoop = true;
	private float _speed = 1f;
	private float _scaleValue = 1f;
	private float _travelElapsed;

	private sealed class CaptureClip(string name, string effectId, bool dark, int frames, int skip)
	{
		public string Name { get; } = name;
		public string EffectId { get; } = effectId;
		public bool Dark { get; } = dark;
		public int Frames { get; } = frames;
		public int Skip { get; } = skip;
	}

	private static readonly CaptureClip[] DarkCaptureClips =
	[
		new("22_dark_vfx_fire_projectile_01", "vfx_fire_projectile_01", true, 26, 0),
		new("23_dark_vfx_zap_lightning_01", "vfx_zap_lightning_01", true, 24, 0),
		new("24_dark_vfx_impact_01", "vfx_impact_01", true, 24, 0),
	];

	private bool _captureMode;
	private string _captureDir = "";
	private readonly List<CaptureClip> _captureQueue = [];
	private int _captureIdx = -1;
	private int _captureStage; // 0 = warmup, 1 = next clip, 2 = skip, 3 = record
	private int _captureWait;
	private int _captureFrame;
	private string _captureClipDir = "";

	public override void _Ready()
	{
		BuildActors();
		BuildControls();
		SelectEffectByIndex(0);
		TryStartCaptureMode();
	}

	public override void _Process(double delta)
	{
		if (GodotObject.IsInstanceValid(_activeEffect) && Entries[SelectedIndex].Mode == EffectPlaybackMode.ProjectileTravel)
		{
			_travelElapsed += (float)delta * _speed;
			float t = _autoLoop
				? (_travelElapsed % ProjectileTravelDuration) / ProjectileTravelDuration
				: Mathf.Clamp(_travelElapsed / ProjectileTravelDuration, 0f, 1f);
			_activeEffect.Position = ProjectileStart.Lerp(ProjectileEnd, t);
		}
		if (_captureMode) StepCapture();
	}

	private void TryStartCaptureMode()
	{
		foreach (string arg in OS.GetCmdlineUserArgs())
		{
			if (!arg.StartsWith("--audition-capture=", StringComparison.Ordinal)) continue;
			_captureDir = arg["--audition-capture=".Length..];
			break;
		}
		if (string.IsNullOrEmpty(_captureDir)) return;

		SetUiVisible(false);
		SetAutoLoop(true);
		System.IO.Directory.CreateDirectory(_captureDir);

		_captureQueue.Clear();
		for (int i = 0; i < Entries.Length; i++)
		{
			var e = Entries[i];
			int frames = e.Mode is EffectPlaybackMode.EmitterSustained or EffectPlaybackMode.ProjectileTravel ? 26 : 24;
			int skip = e.Mode is EffectPlaybackMode.EmitterSustained or EffectPlaybackMode.Beam ? 2 : 0;
			_captureQueue.Add(new CaptureClip($"{i + 1:00}_{e.Id}", e.Id, false, frames, skip));
		}
		_captureQueue.AddRange(DarkCaptureClips);
		_captureIdx = -1;
		_captureStage = 0;
		_captureWait = 10;
		_captureMode = true;
		GD.Print($"BINBUN_CAPTURE_START: {_captureQueue.Count} clips -> {_captureDir}");
	}

	private void StepCapture()
	{
		if (_captureWait > 0) { _captureWait--; return; }

		if (_captureStage == 0 || _captureStage == 1)
		{
			_captureIdx++;
			if (_captureIdx >= _captureQueue.Count)
			{
				GD.Print($"BINBUN_CAPTURE_DONE: {_captureQueue.Count}");
				_captureMode = false;
				GetTree().Quit(0);
				return;
			}
			var clip = _captureQueue[_captureIdx];
			_captureClipDir = System.IO.Path.Combine(_captureDir, clip.Name);
			System.IO.Directory.CreateDirectory(_captureClipDir);
			SetDarkLevel(clip.Dark);
			SelectEffect(clip.EffectId);
			_captureFrame = 0;
			_captureWait = clip.Skip;
			_captureStage = 3;
			return;
		}

		if (_captureStage == 3)
		{
			var clip = _captureQueue[_captureIdx];
			string path = System.IO.Path.Combine(_captureClipDir, $"f_{_captureFrame:000}.png");
			GetViewport().GetTexture().GetImage().SavePng(path);
			_captureFrame++;
			if (_captureFrame >= clip.Frames)
			{
				_captureStage = 1;
				_captureWait = 2;
			}
		}
	}

	public string GetEffectId(int index) => index >= 0 && index < Entries.Length ? Entries[index].Id : "";

	public bool SelectEffect(string id)
	{
		int index = Array.FindIndex(Entries, e => e.Id == id);
		if (index < 0) return false;
		SelectEffectByIndex(index);
		return true;
	}

	public void SelectEffectByIndex(int index)
	{
		if (index < 0 || index >= Entries.Length) return;
		SelectedIndex = index;
		if (_effectChoice != null && _effectChoice.Selected != index) _effectChoice.Selected = index;
		SpawnActiveEffect();
	}

	public void Replay() => SpawnActiveEffect();

	public void SetAutoLoop(bool enabled)
	{
		_autoLoop = enabled;
		if (_loopCheck != null) _loopCheck.SetPressedNoSignal(enabled);
		if (GodotObject.IsInstanceValid(_activeEffect) && Entries[SelectedIndex].Mode == EffectPlaybackMode.ControllerOneShot)
		{
			_activeEffect.Set("one_shot", !enabled);
			_activeEffect.Call("play");
		}
	}

	public void SetPlaybackSpeed(float speed)
	{
		_speed = Mathf.Clamp(speed, 0f, 2f);
		if (GodotObject.IsInstanceValid(_activeEffect))
			_activeEffect.Set("speed_scale", _speed);
	}

	public void SetScaleValue(float scale)
	{
		_scaleValue = Mathf.Clamp(scale, 0.25f, 3f);
		if (_scaleSlider != null) _scaleSlider.SetValueNoSignal(_scaleValue);
		if (_scaleLabel != null) _scaleLabel.Text = $"Scale: {_scaleValue:0.00}×";
		if (GodotObject.IsInstanceValid(_activeEffect))
			_activeEffect.Scale = Vector3.One * _scaleValue;
	}

	public void SetDarkLevel(bool dark)
	{
		if (Lighting != null) Lighting.IsDark = dark;
		if (_darkCheck != null) _darkCheck.SetPressedNoSignal(dark);
	}

	public void SetUiVisible(bool visible)
	{
		if (UiPanel != null) UiPanel.Visible = visible;
	}

	private void BuildActors()
	{
		EffectPreviewStage.ClearChildren(Stage);
		_effectAnchor = new Node3D { Name = "EffectAnchor" };
		Stage.AddChild(_effectAnchor);

		_beamEndPoint = new Marker3D { Name = "BeamEndPoint", Position = ProjectileEnd };
		Stage.AddChild(_beamEndPoint);

		if (HeroScene != null)
		{
			var hero = HeroScene.Instantiate<Node3D>();
			EffectPreviewStage.AddSubject(hero, Stage, _actorAnimations);
			hero.Position = new Vector3(-1.6f, 0f, 0f);
			hero.LookAt(new Vector3(1.6f, 0f, 0f), Vector3.Up);
		}
		if (TargetScene != null)
		{
			var skeleton = TargetScene.Instantiate<Node3D>();
			EffectPreviewStage.AddSubject(skeleton, Stage, _actorAnimations);
			skeleton.Position = new Vector3(1.6f, 0f, 0f);
			skeleton.LookAt(new Vector3(-1.6f, 0f, 0f), Vector3.Up);
		}
		EffectPreviewStage.PlayAnimations(_actorAnimations, 0, 1f);
	}

	private void BuildControls()
	{
		if (Controls == null) return;
		Controls.AddChild(new Label { Text = "BINBUN VFX AUDITION" });
		_effectChoice = Choice(Entries.Select(e => e.Label), SelectedIndex, SelectEffectByIndex);
		Row(Controls, "Effect", _effectChoice, 72);

		var navRow = new HBoxContainer();
		var prev = new Button { Text = "Prev", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FocusMode = Control.FocusModeEnum.None };
		prev.Pressed += () => SelectEffectByIndex((SelectedIndex - 1 + Entries.Length) % Entries.Length);
		var next = new Button { Text = "Next", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FocusMode = Control.FocusModeEnum.None };
		next.Pressed += () => SelectEffectByIndex((SelectedIndex + 1) % Entries.Length);
		navRow.AddChild(prev);
		navRow.AddChild(next);
		Controls.AddChild(navRow);

		Button(Controls, "Replay", Replay);

		_loopCheck = new CheckBox { Text = "Auto-loop", ButtonPressed = _autoLoop, FocusMode = Control.FocusModeEnum.None };
		_loopCheck.Toggled += SetAutoLoop;
		Controls.AddChild(_loopCheck);

		Playback(Controls, SetPlaybackSpeed);

		_scaleLabel = new Label { Text = $"Scale: {_scaleValue:0.00}×" };
		Controls.AddChild(_scaleLabel);
		_scaleSlider = new HSlider { MinValue = 0.25, MaxValue = 2.5, Step = 0.05, Value = _scaleValue, FocusMode = Control.FocusModeEnum.None };
		_scaleSlider.ValueChanged += v => SetScaleValue((float)v);
		Controls.AddChild(_scaleSlider);

		_darkCheck = DarkLighting(Controls, Lighting);
		CameraControls(Controls, Camera as EffectPreviewCamera);
		_statusLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
		Controls.AddChild(_statusLabel);
	}

	private void SpawnActiveEffect()
	{
		EffectPreviewStage.ClearChildren(_effectAnchor);
		_activeEffect = null;
		_travelElapsed = 0f;

		var entry = Entries[SelectedIndex];
		ResourceCacheGuard.Settle();
		var packed = GD.Load<PackedScene>(entry.ScenePath);
		if (packed == null)
		{
			if (_statusLabel != null) _statusLabel.Text = $"Missing: {entry.ScenePath}";
			return;
		}

		var instance = packed.Instantiate<Node3D>();
		instance.Position = entry.Position;
		instance.RotationDegrees = entry.RotationDegrees;
		instance.Scale = Vector3.One * _scaleValue;
		_effectAnchor.AddChild(instance);
		_activeEffect = instance;

		if (entry.Mode == EffectPlaybackMode.ControllerOneShot)
		{
			instance.Set("one_shot", !_autoLoop);
			instance.Set("speed_scale", _speed);
			instance.Call("play");
		}
		else if (entry.Mode is EffectPlaybackMode.EmitterSustained or EffectPlaybackMode.ProjectileTravel)
		{
			instance.Set("speed_scale", _speed);
			instance.Set("emitting", true);
			RestartEmitterChildren(instance);
		}
		else if (entry.Mode == EffectPlaybackMode.Beam)
		{
			instance.Set("end_point", _beamEndPoint);
			instance.Set("open_amount", 1.0f);
			instance.Set("start_emitting", true);
			instance.Set("end_emitting", true);
		}

		if (_statusLabel != null) _statusLabel.Text = entry.ScenePath;
	}

	private static void RestartEmitterChildren(Node root)
	{
		foreach (var child in root.GetChildren())
		{
			if (child is GpuParticles3D particles)
			{
				particles.Restart();
				particles.Emitting = true;
			}
			else if (child is AnimationPlayer anim)
			{
				if (anim.HasAnimation("open"))
				{
					anim.Play("open");
					anim.Seek(0.0, true);
				}
				else if (anim.HasAnimation("main"))
				{
					anim.Play("main");
					anim.Seek(0.0, true);
				}
			}
		}
	}
}