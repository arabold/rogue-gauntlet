using Godot;
using System.Collections.Generic;

/// <summary>
/// Shards falling evenly spread over the area (<see cref="HailPattern"/>) while the storm falls
/// (<see cref="HailstormVisual"/>), each hitting whoever's body edge lies within <see cref="ShardHitRadius"/> of where it
/// lands. Shards land many small hits, so they never interrupt or stagger.
/// </summary>
[GlobalClass]
public partial class FallingShardDelivery : LingeringDelivery
{
	/// <summary>Shards landing per second at each level. They spread evenly over the area, so larger areas need more.</summary>
	[Export] public float[] ShardsPerSecondByLevel { get; set; } = [14, 26, 40];

	/// <summary>Actors whose body edge lies this close to a landing point take that shard's hit.</summary>
	[Export] public float ShardHitRadius { get; set; } = 1f;

	public override string ContactName => "shard";
	public override bool IsValidLevel(int level) =>
		ShardsPerSecondByLevel != null && level >= 1 && level <= ShardsPerSecondByLevel.Length
		&& float.IsFinite(ShardsPerSecondByLevel[level - 1]) && ShardsPerSecondByLevel[level - 1] > 0
		&& float.IsFinite(ShardHitRadius) && ShardHitRadius > 0;

	public override bool ConfigureVisual(VisualEffectInstance visual, int level, float radius) =>
		visual is WaterSpellVisual { Hailstorm: not null } water && water.ConfigureArea(level, radius);

	public override DamageContext Contact(in DamageContext contact) => contact with { SuppressHitReaction = true };
	public override Contacts Start(LingeringAreaField field) => new Shards(this, field);

	/// <summary>The field's landing pattern and the shards still falling, each with when it lands.</summary>
	private sealed class Shards : Contacts
	{
		private readonly FallingShardDelivery _delivery;
		private readonly LingeringAreaField _field;
		private readonly HailstormVisual _storm;
		private readonly HailPattern _pattern;
		private readonly Queue<(Vector3 Point, double Due)> _falling = new();
		private readonly List<Node3D> _struck = [];

		public Shards(FallingShardDelivery delivery, LingeringAreaField field)
		{
			_delivery = delivery; _field = field; _storm = ((WaterSpellVisual)field.Visual).Hailstorm;
			_pattern = new HailPattern(field.Cast.Random, delivery.ShardsPerSecondByLevel[field.Level - 1]);
		}

		public override void Tick(IReadOnlyList<Node3D> targets, float delta)
		{
			var cast = _field.Cast;
			if (_storm.IsFalling)
				for (int count = _pattern.Advance(delta); count > 0; count--)
				{
					Vector3 point = _pattern.Next(cast.Origin, _field.Radius);
					if (!WorldSight.IsClear(cast.World, cast.Origin + Vector3.Up, point + Vector3.Up)) continue;
					_storm.DropShard(point); _falling.Enqueue((point, _field.Clock + _storm.FlightTime));
				}
			while (_falling.Count > 0 && _falling.Peek().Due <= _field.Clock)
			{
				Vector3 point = _falling.Dequeue().Point;
				_struck.Clear();
				for (int i = 0; i < targets.Count; i++)
				{
					if (AreaSpellTargets.Reaches(targets[i], point, _delivery.ShardHitRadius)) _struck.Add(targets[i]);
				}
				if (_struck.Count > 0) _field.Resolve(_struck, point);
				if (_field.HasEnded) return;
			}
		}
	}
}
