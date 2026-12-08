using Godot;
using System;

/// <summary>
/// Resolves a lingering field's contacts, each carrying the spell's effect, while its visual plays. Its definition's
/// <see cref="LingeringDelivery"/> decides who is hit when (flames sweeping through, shards falling, a wall repelling);
/// the field keeps what every contact shares. A field only reaches as far as its visual's front has travelled, and each
/// delivery runs its cheap checks before the line-of-sight test.
/// </summary>
public partial class LingeringAreaField : Node3D
{
	private LingeringAreaSpell _source;
	private AreaFront _front;
	private LingeringAreaDefinition _definition;
	private AttackStats _hit;
	private LingeringDelivery.Contacts _contacts;
	private Func<bool> _isActive;
	private ulong _sequence;
	private bool _ended;

	/// <summary>The cast that released the field: its caster, centre, world and random stream.</summary>
	public AreaCastLifecycle.Cast Cast { get; private set; }
	public VisualEffectInstance Visual { get; private set; }
	public int Level { get; private set; }
	/// <summary>The field's full radius at its level, which its front grows to.</summary>
	public float Radius { get; private set; }
	/// <summary>Seconds the field has lingered, on the physics clock.</summary>
	public double Clock { get; private set; }
	public bool HasEnded => _ended;

	public void Configure(LingeringAreaSpell source, AreaCastLifecycle.Cast cast, LingeringAreaDefinition definition, in SpellPower power, VisualEffectInstance visual)
	{
		int level = power.Level;
		_source = source; Cast = cast; _definition = definition; Level = level; Visual = visual; _front = visual.Front;
		Radius = definition.RadiusByLevel[level - 1];
		_hit = power.ResolveDamage(definition.DamageScaleByLevel[level - 1]);
		_isActive = () => !_ended;
		_contacts = definition.Delivery.Start(this);
	}
	public override void _PhysicsProcess(double delta)
	{
		if (_ended || !IsInstanceValid(_source) || !_source.IsInsideTree() || !IsInstanceValid(Cast.Caster) || !Cast.Caster.IsInsideTree()
			|| !IsInstanceValid(Visual) || Visual.IsQueuedForDeletion()) { End(); return; }
		Clock += delta;
		float reach = _front.Reach((float)Clock);
		if (reach <= 0) return;
		var targets = AreaSpellTargets.Capture(_source, Cast.Caster, Cast.Origin, Radius * reach, Cast.World) ?? [];
		_contacts.Tick(targets, (float)delta);
	}
	/// <summary>
	/// Hits each visible target from <paramref name="origin"/> with one field contact of the spell's element, which armor
	/// never softens, shaped by the delivery (<see cref="LingeringDelivery.Contact"/>).
	/// </summary>
	public void Resolve(Node3D[] targets, Vector3 origin, Action<Node3D> afterContact = null)
	{
		var contact = _definition.PayloadAt(Level).Carry(_definition.Delivery.Contact(new DamageContext
		{
			ExecutionId = new AttackIdentity(Cast.Caster.GetInstanceId(), ++_sequence),
			Parent = Cast.Parent, SourceNode = _source, OwnerNode = Cast.Caster, Faction = HurtBoxComponent.GetDamageSource(Cast.Caster),
			Random = Cast.Random,
			DefenseTraits = AttackDefenseTraits.Guardable, DeliveryKind = DamageDeliveryKind.AreaImpact,
			Element = _definition.Element
		}));
		AreaSpellTargets.Resolve(targets, Cast.World, origin, Cast.Facing, contact, _hit, _isActive, afterContact);
	}
	public void End()
	{
		if (_ended) return;
		_ended = true; Visible = false; SetPhysicsProcess(false);
		QueueFree();
	}
	public override void _ExitTree() => End();
}
