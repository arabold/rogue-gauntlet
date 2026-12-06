using Godot;

/// <summary>
/// The shape of a lingering field's contacts while its visual plays: flames sweeping through, shards falling, a wall
/// repelling. The <see cref="LingeringAreaField"/> keeps what every contact shares (the spell's element and effects, line
/// of sight, the area its visual's front has reached); the delivery decides who is hit when, so a new shape is one
/// subclass and its authored data. Stateless and shared: each field's running state lives in the <see cref="Contacts"/>
/// it starts.
/// </summary>
[GlobalClass]
public abstract partial class LingeringDelivery : Resource
{
	/// <summary>What one contact is, as the tooltip counts its damage: "touch", "shard", "repel".</summary>
	public abstract string ContactName { get; }

	/// <summary>Whether its own data is valid at spell <paramref name="level"/>.</summary>
	public virtual bool IsValidLevel(int level) => true;

	/// <summary>
	/// Sizes <paramref name="visual"/>, an instance of the spell's visual scene, to <paramref name="radius"/> at
	/// <paramref name="level"/> before it enters the tree; false when it cannot show this delivery.
	/// </summary>
	public abstract bool ConfigureVisual(VisualEffectInstance visual, int level, float radius);

	/// <summary><paramref name="contact"/> with what this delivery's contacts add to the spell's; none by default.</summary>
	public virtual DamageContext Contact(in DamageContext contact) => contact;

	/// <summary>Starts landing <paramref name="field"/>'s contacts, once the field is configured.</summary>
	public abstract Contacts Start(LingeringAreaField field);

	/// <summary>One field's contacts as its delivery lands them, with what the delivery tracks between ticks.</summary>
	public abstract class Contacts
	{
		/// <summary>
		/// Lands the contacts due this physics tick on <paramref name="targets"/>, the enemies inside the area of
		/// <paramref name="radius"/> its front has reached so far.
		/// </summary>
		public abstract void Tick(Node3D[] targets, float delta, float radius);
	}
}
