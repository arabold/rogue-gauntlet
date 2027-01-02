using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// Live 3D cutscene diorama for <see cref="CutscenePlayer"/>. Assembles the Garrison descent hall or per-beat
/// realm montage rooms, driving sweeping perspective camera moves, shallow DOF bokeh, chiaroscuro vs. dawn flood
/// lighting, surging cyan-gold healing wisps, tumbling rubble that settles as tremors end, and stair-aligned hero motion.
/// </summary>
public partial class CutsceneStage : Node3D, ILitWorld
{
	private struct HealingWispProfile
	{
		public float Phase;
		public float Direction;
		public float OrbitRadius;
		public float Delay;
	}

	private const int RibbonSamples = 30;
	private const float RibbonWindowSeconds = 0.68f;
	private const float WalkNaturalSpeed = 1.5f;

	[Export] public WorldLighting Lighting { get; set; }
	[Export] public RoomType RoomType { get; set; }
	[Export] public WorldTag Look { get; set; }
	[Export] public ulong Seed { get; set; } = 17;
	[Export] public PackedScene DescentGateScene { get; set; }
	[Export] public Camera3D Camera { get; set; }
	[Export] public HeroShowcase Hero { get; set; }
	[Export] public Node3D PortraitLights { get; set; }
	[Export] public Node3D HeroLight { get; set; }
	[Export] public Node3D Embers { get; set; }
	[Export] public Node3D Sunbeams { get; set; }
	[Export] public Node3D SunShafts { get; set; }
	[Export] public DirectionalLight3D OpeningRimLight { get; set; }
	[Export] public OmniLight3D AbyssLight { get; set; }
	[Export] public DirectionalLight3D DawnSunLight { get; set; }
	[Export] public OmniLight3D HealingWaveLight { get; set; }
	[Export] public Shader WispRibbonShader { get; set; }
	[Export] public Texture2D WispNoiseTexture { get; set; }
	[Export] public Texture2D CyanWispRamp { get; set; }
	[Export] public Texture2D GoldWispRamp { get; set; }
	[Export] public Texture2D WispFlareTexture { get; set; }
	[Export] public Color WispCoreColor { get; set; } = Colors.White;
	[Export] public Color CyanWispLightColor { get; set; } = Colors.White;
	[Export] public Color GoldWispLightColor { get; set; } = Colors.White;
	[Export] public Color RubbleColor { get; set; } = Colors.DimGray;
	[Export(PropertyHint.Range, "0.05,2,0.05")] public float OpeningFillScale { get; set; } = 0.25f;
	[Export(PropertyHint.Range, "0.01,2,0.01")] public float DescentGateFillScale { get; set; } = 0.05f;
	[Export(PropertyHint.Range, "0.05,2,0.05")] public float DescentGateRimEnergyScale { get; set; } = 0.28f;
	[Export(PropertyHint.Range, "0.05,2,0.05")] public float DawnFillScale { get; set; } = 0.65f;
	[Export(PropertyHint.Range, "0.02,2,0.02")] public float MontageDarkFillScale { get; set; } = 0.06f;
	[Export(PropertyHint.Range, "0.02,2.5,0.02")] public float MontageBrightFillScale { get; set; } = 0.28f;

	public bool IsDawnMood { get; private set; }
	public bool IsDescentGateStage { get; private set; }
	public Room AssembledRoom { get; private set; }
	public CutsceneDescentGate ActiveDescentGate { get; private set; }

	private RoomType _activeRoomType;
	private WorldTag _activeLook;
	private ulong _activeSeed;
	private bool _hasStairsInRoom;
	private float _defaultOpeningRimEnergy = 1.25f;
	private float _defaultDawnSunEnergy = 2.05f;
	private Vector3 _stand;
	private Basis _stageBasis = Basis.Identity;
	private float _baseYaw;
	private CameraAttributesPractical _cameraAttributes;
	private Tween _cameraTween;
	private Tween _heroMoveTween;
	private Tween _heroTurnTween;
	private Tween _eyeCueTween;
	private Tween _tremorTween;
	private Tween _lightFloodTween;
	private Tween _heroDarknessTween;
	private float _heroLightBaseEnergy = -1f;
	private float _heroHighlightBaseEnergy = -1f;
	private Vector3 _camStartOffset;
	private Vector3 _camEndOffset;
	private Vector3 _camStartLookAt;
	private Vector3 _camEndLookAt;
	private float _camStartFov = 44f;
	private float _camEndFov = 38f;
	private float _camOrbitDeg;
	private float _camProgress = 1f;
	private float _dofBlurAmount = 0.16f;
	private float _dofFarTransition = 6.0f;
	private Vector3 _shakeOffset = Vector3.Zero;

	private Node3D _vfxRoot;
	private HealingWispProfile[] _wispProfiles = [];
	private WispRibbonRig _ribbonRig;
	private FacetedDebrisBurst _debrisBurst;
	private Func<int, float, Vector3> _sampleWispPos;
	private Action<int, OmniLight3D, float> _updateWispLight;
	private bool _wispsActive;
	private bool _wispsFromStairwell;
	private bool _rocksActive;
	private float _vfxElapsed;
	private float _vfxDuration = 3.0f;

	public override void _Ready()
	{
		SetProcess(false);
		_sampleWispPos = SampleMontageWispPosition;
		_updateWispLight = UpdateMontageWispLight;
		if (OpeningRimLight != null)
		{
			_defaultOpeningRimEnergy = OpeningRimLight.LightEnergy;
		}
		if (DawnSunLight != null)
		{
			_defaultDawnSunEnergy = DawnSunLight.LightEnergy;
		}
		if (Camera?.Attributes is CameraAttributesPractical practical)
		{
			_cameraAttributes = (CameraAttributesPractical)practical.Duplicate();
			Camera.Attributes = _cameraAttributes;
		}
		BuildHealingVfxRig();
	}

	/// <summary>Assembles the initial stage hall (or Garrison Descent Gate), configures Opening vs. Dawn lighting, and stages <see cref="Hero"/>.</summary>
	public void Configure(CharacterClass characterClass, Inventory inventory, bool isDawn, bool hideWeapons = false, CutsceneBeat initialBeat = null, bool useDescentGate = false)
	{
		bool resolveDescentGate = useDescentGate && DescentGateScene != null;
		if (Camera == null || Hero == null || (!resolveDescentGate && RoomType == null))
		{
			GD.PushError($"{Name}: assign Camera, Hero, and either DescentGateScene (when UseDescentGateStage is enabled) or RoomType.");
			return;
		}

		IsDawnMood = isDawn;
		IsDescentGateStage = resolveDescentGate;
		KillActiveTweens();
		RestoreHeroLightEnergy();
		StopHealingEffects();

		if (IsDescentGateStage)
		{
			AssembleDescentGate();
		}
		else
		{
			var (roomType, look, seed) = ResolveStageTarget(initialBeat);
			AssembleStageRoom(roomType, look, seed);
		}
		ApplyRoomLighting(isMontage: initialBeat?.PlayLightFlood == true);

		_baseYaw = YawForStageAngle(isDawn ? 180f : 0f);
		Hero.AutoFlourish = false;
		Hero.Rotation = new Vector3(0f, _baseYaw, 0f);
		Hero.GlobalPosition = _stand;
		if (HeroLight != null)
		{
			HeroLight.GlobalPosition = _stand;
		}

		if (characterClass != null)
		{
			Inventory showcaseInventory = inventory ?? HeroShowcase.StartingGear(characterClass);
			if (hideWeapons)
			{
				showcaseInventory = showcaseInventory.CopyEquipped(includeHeld: false);
			}
			Hero.Show(characterClass, showcaseInventory);
			Hero.PlayIdlePose();
			Hero.SetEyeExpression(0f, 0f, immediate: true);
		}
	}

	private (RoomType Room, WorldTag Look, ulong Seed) ResolveStageTarget(CutsceneBeat beat) => (
		beat?.StageRoomType ?? RoomType,
		beat?.StageLook ?? Look,
		beat is { StageSeed: > 0 } ? beat.StageSeed : Seed);

	/// <summary>True when advancing to <paramref name="beat"/> requires assembling a different stage room or seed.</summary>
	public bool WillSwitchRoom(CutsceneBeat beat)
	{
		if (IsDescentGateStage && beat?.StageRoomType == null)
		{
			return false;
		}
		var (targetRoom, targetLook, targetSeed) = ResolveStageTarget(beat);
		return !GodotObject.IsInstanceValid(AssembledRoom)
			|| targetRoom != _activeRoomType
			|| targetLook != _activeLook
			|| targetSeed != _activeSeed;
	}

	/// <summary>Applies stage room swaps, moving perspective framing, hero cues, and healing montage effects for <paramref name="beat"/>.</summary>
	public void ApplyBeat(CutsceneBeat beat, bool immediate)
	{
		if (beat == null)
		{
			return;
		}

		StopHealingEffects();
		_heroDarknessTween?.Kill();
		RestoreHeroLightEnergy();

		if (WillSwitchRoom(beat))
		{
			IsDescentGateStage = false;
			var (targetRoom, targetLook, targetSeed) = ResolveStageTarget(beat);
			AssembleStageRoom(targetRoom, targetLook, targetSeed);
			ApplyRoomLighting(isMontage: beat.PlayLightFlood);
		}
		else if (beat.PlayLightFlood)
		{
			ApplyRoomLighting(isMontage: true);
		}
		else if (IsDawnMood)
		{
			ApplyRoomLighting(isMontage: false);
		}

		ActiveDescentGate?.SetDarkThreshold(beat.EnterDarkness, beat.HeroStandoffPose);
		if (IsDescentGateStage && !beat.PlayLightFlood)
		{
			// The threshold spots point straight into the reverse close-up. Keep them for the silhouette only.
			if (AbyssLight != null) AbyssLight.Visible = beat.HeroStandoffPose;
			if (OpeningRimLight != null) OpeningRimLight.Visible = beat.HeroStandoffPose;
			if (Embers != null) Embers.Visible = !beat.EnterDarkness;
		}

		// Leave the opening silhouette, the dark crossing and the room floods to their own lights.
		// In the reverse shot the camera faces the hero from inside the gate.
		PortraitLights.Visible = !beat.HideHero && !beat.HeroStandoffPose && !beat.EnterDarkness && !beat.PlayLightFlood;
		PortraitLights.GlobalTransform = new Transform3D(
			_stageBasis * new Basis(Vector3.Up, IsDawnMood ? 0f : Mathf.DegToRad(-117)), _stand);

		Hero.Visible = !beat.HideHero;
		if (HeroLight != null)
		{
			HeroLight.Visible = !beat.HideHero && !beat.SuppressHeroLight;
		}

		if (beat.HasHeroSnap)
		{
			_heroMoveTween?.Kill();
			_heroTurnTween?.Kill();
			_baseYaw = YawForStageAngle(beat.SnapHeroYawDegrees);
			Hero.Rotation = new Vector3(0f, _baseYaw, 0f);
			Vector3 snapPos = _stand + _stageBasis * beat.SnapHeroOffset;
			Hero.GlobalPosition = snapPos;
			Hero.ResetPhysicsInterpolation();
			if (HeroLight != null) HeroLight.GlobalPosition = snapPos;
		}

		TransitionCamera(beat, immediate);

		if (beat.HeroStandoffPose)
		{
			Hero.ApplyStandoffPose();
		}
		else if (!beat.HeroClip.IsEmpty)
		{
			float clipSpeed = 1f;
			if (beat.LoopHeroClip && beat.HeroMoveOffset != Vector3.Zero && beat.HeroMoveSeconds > 0f)
			{
				float groundSpeed = new Vector2(beat.HeroMoveOffset.X, beat.HeroMoveOffset.Z).Length() / beat.HeroMoveSeconds;
				clipSpeed = Mathf.Clamp(groundSpeed / WalkNaturalSpeed, 0.5f, 2.5f);
			}
			Hero.PlayClip(beat.HeroClip, beat.LoopHeroClip, clipSpeed);
		}
		else if (Hero.IsCustomPoseActive)
		{
			Hero.PlayIdlePose();
		}
		if (beat.HeroMoveOffset != Vector3.Zero)
		{
			bool stopToIdle = beat.LoopHeroClip && beat.HeroMoveSeconds > 0f && beat.HeroMoveSeconds < beat.Duration - 0.05f;
			MoveHero(beat.HeroMoveOffset, beat.HeroMoveSeconds, beat.ClimbStairs, beat.HeroArrivalClip, stopToIdle);
		}
		if (IsDescentGateStage && beat.EnterDarkness && !immediate && beat.Duration > 0f && !beat.HideHero && !beat.SuppressHeroLight
			&& HeroLight is PlayerLight playerLight && playerLight.Light != null && playerLight.Highlight != null)
		{
			_heroDarknessTween = CreateTween();
			_heroDarknessTween.TweenInterval(beat.Duration * 0.28f);
			_heroDarknessTween.TweenProperty(playerLight.Light, "Energy", 0f, beat.Duration * 0.44f)
				.SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
			_heroDarknessTween.Parallel().TweenProperty(playerLight.Highlight, "light_energy", 0f, beat.Duration * 0.44f)
				.SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
		}
		if (!Mathf.IsZeroApprox(beat.HeroTurnDeltaDegrees))
		{
			PlayDeadpanGlance(beat.HeroTurnDeltaDegrees);
		}
		ApplyHeroEyeCues(beat, immediate);
		if (beat.TriggerTremor)
		{
			PlayTremor();
		}

		if (beat.PlayLightFlood)
		{
			PlayLightFlood(beat.Duration);
		}
		if (beat.PlayHealingWisps)
		{
			StartHealingWisps(beat.Duration, fromStairwell: _hasStairsInRoom);
		}
		if (beat.PlayFallingRocks)
		{
			StartFallingRocks(beat.Duration);
		}
	}

	/// <summary>Stops any active healing wisps, falling rocks, and tweens when the cutscene completes or is skipped.</summary>
	public void StopEffects()
	{
		KillActiveTweens();
		StopHealingEffects();
	}

	public override void _Process(double delta)
	{
		if (!_wispsActive && !_rocksActive)
		{
			SetProcess(false);
			return;
		}

		float dt = (float)delta;
		_vfxElapsed += dt;

		if (_wispsActive)
		{
			UpdateHealingWisps();
		}
		if (_rocksActive)
		{
			UpdateFallingRocks(dt);
		}

		if (_vfxElapsed >= _vfxDuration)
		{
			StopHealingEffects();
		}
	}

	private void ClearStageGeometry()
	{
		if (GodotObject.IsInstanceValid(AssembledRoom))
		{
			RemoveChild(AssembledRoom);
			AssembledRoom.QueueFree();
		}
		AssembledRoom = null;

		if (GodotObject.IsInstanceValid(ActiveDescentGate))
		{
			RemoveChild(ActiveDescentGate);
			ActiveDescentGate.QueueFree();
		}
		ActiveDescentGate = null;
	}

	private void AssembleDescentGate()
	{
		ClearStageGeometry();
		ResourceCacheGuard.Settle();

		ActiveDescentGate = DescentGateScene.Instantiate<CutsceneDescentGate>();
		AddChild(ActiveDescentGate);
		_stand = ActiveDescentGate.HeroStandMarker?.GlobalPosition ?? new Vector3(0f, 0f, 3.4f);
		_stageBasis = Basis.Identity;
		_hasStairsInRoom = false;

		if (_vfxRoot != null)
		{
			_vfxRoot.GlobalTransform = new Transform3D(_stageBasis, _stand);
		}
	}

	private void AssembleStageRoom(RoomType roomType, WorldTag look, ulong seed)
	{
		ClearStageGeometry();

		ResourceCacheGuard.Settle();

		AssembledRoom = RoomAssembler.Assemble(roomType, seed, look);
		AddChild(AssembledRoom);
		_activeRoomType = roomType;
		_activeLook = look;
		_activeSeed = seed;

		var transitions = new List<LevelTransitionTrigger>();
		var fixtures = new List<LightFixture>();
		PlayerSpawnPoint arrival = null;
		ScanRoom(AssembledRoom, transitions, fixtures, ref arrival);

		ResolveStageFrame(AssembledRoom, transitions.Count > 0 ? transitions[0] : null, arrival);

		foreach (LevelTransitionTrigger area in transitions)
		{
			area.Monitoring = false;
			area.Monitorable = false;
			area.QueueFree();
		}

		foreach (LightFixture fixture in fixtures)
		{
			fixture.IsLit = !IsDawnMood;
		}

		if (_vfxRoot != null)
		{
			_vfxRoot.GlobalTransform = new Transform3D(_stageBasis, _stand);
		}
	}

	private static void ScanRoom(
		Node root,
		List<LevelTransitionTrigger> transitions,
		List<LightFixture> fixtures,
		ref PlayerSpawnPoint arrival)
	{
		foreach (Node child in root.GetChildren())
		{
			switch (child)
			{
				case LevelTransitionTrigger trigger:
					transitions.Add(trigger);
					break;
				case LightFixture fixture:
					fixtures.Add(fixture);
					break;
				case PlayerSpawnPoint spawn when arrival == null:
					arrival = spawn;
					break;
			}
			ScanRoom(child, transitions, fixtures, ref arrival);
		}
	}

	private void ApplyRoomLighting(bool isMontage)
	{
		if (Lighting != null)
		{
			Lighting.IsDark = false;
			Lighting.FillScale = isMontage
				? MontageDarkFillScale
				: (IsDescentGateStage ? DescentGateFillScale : (IsDawnMood ? DawnFillScale : OpeningFillScale));
		}
		if (OpeningRimLight != null)
		{
			OpeningRimLight.Visible = !IsDawnMood && !isMontage;
			OpeningRimLight.LightEnergy = IsDescentGateStage ? _defaultOpeningRimEnergy * DescentGateRimEnergyScale : _defaultOpeningRimEnergy;
			OpeningRimLight.GlobalBasis = _stageBasis * new Basis(Vector3.Up, Mathf.DegToRad(-145f)) * new Basis(Vector3.Right, Mathf.DegToRad(-32f));
		}
		if (AbyssLight != null)
		{
			AbyssLight.Visible = !IsDawnMood && !isMontage;
			AbyssLight.GlobalPosition = IsDescentGateStage
				? _stand + new Vector3(0f, 2.2f, -5.0f)
				: _stand + _stageBasis * new Vector3(0f, -2.0f, -3.6f);
		}
		bool showDawnSun = IsDawnMood && !isMontage;
		if (DawnSunLight != null)
		{
			DawnSunLight.Visible = showDawnSun;
			DawnSunLight.LightEnergy = _defaultDawnSunEnergy;
			DawnSunLight.GlobalBasis = _stageBasis * new Basis(Vector3.Up, Mathf.DegToRad(34f)) * new Basis(Vector3.Right, Mathf.DegToRad(-26f));
		}
		if (SunShafts != null)
		{
			SunShafts.Visible = showDawnSun;
			SunShafts.GlobalTransform = new Transform3D(_stageBasis, _stand);
		}
		if (Sunbeams != null)
		{
			Sunbeams.Visible = showDawnSun;
			Sunbeams.GlobalPosition = _stand + _stageBasis * new Vector3(0f, 1.8f, 0.8f);
		}
		if (Embers != null)
		{
			Embers.Visible = !IsDawnMood && !isMontage;
			Embers.GlobalPosition = _stand + _stageBasis * new Vector3(0f, 1.6f, -1.5f);
		}
	}

	private void ResolveStageFrame(Room room, LevelTransitionTrigger transition, PlayerSpawnPoint arrival)
	{
		if (transition?.GetParent() is Node3D stairs3D)
		{
			_hasStairsInRoom = true;
			Marker3D landing = stairs3D.GetNodeOrNull<Marker3D>("Landing");
			_stand = landing?.GlobalPosition ?? stairs3D.GlobalPosition;
			Vector3 fwd = stairs3D.GlobalBasis.Z with { Y = 0f };
			if (fwd.LengthSquared() > 0.001f)
			{
				Vector3 zAxis = fwd.Normalized();
				Vector3 xAxis = Vector3.Up.Cross(zAxis).Normalized();
				_stageBasis = new Basis(xAxis, Vector3.Up, zAxis).Orthonormalized();
				return;
			}
		}

		_hasStairsInRoom = false;
		if (room.FloorGridMap != null)
		{
			Godot.Collections.Array<Vector3I> cells = room.FloorGridMap.GetUsedCells();
			if (cells.Count > 0)
			{
				float minX = float.MaxValue, maxX = float.MinValue;
				float minZ = float.MaxValue, maxZ = float.MinValue;
				foreach (Vector3I cell in cells)
				{
					Vector3 world = room.FloorGridMap.ToGlobal(room.FloorGridMap.MapToLocal(cell));
					if (world.X < minX) minX = world.X;
					if (world.X > maxX) maxX = world.X;
					if (world.Z < minZ) minZ = world.Z;
					if (world.Z > maxZ) maxZ = world.Z;
				}
				_stand = new Vector3((minX + maxX) * 0.5f, 0f, (minZ + maxZ) * 0.5f);
				_stageBasis = (maxX - minX) > (maxZ - minZ) * 1.15f
					? new Basis(Vector3.Up, Mathf.Pi * 0.5f)
					: Basis.Identity;
				return;
			}
		}

		_stand = (arrival?.Landing ?? arrival)?.GlobalPosition ?? Vector3.Zero;
		_stageBasis = Basis.Identity;
	}

	private float YawForStageAngle(float degreesRelativeToDescent)
	{
		Vector3 downDir = -_stageBasis.Z;
		float descentYaw = Mathf.Atan2(downDir.X, downDir.Z);
		return descentYaw + Mathf.DegToRad(degreesRelativeToDescent);
	}

	private void TransitionCamera(CutsceneBeat beat, bool immediate)
	{
		bool snapToStart = immediate || beat.CutToStart;
		Vector3 currentPosOffset = _stageBasis.Inverse() * (Camera.GlobalPosition - _stand);

		_camStartOffset = snapToStart ? beat.StartOffset : currentPosOffset;
		_camEndOffset = beat.EndOffset;
		_camStartLookAt = snapToStart ? beat.StartLookAtOffset : _camStartLookAt.Lerp(_camEndLookAt, _camProgress);
		_camEndLookAt = beat.EndLookAtOffset;
		_camStartFov = snapToStart ? beat.StartFov : Camera.Fov;
		_camEndFov = beat.EndFov;
		_camOrbitDeg = beat.OrbitDegrees;
		_dofBlurAmount = beat.DofBlurAmount;
		_dofFarTransition = beat.DofFarTransition;

		_cameraTween?.Kill();
		float tweenTime = beat.CameraTweenSeconds;
		if (tweenTime <= 0f)
		{
			_camProgress = 1f;
			ApplyCamera(1f);
			Camera.ResetPhysicsInterpolation();
			return;
		}

		_camProgress = 0f;
		ApplyCamera(0f);
		if (snapToStart)
		{
			Camera.ResetPhysicsInterpolation();
		}

		_cameraTween = CreateTween().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
		_cameraTween.TweenMethod(Callable.From<float>(t =>
		{
			_camProgress = t;
			ApplyCamera(t);
		}), 0f, 1f, tweenTime);
	}

	private Vector3 EvaluateCamOffset()
	{
		Vector3 look = _camStartLookAt.Lerp(_camEndLookAt, _camProgress);
		Vector3 baseOff = _camStartOffset.Lerp(_camEndOffset, _camProgress);
		if (Mathf.IsZeroApprox(_camOrbitDeg))
		{
			return baseOff;
		}
		Basis rot = new Basis(Vector3.Up, Mathf.DegToRad(_camOrbitDeg * _camProgress));
		return look + rot * (baseOff - look);
	}

	private void ApplyCamera(float t)
	{
		_camProgress = t;
		Vector3 localOffset = EvaluateCamOffset();
		Vector3 localLook = _camStartLookAt.Lerp(_camEndLookAt, t);
		Vector3 worldPos = _stand + _stageBasis * localOffset + _shakeOffset;
		Vector3 worldLook = _stand + _stageBasis * localLook + _shakeOffset;

		float fov = Mathf.Lerp(_camStartFov, _camEndFov, t);
		GameCameraRig.ApplyPerspective(Camera, Camera, worldPos, worldLook, fov, -_stageBasis.Z);

		if (_cameraAttributes != null)
		{
			float subjectDist = worldPos.DistanceTo(worldLook);
			_cameraAttributes.DofBlurNearEnabled = false;
			_cameraAttributes.DofBlurFarEnabled = _dofBlurAmount > 0.005f;
			_cameraAttributes.DofBlurAmount = _dofBlurAmount;
			_cameraAttributes.DofBlurFarDistance = subjectDist + (PortraitLights.Visible ? 1.1f : 1.8f);
			_cameraAttributes.DofBlurFarTransition = _dofFarTransition;
		}
	}

	private static float EvaluateStairY(float z)
	{
		float stepPos = -1.90f - z;
		if (stepPos <= 0f)
		{
			return 0f;
		}

		int stepIndex = Mathf.FloorToInt(stepPos);
		float frac = stepPos - stepIndex;
		// Smoothly cross each riser in the first 32% of its 1.0 m tread, staying flat across the remaining 68%.
		float riserBlend = Mathf.SmoothStep(0f, 0.32f, frac);
		return -(stepIndex + riserBlend) * 0.5f;
	}

	private void MoveHero(Vector3 stageOffset, float seconds, bool climbStairs, StringName arrivalClip, bool stopToIdleOnArrival)
	{
		_heroMoveTween?.Kill();
		Vector3 startPos = Hero.GlobalPosition;
		Vector3 endPos = startPos + _stageBasis * stageOffset;
		if (seconds <= 0f)
		{
			Hero.GlobalPosition = endPos;
			if (HeroLight != null) HeroLight.GlobalPosition = endPos;
			if (!arrivalClip.IsEmpty) Hero.PlayClip(arrivalClip, loop: true);
			else if (stopToIdleOnArrival) Hero.PlayIdlePose();
			return;
		}

		if (climbStairs)
		{
			Vector3 startLocal = _stageBasis.Inverse() * (startPos - _stand);
			Vector3 endLocal = startLocal + stageOffset;
			float floorMin = Mathf.Min(startLocal.Y, endLocal.Y);
			float floorMax = Mathf.Max(startLocal.Y, endLocal.Y);

			_heroMoveTween = CreateTween().SetTrans(Tween.TransitionType.Linear);
			_heroMoveTween.TweenMethod(Callable.From<float>(t =>
			{
				float x = Mathf.Lerp(startLocal.X, endLocal.X, t);
				float z = Mathf.Lerp(startLocal.Z, endLocal.Z, t);
				float y = Mathf.Clamp(EvaluateStairY(z), floorMin, floorMax);
				Vector3 pos = _stand + _stageBasis * new Vector3(x, y, z);
				Hero.GlobalPosition = pos;
				if (HeroLight != null) HeroLight.GlobalPosition = pos;
			}), 0f, 1f, seconds);
		}
		else
		{
			_heroMoveTween = CreateTween().SetTrans(Tween.TransitionType.Linear);
			_heroMoveTween.TweenMethod(Callable.From<float>(t =>
			{
				Vector3 pos = startPos.Lerp(endPos, t);
				Hero.GlobalPosition = pos;
				if (HeroLight != null) HeroLight.GlobalPosition = pos;
			}), 0f, 1f, seconds);
		}

		if (!arrivalClip.IsEmpty)
		{
			_heroMoveTween.TweenCallback(Callable.From(() => Hero.PlayClip(arrivalClip, loop: true)));
		}
		else if (stopToIdleOnArrival)
		{
			_heroMoveTween.TweenCallback(Callable.From(() => Hero.PlayIdlePose()));
		}
	}

	private void ApplyHeroEyeCues(CutsceneBeat beat, bool immediate)
	{
		_eyeCueTween?.Kill();
		if (Hero == null || beat.HideHero)
		{
			return;
		}

		if (immediate || beat.HeroEyeCueDelay <= 0f)
		{
			Hero.SetEyeExpression(beat.HeroEyeSquint, beat.HeroEyeLookDown, immediate);
			if (beat.HeroEyeBlink && !immediate)
			{
				Hero.TriggerBlink();
			}
			return;
		}

		Hero.SetEyeExpression(0f, 0f, immediate: true);
		_eyeCueTween = CreateTween();
		if (beat.HeroEyeBlink)
		{
			_eyeCueTween.TweenInterval(beat.HeroEyeCueDelay * 0.55f);
			_eyeCueTween.TweenCallback(Callable.From(() => Hero.TriggerBlink(0.18f)));
			_eyeCueTween.TweenInterval(beat.HeroEyeCueDelay * 0.45f);
			_eyeCueTween.TweenCallback(Callable.From(() => Hero.SetEyeExpression(beat.HeroEyeSquint, beat.HeroEyeLookDown)));
			if (beat.Duration >= beat.HeroEyeCueDelay + 2.0f)
			{
				_eyeCueTween.TweenInterval(1.85);
				_eyeCueTween.TweenCallback(Callable.From(() => Hero.TriggerBlink(0.18f)));
			}
		}
		else
		{
			_eyeCueTween.TweenInterval(beat.HeroEyeCueDelay);
			_eyeCueTween.TweenCallback(Callable.From(() => Hero.SetEyeExpression(beat.HeroEyeSquint, beat.HeroEyeLookDown)));
		}
	}

	/// <summary>
	/// Turns the hero aside and back. It tweens the offset from the base yaw, never the yaw read back from the node:
	/// a half turn reads as 180° or -180° depending on the processor's rounding, and the wrong one spins the hero around.
	/// </summary>
	private void PlayDeadpanGlance(float deltaDegrees)
	{
		_heroTurnTween?.Kill();
		Callable turn = Callable.From<float>(degrees => Hero.Rotation = new Vector3(0f, _baseYaw + Mathf.DegToRad(degrees), 0f));
		_heroTurnTween = CreateTween().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
		_heroTurnTween.TweenMethod(turn, 0f, deltaDegrees, 0.45f);
		_heroTurnTween.TweenInterval(0.75);
		_heroTurnTween.TweenMethod(turn, deltaDegrees, 0f, 0.45f);
	}

	private void PlayTremor()
	{
		_tremorTween?.Kill();
		_tremorTween = CreateTween();
		Vector3[] offsets =
		[
			new(0.08f, -0.05f, 0.04f),
			new(-0.09f, 0.06f, -0.05f),
			new(0.06f, -0.04f, 0.04f),
			new(-0.04f, 0.02f, -0.03f),
			Vector3.Zero,
		];
		foreach (Vector3 offset in offsets)
		{
			Vector3 next = offset;
			_tremorTween.TweenCallback(Callable.From(() =>
			{
				_shakeOffset = next;
				ApplyCamera(_camProgress);
			}));
			_tremorTween.TweenInterval(0.08);
		}
	}

	private void PlayLightFlood(float beatDuration)
	{
		_lightFloodTween?.Kill();
		float rampDuration = Mathf.Clamp(beatDuration * 0.72f, 0.25f, 2.3f);
		_lightFloodTween = CreateTween().SetParallel(true).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);

		if (Lighting != null)
		{
			Lighting.FillScale = MontageDarkFillScale;
			_lightFloodTween.TweenProperty(Lighting, "FillScale", MontageBrightFillScale, rampDuration);
		}
		if (HealingWaveLight != null)
		{
			HealingWaveLight.Visible = true;
			HealingWaveLight.LightEnergy = 0f;
			HealingWaveLight.GlobalPosition = _stand + _stageBasis * new Vector3(0f, 2.2f, -5.2f);
			_lightFloodTween.TweenProperty(HealingWaveLight, "global_position", _stand + _stageBasis * new Vector3(0f, 4.0f, 4.2f), rampDuration);

			Tween energySeq = CreateTween();
			energySeq.TweenProperty(HealingWaveLight, "light_energy", 2.8f, rampDuration * 0.45f)
				.SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
			energySeq.TweenProperty(HealingWaveLight, "light_energy", 0.8f, rampDuration * 0.65f);
		}
	}

	private void StartHealingWisps(float duration, bool fromStairwell)
	{
		if (_vfxRoot == null || _ribbonRig == null)
		{
			return;
		}

		_vfxElapsed = 0f;
		_vfxDuration = Mathf.Max(0.25f, duration);
		_wispsActive = true;
		_wispsFromStairwell = fromStairwell;
		_ribbonRig.SetActive(true);
		SetProcess(true);
		UpdateHealingWisps();
	}

	private void StartFallingRocks(float duration)
	{
		if (_vfxRoot == null || _debrisBurst == null)
		{
			return;
		}

		_vfxElapsed = 0f;
		_vfxDuration = Mathf.Max(0.25f, duration);
		_rocksActive = true;
		_debrisBurst.BeginBurst();

		var rng = new RandomNumberGenerator { Seed = 0x5EED42u + _activeSeed };
		for (int i = 0; i < _debrisBurst.Count; i++)
		{
			float scale = rng.RandfRange(0.75f, 1.30f);
			_debrisBurst.ConfigurePiece(i, new FacetedDebrisBurst.SpawnPiece
			{
				Position = new Vector3(
					rng.RandfRange(-3.6f, 3.6f),
					rng.RandfRange(5.2f, 8.2f),
					rng.RandfRange(-4.2f, 2.4f)),
				Rotation = new Vector3(rng.RandfRange(0f, Mathf.Tau), rng.RandfRange(0f, Mathf.Tau), rng.RandfRange(0f, Mathf.Tau)),
				Velocity = new Vector3(rng.RandfRange(-0.9f, 0.9f), rng.RandfRange(-1.5f, 0f), rng.RandfRange(-0.8f, 1.1f)),
				AngularVelocity = new Vector3(rng.RandfRange(-5f, 5f), rng.RandfRange(-5f, 5f), rng.RandfRange(-5f, 5f)),
				Scale = scale,
				Delay = i * 0.08f,
				FloorHeight = 0.18f * scale,
				MaterialIndex = 0,
			});
		}

		SetProcess(true);
	}

	private void UpdateHealingWisps()
	{
		if (Camera == null || _vfxRoot == null || _ribbonRig == null)
		{
			return;
		}

		float progress = Mathf.Clamp(_vfxElapsed / _vfxDuration, 0f, 1f);
		float fadeIn = Mathf.Clamp(_vfxElapsed / 0.18f, 0f, 1f);
		float fadeOut = progress < 0.82f ? 1f : Mathf.Clamp((1f - progress) / 0.18f, 0f, 1f);
		float alpha = fadeIn * fadeOut;

		Vector3 camLocal = _vfxRoot.ToLocal(Camera.GlobalPosition);
		_ribbonRig.Update(camLocal, _vfxElapsed, alpha, _sampleWispPos, _updateWispLight);
	}

	private Vector3 SampleMontageWispPosition(int index, float sampleElapsed)
	{
		ref readonly HealingWispProfile wisp = ref _wispProfiles[index];
		float travelSpan = Mathf.Max(0.4f, _vfxDuration * 0.72f);
		float u = Mathf.Clamp((sampleElapsed - wisp.Delay) / travelSpan, 0f, 1f);

		if (_wispsFromStairwell)
		{
			float spiral = wisp.Phase + wisp.Direction * (u * 8.5f + sampleElapsed * 1.6f);
			float radius = Mathf.Lerp(0.45f, 1.95f, Mathf.Sin(u * Mathf.Pi * 0.85f));
			return new Vector3(
				Mathf.Cos(spiral) * radius,
				Mathf.Lerp(-1.55f, 7.8f, u),
				Mathf.Lerp(-3.8f, -1.2f, u) + Mathf.Sin(spiral) * radius * 0.5f);
		}

		float helix = wisp.Phase + wisp.Direction * (u * 7.2f + sampleElapsed * 1.3f);
		float swell = Mathf.Lerp(0.75f, wisp.OrbitRadius, Mathf.Sin(u * Mathf.Pi));
		return new Vector3(
			Mathf.Cos(helix) * swell,
			Mathf.Max(0.55f, Mathf.Lerp(0.95f, 4.6f, Mathf.Pow(u, 0.85f)) + Mathf.Sin(helix) * 0.75f),
			Mathf.Lerp(-6.0f, 5.8f, u));
	}

	private void UpdateMontageWispLight(int index, OmniLight3D light, float alpha)
	{
		float travelSpan = Mathf.Max(0.4f, _vfxDuration * 0.72f);
		float peakLightEnergy = _wispsFromStairwell ? 2f : 3.2f;
		ref readonly HealingWispProfile wisp = ref _wispProfiles[index];
		float u = Mathf.Clamp((_vfxElapsed - wisp.Delay) / travelSpan, 0f, 1f);
		float active = u > 0.01f && u < 0.99f ? Mathf.Sin(u * Mathf.Pi) : 0f;
		float pulse = 0.85f + 0.15f * Mathf.Sin(_vfxElapsed * 7.0f + wisp.Phase);
		light.LightEnergy = peakLightEnergy * active * pulse * alpha;
	}

	private void UpdateFallingRocks(float dt)
	{
		float fadeAlpha = _vfxElapsed < _vfxDuration - 0.30f
			? 1f
			: Mathf.Clamp((_vfxDuration - _vfxElapsed) / 0.30f, 0f, 1f);
		_debrisBurst?.Update(dt, _vfxElapsed, fadeAlpha);
	}

	private void StopHealingEffects()
	{
		_wispsActive = false;
		_rocksActive = false;
		SetProcess(false);
		_lightFloodTween?.Kill();
		if (HealingWaveLight != null)
		{
			HealingWaveLight.Visible = false;
			HealingWaveLight.LightEnergy = 0f;
		}
		_ribbonRig?.SetActive(false);
		_debrisBurst?.Hide();
	}

	private void BuildHealingVfxRig()
	{
		_vfxRoot = new Node3D { Name = "HealingVfxRoot" };
		AddChild(_vfxRoot);

		if (WispRibbonShader != null)
		{
			const int count = 14;
			_wispProfiles = new HealingWispProfile[count];
			var configs = new WispRibbonRig.SlotConfig[count];
			for (int i = 0; i < count; i++)
			{
				OmniLight3D light = null;
				if (i % 2 == 0 && i < 12)
				{
					light = new OmniLight3D
					{
						Name = $"HealingWispLight_{i}",
						Visible = false,
						LightColor = (i / 2) % 2 == 0 ? CyanWispLightColor : GoldWispLightColor,
						LightEnergy = 0f,
						OmniRange = 18.0f,
						OmniAttenuation = 1.35f,
						ShadowEnabled = i < 4,
					};
				}

				_wispProfiles[i] = new HealingWispProfile
				{
					Phase = i * (Mathf.Tau / count),
					Direction = i % 2 == 0 ? 1f : -1f,
					OrbitRadius = 1.65f + (i % 4) * 0.48f,
					Delay = (i / 7) * 0.52f + (i % 7) * 0.07f,
				};
				configs[i] = new WispRibbonRig.SlotConfig(
					phaseSeed: (float)i / count,
					width: 0.11f + (i % 3) * 0.03f,
					isGold: i % 2 == 1,
					light: light);
			}

			_ribbonRig = new WispRibbonRig(
				_vfxRoot,
				WispRibbonShader,
				WispNoiseTexture,
				CyanWispRamp,
				GoldWispRamp,
				WispFlareTexture,
				WispCoreColor,
				new Vector2(0.28f, 0.28f),
				cyanBrightness: 1.75f,
				goldBrightness: 1.65f,
				headStartScale: 0.14f,
				samples: RibbonSamples,
				ribbonWindowSeconds: RibbonWindowSeconds,
				namePrefix: "HealingWisp",
				configs);
		}

		(Vector3, int)[] rockShapes =
		[
			(new Vector3(0.26f, 0.22f, 0.28f), 11),
			(new Vector3(0.18f, 0.18f, 0.20f), 22),
			(new Vector3(0.32f, 0.24f, 0.26f), 33),
			(new Vector3(0.14f, 0.16f, 0.14f), 44),
		];
		var rockMat = new StandardMaterial3D
		{
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			AlbedoColor = RubbleColor,
			Roughness = 0.88f,
		};
		_debrisBurst = new FacetedDebrisBurst(
			_vfxRoot,
			count: 14,
			rockShapes,
			[rockMat],
			gravity: 14.5f,
			bounceFactor: 0.34f,
			horizDamping: 0.62f,
			angularDamping: 0.55f,
			settleThreshold: 0.35f,
			namePrefix: "MontageRock");
	}

	private void KillActiveTweens()
	{
		_cameraTween?.Kill();
		_heroMoveTween?.Kill();
		_heroTurnTween?.Kill();
		_eyeCueTween?.Kill();
		_tremorTween?.Kill();
		_lightFloodTween?.Kill();
		_heroDarknessTween?.Kill();
		_shakeOffset = Vector3.Zero;
	}

	private void RestoreHeroLightEnergy()
	{
		if (HeroLight is not PlayerLight playerLight || playerLight.Light == null || playerLight.Highlight == null)
		{
			return;
		}

		if (_heroLightBaseEnergy < 0f)
		{
			_heroLightBaseEnergy = playerLight.Light.Energy;
			_heroHighlightBaseEnergy = playerLight.Highlight.LightEnergy;
		}
		playerLight.Light.Energy = _heroLightBaseEnergy;
		playerLight.Highlight.LightEnergy = _heroHighlightBaseEnergy;
	}
}