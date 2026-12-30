using Godot;

/// <summary>Coordinates optional presentation for contacts resolved by one actor's shared hurtbox.</summary>
[GlobalClass]
public partial class CombatFeedbackController : Node
{
	private bool _enabled = true;
	[Export] public Node3D Actor { get; set; }
	[Export] public HurtBoxComponent HurtBox { get; set; }
	[Export] public MovementComponent Movement { get; set; }
	[Export] public SurfaceAppearanceController SurfaceAppearance { get; set; }
	[Export] public CombatVisualMotionComponent VisualMotion { get; set; }
	[Export] public InvisibilityComponent Invisibility { get; set; }
	/// <summary>
	/// Carries the actor forward a little on each melee hit it lands; off for monsters rooted in place. A switch, not an
	/// emptied <see cref="Movement"/>: Godot drops a node reference cleared in an inherited scene when the scene is saved.
	/// </summary>
	[Export] public bool LungesOnHit { get; set; } = true;
	[Export]
	public bool Enabled
	{
		get => _enabled;
		set { _enabled = value; if (!value) VisualMotion?.Clear(); }
	}

	public override void _Ready()
	{
		if (Actor == null || HurtBox == null)
		{
			GD.PushError($"{Name}: assign Actor and HurtBox to enable combat feedback.");
			return;
		}
		this.SubscribeUntilExit(HurtBox, h => h.ContactResolved += OnTargetContact, h => h.ContactResolved -= OnTargetContact);
		this.SubscribeUntilExit(SignalBus.Instance,
			_ => SignalBus.CombatContactResolved += OnWorldContact,
			_ => SignalBus.CombatContactResolved -= OnWorldContact);
	}

	public override void _ExitTree() => VisualMotion?.Clear();

	private void OnTargetContact(in CombatContactFeedback feedback) => PresentTarget(feedback);

	private void OnWorldContact(in CombatContactFeedback feedback)
	{
		if (!ReferenceEquals(feedback.Context.OwnerNode, Actor) || ReferenceEquals(feedback.Target, HurtBox)) return;
		if (!Enabled || !LungesOnHit || feedback.Outcome != DamageOutcome.Damaged || feedback.Context.DeliveryKind != DamageDeliveryKind.DirectMelee
			|| feedback.Lethal || feedback.Settings.Enabled != true) return;
		float scale = feedback.Settings.ScaleFor(feedback.Outcome, feedback.Emphasis);
		float distance = feedback.Settings.LungeDistance * scale;
		bool triggered = Movement?.TryLunge(feedback.Context.ExecutionId, feedback.IncomingDirection,
			distance, feedback.Settings.MotionDuration) == true;
		if (CombatTrace.Enabled) CombatTrace.Write(this, "effect.lunge", ("execution", feedback.Context.ExecutionId.Sequence),
			("distance", distance), ("duration", feedback.Settings.MotionDuration),
			("speed", feedback.Settings.MotionDuration > 0 ? distance / feedback.Settings.MotionDuration : 0),
			("triggered", triggered));
	}

	private void PresentTarget(in CombatContactFeedback feedback)
	{
		if (!Enabled || feedback.ReactionSuppressed || Invisibility?.IsInvisible == true) return;
		var settings = feedback.Settings;
		if (!settings.Enabled || settings.ScaleFor(feedback.Outcome, feedback.Emphasis) <= 0) return;
		float scale = settings.ScaleFor(feedback.Outcome, feedback.Emphasis);
		// Every damaging hit flashes and bleeds, whatever its reaction: a stagger or a forced push needs the read most.
		if (feedback.Outcome == DamageOutcome.Damaged)
		{
			float flashAmount = settings.FlashAmount * scale;
			Color hitColor = HitColorFor(feedback);
			bool flashTriggered = SurfaceAppearance?.PulseHit(hitColor, flashAmount, settings.FlashDuration, feedback.IncomingDirection) == true;
			if (CombatTrace.Enabled) CombatTrace.Write(this, "effect.hit_flash", ("outcome", feedback.Outcome.ToString()),
				("amount", flashAmount), ("duration", settings.FlashDuration),
				("triggered", flashTriggered));
			PackedScene damageParticles = HurtBox.ImpactSurface != null ? HurtBox.ImpactSurface.DamageParticles : HurtBox.HitEffect;
			PlayParticles(damageParticles, feedback.Position, feedback.IncomingDirection, "damage", feedback.Outcome);
			var blow = feedback.Context.LandedBlow;
			PlayVfxBurst(blow?.Burst ?? HurtBox.ImpactSurface?.HitFlashEffect, feedback.Position, feedback.IncomingDirection);
			blow?.Ground?.Play(Actor, Actor.GlobalPosition, blow.GroundRadius);
			if (blow is { Jolt: > 0 }) VisualMotion?.Jolt(feedback.IncomingDirection, blow.Jolt * scale);
			// A blow through the ground throws the body off its feet, whatever its reaction.
			if (feedback.Context.GroundBorne)
			{
				// Only the visual offset moves. Target position and the timing of the hit stay unchanged.
				float tier = Mathf.Clamp((feedback.Context.Payload.Level - 1f) / (SpellLevels.Max - 1), 0, 1);
				float strength = scale * (1f + .85f * tier);
				bool jolted = VisualMotion?.Jolt(feedback.IncomingDirection, strength) == true;
				if (CombatTrace.Enabled) CombatTrace.Write(this, "effect.jolt", ("strength", strength), ("triggered", jolted));
			}
			if (feedback.Reaction == HitReaction.Flinch)
			{
				float distance = settings.RecoilDistance * scale;
				bool recoilTriggered = VisualMotion?.Recoil(feedback.IncomingDirection, distance, settings.MotionDuration) == true;
				if (CombatTrace.Enabled) CombatTrace.Write(this, "effect.visual_recoil", ("distance", distance),
					("duration", settings.MotionDuration), ("triggered", recoilTriggered));
			}
			return;
		}

		bool isGuard = feedback.Outcome is DamageOutcome.Blocked or DamageOutcome.GuardBroken or DamageOutcome.Absorbed;
		PackedScene particles = feedback.Outcome switch
		{
			DamageOutcome.Blocked or DamageOutcome.GuardBroken => HurtBox.ImpactSurface?.GuardParticles,
			DamageOutcome.Parried => HurtBox.ImpactSurface?.ParryParticles,
			DamageOutcome.Absorbed => HurtBox.ImpactSurface?.GuardParticles,
			_ => null
		};
		PlayParticles(particles, feedback.Position, feedback.IncomingDirection, isGuard ? "guard" : "parry", feedback.Outcome);

		PackedScene flash = isGuard ? HurtBox.ImpactSurface?.GuardFlashEffect
			: feedback.Outcome == DamageOutcome.Parried ? HurtBox.ImpactSurface?.ParryFlashEffect : null;
		PlayVfxBurst(flash, feedback.Position, feedback.IncomingDirection);
	}

	/// <summary>A spell's hit flashes in its element's color; a weapon's in the hit flash, gold when it lands hard.</summary>
	private static Color HitColorFor(in CombatContactFeedback feedback) =>
		feedback.Context.Element != DamageElement.None ? GamePalette.Element(feedback.Context.Element)
		: feedback.Emphasis != DamageEmphasis.None ? GamePalette.HitFlashEmphasis : GamePalette.HitFlash;

	/// <summary>A hit, guard or parry burst, drawn just in front of the contact so the surface does not hide it.</summary>
	private void PlayVfxBurst(PackedScene scene, Vector3 position, Vector3 incoming)
	{
		Vector3 offset = incoming.LengthSquared() > 0.0001f ? incoming.Normalized() * 0.35f : Vector3.Zero;
		ScenePool.SpawnAt<Node3D>(scene, this, position - offset);
	}

	private void PlayParticles(PackedScene scene, Vector3 position, Vector3 incoming, string cue, DamageOutcome outcome)
	{
		if (scene == null || !IsInsideTree())
		{
			if (CombatTrace.Enabled) CombatTrace.Write(this, "effect.particles", ("cue", cue), ("outcome", outcome.ToString()),
				("scene", scene?.ResourcePath ?? ""), ("amount", 0), ("triggered", false),
				("reason", scene == null ? "not_configured" : "outside_tree"));
			return;
		}
		Node world = GetTree().CurrentScene ?? GetTree().Root;
		var particles = ScenePool.Spawn<GpuParticles3D>(scene, world);
		particles.GlobalPosition = position - incoming.Normalized() * 0.35f;
		particles.ResetPhysicsInterpolation();
		particles.OneShot = true;
		particles.Restart();
		particles.Emitting = true;
		if (CombatTrace.Enabled) CombatTrace.Write(this, "effect.particles", ("cue", cue), ("outcome", outcome.ToString()),
			("scene", scene.ResourcePath), ("amount", particles.Amount), ("triggered", true));
	}
}