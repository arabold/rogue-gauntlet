using Godot;
using System.Collections.Generic;

/// <summary>
/// The shape of a <see cref="TargetedSpell"/>'s cast: which monsters its shots go for, the path each takes there and the
/// visual that shows it. The spell keeps the rules every landing follows (a strike on a point, a focused hit, a splash)
/// except a projectile's, which resolves its own contact, so a new shape is one subclass and its authored data. Stateless and shared: one cast's state is the
/// <see cref="TargetedVolley"/> it is handed.
/// </summary>
[GlobalClass]
public abstract partial class TargetedDelivery : Resource
{
	/// <summary>Whether its shots go for monsters anywhere within the spell's reach rather than ahead, in its aiming cone.</summary>
	public virtual bool IsArea => false;

	/// <summary>Whether its strikes splash the monsters beside the one they strike.</summary>
	public virtual bool Splashes => false;

	/// <summary>Whether standing ground leaves one cast-origin patch instead of per-landing patches.</summary>
	public virtual bool SpawnsGroundAtCastOrigin => false;

	/// <summary>Whether each strike places its own landing marker, suppressing the caster-centred warning circle.</summary>
	public virtual bool MarksLandingSpots => false;

	/// <summary>Defense traits carried by strikes landing on a point (rather than a direct projectile hit).</summary>
	public virtual AttackDefenseTraits PointDefenseTraits => AttackDefenseTraits.Guardable;

	/// <summary>Whether <paramref name="visual"/>, an instance of the spell's visual scene, can show this delivery's shots.</summary>
	public abstract bool CanShow(Node visual);

	/// <summary>Whether its own data is valid at spell <paramref name="level"/>.</summary>
	public abstract bool IsValidLevel(int level);

	/// <summary>The tooltip lines its own data adds at <paramref name="level"/>.</summary>
	public virtual IEnumerable<DescriptionLine> DescribeLevel(int level) => [];

	/// <summary>Shows the cast's shots and schedules where and when each one lands.</summary>
	public abstract void Release(TargetedVolley volley);
}