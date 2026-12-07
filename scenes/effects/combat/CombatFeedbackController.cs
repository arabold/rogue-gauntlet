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
		if (!Enabled || feedback.Outcome != DamageOutcome.Damaged || feedback.Context.DeliveryKind != DamageDeliveryKind.DirectMelee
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
			Color hitColor = HitColorFor(feedback, settings);
			bool flashTriggered = SurfaceAppearance?.PulseHit(hitColor, flashAmount, settings.FlashDuration, feedback.IncomingDirection) == true;
			if (CombatTrace.Enabled) CombatTrace.Write(this, "effect.hit_flash", ("outcome", feedback.Outcome.ToString()),
				("amount", flashAmount), ("duration", settings.FlashDuration),
				("triggered", flashTriggered));
			PackedScene damageParticles = HurtBox.ImpactSurface != null ? HurtBox.ImpactSurface.DamageParticles : HurtBox.HitEffect;
			PlayParticles(damageParticles, feedback.Position, feedback.IncomingDirection, "damage", feedback.Outcome);
			PlayVfxBurst(HurtBox.ImpactSurface?.HitFlashEffect, feedback.Position, feedback.IncomingDirection);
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
		if (feedback.Outcome == DamageOutcome.Parried)
		{
			PlayVfxBurst(flash, feedback.Position, feedback.IncomingDirection,
				new Color(1f, 0.97f, 0.82f), new Color(1f, 0.72f, 0.2f), new Color(1f, 0.85f, 0.35f));
		}
		else
		{
			PlayVfxBurst(flash, feedback.Position, feedback.IncomingDirection);
		}
	}

	private static Color HitColorFor(in CombatContactFeedback feedback, in CombatFeedbackSettings settings) =>
		feedback.Context.Element switch
		{
			DamageElement.Fire => new Color(1.0f, 0.48f, 0.08f),
			DamageElement.Water => new Color(0.32f, 0.86f, 1.0f),
			DamageElement.Air => new Color(0.45f, 0.74f, 1.0f),
			DamageElement.Earth => new Color(0.95f, 0.68f, 0.24f),
			_ => feedback.Emphasis != DamageEmphasis.None ? new Color(1.0f, 0.88f, 0.45f) : settings.FlashColor
		};

	private void PlayVfxBurst(PackedScene scene, Vector3 position, Vector3 incoming,
		Color? primary = null, Color? secondary = null, Color? light = null)
	{
		if (scene == null || !IsInsideTree()) return;
		Node world = GetTree().CurrentScene ?? GetTree().Root;
		var burst = ScenePool.Spawn<PooledVfxBurst>(scene, world);
		Vector3 offset = incoming.LengthSquared() > 0.0001f ? incoming.Normalized() * 0.35f : Vector3.Zero;
		burst.GlobalPosition = position - offset;
		burst.ResetPhysicsInterpolation();
		if (primary.HasValue && secondary.HasValue && light.HasValue)
		{
			burst.ApplyPalette(primary.Value, secondary.Value, light.Value);
		}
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