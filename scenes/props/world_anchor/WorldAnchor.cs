using System.Linq;
using Godot;

/// <summary>
/// The World-Anchor capstan in Depth 25's Anchor Chamber. Sealed until the Horned Demon falls; interacting with it
/// after the kill triggers the hero's default weapon swing, shatters the Crystal Keystone in a cyan-gold flash,
/// spins the capstan free, unleashes spiraling light wisps upward, cools the magma well, and ends the run in victory.
/// </summary>
[GlobalClass]
public partial class WorldAnchor : Node3D, IProgressionAnchor
{
	private bool _isShattered;
	private Level _level;
	private Tween _shatterTween;
	private Tween _climaxTimeline;
	private Tween _poseTween;
	private Material[] _capstanOrthoFadeMaterials;

	[Export] public InteractiveComponent Interactive { get; set; }
	[Export] public Node3D CrystalCore { get; set; }
	[Export] public Node3D CapstanHead { get; set; }
	[Export] public MeshInstance3D MagmaMesh { get; set; }
	[Export] public OmniLight3D CoreLight { get; set; }
	[Export] public OmniLight3D MagmaLight { get; set; }
	[Export] public WorldAnchorClimaxVfx ClimaxVfx { get; set; }
	[Export] public string InteractLabel { get; set; } = "Shatter World-Anchor";
	[Export] public string SealedLabel { get; set; } = "Defeat the Horned Demon";
	[Export(PropertyHint.Range, "0,5,0.05")] public float InteractDuration { get; set; } = 0.6f;
	[Export(PropertyHint.Range, "0.5,8,0.1")] public float InteractionRange { get; set; } = 3.8f;
	[Export(PropertyHint.Range, "0.1,1.0,0.02")] public float ContactDelaySeconds { get; set; } = 0.32f;
	[Export(PropertyHint.Range, "0,3,0.05")] public float ShakeStrength { get; set; } = 0.85f;
	[Export(PropertyHint.Range, "1,40,0.5")] public float ShakeRadius { get; set; } = 22f;
	/// <summary>
	/// The crystal bursting and its pieces and light, a Story cue that rings on into the ending's first picture, whose
	/// soundtrack continues it.
	/// </summary>
	[Export] public SoundCueProfile ShatterCue { get; set; }
	[Export] public Color CooledMagmaColor { get; set; } = Colors.DimGray;
	[Export] public StringName FallbackSwingClip { get; set; } = "1H_Melee_Attack_Chop";
	[Export] public StringName VictoryPoseClip { get; set; } = "Cheer";

	[Export]
	public bool IsShattered
	{
		get => _isShattered;
		set
		{
			_isShattered = value;
			if (IsNodeReady())
			{
				ApplyVisualState(animate: false);
			}
		}
	}

	public override void _EnterTree() => _level = this.GetAncestorOrNull<Level>();

	public override void _Ready()
	{
		if (Interactive == null)
		{
			GD.PushError($"{Name}: WorldAnchor requires an assigned Interactive component.");
			return;
		}

		Interactive.OfferProvider = GetOffer;
		Interactive.CommitHandler = OnCommit;
		if (CapstanHead is MeshInstance3D { Mesh: { } capstanMesh } capstanNode)
		{
			_capstanOrthoFadeMaterials = new Material[capstanMesh.GetSurfaceCount()];
			for (int s = 0; s < _capstanOrthoFadeMaterials.Length; s++)
			{
				_capstanOrthoFadeMaterials[s] = capstanNode.GetSurfaceOverrideMaterial(s);
			}
		}
		ApplyVisualState(animate: false);
	}

	private bool IsAnchorUnlocked() =>
		_level?.Encounters is not { GatekeeperId: { Length: > 0 } id } || _level.Run?.IsCleared(id) != false;

	private InteractionOffer GetOffer(ActorInteractionContext actor)
	{
		if (_isShattered)
		{
			return InteractionOffer.None;
		}

		bool unlocked = IsAnchorUnlocked();
		return new InteractionOffer(
			Interactive,
			"shatter_world_anchor",
			unlocked ? InteractLabel : SealedLabel,
			InteractDuration,
			InteractionRange,
			InteractionPermission.None,
			Interactive.StateRevision,
			IsBlocked: !unlocked);
	}

	private InteractionCommitResult OnCommit(InteractionReservation reservation, ActorInteractionContext actor)
	{
		if (_isShattered || actor.Actor is not Player player || !IsAnchorUnlocked())
		{
			return InteractionCommitResult.TargetInvalidated;
		}

		_isShattered = true;
		if (Interactive != null)
		{
			Interactive.IsInteractive = false;
		}

		BeginClimaxSequence(player);
		SignalBus.EmitRunVictory(player);
		return InteractionCommitResult.Success;
	}

	private void BeginClimaxSequence(Player player)
	{
		SetCapstanOverheadFade(false);
		LockPlayerForClimax(player);

		GameCameraRig cameraRig = GameCameraRig.Of(this);
		Vector3 forward = GlobalTransform.Basis.Z.Normalized();
		Vector3 right = GlobalTransform.Basis.X.Normalized();
		cameraRig?.TransitionToCinematicPerspective(
			GlobalPosition + forward * 5.75f + right * 3.15f + Vector3.Up * 1.72f,
			GlobalPosition + forward * 6.25f + right * 3.45f + Vector3.Up * 1.92f,
			GlobalPosition + forward * 4.55f + Vector3.Up * 1.18f,
			GlobalPosition + forward * 4.45f + Vector3.Up * 1.25f,
			startFov: 48f,
			endFov: 44f,
			durationSeconds: 1.35f);

		float contactDelay = PlayHeroSwing(player);
		float beat2Delay = Mathf.Max(0.25f, 1.45f - contactDelay);
		_climaxTimeline?.Kill();
		_climaxTimeline = CreateTween();
		_climaxTimeline.TweenInterval(contactDelay);
		_climaxTimeline.TweenCallback(Callable.From(() => TriggerImpact(player)));
		_climaxTimeline.TweenInterval(beat2Delay);
		_climaxTimeline.TweenCallback(Callable.From(() => BeginVortexBeat(player, cameraRig)));
	}

	private void BeginVortexBeat(Player player, GameCameraRig cameraRig)
	{
		PlayVictoryPose(player);
		if (cameraRig == null || !GodotObject.IsInstanceValid(cameraRig))
		{
			return;
		}

		Vector3 forward = GlobalTransform.Basis.Z.Normalized();
		Vector3 right = GlobalTransform.Basis.X.Normalized();
		cameraRig.TransitionToCinematicPerspective(
			GlobalPosition + forward * 10.6f + right * 6.4f + Vector3.Up * 2.8f,
			GlobalPosition + forward * 10.8f - right * 6.4f + Vector3.Up * 3.8f,
			GlobalPosition + forward * 1.8f + Vector3.Up * 3.8f,
			GlobalPosition + forward * 0.8f + Vector3.Up * 5.2f,
			startFov: 68f,
			endFov: 74f,
			durationSeconds: 3.4f);
	}

	private void LockPlayerForClimax(Player player)
	{
		player.PointerController?.CancelOrder(clearHolds: true);
		player.ActionGate?.Disable();
		player.InputController?.RequireFreshInput();
		player.InputController?.SetPhysicsProcess(false);
		player.PointerController?.SetPhysicsProcess(false);
		if (player.InputComponent != null)
		{
			player.InputComponent.DeviceEnabled = false;
			player.InputComponent.InputDirection = Vector3.Zero;
			player.InputComponent.SetPhysicsProcess(false);
		}
		if (player.MovementComponent != null)
		{
			player.MovementComponent.HaltLocomotion();
			player.MovementComponent.SetPhysicsProcess(false);
		}
		player.SetPhysicsProcess(false);
		if (player.HurtBoxComponent != null)
		{
			player.HurtBoxComponent.Invulnerable = true;
		}
		if (GodotObject.IsInstanceValid(player))
		{
			Vector3 forward = GlobalTransform.Basis.Z.Normalized();
			player.GlobalPosition = GlobalPosition + forward * 5.18f + Vector3.Up * 0.24f;
			if (player.MovementComponent != null)
			{
				player.MovementComponent.SnapLookAtDirection(-forward);
			}
			else
			{
				player.LookAt(player.GlobalPosition - forward, Vector3.Up);
			}
			player.ResetPhysicsInterpolation();
		}
	}

	private float PlayHeroSwing(Player player)
	{
		CombatAnimationComponent anim = player.AttackController?.AnimationComponent;
		if (anim == null)
		{
			return ContactDelaySeconds;
		}

		Weapon weapon = player.Inventory?.EquippedWeapon;
		if (weapon != null && anim.TryResolve(weapon.AttackStyle, out AttackPlayback playback))
		{
			DrivePose(anim, playback.Clip, blend: 0.08, loop: false, durationSeconds: playback.ClipLength);
			float contactSeconds = playback.ContactStart > 0f
				? playback.ContactStart * (float)playback.ClipLength
				: ContactDelaySeconds;
			return Mathf.Clamp(contactSeconds, 0.18f, 0.45f);
		}

		DrivePose(anim, FallbackSwingClip, blend: 0.08, loop: false, durationSeconds: 0.85);
		return ContactDelaySeconds;
	}

	private void TriggerImpact(Player player)
	{
		SignalBus.EmitStorySoundEmitted(ShatterCue, this);
		ApplyVisualState(animate: true);

		var impulse = new CameraImpulseRequest(ShakeStrength, ShakeRadius, GlobalPosition, 0.03f, 0.12f, 0.45f);
		SignalBus.EmitCameraImpulseRequested(in impulse);

		Vector3 burstOrigin = CrystalCore is MeshInstance3D crystalMesh
			? ToLocal(crystalMesh.GlobalTransform * crystalMesh.GetAabb().GetCenter()) + new Vector3(0f, 0.04f, 0.34f)
			: (CrystalCore?.Position ?? Vector3.Zero) + new Vector3(0f, 1.20f, 4.26f);
		ClimaxVfx?.PlayRelease(burstOrigin, GodotObject.IsInstanceValid(player) ? player : null);
	}

	private void PlayVictoryPose(Player player)
	{
		if (!GodotObject.IsInstanceValid(player))
		{
			return;
		}

		CombatAnimationComponent anim = player.AttackController?.AnimationComponent;
		if (anim != null)
		{
			DrivePose(anim, VictoryPoseClip, blend: 0.15, loop: true, durationSeconds: 4.5);
		}
	}

	private void DrivePose(CombatAnimationComponent anim, StringName clip, double blend, bool loop, double durationSeconds)
	{
		if (!anim.BeginPose(this, clip, blend, loop))
		{
			return;
		}

		double length = anim.PoseLength(this);
		double span = loop ? durationSeconds : (length > 0 ? length : durationSeconds);
		_poseTween?.Kill();
		_poseTween = CreateTween();
		_poseTween.TweenMethod(Callable.From<float>(t =>
		{
			if (GodotObject.IsInstanceValid(anim))
			{
				anim.SamplePose(this, t);
			}
		}), 0f, (float)span, (float)span);
	}

	private void ApplyVisualState(bool animate)
	{
		if (Interactive != null)
		{
			Interactive.IsInteractive = !_isShattered;
		}
		if (CrystalCore != null)
		{
			CrystalCore.Visible = !_isShattered;
		}
		SetCapstanOverheadFade(!_isShattered);

		_shatterTween?.Kill();
		if (_isShattered && animate)
		{
			_shatterTween = CreateTween().SetParallel(true);
			if (CapstanHead != null)
			{
				_shatterTween.TweenProperty(CapstanHead, "rotation_degrees:y", CapstanHead.RotationDegrees.Y + 900f, 2.4f)
					.SetTrans(Tween.TransitionType.Quad)
					.SetEase(Tween.EaseType.Out);
				_shatterTween.TweenProperty(CapstanHead, "position:y", CapstanHead.Position.Y - 0.32f, 0.4f)
					.SetTrans(Tween.TransitionType.Bounce)
					.SetEase(Tween.EaseType.Out);
			}
			if (CoreLight != null)
			{
				_shatterTween.TweenProperty(CoreLight, "light_energy", 0f, 0.12f);
			}
			if (MagmaLight != null)
			{
				_shatterTween.TweenProperty(MagmaLight, "light_energy", 0f, 1.6f);
			}
			CoolMagma(animate: true);
		}
		else
		{
			if (CoreLight != null)
			{
				CoreLight.LightEnergy = _isShattered ? 0f : 5.0f;
			}
			if (MagmaLight != null)
			{
				MagmaLight.LightEnergy = _isShattered ? 0f : 3.6f;
			}
			if (_isShattered)
			{
				CoolMagma(animate: false);
			}
		}
	}

	private void SetCapstanOverheadFade(bool enabled)
	{
		if (CapstanHead is not MeshInstance3D capstanNode || _capstanOrthoFadeMaterials == null)
		{
			return;
		}

		for (int s = 0; s < _capstanOrthoFadeMaterials.Length; s++)
		{
			capstanNode.SetSurfaceOverrideMaterial(s, enabled ? _capstanOrthoFadeMaterials[s] : null);
		}

		if (!enabled && _level?.FindChildren("*", nameof(DungeonSurfaceFinish), true, false).OfType<DungeonSurfaceFinish>().FirstOrDefault() is { } finish)
		{
			finish.Apply(capstanNode);
		}
	}

	private void CoolMagma(bool animate)
	{
		if (MagmaMesh == null)
		{
			return;
		}

		Material active = MagmaMesh.GetActiveMaterial(0);
		if (active == null)
		{
			return;
		}

		var cooled = active.Duplicate() as StandardMaterial3D;
		if (cooled == null)
		{
			return;
		}

		MagmaMesh.SetSurfaceOverrideMaterial(0, cooled);
		if (!animate)
		{
			cooled.AlbedoColor = CooledMagmaColor;
			cooled.EmissionEnabled = false;
			cooled.EmissionEnergyMultiplier = 0f;
			return;
		}

		_shatterTween.TweenProperty(cooled, "albedo_color", CooledMagmaColor, 2.2f);
		_shatterTween.TweenProperty(cooled, "emission_energy_multiplier", 0f, 1.8f);
	}
}
