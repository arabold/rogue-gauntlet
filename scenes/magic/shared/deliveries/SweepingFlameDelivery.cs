using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Flame ribbons sweeping through the area (<see cref="FireSweepMotion"/>): a flame head passing within
/// <see cref="FlameContactRadius"/> of an enemy's body edge touches it, at most once every <see cref="FlameHitCooldown"/>.
/// </summary>
[GlobalClass]
public partial class SweepingFlameDelivery : LingeringDelivery
{
	/// <summary>A flame head passing this close to an actor's body edge touches it.</summary>
	[Export] public float FlameContactRadius { get; set; } = 1f;

	/// <summary>Minimum seconds between repeated touches on the same target.</summary>
	[Export] public float FlameHitCooldown { get; set; } = .45f;

	public override string ContactName => "touch";
	public override bool IsValidLevel(int level) =>
		float.IsFinite(FlameContactRadius) && FlameContactRadius > 0 && float.IsFinite(FlameHitCooldown) && FlameHitCooldown > 0;

	public override bool ConfigureVisual(VisualEffectInstance visual, int level, float radius)
	{
		if (visual is not FireSpellVisual { Sweep: not null, Timeline: not null } fire) return false;
		fire.ConfigureSweep(level, radius);
		return true;
	}

	public override Contacts Start(LingeringAreaField field) => new Flames(this, field);

	/// <summary>Each target's next allowed touch, and where every flame head stood last tick and stands now.</summary>
	private sealed class Flames : Contacts
	{
		private readonly SweepingFlameDelivery _delivery;
		private readonly LingeringAreaField _field;
		private readonly FireSweepMotion _sweep;
		private readonly Dictionary<Node3D, double> _nextTouch = [];
		private readonly List<Node3D> _touched = [];
		private Vector3[] _currentHeads;
		private Vector3[] _previousHeads;

		public Flames(SweepingFlameDelivery delivery, LingeringAreaField field)
		{
			_delivery = delivery; _field = field; _sweep = ((FireSpellVisual)field.Visual).Sweep;
		}

		public override void Tick(Node3D[] targets, float delta, float radius)
		{
			int count = Mathf.Min(_sweep.ActiveCount, _sweep.Heads.Length);
			if (count <= 0) return;
			_currentHeads ??= new Vector3[count];
			for (int i = 0; i < count; i++) _currentHeads[i] = _sweep.Heads[i].GlobalPosition;
			if (_previousHeads == null)
			{
				_previousHeads = new Vector3[count];
				Array.Copy(_currentHeads, _previousHeads, count);
			}
			_touched.Clear();
			foreach (var target in targets)
			{
				if ((!_nextTouch.TryGetValue(target, out double next) || _field.Clock >= next)
					&& Touches(target, _currentHeads, count))
					_touched.Add(target);
			}
			if (_touched.Count > 0) _field.Resolve(_touched.ToArray(), _field.Cast.Origin, target => _nextTouch[target] = _field.Clock + _delivery.FlameHitCooldown);
			(_previousHeads, _currentHeads) = (_currentHeads, _previousHeads);
		}

		/// <summary>Whether a flame head's path this tick passed within its contact radius of <paramref name="target"/>'s body edge.</summary>
		private bool Touches(Node3D target, Vector3[] heads, int count)
		{
			float reach = _delivery.FlameContactRadius + AreaSpellTargets.BodyRadius(target), contactRadiusSq = reach * reach;
			Vector2 point = target.GlobalPosition.Xz();
			for (int i = 0; i < count; i++)
			{
				Vector2 a = _previousHeads[i].Xz(), b = heads[i].Xz();
				Vector2 segment = b - a;
				float t = segment.LengthSquared() > .00001f ? Mathf.Clamp((point - a).Dot(segment) / segment.LengthSquared(), 0, 1) : 0;
				if (point.DistanceSquaredTo(a + segment * t) <= contactRadiusSq) return true;
			}
			return false;
		}
	}
}
