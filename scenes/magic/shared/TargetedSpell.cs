using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Samples enemy owners once and hands the cast to its definition's <see cref="TargetedDelivery"/>, which shows the shots
/// and schedules where they land; the spell lands them on its physics clock. Every reach is measured to the body's edge.
/// A strike's direct hit takes the full hit and the rest of its splash the definition's share (part 4b of
/// <c>docs/specs/combat-roles-plan.md</c>).
/// </summary>
public partial class TargetedSpell : Node, ICombatSpell
{
	[Export] public TargetedSpellDefinition Definition { get; set; }
	[Export] public PackedScene VisualScene { get; set; }
	/// <summary>Optional cosmetic burst carried by each actor damaged by a direct or splash hit.</summary>
	[Export] public WorldEffectDefinition HitBurst { get; set; }
	[Export] public PackedScene DebrisScene { get; set; }
	[Export] public Node3D VisualRoot { get; set; }
	public string DisplayName => Definition?.SpellName ?? "";
	public int LevelCount => Definition?.LevelCount ?? 0;
	public DamageDeliveryKind? Delivery => Definition?.Delivery?.IsArea == true ? DamageDeliveryKind.AreaImpact : DamageDeliveryKind.Projectile;
	public IEnumerable<string> DescribeLevel(in SpellPower power) => Definition?.DescribeLevel(power) ?? [];
	/// <summary>A forward spell warns with the cone it picks targets in; an area-targeted one with the reach its strikes land in.</summary>
	public AttackWarning Warning(int level) => Definition?.IsValidLevel(level) != true ? default
		: Definition.Delivery.MarksLandingSpots ? default
		: Definition.Delivery.IsArea ? AttackWarning.Circle(Definition.Radius) : AttackWarning.Aimed(Definition.Radius, Definition.AimingAngle);
	public bool CanCast(in SpellCastContext context) => GodotObject.IsInstanceValid(context.Caster)
		&& Definition?.IsValidLevel(context.Power.Level) == true && VisualScene != null && VisualRoot != null;
	private readonly AreaCastLifecycle _cast = new();
	private readonly List<PendingHit> _pending = [];
	private double _clock;
	private ulong _sequence;
	private (TargetedDelivery Delivery, PackedScene Scene, bool Shows) _shown;
	/// <summary>
	/// One scheduled contact of a <paramref name="Volley"/>: a strike on <paramref name="Position"/> (<paramref name="IsStrike"/>),
	/// or a focused hit on <paramref name="Target"/> that misses once it has left <see cref="TargetedSpellDefinition.HitRadius"/>
	/// of where it stood.
	/// </summary>
	private sealed record PendingHit(TargetedVolley Volley, Node3D Target, Vector3 Origin, Vector3 Position, AttackIdentity Identity,
		double Due, bool IsStrike, float DamageScale, Action OnLanding)
	{
		public Node3D Caster => Volley.Cast.Caster;
		public World3D World => Volley.Cast.World;
		public AttackStats HitStats => Volley.Hit.Scaled(DamageScale);
	}

	public override void _Ready() => SetPhysicsProcess(false);
	public override void _PhysicsProcess(double delta)
	{
		_clock += delta;
		while (_pending.Count > 0 && _pending[0].Due <= _clock)
		{
			var hit = _pending[0]; _pending.RemoveAt(0);
			if (!IsInstanceValid(hit.Caster) || !hit.Caster.IsInsideTree()) continue;
			if (hit.IsStrike)
			{
				// Queue the next warning before resolving damage so a cancellation during contact clears it too.
				hit.OnLanding?.Invoke();
				Strike(hit);
			}
			else if (AttackController.IsLivingTarget(hit.Target) && AreaSpellTargets.IsVisible(hit.Target, hit.World, hit.Origin)
				&& AreaSpellTargets.Reaches(hit.Target, hit.Position, Definition.HitRadius))
			{
				Direct(hit, hit.Target, Contact(hit, dodgeable: true), hit.HitStats);
				if (Definition.Ground != null && !Definition.Delivery.SpawnsGroundAtCastOrigin)
					hit.Volley.SpawnGround(hit.Position);
			}
		}
		if (_pending.Count == 0) SetPhysicsProcess(false);
	}

	/// <summary>
	/// A strike on a point: the monster whose body edge lies within <see cref="TargetedSpellDefinition.StrikeRadius"/> of it,
	/// the nearest if several, takes the full hit directly, and everyone else within the splash its share.
	/// </summary>
	private void Strike(PendingHit hit)
	{
		if (Definition.Ground != null && !Definition.Delivery.SpawnsGroundAtCastOrigin)
			hit.Volley.SpawnGround(hit.Position);
		var targets = AreaSpellTargets.Capture(this, hit.Caster, hit.Position, Definition.HitRadius, hit.World,
			groundBorne: Definition.GroundBorne);
		if (targets is not { Length: > 0 }) return;
		// A strike is escaped, not dodged through, its direct hit included; a raised guard still holds it.
		var contact = Contact(hit, dodgeable: false);
		int struckIndex = -1;
		float bestDistance = float.PositiveInfinity;
		for (int i = 0; i < targets.Length; i++)
		{
			Node3D candidate = targets[i];
			if (!AreaSpellTargets.Reaches(candidate, hit.Position, Definition.StrikeRadius)
				|| !AreaSpellTargets.IsVisible(candidate, hit.World, hit.Position)) continue;
			float dist = AreaSpellTargets.EdgeDistance(candidate, hit.Position);
			if (dist < bestDistance) { bestDistance = dist; struckIndex = i; }
		}
		bool IsActive() => IsInstanceValid(hit.Caster) && hit.Caster.IsInsideTree();
		AttackStats hitStats = hit.HitStats;
		IReadOnlyList<Node3D> splashTargets = targets;
		if (struckIndex >= 0)
		{
			Direct(hit, targets[struckIndex], contact, hitStats);
			if (!IsActive()) return;
			targets[struckIndex] = targets[^1];
			splashTargets = new ArraySegment<Node3D>(targets, 0, targets.Length - 1);
		}
		if (Definition.SplashDamageScale > 0 && splashTargets.Count > 0)
			AreaSpellTargets.Resolve(splashTargets, hit.World, hit.Position, Heading(hit), contact, hitStats.Scaled(Definition.SplashDamageScale), IsActive, hitBurst: HitBurst);
	}

	/// <summary>
	/// The full hit on <paramref name="target"/>, landing as a projectile along the shot's heading so rear hits count, and
	/// carrying the spell's effect, which a splash leaves out.
	/// </summary>
	private void Direct(PendingHit hit, Node3D target, DamageContext contact, AttackStats hitStats)
	{
		var (amount, critical) = hitStats.Roll(hit.Volley.Cast.Random);
		var directed = hit.Volley.Payload.Carry(contact with { DeliveryKind = DamageDeliveryKind.Projectile, IncomingDirection = Heading(hit),
			Amount = amount, Critical = critical });
		AreaSpellTargets.ResolveContact(target, in directed, HitBurst);
	}

	/// <summary>The contact one pending hit's damage shares; a focused strike can be dodged, a strike on a point only escaped.</summary>
	private DamageContext Contact(PendingHit hit, bool dodgeable) => new()
	{
		ExecutionId = hit.Identity,
		Parent = hit.Volley.Cast.Parent,
		SourceNode = this,
		OwnerNode = hit.Caster,
		Credit = hit.Volley.Cast.Credit,
		Faction = HurtBoxComponent.GetDamageSource(hit.Caster),
		Random = hit.Volley.Cast.Random,
		DefenseTraits = dodgeable ? AttackDefenseTraits.Dodgeable | AttackDefenseTraits.Guardable : Definition.Delivery.PointDefenseTraits,
		DeliveryKind = DamageDeliveryKind.AreaImpact,
		Element = Definition.Element
	};

	/// <summary>The flat direction from where the hit left to where it lands, forward when they coincide.</summary>
	private static Vector3 Heading(PendingHit hit) =>
		(hit.Position - hit.Origin).TryNormalizeHorizontal(out var heading) ? heading : Vector3.Forward;

	public bool Cast(in SpellCastContext context, RandomNumberGenerator random)
	{
		if (!CanCast(in context) || !AreaCastLifecycle.TryCapture(this, in context, VisualRoot, random, Definition.Radius, out var cast,
			Definition.GroundBorne) || !ShowsDelivery()) return false;
		List<Node3D> candidates = Definition.Delivery.IsArea
			? cast.Targets.Where(target => AreaSpellTargets.IsEligible(target, cast.World, cast.Origin)).ToList()
			: AreaSpellTargets.FilterForward(cast.Targets, cast.Origin, cast.Facing, Definition.AimingAngle, cast.World);

		var group = new SpellEffectGroup(); VisualRoot.AddChild(group); _cast.Track(group);
		var volley = new TargetedVolley(this, cast, candidates, context.Power, group);
		Definition.Delivery.Release(volley);
		if (Definition.Ground != null && Definition.Delivery.SpawnsGroundAtCastOrigin)
			volley.SpawnGround(cast.Origin, volley.Visibility);
		if (_pending.Count > 0) SetPhysicsProcess(true);
		return true;
	}

	/// <summary>
	/// Whether the visual scene can show the delivery's shots. It is checked once for each pairing of the two, rather than
	/// by instancing the scene on every cast only to look at it.
	/// </summary>
	private bool ShowsDelivery()
	{
		var delivery = Definition.Delivery;
		if (_shown.Delivery != delivery || _shown.Scene != VisualScene)
		{
			Node template = VisualScene.Instantiate();
			_shown = (delivery, VisualScene, delivery.CanShow(template));
			template?.Free();
		}
		return _shown.Shows;
	}

	/// <summary>A pending hit of <paramref name="volley"/>, landing <paramref name="delay"/> seconds from now; deliveries schedule through <see cref="TargetedVolley"/>.</summary>
	internal void Schedule(TargetedVolley volley, Node3D target, Vector3 origin, Vector3 position, double delay, bool strike, float damageScale = 1f, Action onLanding = null)
	{
		var hit = new PendingHit(volley, target, origin, position, new AttackIdentity(volley.Cast.Caster.GetInstanceId(), ++_sequence),
			_clock + delay, strike, damageScale, onLanding);
		// Later waves can schedule new hits while another cast is still in flight.
		int index = _pending.Count;
		while (index > 0 && _pending[index - 1].Due > hit.Due) index--;
		_pending.Insert(index, hit);
	}

	/// <summary>The running count of scheduled hits and showers, which numbers contacts and varies cosmetic seeds.</summary>
	internal ulong Sequence => _sequence;
	internal ulong NextSequence() => ++_sequence;

	public void Cancel()
	{
		_pending.Clear(); SetPhysicsProcess(false);
		var visuals = _cast.Cancel();
		foreach (var group in visuals)
		{
			if (!IsInstanceValid(group)) continue;
			for (int i = group.GetChildCount() - 1; i >= 0; i--)
			{
				Node child = group.GetChild(i);
				if (child is Projectile projectile) projectile.Cancel();
				if (child is IPooledNode && ScenePool.IsTracked(child)) ScenePool.Despawn(child);
			}
		}
		AreaCastLifecycle.ClearVisuals(visuals);
	}
	public override void _ExitTree() => Cancel();
}