using Godot;
using System.Collections.Generic;

/// <summary>
/// One cast of a <see cref="TargetedSpell"/>, handed to its <see cref="TargetedDelivery"/>: what every shot shares, the
/// monsters the shots may go for, and the spell's clock to schedule their landings on. Direct hits carry
/// <see cref="Payload"/>; a splash carries none.
/// </summary>
public sealed class TargetedVolley
{
	private readonly TargetedSpell _spell;
	private readonly SpellPower _power;
	private int _spawnedGroundCount;

	internal TargetedVolley(TargetedSpell spell, in AreaCastLifecycle.Cast cast, List<Node3D> candidates, in SpellPower power, SpellEffectGroup group)
	{
		_spell = spell; Cast = cast; Candidates = candidates; Group = group; _power = power;
		Definition = spell.Definition; Level = power.Level; Shots = Definition.TargetsByLevel[Level - 1];
		Visibility = AreaVisibility.Capture(cast.World, cast.Origin, Definition.Radius);
		Hit = power.ResolveDamage(Definition.DamageScaleByLevel[Level - 1]);
		Payload = Definition.PayloadAt(in _power);
	}

	public AreaCastLifecycle.Cast Cast { get; }
	public TargetedSpellDefinition Definition { get; }
	public int Level { get; }

	/// <summary>The level's shots: one per monster aimed at, per wave or per hop.</summary>
	public int Shots { get; }

	/// <summary>
	/// The monsters the shots may go for: those in the aiming cone, nearest its centre line first, or for an area delivery
	/// every eligible one in reach. A delivery may reorder them.
	/// </summary>
	public List<Node3D> Candidates { get; }

	/// <summary>The cast's own node under the spell's visual root; every shot's visual goes under it.</summary>
	public SpellEffectGroup Group { get; }

	/// <summary>The line-of-sight boundary captured around the caster, which clips the shots' visuals.</summary>
	public AreaVisibility Visibility { get; }

	/// <summary>The full hit a direct hit deals, which a splash scales.</summary>
	public AttackStats Hit { get; }

	public ContactPayload Payload { get; }
	public PackedScene VisualScene => _spell.VisualScene;
	public PackedScene DebrisScene => _spell.DebrisScene;

	/// <summary>The casting spell's instance id, which seeds the cosmetic variety between its shots.</summary>
	public ulong SpellId => _spell.GetInstanceId();

	/// <summary>The spell's running contact count, which varies cosmetic seeds from cast to cast.</summary>
	public ulong Sequence => _spell.Sequence;

	/// <summary>Spawns world-owned standing ground at <paramref name="position"/> when authored and within <c>MaxPerCast</c>.</summary>
	public void SpawnGround(Vector3 position, AreaVisibility sharedVisibility = null)
	{
		if (Definition.Ground == null || _spawnedGroundCount >= Definition.Ground.MaxPerCast || !GodotObject.IsInstanceValid(Cast.Caster))
			return;
		_spawnedGroundCount++;
		LingeringAreaField.SpawnStandingGround(Cast.Caster, _spell, Cast, Definition, Definition.Ground, _power,
			position, Cast.Facing, sharedVisibility: sharedVisibility);
	}

	/// <summary>Advances <see cref="Sequence"/> and returns it.</summary>
	public ulong NextSequence() => _spell.NextSequence();

	/// <summary>
	/// A strike on <paramref name="position"/> <paramref name="delay"/> seconds from now: the monster it lands on takes
	/// the full hit and everyone in its splash their share.
	/// </summary>
	public void ScheduleStrike(Vector3 position, double delay, float damageScale = 1f, System.Action onLanding = null) =>
		_spell.Schedule(this, null, Cast.Origin, position, delay, strike: true, damageScale, onLanding);

	/// <summary>
	/// A focused hit on <paramref name="target"/>, travelling from <paramref name="from"/> to <paramref name="position"/>,
	/// <paramref name="delay"/> seconds from now; it misses once the target has left the spell's hit radius of that point.
	/// </summary>
	public void ScheduleHit(Node3D target, Vector3 from, Vector3 position, double delay, float damageScale = 1f) =>
		_spell.Schedule(this, target, from, position, delay, strike: false, damageScale);

	/// <summary>
	/// The point <paramref name="distance"/> along <paramref name="direction"/>, or the farthest clear one within the spell's
	/// radius when a wall stands nearer: it stops short of the wall but never at the caster, since a shot aimed at its own
	/// origin has no direction and would hang in place.
	/// </summary>
	public Vector3 Ahead(Vector3 direction, float distance = float.PositiveInfinity)
	{
		float reach = WorldSight.ClearDistance(Cast.World, Cast.Origin + Vector3.Up, direction, Definition.Radius);
		return Cast.Origin + direction * Mathf.Max(Mathf.Min(distance, reach - .5f), 1);
	}

	/// <summary>A random spot within the spell's radius in clear sight of the caster, else straight ahead.</summary>
	public Vector3 ClearSpot(RandomNumberGenerator random)
	{
		for (int attempt = 0; attempt < 16; attempt++)
		{
			float angle = random.RandfRange(0, Mathf.Tau), distance = random.RandfRange(1, Definition.Radius);
			Vector3 point = Cast.Origin + new Vector3(Mathf.Cos(angle) * distance, 0, Mathf.Sin(angle) * distance);
			if (WorldSight.IsClear(Cast.World, Cast.Origin + Vector3.Up, point + Vector3.Up)) return point;
		}
		return Ahead(Cast.Facing);
	}
}