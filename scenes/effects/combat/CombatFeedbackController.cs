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
	/// <summary>Bodies one frame's area spells burst from, which bounds what a spell over a whole horde draws.</summary>
	private const int AreaBurstsPerFrame = 8;
	private static ulong _areaBurstFrame;
	private static int _areaBursts;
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
		if (!Enabled || feedback.ReactionSuppressed || Invisibility?.IsInvisible == true || !feedback.Settings.Enabled) return;
		float scale = feedback.Settings.ScaleFor(feedback.Outcome, feedback.Emphasis);
		if (scale <= 0) return;
		if (feedback.Outcome == DamageOutcome.Damaged) PresentDamage(feedback, scale);
		else PresentDefense(feedback, scale);
	}

	/// <summary>Every damaging hit flashes, whatever its reaction: a stagger or a forced push needs the read most. Only a solid blow spills.</summary>
	private void PresentDamage(in CombatContactFeedback feedback, float scale)
	{
		var settings = feedback.Settings;
		var context = feedback.Context;
		float strength = scale * feedback.Weight;
		float flashAmount = settings.FlashAmount * scale;
		bool flashTriggered = SurfaceAppearance?.PulseHit(HitColorFor(feedback), flashAmount, settings.FlashDuration, feedback.IncomingDirection) == true;
		if (CombatTrace.Enabled) CombatTrace.Write(this, "effect.hit_flash", ("outcome", feedback.Outcome.ToString()),
			("amount", flashAmount), ("duration", settings.FlashDuration),
			("triggered", flashTriggered));
		float thrown = strength * CombatContactFeedback.Force(feedback.Damage);
		if (context.IsSolidStrike) SpillMaterial(feedback, thrown);
		BurstElement(feedback, thrown);
		var blow = context.LandedBlow;
		PlayVfxBurst(blow?.Burst ?? HurtBox.ImpactSurface?.HitFlashEffect, feedback, context.SpellElement);
		if (!context.Blunt && context.SwingDirection != Vector3.Zero)
			PlayParticles(HurtBox.ImpactSurface?.CutEffect, feedback, "cut", strength, context.SwingDirection);
		blow?.Ground?.Play(Actor, Actor.GlobalPosition, blow.GroundRadius);
		MoveBody(feedback, scale, strength);
	}

	/// <summary>Jolts, throws or knocks back the visual only: the target's position and the timing of the hit stay unchanged.</summary>
	private void MoveBody(in CombatContactFeedback feedback, float scale, float strength)
	{
		var settings = feedback.Settings;
		if (feedback.Context.LandedBlow is { Jolt: > 0 } blow) VisualMotion?.Jolt(feedback.IncomingDirection, blow.Jolt * scale);
		// A blow through the ground throws the body off its feet, whatever its reaction.
		if (feedback.Context.GroundBorne)
		{
			float tier = Mathf.Clamp((feedback.Context.Payload.Level - 1f) / (SpellLevels.Max - 1), 0, 1);
			float jolt = scale * (1f + .85f * tier);
			bool jolted = VisualMotion?.Jolt(feedback.IncomingDirection, jolt) == true;
			if (CombatTrace.Enabled) CombatTrace.Write(this, "effect.jolt", ("strength", jolt), ("triggered", jolted));
		}
		// A jolt already throws the body; anything else that is a blow knocks it back.
		if (feedback.Context.IsTick || feedback.Context.GroundBorne || feedback.Context.LandedBlow is { Jolt: > 0 }) return;
		float hold = settings.HoldDuration * feedback.Weight;
		if (feedback.Lethal && Actor is EnemyBase { MovementComponent.ResistsKnockback: false })
		{
			float thrown = settings.DeathThrow * strength;
			bool threw = ThrowBody(feedback, thrown, hold);
			if (CombatTrace.Enabled) CombatTrace.Write(this, "effect.death_throw", ("distance", thrown),
				("duration", ThrowDuration), ("hold", hold), ("triggered", threw));
			return;
		}
		float distance = settings.RecoilDistance * strength;
		bool recoiled = VisualMotion?.Recoil(feedback.IncomingDirection, distance, settings.RecoilDuration, hold) == true;
		if (CombatTrace.Enabled) CombatTrace.Write(this, "effect.visual_recoil", ("distance", distance),
			("duration", settings.RecoilDuration), ("hold", hold), ("triggered", recoiled));
	}

	private void PresentDefense(in CombatContactFeedback feedback, float scale)
	{
		var surface = HurtBox.ImpactSurface;
		bool isGuard = feedback.Outcome is DamageOutcome.Blocked or DamageOutcome.GuardBroken or DamageOutcome.Absorbed;
		PackedScene particles = feedback.Outcome switch
		{
			DamageOutcome.Blocked or DamageOutcome.GuardBroken => surface?.GuardParticles,
			DamageOutcome.Parried => surface?.ParryParticles,
			_ => null
		};
		PlayParticles(particles, feedback, isGuard ? "guard" : "parry", scale * 2, feedback.IncomingDirection);
		PlayVfxBurst(isGuard ? surface?.GuardFlashEffect : feedback.Outcome == DamageOutcome.Parried ? surface?.ParryFlashEffect : null, feedback);
	}

	/// <summary>A spell's hit flashes in its element's color; a weapon's in the hit flash, gold when it lands hard.</summary>
	private static Color HitColorFor(in CombatContactFeedback feedback) =>
		feedback.Context.SpellElement != DamageElement.None ? GamePalette.Element(feedback.Context.SpellElement)
		: feedback.Emphasis != DamageEmphasis.None ? GamePalette.HitFlashEmphasis : GamePalette.HitFlash;

	/// <summary>
	/// Throws the blow's element out of the contact: the spell's, or else the one the weapon carries. A spell that covers a
	/// crowd bursts from the first few bodies it strikes in a frame; the flash marks the rest.
	/// </summary>
	private void BurstElement(in CombatContactFeedback feedback, float strength)
	{
		var context = feedback.Context;
		var element = context.SpellElement;
		if (element == DamageElement.None)
			element = context.Bonuses.Main.Fraction > 0 ? context.Bonuses.Main.Element
				: context.Bonuses.Offhand.Fraction > 0 ? context.Bonuses.Offhand.Element : DamageElement.None;
		if (context.IsTick || ElementalImpacts?.For(element) is not { } burst) return;
		bool area = context.DeliveryKind == DamageDeliveryKind.AreaImpact;
		if (area && !TakeAreaBurst()) return;
		strength *= context.IsSolidStrike ? WeaponElementShare : area ? AreaElementShare : ShotElementShare;
		PlayParticles(burst, feedback, "element", strength);
	}

	private static bool TakeAreaBurst()
	{
		ulong frame = Engine.GetPhysicsFrames();
		if (frame != _areaBurstFrame) (_areaBurstFrame, _areaBursts) = (frame, 0);
		return _areaBursts++ < AreaBurstsPerFrame;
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
		if (armored > 0) PlayParticles(surface.ArmorParticles, feedback, "armor", strength * 2 * armored);
		float spilled = strength * (1 - armored);
		bool wet = surface.FloorSplat != null;
		if (wet && (feedback.Context.Blunt || feedback.Context.DeliveryKind == DamageDeliveryKind.AreaImpact)) spilled *= BluntSpill;
		PlayParticles(surface.DamageParticles, feedback, "damage", spilled);
		if (wet) LeaveSplat(surface.FloorSplat, Spray(feedback, back: false), SplatSize * Mathf.Sqrt(spilled));
	}

	/// <summary>The way the blow throws what it knocks loose: along the blade's path and into the body, or <paramref name="back"/> off it.</summary>
	private static Vector3 Spray(in CombatContactFeedback feedback, bool back)
	{
		feedback.IncomingDirection.TryNormalizeHorizontal(out Vector3 through);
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
		if (VisualMotion == null || !Actor.IsInsideTree() || !feedback.IncomingDirection.TryNormalizeHorizontal(out Vector3 direction)) return false;
		float radius = AreaSpellTargets.BodyRadius(Actor);
		distance = Mathf.Min(distance, WorldSight.ClearDistance(Actor.GetWorld3D(), Actor.GlobalPosition + Vector3.Up * .5f, direction, distance + radius) - radius);
		return distance > .05f && VisualMotion.Throw(direction, distance, ThrowDuration, hold);
	}

	/// <summary>Lays the splat on the floor past the body, short of any wall; over a pit or a lake there is no floor to lie on.</summary>
	private void LeaveSplat(PackedScene scene, Vector3 spray, float size)
	{
		if (!Actor.IsInsideTree()) return;
		Vector3 origin = Actor.GlobalPosition + Vector3.Up;
		if (spray.TryNormalizeHorizontal(out Vector3 away))
		{
			float clear = WorldSight.ClearDistance(Actor.GetWorld3D(), origin, away, SplatDistance + size / 2) - size / 2;
			if (clear > 0) origin += away * clear;
		}
		if (WorldSight.FloorBelow(Actor.GetWorld3D(), origin, 2) is not { } floor) return;
		ScenePool.SpawnAt<FloorSplat>(scene, this, floor)?.Play(size);
	}

	/// <summary>A hit, guard or parry burst at the contact, in the color of the spell's <paramref name="element"/>.</summary>
	private void PlayVfxBurst(PackedScene scene, in CombatContactFeedback feedback, DamageElement element = DamageElement.None)
	{
		Vector3 incoming = feedback.IncomingDirection;
		Vector3 offset = incoming.LengthSquared() > 0.0001f ? incoming.Normalized() * BurstClearance : Vector3.Zero;
		var burst = ScenePool.SpawnAt<Node3D>(scene, this, feedback.Position - offset);
		if (element != DamageElement.None) (burst as PooledVfxBurst)?.Tint(GamePalette.Element(element));
	}

	/// <summary>
	/// Bursts from the contact along <paramref name="direction"/>, or else the way the blow throws such a burst. A
	/// <paramref name="strength"/> of 1 is a blow of ordinary weight.
	/// </summary>
	private void PlayParticles(PackedScene scene, in CombatContactFeedback feedback, string cue, float strength, Vector3? direction = null)
	{
		HitEffect particles = null;
		if (scene != null && IsInsideTree())
		{
			particles = ScenePool.Spawn<HitEffect>(scene, GetTree().CurrentScene ?? GetTree().Root);
			particles.Play(feedback.Position, direction ?? Spray(feedback, particles.SpringsBack), BaseShare * strength);
		}
		if (CombatTrace.Enabled) CombatTrace.Write(this, "effect.particles", ("cue", cue), ("outcome", feedback.Outcome.ToString()),
			("scene", scene?.ResourcePath ?? ""), ("amount", particles == null ? 0 : Mathf.RoundToInt(particles.Amount * particles.AmountRatio)),
			("triggered", particles != null), ("reason", particles != null ? "" : scene == null ? "not_configured" : "outside_tree"));
	}
}