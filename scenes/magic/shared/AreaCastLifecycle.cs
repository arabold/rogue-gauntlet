using Godot;
using System;
using System.Collections.Generic;

/// <summary>Shared capture, contact identity and visual lifetime for one area-spell node.</summary>
public sealed class AreaCastLifecycle
{
	/// <summary>
	/// One captured cast; <paramref name="Parent"/> is the attack execution that released it and <paramref name="Credit"/>
	/// what its contacts and standing ground are credited to.
	/// </summary>
	public readonly record struct Cast(Node Owner, Node3D Caster, Vector3 Origin, Vector3 Facing,
		World3D World, float Radius, Node3D[] Targets, RandomNumberGenerator Random, AttackIdentity Parent, DamageCredit Credit)
	{
		public bool IsCasterAlive(bool checkHealth = false) =>
			GodotObject.IsInstanceValid(Owner) && Owner.IsInsideTree()
			&& GodotObject.IsInstanceValid(Caster) && Caster.IsInsideTree()
			&& Caster.GetWorld3D() == World
			&& (!checkHealth || Caster is not IBuffTarget { Health.IsDead: true });

		public DamageContext CreateDamageContext(AttackIdentity executionId, DamageElement element = DamageElement.None,
			AttackDefenseTraits traits = AttackDefenseTraits.Guardable, float push = 0,
			bool bypassArmor = false, bool suppressHitReaction = false) => new()
		{
			ExecutionId = executionId,
			Parent = Parent,
			SourceNode = Owner,
			OwnerNode = Caster,
			Credit = Credit,
			Faction = HurtBoxComponent.GetDamageSource(Caster),
			Random = Random,
			DefenseTraits = traits,
			DeliveryKind = DamageDeliveryKind.AreaImpact,
			Element = element,
			ForcedPush = push,
			BypassArmor = bypassArmor,
			SuppressHitReaction = suppressHitReaction
		};
	}
	private readonly List<Node3D> _visuals = [];
	private readonly List<PendingContact> _pending = [];
	/// <summary>One cast's contact, sweeping outward with its front; every actor it reaches counts once.</summary>
	private sealed record PendingContact(Cast Cast, AreaFront Front, AttackIdentity Identity, AttackStats Hit, AttackDefenseTraits Traits,
		ContactPayload Payload, Action<Node3D> AfterContact, DamageElement Element, double Start, bool GroundBorne, uint Cover)
	{
		public HashSet<Node3D> Reached { get; } = [];
	}

	/// <summary>Parent node for world-owned effects (such as standing ground) so unequipping a focus leaves them intact.</summary>
	public static Node WorldEffectsParent(Node3D caster) => GodotObject.IsInstanceValid(caster) ? caster.GetParent() : null;
	private double _clock;
	private ulong _sequence, _generation;

	/// <summary>Validate cast ownership and capture caster origin/facing without scanning targets (for live-querying fields).</summary>
	public static bool TryCaptureFrame(Node owner, in SpellCastContext context, Node3D visualRoot, RandomNumberGenerator random,
		out Cast cast)
	{
		cast = default;
		Node3D caster = context.Caster;
		if (!owner.IsInsideTree() || !GodotObject.IsInstanceValid(caster) || !caster.IsInsideTree()
			|| !GodotObject.IsInstanceValid(visualRoot) || !visualRoot.IsInsideTree()
			|| visualRoot.GetWorld3D() != caster.GetWorld3D() || random == null) return false;
		// Every consumer aims along the ground, so the facing is captured flat and normalized.
		Vector3 origin = caster.GlobalPosition;
		Vector3 facing = (-caster.GlobalBasis.Z).TryNormalizeHorizontal(out var flat) ? flat : Vector3.Forward;
		cast = new Cast(owner, caster, origin, facing, caster.GetWorld3D(), 0f, [], random, context.Parent, context.Credit);
		return true;
	}

	/// <summary>Capture eligible targets without mutating the world.</summary>
	public static bool TryCapture(Node owner, in SpellCastContext context, Node3D visualRoot, RandomNumberGenerator random,
		float radius, out Cast cast, bool groundBorne = false)
	{
		if (!TryCaptureFrame(owner, in context, visualRoot, random, out var frame))
		{
			cast = default;
			return false;
		}
		var targets = AreaSpellTargets.Capture(owner, frame.Caster, frame.Origin, radius, frame.World, groundBorne: groundBorne);
		if (targets == null)
		{
			cast = default;
			return false;
		}
		cast = frame with { Radius = radius, Targets = targets };
		return true;
	}

	/// <summary>Track a spawned visual for focus cancellation.</summary>
	public void Track(Node3D visual)
	{
		_visuals.RemoveAll(v => !GodotObject.IsInstanceValid(v));
		_visuals.Add(visual);
	}

	/// <summary>Spawns one configured visual and scheduled contact sweep per wave.</summary>
	public bool TryReleaseWaves(PackedScene visualScene, Node3D visualRoot, AreaDamageDefinition definition, Cast cast, float radius,
		AttackStats hit, Action<Node3D> afterContact, Action onFailure, in SpellPower power)
	{
		int level = power.Level;
		var visibility = AreaVisibility.Capture(cast.World, cast.Origin, radius, cover: definition.Cover);
		int waves = definition.WavesAt(level);
		var payload = definition.PayloadAt(in power);
		for (int wave = 0; wave < waves; wave++)
		{
			var node = visualScene.Instantiate();
			if (node is not Node3D visual || node is not IAreaSpellVisual area || !area.ConfigureArea(level, radius))
			{
				node?.Free();
				if (wave > 0) onFailure?.Invoke();
				return false;
			}
			float waveDelay = wave * definition.WaveInterval;
			area.StartDelay = waveDelay;
			visualRoot.AddChild(visual);
			visual.GlobalPosition = cast.Origin;
			area.SetAreaVisibility(visibility);
			Track(visual);
			Schedule(cast, definition.ContactDelay + waveDelay, area.Front, hit, definition.DefenseTraits, payload, afterContact,
				definition.Element, definition.GroundBorne, definition.Cover);
		}
		if (definition.Ground != null)
			LingeringAreaField.SpawnStandingGround(cast.Caster, cast.Owner, cast, definition, definition.Ground, in power,
				cast.Origin, cast.Facing, sharedVisibility: visibility);
		return true;
	}

	/// <summary>
	/// Schedule an area contact on the physics clock. After <paramref name="delay"/> it follows the visual's
	/// <paramref name="front"/>, hitting each occupant once as the front reaches it; whatever reaches the front
	/// right away, such as everyone for an instant front without delay, is hit before this returns. Each contact carries
	/// <paramref name="payload"/>, an area spell's mark among its entries.
	/// </summary>
	private void Schedule(Cast cast, float delay, AreaFront front, AttackStats hit, AttackDefenseTraits traits, ContactPayload payload,
		Action<Node3D> afterContact, DamageElement element, bool groundBorne, uint cover)
	{
		var contact = new PendingContact(cast, front with { Delay = front.Delay + delay },
			new AttackIdentity(cast.Caster.GetInstanceId(), ++_sequence), hit, traits, payload, afterContact, element, _clock, groundBorne, cover);
		ulong generation = _generation;
		if (Sweep(contact) || _generation != generation) return;
		_pending.Add(contact);
		cast.Owner.SetPhysicsProcess(true);
	}

	/// <summary>Advance pending fronts; the owning node can stop processing when none remain.</summary>
	public bool Advance(double delta)
	{
		_clock += delta;
		ulong generation = _generation;
		// Backwards, so contacts a callback schedules or a finished front's removal never shift the ones still due.
		for (int i = _pending.Count - 1; i >= 0 && _generation == generation; i--)
			if (Sweep(_pending[i]) && _generation == generation) _pending.RemoveAt(i);
		return _pending.Count > 0;
	}

	/// <summary>
	/// Hit the occupants the front has newly reached and report whether it has covered the whole area. An actor
	/// the front passes behind cover is spared rather than caught later when it steps out.
	/// </summary>
	private bool Sweep(PendingContact contact)
	{
		float reach = contact.Front.Reach((float)(_clock - contact.Start));
		if (reach > 0) Resolve(contact, contact.Cast.Radius * reach);
		return reach >= 1;
	}

	/// <summary>Resolve newly reached occupants within the captured area and cancellation generation.</summary>
	private void Resolve(PendingContact pending, float radius)
	{
		var cast = pending.Cast;
		if (!GodotObject.IsInstanceValid(cast.Owner) || !cast.Owner.IsInsideTree()
			|| !GodotObject.IsInstanceValid(cast.Caster) || !cast.Caster.IsInsideTree()
			|| cast.Caster.GetWorld3D() != cast.World) return;
		var targets = AreaSpellTargets.Capture(cast.Owner, cast.Caster, cast.Origin, radius, cast.World, pending.Reached, pending.GroundBorne);
		if (targets is not { Length: > 0 }) return;
		pending.Reached.UnionWith(targets);
		Hit(pending, targets);
	}

	/// <summary>Deliver one contact to each target; kept apart so ticks without new arrivals allocate no callback.</summary>
	private void Hit(PendingContact pending, Node3D[] targets)
	{
		var cast = pending.Cast;
		ulong generation = _generation;
		var contact = pending.Payload.Carry(new DamageContext { ExecutionId = pending.Identity, Parent = cast.Parent, Credit = cast.Credit, SourceNode = cast.Owner,
			OwnerNode = cast.Caster, Faction = HurtBoxComponent.GetDamageSource(cast.Caster), Random = cast.Random,
			DefenseTraits = pending.Traits, DeliveryKind = DamageDeliveryKind.AreaImpact, Element = pending.Element,
			GroundBorne = pending.GroundBorne });
		AreaSpellTargets.Resolve(targets, cast.World, cast.Origin, cast.Facing, contact, pending.Hit,
			() => _generation == generation && cast.Owner.IsInsideTree(), pending.AfterContact, cover: pending.Cover);
	}

	/// <summary>Invalidate contacts and detach the current visual set before callbacks can reenter.</summary>
	public Node3D[] Cancel()
	{
		_generation++;
		_pending.Clear();
		var visuals = _visuals.ToArray(); _visuals.Clear();
		return visuals;
	}

	public static void ClearVisual(Node3D visual)
	{
		if (!GodotObject.IsInstanceValid(visual)) return;
		visual.Visible = false;
		visual.ProcessMode = Node.ProcessModeEnum.Disabled;
		visual.QueueFree();
	}

	public static void ClearVisuals(IEnumerable<Node3D> visuals)
	{
		foreach (var visual in visuals) ClearVisual(visual);
	}
}
