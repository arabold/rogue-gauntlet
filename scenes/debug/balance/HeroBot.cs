using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>How the <see cref="HeroBot"/> plays, kept in <c>scripts/balance/hero_bot.json</c> and held against recorded playtests by <c>simulate.py bot --check</c>.</summary>
/// <param name="Reaction">Mean seconds from an attack's start until the player acts on it.</param>
/// <param name="Spread">Standard deviation of those reactions, in seconds.</param>
/// <param name="Attention">Share of the attacks aimed at them that the player acts on at all.</param>
/// <param name="Caution">Share of their own swings after which the player steps out of reach before the next.</param>
/// <param name="Hesitation">Mean seconds between being able to swing and swinging.</param>
/// <param name="Misjudgement">How far out of reach the player starts a swing, in metres: the spread of a one-sided error, since people swing early.</param>
public sealed record HeroBotSkill(float Reaction, float Spread, float Attention, float Caution, float Hesitation, float Misjudgement);

/// <summary>
/// Plays the real hero through its input, as a person with a melee weapon does: it walks up to the nearest monster, swings,
/// steps back out, and gets away from the attacks it notices, late or not at all. It sees only what a player sees, which
/// is that a monster has begun an attack, and everything it does goes through the press buffer, dodge charges and action
/// gates. It casts no spells, drinks nothing and never guards. Its choices come from its own seeded stream, so a run replays.
/// </summary>
public partial class HeroBot : Node
{
	/// <summary>No person reacts faster than this, in seconds.</summary>
	private const float FastestReaction = .12f;
	/// <summary>Metres beyond a melee attack's reach at which the player still minds it.</summary>
	private const float Wariness = 1.5f;
	/// <summary>Metres at which a shot or spell is minded.</summary>
	private const float ShotWariness = 14f;
	/// <summary>Seconds a step back out of reach lasts.</summary>
	private const float StepBack = .45f;
	/// <summary>Metres kept from the arena's edge.</summary>
	private const float EdgeMargin = 3f;
	private const int Headings = 12;

	private readonly Player _hero;
	private readonly HeroBotSkill _skill;
	private readonly Func<EnemyBase> _target;
	private readonly Rect2 _bounds;
	private readonly RandomNumberGenerator _random = new();
	/// <summary>The attacks seen, each with when the player acts on it: never for one they miss.</summary>
	private readonly Dictionary<AttackIdentity, double> _seen = [];
	private double _clock, _swingAt, _stepBackUntil;
	private float _judgedReach;
	private bool _swinging;

	/// <summary>Plays <paramref name="hero"/> against what <paramref name="target"/> names, inside <paramref name="bounds"/>.</summary>
	public HeroBot(Player hero, HeroBotSkill skill, Func<EnemyBase> target, Rect2 bounds, ulong seed)
	{
		(_hero, _skill, _target, _bounds) = (hero, skill, target, bounds);
		_random.Seed = GenerationRandom.DeriveSeed(seed, "debug.hero.bot");
	}

	public override void _Ready() => ProcessPhysicsPriority = CombatPhysics.Input;

	public override void _PhysicsProcess(double delta)
	{
		_clock += delta;
		var threats = Threats();
		if (threats.Any(threat => _seen[threat.Attack] <= _clock)) Escape(threats);
		else Fight();
	}

	/// <summary>Every attack under way that could reach the hero, noticing the new ones.</summary>
	private List<(EnemyBase Monster, AttackIdentity Attack)> Threats()
	{
		var threats = new List<(EnemyBase, AttackIdentity)>();
		foreach (EnemyBase monster in GetTree().GetNodesInGroup("enemy").OfType<EnemyBase>())
		{
			if (monster.IsDead || monster.AttackController is not { IsAttacking: true } attack || attack.Phase == ActorActionPhase.Recovery) continue;
			bool distant = attack.IsRanged || attack.CurrentAttack?.MeleeContact == null;
			float reach = distant ? ShotWariness : attack.CurrentAttack.MeleeContact.Reach + monster.BodyRadius + attack.CurrentAttack.TravelDistance + Wariness;
			if (monster.GlobalPosition.HorizontalDistanceTo(_hero.GlobalPosition) > reach) continue;
			if (!_seen.ContainsKey(attack.CurrentExecutionId)) _seen[attack.CurrentExecutionId] = Notice(attack);
			threats.Add((monster, attack.CurrentExecutionId));
		}
		return threats;
	}

	/// <summary>When the player acts on a new attack. A shot is dodged as it leaves, however early its draw is seen.</summary>
	private double Notice(AttackController attack)
	{
		if (_random.Randf() >= _skill.Attention) return double.PositiveInfinity;
		float reaction = Mathf.Max(FastestReaction, _random.Randfn(_skill.Reaction, _skill.Spread));
		return _clock + (attack.IsRanged ? Mathf.Max(reaction, attack.CurrentAttack.HitWindowStart + _random.Randfn(0, _skill.Spread / 2)) : reaction);
	}

	/// <summary>Dodges the attack acted on, once, and keeps walking clear until it is over.</summary>
	private void Escape(List<(EnemyBase Monster, AttackIdentity Attack)> threats)
	{
		var acted = threats.Where(threat => _seen[threat.Attack] <= _clock).ToArray();
		Steer(acted.FirstOrDefault(threat => threat.Monster.AttackController.IsRanged).Monster is { } shooter
			? Aside(shooter) : Clear(acted.Select(threat => threat.Monster)));
		if (!acted.Any(threat => _clock - _seen[threat.Attack] < 1.0 / Engine.PhysicsTicksPerSecond)) return;
		_hero.InputController.PushIntent(PlayerIntent.Dodge);
	}

	/// <summary>Across a shot's path, to the side with more room: straight back would stay in it.</summary>
	private Vector3 Aside(EnemyBase shooter)
	{
		if (!(_hero.GlobalPosition - shooter.GlobalPosition).TryNormalizeHorizontal(out Vector3 path)) return Vector3.Zero;
		Vector3 side = path.Cross(Vector3.Up);
		Vector2 center = _bounds.GetCenter();
		return side.Dot(new Vector3(center.X, 0, center.Y) - _hero.GlobalPosition) >= 0 ? side : -side;
	}

	private void Fight()
	{
		if (_target() is not { } target)
		{
			Steer(Vector3.Zero);
			return;
		}
		// A swing just ended: decide whether to step out, and when the next one comes.
		bool swinging = _hero.AttackController.IsAttacking;
		if (_swinging && !swinging)
		{
			PlanSwing();
			if (_random.Randf() < _skill.Caution) _stepBackUntil = _clock + StepBack;
		}
		_swinging = swinging;
		if (_clock < _stepBackUntil)
		{
			Steer(Clear([target]));
			return;
		}
		(target.GlobalPosition - _hero.GlobalPosition).TryNormalizeHorizontal(out Vector3 toward);
		if (target.GlobalPosition.HorizontalDistanceTo(_hero.GlobalPosition) > Reach(target) + _judgedReach)
		{
			Steer(toward);
			return;
		}
		// Within reach: face it, and press once the hands are ready.
		_hero.MovementComponent.SetLookAtDirection(toward);
		Steer(Vector3.Zero);
		if (swinging || _clock < _swingAt) return;
		_hero.InputController.PushIntent(PlayerIntent.Primary);
	}

	private void PlanSwing()
	{
		_swingAt = _clock - _skill.Hesitation * Mathf.Log(Mathf.Max(1e-6f, _random.Randf()));
		_judgedReach = Mathf.Abs(_random.Randfn(0, _skill.Misjudgement));
	}

	/// <summary>How near the hero's weapon must be to strike <paramref name="target"/>.</summary>
	private float Reach(EnemyBase target)
	{
		MeleeAttackProfile contact = _hero.AttackController.ResolveMeleeContact(_hero.Inventory.EquippedWeapon, false);
		return contact.Reach - contact.EngagementMargin + target.BodyRadius;
	}

	private void Steer(Vector3 direction) => _hero.InputComponent.InputDirection = direction;

	/// <summary>The heading that leads farthest from <paramref name="monsters"/> without running into the arena's edge.</summary>
	private Vector3 Clear(IEnumerable<EnemyBase> monsters)
	{
		Vector3 from = _hero.GlobalPosition;
		Vector3[] away = [.. monsters.Select(monster => monster.GlobalPosition)];
		Rect2 room = _bounds.Grow(-EdgeMargin);
		return Enumerable.Range(0, Headings).Select(i => Vector3.Forward.Rotated(Vector3.Up, Mathf.Tau * i / Headings)).MaxBy(heading =>
		{
			Vector3 to = from + heading * 4;
			var spot = new Vector2(to.X, to.Z);
			return away.Min(monster => monster.HorizontalDistanceTo(to)) - 3 * spot.DistanceTo(spot.Clamp(room.Position, room.End));
		});
	}
}
