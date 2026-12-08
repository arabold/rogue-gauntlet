using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Drives a cast's roaming tornadoes around the live caster position, avoiding walls. A tornado touches each monster
/// whose body edge it reaches at most once per <see cref="WhirlwindDefinition.HitCooldown"/>, each touch carrying the
/// spell's entries.
/// </summary>
public partial class WhirlwindField : Node3D
{
	private sealed class TornadoState(Node3D visual, Vector3 position, float angle, float orbitRadius, float angularSpeed, float wanderTimer)
	{
		public Node3D Visual { get; } = visual;
		public Vector3 Position = position;
		public float Angle = angle;
		public float OrbitRadius = orbitRadius;
		public float TargetOrbitRadius = orbitRadius;
		public float AngularSpeed = angularSpeed;
		public float WanderTimer = wanderTimer;
		public Dictionary<Node3D, double> LastHitByTarget { get; } = [];
	}

	private WhirlwindSpell _source;
	private AreaCastLifecycle.Cast _cast;
	private WhirlwindDefinition _definition;
	private AttackStats _hit;
	private ContactPayload _payload;
	private float _maxOrbit;
	private ulong _castGeneration;
	private readonly List<TornadoState> _tornadoes = [];
	private readonly List<Node3D> _candidates = [];
	private readonly List<Node3D> _due = [];
	private Func<bool> _isActive;
	private double _clock;
	private ulong _sequence;
	private bool _ended;

	public override void _Ready() => ProcessPhysicsPriority = CombatPhysics.Damage;

	public bool Configure(WhirlwindSpell source, AreaCastLifecycle.Cast cast, WhirlwindDefinition definition,
		in SpellPower power, PackedScene visualScene)
	{
		int level = power.Level;
		_source = source;
		_cast = cast;
		_castGeneration = source.Generation;
		_definition = definition;
		_hit = power.ResolveDamage(definition.DamageScaleByLevel[level - 1]);
		_payload = definition.PayloadAt(level);
		_maxOrbit = definition.OrbitRadiusByLevel[level - 1];
		_isActive = () => !_ended && _source.Generation == _castGeneration && _source.IsInsideTree();

		int count = definition.CountByLevel[level - 1];
		float initialAngle = cast.Random.RandfRange(0f, Mathf.Tau);
		float scale = 0.88f + 0.08f * (level - 1);

		for (int i = 0; i < count; i++)
		{
			if (visualScene.Instantiate() is not Node3D visual)
			{
				End();
				return false;
			}
			if (visual is VisualEffectInstance { Timeline: { } timeline })
				timeline.Duration = definition.Duration;

			float angle = initialAngle + Mathf.Tau * i / count;
			float radius = cast.Random.RandfRange(definition.MinOrbitRadius, _maxOrbit);
			Vector3 dir = new(Mathf.Cos(angle), 0, Mathf.Sin(angle));
			float clear = WorldSight.ClearDistance(cast.World, cast.Origin + Vector3.Up * 0.8f, dir, radius);
			float spawnRadius = Mathf.Max(0.4f, Mathf.Min(radius, clear - 0.5f));
			Vector3 spawnPos = cast.Origin + dir * spawnRadius;
			visual.Scale = new Vector3(scale, 0.92f + 0.08f * (level - 1), scale);
			AddChild(visual);
			visual.GlobalPosition = spawnPos;
			visual.ResetPhysicsInterpolation();

			float angularSpeed = cast.Random.RandfRange(1.1f, 1.85f) * (i % 2 == 0 ? 1f : -1f);
			_tornadoes.Add(new TornadoState(visual, spawnPos, angle, radius, angularSpeed, cast.Random.RandfRange(0.4f, 1.1f)));
		}
		return _tornadoes.Count > 0;
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_ended || !_cast.IsCasterAlive(checkHealth: true))
		{
			End();
			return;
		}

		_clock += delta;
		if (_clock >= _definition.Duration)
		{
			End();
			return;
		}

		float step = (float)delta;
		Vector3 center = _cast.Caster.GlobalPosition;
		CombatAllegiance.CollectHostileCandidates(_source.GetTree(), _cast.Caster, _candidates);

		for (int i = 0; i < _tornadoes.Count; i++)
		{
			if (_ended || _source.Generation != _castGeneration) return;
			var tornado = _tornadoes[i];
			AdvanceTornado(tornado, center, step);
			ResolveTornadoHits(tornado);
		}
	}

	private void AdvanceTornado(TornadoState tornado, Vector3 center, float step)
	{
		tornado.WanderTimer -= step;
		if (tornado.WanderTimer <= 0f)
		{
			tornado.WanderTimer = _cast.Random.RandfRange(0.75f, 1.6f);
			tornado.TargetOrbitRadius = _cast.Random.RandfRange(_definition.MinOrbitRadius, _maxOrbit);
			if (_cast.Random.Randf() < 0.25f) tornado.AngularSpeed = -tornado.AngularSpeed;
		}

		tornado.OrbitRadius = Mathf.MoveToward(tornado.OrbitRadius, tornado.TargetOrbitRadius, step * 2.2f);
		tornado.Angle += tornado.AngularSpeed * step;

		Vector3 goal = center + new Vector3(Mathf.Cos(tornado.Angle), 0f, Mathf.Sin(tornado.Angle)) * tornado.OrbitRadius;
		goal.Y = center.Y;
		Vector3 toGoal = goal - tornado.Position;
		toGoal.Y = 0f;

		float maxMove = _definition.RoamSpeed * step;
		Vector3 desired = toGoal.Length() > maxMove ? tornado.Position + toGoal.Normalized() * maxMove : goal;
		desired.Y = center.Y;

		Vector3 eye = Vector3.Up * 0.8f;
		if (WorldSight.IsClear(_cast.World, tornado.Position + eye, desired + eye))
		{
			tornado.Position = desired;
		}
		else
		{
			// Slide tangentially or steer back toward the caster when blocked by a wall.
			Vector3 tangent = new(-toGoal.Z, 0f, toGoal.X);
			if (tangent.TryNormalizeHorizontal(out var side))
			{
				Vector3 slide = tornado.Position + side * (maxMove * Mathf.Sign(tornado.AngularSpeed));
				slide.Y = center.Y;
				if (WorldSight.IsClear(_cast.World, tornado.Position + eye, slide + eye))
					tornado.Position = slide;
				else
				{
					tornado.AngularSpeed = -tornado.AngularSpeed;
					Vector3 toCaster = (center - tornado.Position).Horizontal();
					if (toCaster.TryNormalizeHorizontal(out var back))
					{
						Vector3 pull = tornado.Position + back * maxMove;
						if (WorldSight.IsClear(_cast.World, tornado.Position + eye, pull + eye))
							tornado.Position = pull;
					}
				}
			}
		}

		if (IsInstanceValid(tornado.Visual))
			tornado.Visual.GlobalPosition = tornado.Position;
	}

	private void ResolveTornadoHits(TornadoState tornado)
	{
		if (_candidates.Count == 0) return;

		_due.Clear();
		for (int i = 0; i < _candidates.Count; i++)
		{
			var target = _candidates[i];
			if (target is not ICombatDamageable || !AttackController.IsLivingTarget(target) || target.GetWorld3D() != _cast.World
				|| !AreaSpellTargets.Reaches(target, tornado.Position, _definition.HitRadius)) continue;
			if (!tornado.LastHitByTarget.TryGetValue(target, out double next) || _clock >= next)
				_due.Add(target);
		}
		if (_due.Count == 0) return;

		AreaSpellTargets.SortDeterministically(_due);
		var contact = _payload.Carry(_cast.CreateDamageContext(new AttackIdentity(_cast.Caster.GetInstanceId(), ++_sequence),
			_definition.Element));
		AreaSpellTargets.Resolve(_due, _cast.World, tornado.Position, _cast.Facing, contact, _hit, _isActive,
			target => tornado.LastHitByTarget[target] = _clock + _definition.HitCooldown);
	}

	public void End()
	{
		if (_ended) return;
		_ended = true;
		Visible = false;
		SetPhysicsProcess(false);
		ProcessMode = ProcessModeEnum.Disabled;
		for (int i = 0; i < _tornadoes.Count; i++)
			AreaCastLifecycle.ClearVisual(_tornadoes[i].Visual);
		_tornadoes.Clear();
		QueueFree();
	}

	public override void _ExitTree() => End();
}