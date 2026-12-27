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
		SignalBus.EmitPlayerStatusMessage("The World-Anchor shatters! The stolen light of six ages surges upward.");
		SignalBus.EmitRunVictory(player);
		return InteractionCommitResult.Success;
	}

	private void BeginClimaxSequence(Player player)
	{
		LockPlayerForClimax(player);

		GameCameraRig cameraRig = GetTree()?.CurrentScene?.FindChildren("*", nameof(GameCameraRig), true, false)
			.OfType<GameCameraRig>()
			.FirstOrDefault();
		if (cameraRig != null)
		{
			Vector3 forward = GlobalTransform.Basis.Z.Normalized();
			Vector3 right = GlobalTransform.Basis.X.Normalized();
			Vector3 startPos = GlobalPosition + forward * 10.6f + right * 6.4f + Vector3.Up * 2.8f;
			Vector3 endPos = GlobalPosition + forward * 10.8f - right * 6.4f + Vector3.Up * 3.8f;
			Vector3 startLookAt = GlobalPosition + forward * 1.8f + Vector3.Up * 3.8f;
			Vector3 endLookAt = GlobalPosition + forward * 0.8f + Vector3.Up * 5.2f;
			cameraRig.TransitionToCinematicPerspective(
				startPos,
				endPos,
				startLookAt,
				endLookAt,
				startFov: 68f,
				endFov: 74f,
				durationSeconds: 3.4f);
		}

		float contactDelay = PlayHeroSwing(player);
		_climaxTimeline?.Kill();
		_climaxTimeline = CreateTween();
		_climaxTimeline.TweenInterval(contactDelay);
		_climaxTimeline.TweenCallback(Callable.From(() => TriggerImpact(player)));
		_climaxTimeline.TweenInterval(0.65);
		_climaxTimeline.TweenCallback(Callable.From(() => PlayVictoryPose(player)));
	}

	private static void LockPlayerForClimax(Player player)
	{
		player.PointerController?.CancelOrder(clearHolds: true);
		player.ActionGate?.CancelCurrent(ActionInterruptReason.Invalidated);
		player.InputController?.SetPhysicsProcess(false);
		player.PointerController?.SetPhysicsProcess(false);
		player.InputComponent?.SetPhysicsProcess(false);
		player.MovementComponent?.Stop();
		if (player.HurtBoxComponent != null)
		{
			player.HurtBoxComponent.Invulnerable = true;
		}
		if (player.MovementComponent != null && GodotObject.IsInstanceValid(player))
		{
			Vector3 toAnchor = (player.GetAncestorOrNull<Level>()?.Floor?.WorldAnchor?.GlobalPosition ?? player.GlobalPosition) - player.GlobalPosition;
			toAnchor.Y = 0f;
			if (toAnchor.LengthSquared() > 0.001f)
			{
				player.MovementComponent.FaceDirection(toAnchor.Normalized());
			}
		}
	}

	private float PlayHeroSwing(Player player)
	{
		CombatAnimationComponent anim = player.AttackController?.AnimationComponent;
		if (anim == null)
		{
			return ContactDelaySeconds;
		}

		Weapon weapon = player.Inventory?.EquippedItems[EquipmentSlot.WeaponHand]?.Item as Weapon;
		if (weapon != null && anim.TryResolve(weapon.AttackStyle, out AttackPlayback playback))
		{
			anim.BeginPose(this, playback.Clip, blend: 0.08, loop: false);
			float contactSeconds = playback.ContactStart > 0f
				? playback.ContactStart * (float)playback.ClipLength
				: ContactDelaySeconds;
			return Mathf.Clamp(contactSeconds, 0.18f, 0.45f);
		}

		anim.BeginPose(this, FallbackSwingClip, blend: 0.08, loop: false);
		return ContactDelaySeconds;
	}

	private void TriggerImpact(Player player)
	{
		ApplyVisualState(animate: true);

		var impulse = new CameraImpulseRequest(ShakeStrength, ShakeRadius, GlobalPosition, 0.03f, 0.12f, 0.45f);
		SignalBus.EmitCameraImpulseRequested(in impulse);

		Vector3 burstOrigin = CrystalCore is MeshInstance3D crystalMesh
			? ToLocal(crystalMesh.GlobalTransform * crystalMesh.GetAabb().GetCenter())
			: CrystalCore != null ? CrystalCore.Position + new Vector3(0f, 2.76f, 3.08f)
			: new Vector3(0f, 2.76f, 3.08f);
		ClimaxVfx?.PlayRelease(burstOrigin, GodotObject.IsInstanceValid(player) ? player : null);
	}

	private void PlayVictoryPose(Player player)
	{
		if (!GodotObject.IsInstanceValid(player))
		{
			return;
		}

		player.AttackController?.AnimationComponent?.BeginPose(this, VictoryPoseClip, blend: 0.15, loop: true);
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
				_shatterTween.TweenProperty(CoreLight, "light_energy", 0f, 0.75f);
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
