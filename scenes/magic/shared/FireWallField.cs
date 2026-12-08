using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Resolves a static Fire Wall strip: damages and ignites visible hostile enemies inside its oriented box on a cooldown.
/// </summary>
public partial class FireWallField : Node3D
{
	private FireWallSpell _source;
	private AreaCastLifecycle.Cast _cast;
	private FireWallDefinition _definition;
	private FireWallVisual _visual;
	private Vector3 _center;
	private Vector3 _wallRight;
	private Vector3 _wallForward;
	private float _halfWidth;
	private float _halfDepth;
	private float _boundingRadius;
	private AttackStats _hit;
	private float _burnDamage;
	private ulong _castGeneration;
	private readonly Dictionary<Node3D, double> _lastHit = [];
	private readonly List<Node3D> _candidates = [];
	private readonly List<Node3D> _due = [];
	private Func<bool> _isActive;
	private Action<Node3D, DamageResolution> _afterContact;
	private double _clock;
	private ulong _sequence;
	private bool _ended;

	public override void _Ready() => ProcessPhysicsPriority = CombatPhysics.Damage;

	public void Configure(FireWallSpell source, AreaCastLifecycle.Cast cast, FireWallDefinition definition, in SpellPower power,
		FireWallVisual visual, Vector3 center, Vector3 wallRight, Vector3 wallForward, float width, float depth)
	{
		int level = power.Level;
		_source = source;
		_cast = cast;
		_castGeneration = source.Generation;
		_definition = definition;
		_visual = visual;
		_center = center;
		_wallRight = wallRight;
		_wallForward = wallForward;
		_halfWidth = width * 0.5f + 0.35f;
		_halfDepth = depth * 0.5f + 0.35f;
		_boundingRadius = Mathf.Sqrt(_halfWidth * _halfWidth + _halfDepth * _halfDepth) + 2.0f;
		_hit = power.ResolveDamage(definition.DamageScaleByLevel[level - 1]);
		_burnDamage = power.Hit.Average * definition.BurnScaleByLevel[level - 1];
		_isActive = () => !_ended && _source.Generation == _castGeneration && _source.IsInsideTree();
		_afterContact = (target, result) =>
		{
			_lastHit[target] = _clock + _definition.TickInterval;
			if (result.Outcome == DamageOutcome.Damaged && IsInstanceValid(target) && target.IsInsideTree())
				_source.Ignite(_cast.Caster, target, _cast.Random, _burnDamage);
		};
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_ended || !_cast.IsCasterAlive() || !IsInstanceValid(_visual) || _visual.IsQueuedForDeletion())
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

		AreaSpellTargets.CaptureInto(_source, _cast.Caster, _center, _boundingRadius, _cast.World, _candidates);
		if (_candidates.Count == 0) return;

		_due.Clear();
		for (int i = 0; i < _candidates.Count; i++)
		{
			var target = _candidates[i];
			if (IsInsideWall(target.GlobalPosition)
				&& (!_lastHit.TryGetValue(target, out double next) || _clock >= next))
				_due.Add(target);
		}
		if (_due.Count == 0) return;

		var contact = _cast.CreateDamageContext(new AttackIdentity(_cast.Caster.GetInstanceId(), ++_sequence), DamageElement.Fire);
		AreaSpellTargets.Resolve(_due, _cast.World, _center, _wallForward, contact, _hit, _isActive, _afterContact);
	}

	private bool IsInsideWall(Vector3 point)
	{
		Vector3 offset = point - _center;
		offset.Y = 0f;
		return Mathf.Abs(offset.Dot(_wallRight)) <= _halfWidth
			&& Mathf.Abs(offset.Dot(_wallForward)) <= _halfDepth;
	}

	public void End()
	{
		if (_ended) return;
		_ended = true;
		Visible = false;
		SetPhysicsProcess(false);
		QueueFree();
	}

	public override void _ExitTree() => End();
}