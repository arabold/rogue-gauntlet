using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Samples enemy owners once and delivers focused flights, arcs or falling strikes. Every reach is measured to the body's
/// edge. A strike's direct hit takes the full hit and the rest of its splash the definition's share (part 4b of
/// <c>docs/specs/combat-roles-plan.md</c>).
/// </summary>
public partial class TargetedSpell : Node, ICombatSpell
{
	[Export] public TargetedSpellDefinition Definition { get; set; }
	[Export] public PackedScene VisualScene { get; set; }
	[Export] public PackedScene DebrisScene { get; set; }
	[Export] public Node3D VisualRoot { get; set; }
	public string DisplayName => Definition?.SpellName ?? "";
	public int LevelCount => Definition?.LevelCount ?? 0;
	public DamageDeliveryKind? Delivery => Definition?.IsAreaTargeting == true ? DamageDeliveryKind.AreaImpact : DamageDeliveryKind.Projectile;
	public IEnumerable<string> DescribeLevel(in SpellPower power) => Definition?.DescribeLevel(power) ?? [];
	/// <summary>A forward spell warns with the cone it picks targets in; an area-targeted one with the reach its strikes land in.</summary>
	public AttackWarning Warning(int level) => Definition?.IsValidLevel(level) != true ? default
		: Definition.IsAreaTargeting ? AttackWarning.Circle(Definition.Radius) : AttackWarning.Aimed(Definition.Radius, Definition.AimingAngle);
	public bool CanCast(in SpellCastContext context) => GodotObject.IsInstanceValid(context.Caster)
		&& Definition?.IsValidLevel(context.Power.Level) == true && VisualScene != null && VisualRoot != null;
	private readonly AreaCastLifecycle _cast = new();
	private readonly List<PendingHit> _pending = [];
	private double _clock;
	private ulong _sequence;
	/// <summary>
	/// One scheduled contact: a strike on <paramref name="Position"/> (<paramref name="IsStrike"/>), or a focused hit on
	/// <paramref name="Target"/> that misses once it has left <see cref="TargetedSpellDefinition.HitRadius"/> of where it stood.
	/// </summary>
	private sealed record PendingHit(Node3D Caster, Node3D Target, Vector3 Origin, Vector3 Position, World3D World,
		AttackStats Damage, ContactPayload Payload, RandomNumberGenerator Random, AttackIdentity Identity, AttackIdentity Parent,
		double Due, bool IsStrike = false);
	/// <summary>What every shot of one cast shares; <paramref name="Payload"/> rides on its direct hits.</summary>
	private readonly record struct Release(SpellEffectGroup Group, int Level, AreaVisibility Visibility, World3D World, Node3D Caster,
		AttackStats Hit, ContactPayload Payload, RandomNumberGenerator Random, AttackIdentity Parent);

	public override void _Ready() => SetPhysicsProcess(false);
	public override void _PhysicsProcess(double delta)
	{
		_clock += delta;
		while (_pending.Count > 0 && _pending[0].Due <= _clock)
		{
			var hit = _pending[0]; _pending.RemoveAt(0);
			if (!IsInstanceValid(hit.Caster) || !hit.Caster.IsInsideTree()) continue;
			if (hit.IsStrike) Strike(hit);
			else if (IsInstanceValid(hit.Target) && AreaSpellTargets.IsVisible(hit.Target, hit.World, hit.Origin)
				&& AreaSpellTargets.Reaches(hit.Target, hit.Position, Definition.HitRadius))
				Direct(hit, hit.Target, Contact(hit, dodgeable: true));
		}
		if (_pending.Count == 0) SetPhysicsProcess(false);
	}

	/// <summary>
	/// A strike on a point: the monster whose body edge lies within <see cref="TargetedSpellDefinition.StrikeRadius"/> of it,
	/// the nearest if several, takes the full hit directly, and everyone else within the splash its share.
	/// </summary>
	private void Strike(PendingHit hit)
	{
		var targets = AreaSpellTargets.Capture(this, hit.Caster, hit.Position, Definition.HitRadius, hit.World);
		if (targets is not { Length: > 0 }) return;
		// A strike is escaped, not dodged through, its direct hit included; a raised guard still holds it.
		var contact = Contact(hit, dodgeable: false);
		Node3D struck = targets.Where(target => AreaSpellTargets.Reaches(target, hit.Position, Definition.StrikeRadius)
				&& AreaSpellTargets.IsVisible(target, hit.World, hit.Position))
			.OrderBy(target => AreaSpellTargets.EdgeDistance(target, hit.Position)).FirstOrDefault();
		bool IsActive() => IsInstanceValid(hit.Caster) && hit.Caster.IsInsideTree();
		if (struck != null)
		{
			Direct(hit, struck, contact);
			if (!IsActive()) return;
			targets = [.. targets.Where(target => target != struck)];
		}
		if (Definition.SplashDamageScale > 0)
			AreaSpellTargets.Resolve(targets, hit.World, hit.Position, Heading(hit), contact, hit.Damage.Scaled(Definition.SplashDamageScale), IsActive);
	}

	/// <summary>
	/// The full hit on <paramref name="target"/>, landing as a projectile along the shot's heading so rear hits count, and
	/// carrying the spell's effect, which a splash leaves out.
	/// </summary>
	private static void Direct(PendingHit hit, Node3D target, DamageContext contact)
	{
		var (amount, critical) = hit.Damage.Roll(hit.Random);
		var directed = hit.Payload.Carry(contact with { DeliveryKind = DamageDeliveryKind.Projectile, IncomingDirection = Heading(hit),
			Amount = amount, Critical = critical });
		((ICombatDamageable)target).ResolveDamage(in directed);
	}

	/// <summary>The contact one pending hit's damage shares; a focused strike can be dodged, a strike on a point only escaped.</summary>
	private DamageContext Contact(PendingHit hit, bool dodgeable) => new()
	{
		ExecutionId = hit.Identity,
		Parent = hit.Parent,
		SourceNode = this,
		OwnerNode = hit.Caster,
		Faction = HurtBoxComponent.GetDamageSource(hit.Caster),
		Random = hit.Random,
		DefenseTraits = dodgeable ? AttackDefenseTraits.Dodgeable | AttackDefenseTraits.Guardable : AttackDefenseTraits.Guardable,
		DeliveryKind = DamageDeliveryKind.AreaImpact,
		Element = Definition.Element
	};

	/// <summary>The flat direction from where the hit left to where it lands, forward when they coincide.</summary>
	private static Vector3 Heading(PendingHit hit)
	{
		Vector3 flat = (hit.Position - hit.Origin) with { Y = 0 };
		return flat.LengthSquared() >= .0001f ? flat.Normalized() : Vector3.Forward;
	}

	public bool Cast(in SpellCastContext context, RandomNumberGenerator random)
	{
		int level = context.Power.Level;
		if (!CanCast(in context) || !AreaCastLifecycle.TryCapture(this, in context, VisualRoot, random, Definition.Radius, out var cast)) return false;
		Node template = VisualScene.Instantiate();
		bool valid = Definition.Delivery switch
		{
			TargetDeliveryKind.Fireball => template is Projectile,
			TargetDeliveryKind.Traveling => template is TravelingEffectVisual { Timeline: not null, Core: not null, Shell: not null },
			TargetDeliveryKind.Chain => template is LightningArc { Timeline: not null },
			TargetDeliveryKind.Rockfall => template is EarthSpellVisual { Kind: EarthSpellVisual.EarthKind.Rockfall, Fall: not null, Timeline: not null },
			TargetDeliveryKind.Meteor => template is FireSpellVisual { Meteor.Fall: not null, Timeline: not null },
			_ => false
		};
		template?.Free();
		if (!valid) return false;
		int count = Definition.TargetsByLevel[level - 1];
		List<Node3D> candidates = Definition.IsAreaTargeting
			? cast.Targets.Where(target => AreaSpellTargets.IsEligible(target, cast.World, cast.Origin)).ToList()
			: AreaSpellTargets.FilterForward(cast.Targets, cast.Origin, cast.Facing, Definition.AimingAngle, cast.World);

		var group = new SpellEffectGroup(); VisualRoot.AddChild(group); _cast.Track(group);
		var release = new Release(group, level, AreaVisibility.Capture(cast.World, cast.Origin, Definition.Radius), cast.World, context.Caster,
			context.Power.ResolveDamage(Definition.DamageScaleByLevel[level - 1]), Definition.PayloadAt(level), random, cast.Parent);
		if (Definition.Delivery == TargetDeliveryKind.Chain) CastChain(cast, candidates, count, release);
		else if (Definition.IsAreaTargeting) CastShower(cast, candidates, count, release);
		else CastForward(cast, candidates, count, release);
		_pending.Sort((a, b) => a.Due.CompareTo(b.Due));
		if (_pending.Count > 0) SetPhysicsProcess(true);
		return true;
	}

	/// <summary>
	/// One shot at each of up to <paramref name="count"/> monsters in the aiming cone, nearest the centre line first. Shots
	/// beyond them fly a fan <see cref="TargetedSpellDefinition.ScatterSpacing"/> apart, centred on the aimed monster or
	/// straight ahead without one, and land like any shot on their line at the aimed monster's distance; a Fireball bursts
	/// on whatever it touches first. Nothing turns toward a monster, so a close or big one takes several direct hits and a
	/// far one the splashes.
	/// </summary>
	private void CastForward(AreaCastLifecycle.Cast cast, List<Node3D> candidates, int count, in Release release)
	{
		Node3D aimed = candidates.Count > 0 ? candidates[0] : null;
		Vector3 aim = cast.Facing;
		float distance = float.PositiveInfinity;
		if (aimed != null)
		{
			Vector3 toAimed = (aimed.GlobalPosition - cast.Origin) with { Y = 0 };
			if (toAimed.LengthSquared() > .0001f) aim = toAimed.Normalized();
			distance = toAimed.Length();
		}
		Vector3 start = cast.Origin + Vector3.Up;
		for (int i = 0; i < count; i++)
		{
			Node3D target = i < candidates.Count ? candidates[i] : null;
			// The fan's centre is the aimed monster's own shot, or the first shot when there is none.
			Vector3 position = target?.GlobalPosition
				?? ForwardPosition(cast, aim.Rotated(Vector3.Up, Mathf.DegToRad(FanAngle(i - candidates.Count + (aimed != null ? 1 : 0)))), distance);
			double delay = Spawn(release, VisualScene, start, position + Vector3.Up, i, target);
			// A Fireball's projectile resolves its own contact.
			if (Definition.Delivery == TargetDeliveryKind.Fireball) continue;
			if (Definition.SplashOnImpact) AddHit(release, null, cast.Origin, position, delay, strike: true);
			else if (target != null) AddHit(release, target, cast.Origin, position, delay);
		}
	}

	/// <summary>Degrees off the fan's centre for its <paramref name="index"/>-th shot: the centre, then one spacing further out on alternate sides.</summary>
	private float FanAngle(int index) => (index + 1) / 2 * (index % 2 == 1 ? 1f : -1f) * Definition.ScatterSpacing;

	/// <summary>
	/// Each wave drops one strike on each of up to <paramref name="count"/> shuffled monsters and the rest on random clear
	/// spots, where they still strike whoever stands there, plus cosmetic debris.
	/// </summary>
	private void CastShower(AreaCastLifecycle.Cast cast, List<Node3D> candidates, int count, in Release release)
	{
		var cosmetic = new RandomNumberGenerator { Seed = GetInstanceId() ^ ++_sequence * 7919UL };
		int waves = Definition.WavesAt(release.Level), debrisPerWave = Mathf.Max(2, release.Level + 1);
		Vector3 start = cast.Origin + Vector3.Up;
		for (int wave = 0; wave < waves; wave++)
		{
			float waveDelay = wave * Definition.WaveInterval;
			GenerationRandom.Shuffle(candidates, release.Random);
			for (int i = 0; i < count; i++)
			{
				Node3D target = i < candidates.Count ? candidates[i] : null;
				Vector3 position = target?.GlobalPosition ?? CosmeticPosition(cast, cosmetic);
				AddHit(release, null, cast.Origin, position, Spawn(release, VisualScene, start, position + Vector3.Up, i, target, waveDelay, wave), strike: true);
			}
			if (DebrisScene != null)
				for (int i = 0; i < debrisPerWave; i++)
					Spawn(release, DebrisScene, start, CosmeticPosition(cast, cosmetic) + Vector3.Up, count + i, null, waveDelay, wave, debris: true);
		}
	}

	/// <summary>
	/// Chain Lightning: the first arc strikes the aimed monster and each later one the nearest unvisited monster within hop
	/// range of the last, one hop every <see cref="TargetedSpellDefinition.HopInterval"/>. A relaying chain that runs out
	/// of monsters returns to the caster, using up that hop, and strikes again from there as far as the spell's radius,
	/// with every monster eligible again; any other chain ends there.
	/// </summary>
	private void CastChain(AreaCastLifecycle.Cast cast, List<Node3D> candidates, int hops, in Release release)
	{
		var visited = new HashSet<Node3D>();
		Vector3 from = cast.Origin, start = cast.Origin + Vector3.Up;
		bool atCaster = true;
		for (int hop = 0; hop < hops; hop++)
		{
			float delay = hop * Definition.HopInterval;
			Node3D target = hop == 0 ? candidates.FirstOrDefault()
				: NextChainTarget(cast.Targets, from, visited, cast.World, atCaster ? Definition.Radius : Definition.ChainBounceRadius);
			if (target == null)
			{
				// With nothing aimed at, the first arc still flies ahead.
				if (hop == 0) Spawn(release, VisualScene, start, ForwardPosition(cast, cast.Facing) + Vector3.Up, hop, null, delay);
				else if (Definition.RelaysThroughCaster && !atCaster)
				{
					Spawn(release, VisualScene, start, cast.Origin + Vector3.Up, hop, null, delay);
					visited.Clear(); from = cast.Origin; start = cast.Origin + Vector3.Up; atCaster = true;
					continue;
				}
				break;
			}
			visited.Add(target);
			Vector3 position = target.GlobalPosition;
			AddHit(release, target, from, position, Spawn(release, VisualScene, start, position + Vector3.Up, hop, target, delay));
			from = position; start = position + Vector3.Up; atCaster = false;
		}
	}

	private void AddHit(in Release release, Node3D target, Vector3 origin, Vector3 position, double delay, bool strike = false) =>
		_pending.Add(new PendingHit(release.Caster, target, origin, position, release.World, release.Hit, release.Payload, release.Random,
			new AttackIdentity(release.Caster.GetInstanceId(), ++_sequence), release.Parent, _clock + delay, strike));

	/// <summary>The nearest targetable, unvisited monster in sight of <paramref name="from"/> whose body edge lies within <paramref name="reach"/>.</summary>
	private static Node3D NextChainTarget(IEnumerable<Node3D> candidates, Vector3 from, HashSet<Node3D> visited, World3D world, float reach)
	{
		Node3D best = null;
		float bestDistance = reach;
		foreach (var candidate in candidates)
		{
			if (visited.Contains(candidate) || !AttackController.IsTargetable(candidate)) continue;
			float distance = AreaSpellTargets.EdgeDistance(candidate, from);
			if (distance > bestDistance || !AreaSpellTargets.IsVisible(candidate, world, from)) continue;
			bestDistance = distance;
			best = candidate;
		}
		return best;
	}

	/// <summary>
	/// Spawn one shot's visual from <paramref name="start"/> to <paramref name="end"/> after <paramref name="delay"/> and
	/// return when it lands. A Fireball's projectile resolves its own contact: restricted to its target without a splash,
	/// otherwise striking whatever it touches first.
	/// </summary>
	private double Spawn(in Release release, PackedScene scene, Vector3 start, Vector3 end, int index, Node3D target,
		float delay = 0, int wave = 0, bool debris = false)
	{
		int level = release.Level;
		Node node = scene.Instantiate();
		switch (node)
		{
			case Projectile projectile:
				release.Group.AddChild(projectile); projectile.EffectRoot = release.Group; projectile.Element = Definition.Element;
				float effectScale = 1.0f + .28f * (level - 1);
				if (Definition.SplashOnImpact || target == null)
					projectile.ConfigureSplash(Definition.SplashOnImpact ? Definition.HitRadius : 0, Definition.SplashDamageScale, effectScale);
				else projectile.RestrictToTarget(target, effectScale);
				Vector3 displacement = end - start;
				// A splash is escaped like any spell area, not dodged through, but a raised guard still holds it.
				projectile.Initialize(start, displacement.Normalized(), Definition.ProjectileSpeed, displacement.Length() + .5f, release.Hit,
					release.Caster, areaDefenseTraits: AttackDefenseTraits.Guardable, randomSeed: release.Random.Randi(), parentExecution: release.Parent,
					effects: release.Payload.Effects, effectDose: release.Payload.Dose);
				// The spell's entries, not a weapon's default poise; the projectile's splash carries none.
				projectile.Impact = new AttackImpact(0, 0);
				FireballSpell.ConfigureProjectileVisual(projectile, level);
				return 0;
			case TravelingEffectVisual flight:
				flight.Configure(start, end, level, release.Visibility); flight.ImpactGroundHeight = start.Y - 1;
				release.Group.AddChild(flight);
				return Mathf.Max(.08f, start.DistanceTo(end) / Mathf.Max(flight.Speed, .01f));
			case LightningArc arc:
				arc.Configure(start, end, GetInstanceId() ^ (ulong)index * 7919UL); arc.Width *= .85f + .18f * (level - 1);
				arc.Timeline.StartDelay = delay;
				release.Group.AddChild(arc);
				return delay;
			case EarthSpellVisual rock:
				rock.ConfigureLevel(level); rock.StartDelay = delay + index * .04f; rock.Cosmetic = debris;
				rock.ShapeSeed = GetInstanceId() ^ (_sequence << 8) ^ (ulong)(wave * 31 + index + 1) * 7919UL;
				if (debris) rock.Scale *= .55f;
				release.Group.AddChild(rock); rock.GlobalPosition = end - Vector3.Up;
				return rock.StartDelay + rock.Fall.FlightTime;
			case FireSpellVisual meteor:
				meteor.ConfigureLevel(level); meteor.StartDelay = delay + index * .035f; meteor.Cosmetic = debris;
				if (debris) meteor.Scale *= .55f;
				release.Group.AddChild(meteor); meteor.GlobalPosition = end - Vector3.Up;
				meteor.SetVisibility(release.Visibility);
				return meteor.StartDelay + meteor.Meteor.Fall.FlightTime;
			default:
				node?.Free(); return 0;
		}
	}

	/// <summary>
	/// The point <paramref name="distance"/> along <paramref name="direction"/>, or the farthest clear one within the spell's
	/// radius when a wall stands nearer: it stops short of the wall but never at the caster, since a shot aimed at its own
	/// origin has no direction and would hang in place.
	/// </summary>
	private Vector3 ForwardPosition(AreaCastLifecycle.Cast cast, Vector3 direction, float distance = float.PositiveInfinity)
	{
		float reach = WorldSight.ClearDistance(cast.World, cast.Origin + Vector3.Up, direction, Definition.Radius);
		return cast.Origin + direction * Mathf.Max(Mathf.Min(distance, reach - .5f), 1);
	}

	/// <summary>A random clear spot for shower debris, else straight ahead.</summary>
	private Vector3 CosmeticPosition(AreaCastLifecycle.Cast cast, RandomNumberGenerator random)
	{
		for (int attempt = 0; attempt < 16; attempt++)
		{
			float angle = random.RandfRange(0, Mathf.Tau), distance = random.RandfRange(1, Definition.Radius);
			Vector3 point = cast.Origin + new Vector3(Mathf.Cos(angle) * distance, 0, Mathf.Sin(angle) * distance);
			if (WorldSight.IsClear(cast.World, cast.Origin + Vector3.Up, point + Vector3.Up)) return point;
		}
		return ForwardPosition(cast, cast.Facing);
	}
	public void Cancel()
	{
		_pending.Clear(); SetPhysicsProcess(false);
		var visuals = _cast.Cancel();
		foreach (var group in visuals)
			if (IsInstanceValid(group)) foreach (var projectile in group.GetChildren().OfType<Projectile>()) projectile.Cancel();
		AreaCastLifecycle.ClearVisuals(visuals);
	}
	public override void _ExitTree() => Cancel();
}
