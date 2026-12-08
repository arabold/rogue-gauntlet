using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>Samples enemy owners once and delivers focused flights, arcs or falling strikes.</summary>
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
	private sealed record PendingHit(Node3D Caster, Node3D Target, Vector3 Origin, Vector3 Position,
		World3D World, float Radius, AttackStats Damage, RandomNumberGenerator Random, AttackIdentity Identity, AttackIdentity Parent,
		double Due, bool IsAreaImpact = false);

	public override void _Ready() => SetPhysicsProcess(false);
	public override void _PhysicsProcess(double delta)
	{
		_clock += delta;
		while (_pending.Count > 0 && _pending[0].Due <= _clock)
		{
			var hit = _pending[0]; _pending.RemoveAt(0);
			if (!IsInstanceValid(hit.Caster) || !hit.Caster.IsInsideTree()) continue;

			var baseContact = new DamageContext
			{
				ExecutionId = hit.Identity,
				Parent = hit.Parent,
				SourceNode = this,
				OwnerNode = hit.Caster,
				Faction = HurtBoxComponent.GetDamageSource(hit.Caster),
				Random = hit.Random,
				// A focused strike can be dodged; an area strike only escaped.
				DefenseTraits = hit.IsAreaImpact ? AttackDefenseTraits.Guardable : AttackDefenseTraits.Dodgeable | AttackDefenseTraits.Guardable,
				DeliveryKind = hit.IsAreaImpact ? DamageDeliveryKind.AreaImpact : DamageDeliveryKind.Projectile,
				Element = Definition.Element
			};

			if (hit.IsAreaImpact)
			{
				var targets = AreaSpellTargets.Capture(this, hit.Caster, hit.Position, hit.Radius, hit.World);
				if (targets is { Length: > 0 })
				{
					Vector3 flat = hit.Position - hit.Origin; flat.Y = 0;
					Vector3 facing = flat.LengthSquared() >= .0001f ? flat.Normalized() : Vector3.Forward;
					AreaSpellTargets.Resolve(targets, hit.World, hit.Position, facing, baseContact, hit.Damage,
						() => IsInstanceValid(hit.Caster) && hit.Caster.IsInsideTree());
				}
			}
			else if (hit.Target != null && AttackController.IsLivingTarget(hit.Target) && AreaSpellTargets.IsVisible(hit.Target, hit.World, hit.Origin)
				&& hit.Target.GlobalPosition.DistanceTo(hit.Position) <= hit.Radius)
			{
				Vector3 direction = hit.Position - hit.Origin; direction.Y = 0;
				var (amount, critical) = hit.Damage.Roll(hit.Random);
				var directed = baseContact with { IncomingDirection = direction.Normalized(), Amount = amount, Critical = critical };
				((ICombatDamageable)hit.Target).ResolveDamage(in directed);
			}
		}
		if (_pending.Count == 0) SetPhysicsProcess(false);
	}

	public bool Cast(in SpellCastContext context, RandomNumberGenerator random)
	{
		Node3D caster = context.Caster;
		SpellPower power = context.Power;
		int level = power.Level;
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
		AttackStats hit = power.ResolveDamage(Definition.DamageScaleByLevel[level - 1]);
		bool shower = Definition.IsAreaTargeting;
		List<Node3D> candidates = Definition.IsAreaTargeting
			? cast.Targets.Where(target => AreaSpellTargets.IsEligible(target, cast.World, cast.Origin)).ToList()
			: AreaSpellTargets.FilterForward(cast.Targets, cast.Origin, cast.Facing, Definition.AimingAngle, cast.World);

		var group = new SpellEffectGroup(); VisualRoot.AddChild(group); _cast.Track(group);
		var cosmetic = new RandomNumberGenerator { Seed = GetInstanceId() ^ ++_sequence * 7919UL };
		AreaVisibility visibility = AreaVisibility.Capture(cast.World, cast.Origin, Definition.Radius);
		int waves = Definition.IsAreaTargeting ? Definition.WavesAt(level) : 1;
		bool chain = Definition.Delivery == TargetDeliveryKind.Chain;
		int debrisPerWave = Mathf.Max(2, level + 1);

		for (int wave = 0; wave < waves; wave++)
		{
			float waveOffset = wave * Definition.WaveInterval;
			if (Definition.IsAreaTargeting) GenerationRandom.Shuffle(candidates, random);
			Vector3 previous = cast.Origin + Vector3.Up;
			Node3D previousTarget = null;
			int candidateCount = candidates.Count;
			HashSet<Node3D> chainedTargets = chain ? [] : null;

			for (int i = 0; i < count; i++)
			{
				Node3D target = chain
					? (i == 0 ? (candidateCount > 0 ? candidates[0] : null) : NextChainTarget(cast.Targets, previousTarget, chainedTargets, cast.World, Definition.ChainBounceRadius))
					: (i < candidateCount ? candidates[i] : null);
				if (chain)
				{
					if (i > 0 && target == null) break;
					if (target != null) chainedTargets.Add(target);
				}

				Vector3 position;
				Vector3 start;
				Vector3 end;

				if (target != null)
				{
					position = target.GlobalPosition;
					bool jump = chain && i > 0;
					start = jump ? previous : cast.Origin + Vector3.Up;
					end = position + Vector3.Up;
				}
				else
				{
					start = cast.Origin + Vector3.Up;
					if (Definition.IsAreaTargeting)
					{
						position = CosmeticPosition(cast, cosmetic);
						end = position + Vector3.Up;
					}
					else
					{
						Vector3 direction = cast.Facing;
						if (i > 0 || candidateCount > 0)
						{
							float halfSpread = Definition.SpreadAngle * 0.5f;
							float angleOffset = random.RandfRange(-halfSpread, halfSpread);
							direction = cast.Facing.Rotated(Vector3.Up, Mathf.DegToRad(angleOffset)).Normalized();
						}
						position = ForwardPosition(cast, direction);
						end = position + Vector3.Up;
					}
				}

				bool primaryEmptyShot = target == null && i == 0 && candidateCount == 0 && !Definition.IsAreaTargeting;
				bool splashForward = Definition.SplashOnImpact && (target != null || primaryEmptyShot);
				double delay = Spawn(group, VisualScene, level, start, end, i, visibility, target, splashForward, caster, hit, random, parent: cast.Parent, waveDelay: waveOffset, waveIndex: wave);
				previous = end; previousTarget = target;
				if (Definition.IsAreaTargeting || (Definition.Delivery != TargetDeliveryKind.Fireball && (target != null || splashForward)))
					_pending.Add(new PendingHit(caster, target, chain ? start - Vector3.Up : cast.Origin, position, cast.World, Definition.HitRadius,
						hit, random, new AttackIdentity(caster.GetInstanceId(), ++_sequence), cast.Parent, _clock + delay, IsAreaImpact: Definition.IsAreaTargeting || splashForward));
				if (chain && target == null) break;
			}
			if (shower && DebrisScene != null)
				for (int i = 0; i < debrisPerWave; i++)
					Spawn(group, DebrisScene, level, cast.Origin + Vector3.Up, CosmeticPosition(cast, cosmetic) + Vector3.Up,
						count + i, visibility, null, false, caster, default, random, true, waveDelay: waveOffset, waveIndex: wave);
		}
		_pending.Sort((a, b) => a.Due.CompareTo(b.Due));
		if (_pending.Count > 0) SetPhysicsProcess(true);
		return true;
	}

	private static Node3D NextChainTarget(IEnumerable<Node3D> candidates, Node3D fromTarget, HashSet<Node3D> visited, World3D world, float bounceRadius)
	{
		if (fromTarget == null) return null;
		Node3D best = null;
		float bestDist = bounceRadius;
		foreach (var candidate in candidates)
		{
			if (visited.Contains(candidate) || !AttackController.IsTargetable(candidate)) continue;
			float dist = fromTarget.GlobalPosition.HorizontalDistanceTo(candidate.GlobalPosition);
			if (dist > bestDist) continue;
			if (!AreaSpellTargets.IsVisible(candidate, world, fromTarget.GlobalPosition)) continue;
			bestDist = dist;
			best = candidate;
		}
		return best;
	}

	private double Spawn(SpellEffectGroup group, PackedScene scene, int level, Vector3 start, Vector3 end, int index,
		AreaVisibility visibility, Node3D target, bool splashForward, Node3D caster, AttackStats hit, RandomNumberGenerator random, bool debris = false,
		AttackIdentity parent = default, float waveDelay = 0, int waveIndex = 0)
	{
		Node node = scene.Instantiate();
		switch (node)
		{
			case Projectile projectile:
				group.AddChild(projectile); projectile.EffectRoot = group; projectile.Element = Definition.Element;
				float effectScale = 1.0f + .28f * (level - 1);
				if (splashForward) projectile.ConfigureSplash(Definition.HitRadius, effectScale);
				else projectile.RestrictToTarget(target, effectScale);
				Vector3 displacement = end - start;
				// A splash is escaped like any spell area, not dodged through, but a raised guard still holds it.
				projectile.Initialize(start, displacement.Normalized(), Definition.ProjectileSpeed, displacement.Length() + .5f, hit,
					caster, areaDefenseTraits: AttackDefenseTraits.Guardable,
					randomSeed: target != null ? random.Randi() : GetInstanceId() ^ (ulong)(index + 1) * 7919UL, parentExecution: parent);
				FireballSpell.ConfigureProjectileVisual(projectile, level);
				return 0;
			case TravelingEffectVisual flight:
				flight.Configure(start, end, level, visibility); flight.ImpactGroundHeight = start.Y - 1;
				group.AddChild(flight);
				return Mathf.Max(.08f, start.DistanceTo(end) / Mathf.Max(flight.Speed, .01f));
			case LightningArc arc:
				arc.Configure(start, end, GetInstanceId() ^ (ulong)index * 7919UL); arc.Width *= .85f + .18f * (level - 1); group.AddChild(arc); return 0;
			case EarthSpellVisual rock:
				rock.ConfigureLevel(level); rock.StartDelay = waveDelay + index * .04f; rock.Cosmetic = debris;
				rock.ShapeSeed = GetInstanceId() ^ (_sequence << 8) ^ (ulong)(waveIndex * 31 + index + 1) * 7919UL;
				if (debris) rock.Scale *= .55f;
				group.AddChild(rock); rock.GlobalPosition = end - Vector3.Up;
				return rock.StartDelay + rock.Fall.FlightTime;
			case FireSpellVisual meteor:
				meteor.ConfigureLevel(level); meteor.StartDelay = waveDelay + index * .035f; meteor.Cosmetic = debris;
				if (debris) meteor.Scale *= .55f;
				group.AddChild(meteor); meteor.GlobalPosition = end - Vector3.Up;
				meteor.SetVisibility(visibility);
				return meteor.StartDelay + meteor.Meteor.Fall.FlightTime;
			default:
				node?.Free(); return 0;
		}
	}

	/// <summary>
	/// The farthest clear point along <paramref name="direction"/> within the spell's radius, stopping short of a wall but never at the caster:
	/// a shot aimed at its own origin has no direction and would hang in place.
	/// </summary>
	private Vector3 ForwardPosition(AreaCastLifecycle.Cast cast, Vector3 direction)
	{
		float reach = WorldSight.ClearDistance(cast.World, cast.Origin + Vector3.Up, direction, Definition.Radius);
		return cast.Origin + direction * Mathf.Max(reach - .5f, 1);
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
