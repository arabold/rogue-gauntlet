using Godot;

/// <summary>Coordinates optional presentation for contacts resolved by one actor's shared hurtbox.</summary>
[GlobalClass]
public partial class CombatFeedbackController : Node
{
	/// <summary>The share of a burst's particles a blow of ordinary weight throws, which leaves room for heavier ones.</summary>
	private const float BaseShare = .55f;
	/// <summary>What a blunt blow spills of the blood a cut would.</summary>
	private const float BluntSpill = .4f;
	/// <summary>How much of an element's burst an enchanted weapon throws, beside what it spills.</summary>
	private const float WeaponElementShare = .5f;
	/// <summary>How much of it a spell's direct hit throws: more than a blow's material, as it has no blood beside it.</summary>
	private const float ShotElementShare = 1.4f;
	/// <summary>How much of it a spell that covers an area throws from each body it strikes.</summary>
	private const float AreaElementShare = .85f;
	private const float ThrowDuration = .3f;
	private const float SplatSize = 1.6f;
	/// <summary>How far past the body a splat lands.</summary>
	private const float SplatDistance = .9f;
	/// <summary>How far in front of the contact a flash burst stands, so the surface does not cut into it.</summary>
	private const float BurstClearance = .1f;
	private bool _enabled = true;
	[Export] public Node3D Actor { get; set; }
	[Export] public HurtBoxComponent HurtBox { get; set; }
	[Export] public MovementComponent Movement { get; set; }
	[Export] public SurfaceAppearanceController SurfaceAppearance { get; set; }
	[Export] public CombatVisualMotionComponent VisualMotion { get; set; }
	[Export] public InvisibilityComponent Invisibility { get; set; }
	/// <summary>Optional bursts for blows that carry an element.</summary>
	[Export] public ElementalImpactProfile ElementalImpacts { get; set; }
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
		float weight = feedback.Weight;
		// Every damaging hit flashes, whatever its reaction: a stagger or a forced push needs the read most. Only a solid blow spills.
		if (feedback.Outcome == DamageOutcome.Damaged)
		{
			float flashAmount = settings.FlashAmount * scale;
			Color hitColor = HitColorFor(feedback);
			bool flashTriggered = SurfaceAppearance?.PulseHit(hitColor, flashAmount, settings.FlashDuration, feedback.IncomingDirection) == true;
			if (CombatTrace.Enabled) CombatTrace.Write(this, "effect.hit_flash", ("outcome", feedback.Outcome.ToString()),
				("amount", flashAmount), ("duration", settings.FlashDuration),
				("triggered", flashTriggered));
			if (feedback.Context.IsSolidStrike) SpillMaterial(feedback, scale * weight);
			BurstElement(feedback, scale * weight);
			var blow = feedback.Context.LandedBlow;
			PlayVfxBurst(blow?.Burst ?? HurtBox.ImpactSurface?.HitFlashEffect, feedback.Position, feedback.IncomingDirection, feedback.Context.SpellElement);
			if (feedback.Context is { SwingDirection: var swing, Blunt: false } && swing != Vector3.Zero)
				PlayParticles(HurtBox.ImpactSurface?.CutEffect, feedback.Position, swing, "cut", feedback.Outcome, BaseShare * scale * weight);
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
			// A jolt already throws the body; anything else that is a blow knocks it back.
			if (!feedback.Context.IsTick && !feedback.Context.GroundBorne && blow is not { Jolt: > 0 })
			{
				float distance = settings.RecoilDistance * scale * weight;
				float hold = settings.HoldDuration * weight;
				bool recoilTriggered = feedback.Lethal && Actor is EnemyBase { MovementComponent.ResistsKnockback: false }
					? ThrowBody(feedback, settings.DeathThrow * scale * weight, hold)
					: VisualMotion?.Recoil(feedback.IncomingDirection, distance, settings.RecoilDuration, hold) == true;
				if (CombatTrace.Enabled) CombatTrace.Write(this, "effect.visual_recoil", ("distance", distance),
					("duration", settings.RecoilDuration), ("hold", hold), ("triggered", recoilTriggered));
			}
			return;
		}

		bool isGuard = feedback.Outcome is DamageOutcome.Blocked or DamageOutcome.GuardBroken or DamageOutcome.Absorbed;
		PackedScene particles = feedback.Outcome switch
		{
			DamageOutcome.Blocked or DamageOutcome.GuardBroken => HurtBox.ImpactSurface?.GuardParticles,
			DamageOutcome.Parried => HurtBox.ImpactSurface?.ParryParticles,
			_ => null
		};
		PlayParticles(particles, feedback.Position, feedback.IncomingDirection, isGuard ? "guard" : "parry", feedback.Outcome, BaseShare * scale * 2);

		PackedScene flash = isGuard ? HurtBox.ImpactSurface?.GuardFlashEffect
			: feedback.Outcome == DamageOutcome.Parried ? HurtBox.ImpactSurface?.ParryFlashEffect : null;
		PlayVfxBurst(flash, feedback.Position, feedback.IncomingDirection);
	}

	/// <summary>A spell's hit flashes in its element's color; a weapon's in the hit flash, gold when it lands hard.</summary>
	private static Color HitColorFor(in CombatContactFeedback feedback) =>
		feedback.Context.SpellElement != DamageElement.None ? GamePalette.Element(feedback.Context.SpellElement)
		: feedback.Emphasis != DamageEmphasis.None ? GamePalette.HitFlashEmphasis : GamePalette.HitFlash;

	/// <summary>Throws the blow's element out of the contact: fire, lightning and arcane fly on along the blow, ice and stone shatter off the body.</summary>
	private void BurstElement(in CombatContactFeedback feedback, float strength)
	{
		var context = feedback.Context;
		var element = context.ShownElement;
		if (context.IsTick || element == DamageElement.None || ElementalImpacts?.For(element) is not { } burst) return;
		if (context.IsSolidStrike) strength *= WeaponElementShare;
		else if (context.DeliveryKind == DamageDeliveryKind.AreaImpact) strength *= AreaElementShare;
		else strength *= ShotElementShare;
		PlayParticles(burst, feedback.Position, Spray(feedback, back: ElementalImpactProfile.Shatters(element)), "element", feedback.Outcome, BaseShare * strength);
	}

	/// <summary>
	/// Throws the body's material out where the blow landed, more of it for a heavier blow, and leaves its splat on the floor
	/// behind. Where worn armor stopped part of the blow, that part sparks instead.
	/// </summary>
	private void SpillMaterial(in CombatContactFeedback feedback, float strength)
	{
		var surface = HurtBox.ImpactSurface;
		if (surface == null) return;
		float armored = surface.ArmorParticles != null ? feedback.ArmorShare : 0;
		if (armored > 0)
			PlayParticles(surface.ArmorParticles, feedback.Position, Spray(feedback, back: true), "armor", feedback.Outcome, BaseShare * strength * 2 * armored);
		float spilled = strength * (1 - armored);
		bool wet = surface.FloorSplat != null;
		if (wet && (feedback.Context.Blunt || feedback.Context.DeliveryKind == DamageDeliveryKind.AreaImpact)) spilled *= BluntSpill;
		// Hard materials spring back off the weapon; liquids fly on with it.
		Vector3 spray = Spray(feedback, back: !wet);
		PlayParticles(surface.DamageParticles, feedback.Position, spray, "damage", feedback.Outcome, BaseShare * spilled);
		if (wet) LeaveSplat(surface.FloorSplat, spray, SplatSize * Mathf.Sqrt(spilled));
	}

	/// <summary>The way the blow throws what it knocks loose: along the blade's path and into the body, or <paramref name="back"/> off it.</summary>
	private static Vector3 Spray(in CombatContactFeedback feedback, bool back)
	{
		Vector3 through = feedback.IncomingDirection.Horizontal();
		if (through.LengthSquared() > .0001f) through = through.Normalized();
		Vector3 swing = feedback.Context.SwingDirection;
		// Hard material cannot follow the weapon in; it leaves sideways and back off the face that was struck.
		if (back) swing -= through * Mathf.Max(0, swing.Dot(through));
		// A chop drives down, but what it throws still leaves the floor.
		swing.Y = Mathf.Max(swing.Y, -.1f);
		Vector3 spray = swing + through * (back ? -.2f : .5f) + Vector3.Up * (back ? .5f : .28f);
		return spray.LengthSquared() > .01f ? spray.Normalized() : Vector3.Up;
	}

	/// <summary>Throws the killed body away from the blow, short of any wall.</summary>
	private bool ThrowBody(in CombatContactFeedback feedback, float distance, float hold)
	{
		Vector3 direction = feedback.IncomingDirection.Horizontal();
		if (VisualMotion == null || !Actor.IsInsideTree() || direction.LengthSquared() < .0001f) return false;
		float radius = AreaSpellTargets.BodyRadius(Actor);
		distance = Mathf.Min(distance, WorldSight.ClearDistance(Actor.GetWorld3D(), Actor.GlobalPosition + Vector3.Up * .5f, direction.Normalized(), distance + radius) - radius);
		return distance > .05f && VisualMotion.Throw(direction, distance, distance * .35f, ThrowDuration, hold);
	}

	/// <summary>Lays the splat on the floor past the body, short of any wall; over a pit or a lake there is no floor to lie on.</summary>
	private void LeaveSplat(PackedScene scene, Vector3 incoming, float size)
	{
		if (!Actor.IsInsideTree()) return;
		Vector3 origin = Actor.GlobalPosition + Vector3.Up;
		incoming.Y = 0;
		if (incoming.LengthSquared() > .0001f)
		{
			incoming = incoming.Normalized();
			float clear = WorldSight.ClearDistance(Actor.GetWorld3D(), origin, incoming, SplatDistance + size / 2) - size / 2;
			if (clear > 0) origin += incoming * clear;
		}
		if (WorldSight.FloorBelow(Actor.GetWorld3D(), origin, 2) is not { } floor) return;
		ScenePool.SpawnAt<FloorSplat>(scene, this, floor)?.Play(size);
	}

	/// <summary>A hit, guard or parry burst at the contact, in the color of the spell's <paramref name="element"/>.</summary>
	private void PlayVfxBurst(PackedScene scene, Vector3 position, Vector3 incoming, DamageElement element = DamageElement.None)
	{
		Vector3 offset = incoming.LengthSquared() > 0.0001f ? incoming.Normalized() * BurstClearance : Vector3.Zero;
		var burst = ScenePool.SpawnAt<Node3D>(scene, this, position - offset);
		if (element != DamageElement.None) (burst as PooledVfxBurst)?.Tint(GamePalette.Element(element));
	}

	private void PlayParticles(PackedScene scene, Vector3 position, Vector3 incoming, string cue, DamageOutcome outcome, float share)
	{
		if (scene == null || !IsInsideTree())
		{
			if (CombatTrace.Enabled) CombatTrace.Write(this, "effect.particles", ("cue", cue), ("outcome", outcome.ToString()),
				("scene", scene?.ResourcePath ?? ""), ("amount", 0), ("triggered", false),
				("reason", scene == null ? "not_configured" : "outside_tree"));
			return;
		}
		Node world = GetTree().CurrentScene ?? GetTree().Root;
		var particles = ScenePool.Spawn<HitEffect>(scene, world);
		particles.Play(position, incoming, share);
		if (CombatTrace.Enabled) CombatTrace.Write(this, "effect.particles", ("cue", cue), ("outcome", outcome.ToString()),
			("scene", scene.ResourcePath), ("amount", Mathf.RoundToInt(particles.Amount * particles.AmountRatio)), ("triggered", true));
	}
}