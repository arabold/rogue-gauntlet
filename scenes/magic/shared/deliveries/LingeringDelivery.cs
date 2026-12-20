using System.Collections.Generic;
using Godot;

/// <summary>
/// The shape of a lingering field's contacts while its visual plays: flames sweeping through, shards falling, a wall
/// repelling or standing ground. The <see cref="LingeringAreaField"/> keeps what every contact shares (the spell's element and effects, line
/// of sight, the area its visual's front has reached); the delivery decides who is hit when, so a new shape is one
/// subclass and its authored data. Stateless and shared: each field's running state lives in the <see cref="Contacts"/>
/// it starts.
/// </summary>
[GlobalClass]
public abstract partial class LingeringDelivery : Resource
{
	/// <summary>What one contact is, as the tooltip counts its damage: "touch", "shard", "repel".</summary>
	public abstract string ContactName { get; }

	/// <summary>Whether fields spawned by this delivery outlive their focus under the active world.</summary>
	public virtual bool IsWorldOwned => false;

	/// <summary>Whether <see cref="LingeringAreaDefinition"/> requires a positive <c>RadiusByLevel</c> entry.</summary>
	public virtual bool RequiresRadius => true;

	/// <summary>Effects applied by contacts resolved through this delivery.</summary>
	public virtual Effect[] ResolveEffects(SpellContactDefinition definition) => definition?.Effects ?? [];

	/// <summary>Whether its own data is valid at spell <paramref name="level"/>.</summary>
	public abstract bool IsValidLevel(int level);

	/// <summary>Cast-range warning for this delivery at <paramref name="level"/>.</summary>
	public virtual AttackWarning Warning(int level, LingeringAreaDefinition definition) =>
		definition?.IsValidLevel(level) == true ? AttackWarning.Circle(definition.RadiusByLevel[level - 1]) : default;

	/// <summary>Tooltip lines added by this delivery for <paramref name="definition"/>.</summary>
	public virtual IEnumerable<string> DescribeLevel(LingeringAreaDefinition definition, in SpellPower power)
	{
		AttackStats contact = power.ResolveDamage(definition.DamageScaleByLevel[power.Level - 1]);
		var lines = new List<string> { $"{SpellLevels.Damage(contact)} per {ContactName}" };
		lines.AddRange(Effect.DescribeAll(definition.Effects, power.Level, contact));
		return lines;
	}

	/// <summary>
	/// Sizes <paramref name="visual"/>, an instance of the spell's visual scene, to <paramref name="radius"/> at
	/// <paramref name="level"/> before it enters the tree; false when it cannot show this delivery.
	/// </summary>
	public abstract bool ConfigureVisual(VisualEffectInstance visual, int level, float radius);

	/// <summary>Optional custom cast placement (e.g. a clipped floor strip). Returns false to use standard circular spawning.</summary>
	public virtual bool SpawnField(LingeringAreaSpell spell, in AreaCastLifecycle.Cast cast, LingeringAreaDefinition definition, in SpellPower power) => false;

	/// <summary><paramref name="contact"/> with what this delivery's contacts add to the spell's; none by default.</summary>
	public virtual DamageContext Contact(in DamageContext contact) => contact;

	/// <summary>Starts landing <paramref name="field"/>'s contacts, once the field is configured.</summary>
	public abstract Contacts Start(LingeringAreaField field);

	/// <summary>One field's contacts as its delivery lands them, with what the delivery tracks between ticks.</summary>
	public abstract class Contacts
	{
		/// <summary>
		/// Lands the contacts due this physics tick on <paramref name="targets"/>, the enemies inside the part of the
		/// field's area its front has reached so far.
		/// </summary>
		public abstract void Tick(IReadOnlyList<Node3D> targets, float delta);
	}
}
