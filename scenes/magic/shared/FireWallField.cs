using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Resolves a static Fire Wall strip: touches each visible monster whose body reaches into its oriented box once per
/// <see cref="FireWallDefinition.TickInterval"/>, each touch carrying the spell's entries.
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
	private ContactPayload _payload;
	private ulong _castGeneration;
	private readonly Dictionary<Node3D, double> _lastHit = [];
	private readonly List<Node3D> _candidates = [];
	private readonly List<Node3D> _due = [];
	private Func<bool> _isActive;
	private Action<Node3D> _afterContact;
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
		_halfWidth = width * 0.5f;
		_halfDepth = depth * 0.5f;
		_boundingRadius = Mathf.Sqrt(_halfWidth * _halfWidth + _halfDepth * _halfDepth);
		_hit = power.ResolveDamage(definition.DamageScaleByLevel[level - 1]);
		_payload = definition.PayloadAt(level);
		_isActive = () => !_ended && _source.Generation == _castGeneration && _source.IsInsideTree();
		_afterContact = target => _lastHit[target] = _clock + _definition.TickInterval;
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
			if (IsInsideWall(target)
				&& (!_lastHit.TryGetValue(target, out double next) || _clock >= next))
				_due.Add(target);
		}
		if (_due.Count == 0) return;

		var contact = _payload.Carry(_cast.CreateDamageContext(new AttackIdentity(_cast.Caster.GetInstanceId(), ++_sequence),
			_definition.Element));
		AreaSpellTargets.Resolve(_due, _cast.World, _center, _wallForward, contact, _hit, _isActive, _afterContact);
	}

	/// <summary>Whether <paramref name="target"/>'s body reaches into the strip (<see cref="AreaSpellTargets.BodyRadius"/>).</summary>
	private bool IsInsideWall(Node3D target)
	{
		Vector3 offset = target.GlobalPosition - _center;
		offset.Y = 0f;
		float body = AreaSpellTargets.BodyRadius(target);
		return Mathf.Abs(offset.Dot(_wallRight)) <= _halfWidth + body
			&& Mathf.Abs(offset.Dot(_wallForward)) <= _halfDepth + body;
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