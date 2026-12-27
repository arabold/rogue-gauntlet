using System.Linq;
using Godot;

/// <summary>
/// Live 3D Garrison Descent Hall diorama for <see cref="CutscenePlayer"/>. Assembles a grand pillared hall with a
/// sunken descending staircase, driving sweeping perspective camera moves, shallow DOF bokeh, dramatic shadows,
/// volumetric morning sun shafts, and deadpan hero stage cues.
/// </summary>
public partial class CutsceneStage : Node3D, ILitWorld
{
	[Export] public WorldLighting Lighting { get; set; }
	[Export] public RoomType RoomType { get; set; }
	[Export] public WorldTag Look { get; set; }
	[Export] public ulong Seed { get; set; } = 17;
	[Export] public Camera3D Camera { get; set; }
	[Export] public HeroShowcase Hero { get; set; }
	[Export] public Node3D HeroLight { get; set; }
	[Export] public Node3D Embers { get; set; }
	[Export] public Node3D Sunbeams { get; set; }
	[Export] public Node3D SunShafts { get; set; }
	[Export] public DirectionalLight3D OpeningRimLight { get; set; }
	[Export] public OmniLight3D AbyssLight { get; set; }
	[Export] public DirectionalLight3D DawnSunLight { get; set; }
	[Export(PropertyHint.Range, "0.05,2,0.05")] public float OpeningFillScale { get; set; } = 0.25f;
	[Export(PropertyHint.Range, "0.05,2,0.05")] public float DawnFillScale { get; set; } = 0.65f;

	public bool IsDawnMood { get; private set; }
	public Room AssembledRoom { get; private set; }

	private Vector3 _stand;
	private Basis _stageBasis = Basis.Identity;
	private float _baseYaw;
	private CameraAttributesPractical _cameraAttributes;
	private Tween _cameraTween;
	private Tween _heroMoveTween;
	private Tween _heroTurnTween;
	private Tween _tremorTween;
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

	public override void _Ready()
	{
		if (Camera?.Attributes is CameraAttributesPractical practical)
		{
			_cameraAttributes = (CameraAttributesPractical)practical.Duplicate();
			Camera.Attributes = _cameraAttributes;
		}
	}

	/// <summary>Assembles the Garrison descent hall, configures Opening vs. Dawn chiaroscuro lighting, and stages <see cref="Hero"/>.</summary>
	public void Configure(CharacterClass characterClass, Inventory inventory, bool isDawn, bool hideWeapons = false)
	{
		if (RoomType == null || Camera == null || Hero == null)
		{
			GD.PushError($"{Name}: assign RoomType, Camera, and Hero.");
			return;
		}

		IsDawnMood = isDawn;
		KillActiveTweens();

		if (GodotObject.IsInstanceValid(AssembledRoom))
		{
			RemoveChild(AssembledRoom);
			AssembledRoom.QueueFree();
		}

		ResourceCacheGuard.Settle();
		AssembledRoom = RoomAssembler.Assemble(RoomType, Seed, Look);
		AddChild(AssembledRoom);

		DisableTransitions(AssembledRoom);
		ResolveStageFrame(AssembledRoom);

		foreach (LightFixture fixture in AssembledRoom.FindChildren("*", "", true, false).OfType<LightFixture>())
		{
			fixture.IsLit = !isDawn;
		}

		if (Lighting != null)
		{
			Lighting.IsDark = false;
			Lighting.FillScale = isDawn ? DawnFillScale : OpeningFillScale;
		}
		if (OpeningRimLight != null)
		{
			OpeningRimLight.Visible = !isDawn;
			OpeningRimLight.GlobalBasis = _stageBasis * new Basis(Vector3.Up, Mathf.DegToRad(-145f)) * new Basis(Vector3.Right, Mathf.DegToRad(-32f));
		}
		if (AbyssLight != null)
		{
			AbyssLight.Visible = !isDawn;
			AbyssLight.GlobalPosition = _stand + _stageBasis * new Vector3(0f, -2.0f, -3.6f);
		}
		if (DawnSunLight != null)
		{
			DawnSunLight.Visible = isDawn;
			DawnSunLight.GlobalBasis = _stageBasis * new Basis(Vector3.Up, Mathf.DegToRad(34f)) * new Basis(Vector3.Right, Mathf.DegToRad(-26f));
		}
		if (SunShafts != null)
		{
			SunShafts.Visible = isDawn;
			SunShafts.GlobalTransform = new Transform3D(_stageBasis, _stand);
		}
		if (Sunbeams != null)
		{
			Sunbeams.Visible = isDawn;
			Sunbeams.GlobalPosition = _stand + _stageBasis * new Vector3(0f, 1.8f, 0.8f);
		}
		if (Embers != null)
		{
			Embers.Visible = !isDawn;
			Embers.GlobalPosition = _stand + _stageBasis * new Vector3(0f, 1.6f, -1.5f);
		}

		// Local 0° yaw faces down into the stairwell (-_stageBasis.Z); 180° faces back out into the hall (+_stageBasis.Z).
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
				showcaseInventory = WithoutHeldGear(showcaseInventory);
			}
			Hero.Show(characterClass, showcaseInventory);
			Hero.PlayIdlePose();
		}
	}

	private static Inventory WithoutHeldGear(Inventory source)
	{
		var filtered = new Inventory { Pack = source.Pack, BaseCapacity = source.BaseCapacity };
		foreach (var pair in source.EquippedItems)
		{
			if (pair.Key is EquipmentSlot.WeaponHand or EquipmentSlot.ShieldHand || pair.Value?.Item == null)
			{
				continue;
			}

			var slotCopy = new InventoryItemSlot { Item = pair.Value.Item, Quantity = pair.Value.Quantity };
			if (!filtered.Items.Contains(slotCopy))
			{
				filtered.Items.Add(slotCopy);
			}
			filtered.EquippedItems[pair.Key] = slotCopy;
		}
		return filtered;
	}

	/// <summary>Applies moving perspective framing, animation clip, hero motion, and parody cues for <paramref name="beat"/>.</summary>
	public void ApplyBeat(CutsceneBeat beat, bool immediate)
	{
		if (beat == null)
		{
			return;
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

		if (!beat.HeroClip.IsEmpty)
		{
			Hero.PlayClip(beat.HeroClip, beat.LoopHeroClip);
		}
		if (beat.HeroMoveOffset != Vector3.Zero)
		{
			MoveHero(beat.HeroMoveOffset, beat.HeroMoveSeconds);
		}
		if (!Mathf.IsZeroApprox(beat.HeroTurnDeltaDegrees))
		{
			PlayDeadpanGlance(beat.HeroTurnDeltaDegrees);
		}
		if (beat.TriggerTremor)
		{
			PlayTremor();
		}
	}

	private void ResolveStageFrame(Room room)
	{
		Node stairsRoot = room.FindChildren("*", "", true, false)
			.OfType<LevelTransitionTrigger>()
			.FirstOrDefault()
			?.GetParent();
		if (stairsRoot is Node3D stairs3D)
		{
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

		PlayerSpawnPoint arrival = room.FindChildren("*", "", true, false).OfType<PlayerSpawnPoint>().FirstOrDefault();
		_stand = (arrival?.Landing ?? arrival)?.GlobalPosition ?? Vector3.Zero;
		_stageBasis = Basis.Identity;
	}

	private static void DisableTransitions(Room room)
	{
		foreach (Area3D area in room.FindChildren("*", "", true, false).OfType<LevelTransitionTrigger>())
		{
			area.Monitoring = false;
			area.Monitorable = false;
			area.QueueFree();
		}
	}

	private float YawForStageAngle(float degreesRelativeToDescent)
	{
		Vector3 downDir = -_stageBasis.Z;
		float descentYaw = Mathf.Atan2(downDir.X, downDir.Z);
		return descentYaw + Mathf.DegToRad(degreesRelativeToDescent);
	}

	private void TransitionCamera(CutsceneBeat beat, bool immediate)
	{
		Vector3 currentPosOffset = _stageBasis.Inverse() * (Camera.GlobalPosition - _stand);
		Vector3 endCamAtProgress1 = EvaluateCamOffset();

		_camStartOffset = (immediate || beat.CutToStart) ? beat.StartOffset : currentPosOffset;
		_camEndOffset = beat.EndOffset;
		_camStartLookAt = (immediate || beat.CutToStart) ? beat.StartLookAtOffset : _camStartLookAt.Lerp(_camEndLookAt, _camProgress);
		_camEndLookAt = beat.EndLookAtOffset;
		_camStartFov = (immediate || beat.CutToStart) ? beat.StartFov : Camera.Fov;
		_camEndFov = beat.EndFov;
		_camOrbitDeg = beat.OrbitDegrees;
		_dofBlurAmount = beat.DofBlurAmount;
		_dofFarTransition = beat.DofFarTransition;

		_cameraTween?.Kill();
		float tweenTime = immediate ? 0f : beat.CameraTweenSeconds;
		if (tweenTime <= 0f)
		{
			_camProgress = 1f;
			ApplyCamera(1f);
			Camera.ResetPhysicsInterpolation();
			return;
		}

		_camProgress = 0f;
		ApplyCamera(0f);
		if (beat.CutToStart)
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

		Vector3 dir = worldLook - worldPos;
		if (dir.LengthSquared() < 0.0001f)
		{
			dir = -_stageBasis.Z;
		}

		Camera.Projection = Camera3D.ProjectionType.Perspective;
		Camera.Fov = Mathf.Clamp(Mathf.Lerp(_camStartFov, _camEndFov, t), 15f, 100f);
		Basis basis = Transform3D.Identity.LookingAt(dir.Normalized(), Vector3.Up).Basis;
		Camera.GlobalTransform = new Transform3D(basis, worldPos);

		if (_cameraAttributes != null)
		{
			float subjectDist = worldPos.DistanceTo(worldLook);
			_cameraAttributes.DofBlurNearEnabled = false;
			_cameraAttributes.DofBlurFarEnabled = _dofBlurAmount > 0.005f;
			_cameraAttributes.DofBlurAmount = _dofBlurAmount;
			_cameraAttributes.DofBlurFarDistance = subjectDist + 1.8f;
			_cameraAttributes.DofBlurFarTransition = _dofFarTransition;
		}
	}

	private void MoveHero(Vector3 stageOffset, float seconds)
	{
		_heroMoveTween?.Kill();
		Vector3 startPos = Hero.GlobalPosition;
		Vector3 endPos = startPos + _stageBasis * stageOffset;
		if (seconds <= 0f)
		{
			Hero.GlobalPosition = endPos;
			if (HeroLight != null) HeroLight.GlobalPosition = endPos;
			return;
		}

		_heroMoveTween = CreateTween().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
		_heroMoveTween.TweenMethod(Callable.From<float>(t =>
		{
			Vector3 pos = startPos.Lerp(endPos, t);
			Hero.GlobalPosition = pos;
			if (HeroLight != null) HeroLight.GlobalPosition = pos;
		}), 0f, 1f, seconds);
	}

	private void PlayDeadpanGlance(float deltaDegrees)
	{
		_heroTurnTween?.Kill();
		float baseDeg = Mathf.RadToDeg(_baseYaw);
		_heroTurnTween = CreateTween().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
		_heroTurnTween.TweenProperty(Hero, "rotation_degrees:y", baseDeg + deltaDegrees, 0.45f);
		_heroTurnTween.TweenInterval(0.75);
		_heroTurnTween.TweenProperty(Hero, "rotation_degrees:y", baseDeg, 0.45f);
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

	private void KillActiveTweens()
	{
		_cameraTween?.Kill();
		_heroMoveTween?.Kill();
		_heroTurnTween?.Kill();
		_tremorTween?.Kill();
		_shakeOffset = Vector3.Zero;
	}
}
