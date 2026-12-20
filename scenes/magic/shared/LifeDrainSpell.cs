using Godot;
using System.Collections.Generic;

/// <summary>
/// Latches draining beams onto the nearest visible monsters while the caster stays free to move. Each tick lands one
/// contact per beam, carrying the spell's entries, and heals the caster for its share of the damage dealt; a beam snaps
/// when its monster dies, leaves sight or strays past the break range.
/// </summary>
public partial class LifeDrainSpell : Node, ICombatSpell
{
	[Export] public LifeDrainDefinition Definition { get; set; }
	[Export] public PackedScene BeamScene { get; set; }
	[Export] public Node3D VisualRoot { get; set; }

	private sealed record BeamLink(Node3D Target, DrainBeamVisual Visual);

	private sealed class DrainCast(AreaCastLifecycle.Cast frame, AttackStats hit, ContactPayload payload,
		float breakRange, float duration, float tickInterval)
	{
		public AreaCastLifecycle.Cast Frame { get; } = frame;
		public AttackStats Hit { get; } = hit;
		public ContactPayload Payload { get; } = payload;
		public float BreakRange { get; } = breakRange;
		public float Duration { get; } = duration;
		public float TickInterval { get; } = tickInterval;
		public List<BeamLink> Beams { get; } = [];
		public double Elapsed;
		public double UntilTick;
	}

	private readonly List<DrainCast> _casts = [];
	private readonly List<BeamLink> _tickBeams = [];
	private ulong _sequence;
	private ulong _generation;

	public string DisplayName => Definition?.SpellName ?? "";
	public int LevelCount => Definition?.LevelCount ?? 0;
	public DamageDeliveryKind? Delivery => DamageDeliveryKind.AreaImpact;
	public IEnumerable<string> DescribeLevel(in SpellPower power) => Definition?.DescribeLevel(power) ?? [];
	public AttackWarning Warning(int level) => Definition?.IsValidLevel(level) == true
		? AttackWarning.Circle(Definition.RangeByLevel[level - 1]) : default;

	public bool CanCast(in SpellCastContext context) => IsInstanceValid(context.Caster)
		&& Definition?.IsValidLevel(context.Power.Level) == true
		&& BeamScene != null && VisualRoot != null;

	public override void _Ready()
	{
		ProcessPhysicsPriority = CombatPhysics.Damage;
		SetPhysicsProcess(false);
	}

	public bool Cast(in SpellCastContext context, RandomNumberGenerator random)
	{
		if (!CanCast(in context)) return false;
		int level = context.Power.Level;
		float range = Definition.RangeByLevel[level - 1];
		if (!AreaCastLifecycle.TryCapture(this, in context, VisualRoot, random, range, out var captured)) return false;

		int maxBeams = Definition.BeamsByLevel[level - 1];
		var targets = AreaSpellTargets.NearestEligible(captured.Targets, captured.World, captured.Origin, maxBeams);
		if (targets.Count == 0) return true;

		AttackStats hit = context.Power.ResolveDamage(Definition.DamageScaleByLevel[level - 1]);
		var active = new DrainCast(captured, hit, Definition.PayloadAt(level), range * Definition.BreakRangeMultiplier, Definition.Duration,
			Definition.TickInterval);

		Vector3 start = captured.Origin + Vector3.Up;
		float width = 0.2f + 0.035f * (level - 1);

		foreach (var target in targets)
		{
			if (BeamScene.Instantiate() is not DrainBeamVisual beam) continue;
			beam.Configure(Definition.Duration, width, level);
			beam.UpdateEndpoints(start, target.GlobalPosition + Vector3.Up);
			VisualRoot.AddChild(beam);
			beam.ResetPhysicsInterpolation();
			active.Beams.Add(new BeamLink(target, beam));
		}

		if (active.Beams.Count == 0) return true;
		_casts.Add(active);
		SetPhysicsProcess(true);

		ulong generation = _generation;
		TickCast(active, generation);
		if (_generation == generation)
			active.UntilTick = active.TickInterval;
		return true;
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_casts.Count == 0)
		{
			SetPhysicsProcess(false);
			return;
		}

		ulong generation = _generation;
		for (int i = _casts.Count - 1; i >= 0 && _generation == generation; i--)
		{
			var cast = _casts[i];
			if (!cast.Frame.IsCasterAlive(checkHealth: true))
			{
				EndCast(cast);
				_casts.RemoveAt(i);
				continue;
			}

			cast.Elapsed += delta;
			PruneAndUpdateBeams(cast);
			if (cast.Beams.Count == 0 || cast.Elapsed >= cast.Duration)
			{
				EndCast(cast);
				_casts.RemoveAt(i);
				continue;
			}

			cast.UntilTick -= delta;
			if (cast.UntilTick <= 0.000001)
			{
				TickCast(cast, generation);
				if (_generation != generation) return;
				cast.UntilTick += cast.TickInterval;
			}
		}

		if (_casts.Count == 0) SetPhysicsProcess(false);
	}

	private static void PruneAndUpdateBeams(DrainCast cast)
	{
		Vector3 casterOrigin = cast.Frame.Caster.GlobalPosition;
		Vector3 start = casterOrigin + Vector3.Up;
		for (int i = cast.Beams.Count - 1; i >= 0; i--)
		{
			var link = cast.Beams[i];
			if (!IsBeamValid(cast, link.Target, casterOrigin))
			{
				if (IsInstanceValid(link.Visual)) link.Visual.EndEarly();
				cast.Beams.RemoveAt(i);
				continue;
			}
			if (IsInstanceValid(link.Visual))
				link.Visual.UpdateEndpoints(start, link.Target.GlobalPosition + Vector3.Up);
		}
	}

	private static bool IsBeamValid(DrainCast cast, Node3D target, Vector3 casterOrigin)
	{
		return AttackController.IsLivingTarget(target) && target is ICombatDamageable
			&& CombatAllegiance.AreHostile(cast.Frame.Caster, target) && AreaSpellTargets.Reaches(target, casterOrigin, cast.BreakRange)
			&& AreaSpellTargets.IsVisible(target, cast.Frame.World, casterOrigin);
	}

	private void TickCast(DrainCast cast, ulong generation)
	{
		if (!cast.Frame.IsCasterAlive(checkHealth: true)) return;
		Vector3 origin = cast.Frame.Caster.GlobalPosition;
		var baseContact = cast.Frame.CreateDamageContext(
			new AttackIdentity(cast.Frame.Caster.GetInstanceId(), ++_sequence),
			Definition.Element, bypassArmor: true, suppressHitReaction: true);

		_tickBeams.Clear();
		_tickBeams.AddRange(cast.Beams);
		foreach (var link in _tickBeams)
		{
			if (_generation != generation || !cast.Frame.IsCasterAlive(checkHealth: true)) break;
			if (!IsBeamValid(cast, link.Target, origin)) continue;

			Vector3 direction = link.Target.GlobalPosition - origin;
			direction.Y = 0;
			if (direction.LengthSquared() < 0.0001f) direction = -cast.Frame.Caster.GlobalBasis.Z;
			var (amount, critical) = cast.Hit.Roll(cast.Frame.Random);
			var directed = cast.Payload.Carry(baseContact with
			{
				IncomingDirection = direction.Normalized(),
				Amount = amount,
				Critical = critical
			});
			var result = ((ICombatDamageable)link.Target).ResolveDamage(in directed);
			if (_generation != generation || !cast.Frame.IsCasterAlive(checkHealth: true)) break;

			if (result.Outcome == DamageOutcome.Damaged && result.Amount > 0 && Definition.LifeStealFraction > 0
				&& cast.Frame.Caster is IBuffTarget { Health: { IsDead: false } health })
			{
				health.Heal(result.Amount * Definition.LifeStealFraction);
			}
		}
		_tickBeams.Clear();
	}

	private static void EndCast(DrainCast cast)
	{
		foreach (var link in cast.Beams)
			if (IsInstanceValid(link.Visual)) link.Visual.EndEarly();
		cast.Beams.Clear();
	}

	public void Cancel()
	{
		_generation++;
		SetPhysicsProcess(false);
		foreach (var cast in _casts) EndCast(cast);
		_casts.Clear();
		_tickBeams.Clear();
	}

	public override void _ExitTree() => Cancel();
}