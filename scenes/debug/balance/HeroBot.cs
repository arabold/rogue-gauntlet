using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>How the <see cref="HeroBot"/> plays, kept in <c>scripts/balance/hero_bot.json</c> and held against recorded playtests by <c>simulate.py bot --check</c>.</summary>
/// <param name="Reaction">Mean seconds from an attack's start until the player acts on it.</param>
/// <param name="Spread">Standard deviation of those reactions, in seconds.</param>
/// <param name="Attention">Share of the shots, spells and gatekeeper's attacks worth avoiding that the player acts on at all.</param>
/// <param name="Respect">The same share for an ordinary monster's blows: a player fighting one hand to hand mostly trades with it, even over a slow, heavy blow.</param>
/// <param name="Concern">Share of the hero's full health a melee hit must cost for the player to mind it; they trade blows with anything weaker.</param>
/// <param name="Caution">Share of their own swings after which the player steps out of reach before the next.</param>
/// <param name="Hesitation">Mean seconds between being able to swing and swinging.</param>
/// <param name="Misjudgement">How far out of reach the player starts a swing, in metres: the spread of a one-sided error, since people swing early.</param>
public sealed record HeroBotSkill(float Reaction, float Spread, float Attention, float Respect, float Concern, float Caution, float Hesitation, float Misjudgement);

/// <summary>
/// Plays the real hero through its input, as a person does: it walks up to the nearest monster, swings, steps back out, and
/// gets away from the attacks it notices, late or not at all. It respects a gatekeeper and mostly trades with anything else.
/// It minds only what a person would: shots, spells and blows that hurt, and an armored monster's attacks, which it uses to get behind it. With a ranged weapon it shoots from a distance and backs off
/// from what comes close. It sees only what a player sees, which is that a monster has begun an attack, and everything it
/// does goes through the press buffer, dodge charges and action gates. With <see cref="PlaysClass"/> it also strings its
/// attacks together and uses K, and with <see cref="UsesClassMove"/> L. It drinks nothing and never changes weapons. Its
/// choices come from its own seeded stream, so a run replays.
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
	/// <summary>Armor, as a share of the hero's mean hit, from which a monster is better struck from behind.</summary>
	private const float Armored = .5f;
	/// <summary>Metres from which the player shoots: well inside the game camera's view.</summary>
	private const float ShootingDistance = 9f;
	/// <summary>Metres within which a player with a ranged weapon wants a monster gone.</summary>
	private const float KeepAway = 4f;
	/// <summary>Share of their shots after which the player backs off from a monster that close.</summary>
	private const float Kiting = .4f;
	/// <summary>Metres from the first monster at which the player starts a move that only strengthens the hero.</summary>
	private const float ReadyDistance = 6f;
	/// <summary>Special bolts spent in one fight: about what a floor's finds allow each of its larger fights.</summary>
	private const int BoltsPerFight = 2;

	/// <summary>Whether the bot plays the class's whole weapon kit: attacks strung together, and K.</summary>
	public bool PlaysClass { get; init; }
	/// <summary>Whether the bot uses the class move (L).</summary>
	public bool UsesClassMove { get; init; }

	private readonly Player _hero;
	private readonly HeroBotSkill _skill;
	private readonly Func<EnemyBase> _target;
	private readonly Rect2 _bounds;
	private readonly RandomNumberGenerator _random;
	/// <summary>The attacks seen, each with when the player acts on it: never for one they miss.</summary>
	private readonly Dictionary<AttackIdentity, double> _seen = [];
	/// <summary>This tick's living monsters, summons included.</summary>
	private EnemyBase[] _living = [];
	private double _clock, _swingAt, _stepBackUntil;
	private float _judgedReach;
	private bool _committed;
	private int _boltsLeft = BoltsPerFight;
	private int _boltsSeen = -1;

	/// <summary>Plays <paramref name="hero"/> against what <paramref name="target"/> names, inside <paramref name="bounds"/>.</summary>
	public HeroBot(Player hero, HeroBotSkill skill, Func<EnemyBase> target, Rect2 bounds, ulong seed)
	{
		(_hero, _skill, _target, _bounds) = (hero, skill, target, bounds);
		_random = GenerationRandom.Create(seed, "debug.hero.bot");
	}

	public override void _Ready() => ProcessPhysicsPriority = CombatPhysics.Input;

	public override void _PhysicsProcess(double delta)
	{
		_clock += delta;
		_living = [.. GetTree().GetNodesInGroup(CombatAllegiance.EnemyGroup).OfType<EnemyBase>().Where(monster => !monster.IsDead)];
		var threats = Threats();
		if (threats.Any(threat => _seen[threat.Attack] <= _clock)) Escape(threats);
		else Fight();
	}

	/// <summary>Every attack under way that could reach the hero, noticing the new ones.</summary>
	private List<(EnemyBase Monster, AttackIdentity Attack)> Threats()
	{
		var threats = new List<(EnemyBase, AttackIdentity)>();
		foreach (EnemyBase monster in _living)
		{
			if (monster.AttackController is not { IsAttacking: true } attack || attack.Phase == ActorActionPhase.Recovery) continue;
			bool distant = attack.IsRanged || attack.CurrentAttack?.MeleeContact == null;
			float reach = distant ? ShotWariness : attack.CurrentAttack.MeleeContact.Reach + monster.BodyRadius + attack.CurrentAttack.TravelDistance + Wariness;
			if (monster.GlobalPosition.HorizontalDistanceTo(_hero.GlobalPosition) > reach) continue;
			if (!distant && !Hurts(attack) && !WorthFlanking(monster)) continue;
			if (!_seen.ContainsKey(attack.CurrentExecutionId)) _seen[attack.CurrentExecutionId] = Notice(attack, distant || monster.Definition?.Archetype == MonsterArchetype.Boss ? _skill.Attention : _skill.Respect);
			threats.Add((monster, attack.CurrentExecutionId));
		}
		return threats;
	}

	/// <summary>Whether a blow costs enough of the hero's health, after armor or resistance, for a player to give up a swing over it.</summary>
	private bool Hurts(AttackController attack)
	{
		HurtBoxComponent body = _hero.HurtBoxComponent;
		float hit = attack.CurrentMeanDamage;
		DamageElement element = attack.CurrentAttack.Element;
		// The mean of ArmorRules' roll; an element passes armor and meets its resistance instead.
		float damage = element == DamageElement.None ? Mathf.Max(Mathf.Min(hit, body.MinimumDamage), hit - body.Armor / 2)
			: hit * ResistanceRules.Share(body.Resistance(element));
		return damage >= _skill.Concern * _hero.Stats.MaxHealth;
	}

	/// <summary>Whether a player with a melee weapon would rather strike <paramref name="monster"/> from behind, for its armor.</summary>
	private bool WorthFlanking(EnemyBase monster)
	{
		if (_hero.Inventory.EquippedWeapon is RangedWeapon or MagicStaff) return false;
		AttackStats hit = _hero.Stats.ResolveAttack(_hero.Inventory.EquippedWeapon, _hero.Inventory.EquippedOffhandWeapon);
		return monster.HurtBoxComponent.Armor >= Armored * (hit.MinDamage + hit.MaxDamage) / 2;
	}

	/// <summary>When the player acts on a new attack, if at all, which is as likely as <paramref name="attention"/>. A shot is dodged as it leaves, however early its draw is seen.</summary>
	private double Notice(AttackController attack, float attention)
	{
		if (_random.Randf() >= attention) return double.PositiveInfinity;
		float reaction = Mathf.Max(FastestReaction, _random.Randfn(_skill.Reaction, _skill.Spread));
		return _clock + (attack.IsRanged ? Mathf.Max(reaction, attack.CurrentAttack.HitWindowStart + _random.Randfn(0, _skill.Spread / 2)) : reaction);
	}

	/// <summary>Dodges the attack acted on, once, and keeps walking clear, or behind an armored monster, until it is over.</summary>
	private void Escape(List<(EnemyBase Monster, AttackIdentity Attack)> threats)
	{
		var acted = threats.Where(threat => _seen[threat.Attack] <= _clock).ToArray();
		Steer(acted.FirstOrDefault(threat => threat.Monster.AttackController.IsRanged).Monster is { } shooter
			? Aside(shooter) : acted is [var (single, _)] && WorthFlanking(single) ? Behind(single) : Clear(acted.Select(threat => threat.Monster)));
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

	/// <summary>To the spot behind <paramref name="monster"/> from which the hero's weapon reaches it; a dodge passes through it.</summary>
	private Vector3 Behind(EnemyBase monster)
	{
		Vector3 way = monster.GlobalPosition - monster.MovementComponent.LookAtDirection * Reach(monster, false) - _hero.GlobalPosition;
		return way.LengthSquared() > .1f && way.TryNormalizeHorizontal(out Vector3 heading) ? heading : Vector3.Zero;
	}

	private void Fight()
	{
		if (_target() is not { } target)
		{
			Steer(Vector3.Zero);
			return;
		}
		// Free for the next swing, after the last one or, played as a class, out of its recovery: decide whether to step
		// out, and when the next one comes.
		var attack = _hero.AttackController;
		bool free = !attack.IsAttacking || (PlaysClass && (attack.CanChainPrimary || attack.CanRefire));
		bool shoots = _hero.Inventory.EquippedWeapon is RangedWeapon;
		float distance = target.GlobalPosition.HorizontalDistanceTo(_hero.GlobalPosition);
		if (_committed && free)
		{
			PlanSwing();
			if (shoots ? AreaSpellTargets.EdgeDistance(target, _hero.GlobalPosition) < KeepAway && _random.Randf() < Kiting : _random.Randf() < _skill.Caution)
				_stepBackUntil = _clock + StepBack;
		}
		_committed = !free;
		if (UsesClassMove && WantsClassMove(shoots)) _hero.InputController.PushIntent(PlayerIntent.ClassAction);
		if (_clock < _stepBackUntil)
		{
			// The step starts once the swing's recovery lets go.
			if (attack.IsAttacking) _stepBackUntil = _clock + StepBack;
			Steer(Clear([target]));
			return;
		}
		(target.GlobalPosition - _hero.GlobalPosition).TryNormalizeHorizontal(out Vector3 toward);
		if (distance > (shoots ? ShootingDistance : Reach(target, false) + _judgedReach))
		{
			Steer(toward);
			return;
		}
		// Within reach: face it, and press once the hands are ready.
		_hero.MovementComponent.SetLookAtDirection(toward);
		Steer(Vector3.Zero);
		if (!free || _clock < _swingAt) return;
		_hero.InputController.PushIntent(PlaysClass && WantsSecondary(target) ? PlayerIntent.Secondary : PlayerIntent.Primary);
	}

	/// <summary>
	/// Whether K is worth pressing: a spell the hero can pay for unless one ordinary hit would do, a special bolt for a pack
	/// or a gatekeeper, or a heavy blow with a crowd around the hero, or the last monster, in its reach.
	/// </summary>
	private bool WantsSecondary(EnemyBase target)
	{
		switch (_hero.Inventory.EquippedWeapon)
		{
			case MagicStaff:
				return _hero.ActionManager.GetAction(ActionManager.SecondarySlotIndex) is SpellCastAction { ManaCost: > 0 } cast
					&& _hero.ManaComponent.CanSpend(cast.ManaCostFor(_hero.Stats))
					&& (_living.Length >= 2 || target.HealthComponent.CurrentHealth > _hero.Stats.MaxDamage);
			case RangedWeapon:
				int bolts = _hero.Inventory.LoadedBolts?.Quantity ?? 0;
				if (_boltsSeen > bolts) _boltsLeft -= _boltsSeen - bolts;
				_boltsSeen = bolts;
				return bolts > 0 && _boltsLeft > 0 && (_living.Length >= 2 || target.Definition.Archetype == MonsterArchetype.Boss);
			default:
				return !_hero.ActionManager.SecondaryTechniqueSlot.IsOnCooldown
					&& _living.Count(monster => monster.GlobalPosition.HorizontalDistanceTo(_hero.GlobalPosition) <= Reach(monster, true)) >= Math.Min(2, _living.Length);
		}
	}

	/// <summary>
	/// Whether L is ready and worth pressing: a move that strengthens the hero as the first monster nears, any other once it
	/// catches two monsters, or the last one. A hero who shoots wants even one gone.
	/// </summary>
	private bool WantsClassMove(bool shoots)
	{
		if (_hero.ClassAction is not { Action: { } action, RechargeRemaining: <= 0 }
			|| (_hero.AttackController.IsAttacking && _hero.AttackController.Phase != ActorActionPhase.Recovery)) return false;
		float reach = action.ReachAt(action.StageAt(_hero.Stats.XpLevel));
		if (reach <= 0) return _living.Any(monster => AreaSpellTargets.Reaches(monster, _hero.GlobalPosition, ReadyDistance));
		Vector3 facing = _hero.MovementComponent.LookAtDirection;
		int caught = _living.Count(monster => AreaSpellTargets.Reaches(monster, _hero.GlobalPosition, reach)
			&& (action is not ChargeClassAction || (monster.GlobalPosition - _hero.GlobalPosition).Dot(facing) > 0));
		return caught >= (shoots ? 1 : Math.Clamp(_living.Length, 1, 2));
	}

	private void PlanSwing()
	{
		_swingAt = _clock - _skill.Hesitation * Mathf.Log(Mathf.Max(1e-6f, _random.Randf()));
		_judgedReach = Mathf.Abs(_random.Randfn(0, _skill.Misjudgement));
	}

	/// <summary>How near the hero's weapon must be to strike <paramref name="target"/>, with K when <paramref name="heavy"/>.</summary>
	private float Reach(EnemyBase target, bool heavy)
	{
		MeleeAttackProfile contact = _hero.AttackController.ResolveMeleeContact(_hero.Inventory.EquippedWeapon, heavy);
		return contact.EngagementDistance + target.BodyRadius;
	}

	private void Steer(Vector3 direction) => _hero.InputComponent.InputDirection = direction;

	/// <summary>The heading that leads farthest from <paramref name="monsters"/> without running into the arena's edge.</summary>
	private Vector3 Clear(IEnumerable<EnemyBase> monsters)
	{
		Vector3 from = _hero.GlobalPosition;
		Vector3[] away = [.. monsters.Select(monster => monster.GlobalPosition)];
		// A small room leaves less margin to its walls.
		Rect2 room = _bounds.Grow(-Mathf.Min(EdgeMargin, _bounds.Size.X / 5));
		return Enumerable.Range(0, Headings).Select(i => Vector3.Forward.Rotated(Vector3.Up, Mathf.Tau * i / Headings)).MaxBy(heading =>
		{
			Vector3 to = from + heading * 4;
			var spot = new Vector2(to.X, to.Z);
			return away.Min(monster => monster.HorizontalDistanceTo(to)) - 3 * spot.DistanceTo(spot.Clamp(room.Position, room.End));
		});
	}
}
