using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Resolves a lingering field's contacts while its visual plays, unifying focus-owned fields, world-owned standing
/// ground (<see cref="StandingGroundDelivery"/>), and standalone <c>HoldWhileInside</c> monster puddles (slime trails,
/// poison pools) in one <see cref="ScenePool"/>-backed node.
/// </summary>
[GlobalClass]
public partial class LingeringAreaField : Node3D, IPooledNode
{
	private const string FieldScenePath = "res://scenes/magic/shared/lingering_area_field.tscn";
	private static PackedScene _fieldScene;
	private static ulong _nextSpawnSequence;

	[ExportGroup("Standalone Hold Patch")]
	/// <summary>Lasting effects held on the hero while they stand inside a standalone puddle; empty for spell fields.</summary>
	[Export] public LastingEffect[] HeldEffects { get; set; } = [];
	[Export(PropertyHint.Range, "0.2,5,0.05,suffix:m")] public float HoldRadius { get; set; } = 1.1f;
	[Export(PropertyHint.Range, "0.5,30,0.5,suffix:s")] public float HoldLifetime { get; set; } = 6f;
	[Export(PropertyHint.Range, "0,3,0.05,suffix:s")] public float ShrinkTime { get; set; } = 0.8f;
	[Export] public Node3D HoldVisual { get; set; }

	private readonly List<Node3D> _candidates = [];
	private readonly Dictionary<Node3D, double> _sharedNextTick = [];
	private Node _source;
	private AreaFront _front;
	private LingeringDelivery _delivery;
	private LingeringDelivery.Contacts _contacts;
	private Func<bool> _isActive;
	private ulong _sequence;
	private bool _ended;
	private bool _groundBorne;
	private bool _ownsVisual;

	private BuffController _holding;
	private Node3D _cachedHoldHero;
	private double _holdAge;
	private Vector3 _holdVisualScale = Vector3.One;

	/// <summary>The cast that released the field: its caster, centre, world and random stream.</summary>
	public AreaCastLifecycle.Cast Cast { get; private set; }
	public SpellContactDefinition Definition { get; private set; }
	public VisualEffectInstance Visual { get; private set; }
	public AreaVisibility Visibility { get; private set; }
	public AttackStats CastHit { get; private set; }
	public DamageSourceFlags CasterFaction { get; private set; }
	public int Level { get; private set; }
	public float Radius { get; private set; }
	public float Duration { get; private set; }
	public double Clock { get; private set; }
	public bool HasEnded => _ended;
	public bool WorldOwned { get; private set; }
	public bool IsHoldPatch => HeldEffects is { Length: > 0 } && Definition == null;
	public bool IsPlayerSide { get; private set; }
	public ulong CasterId { get; private set; }
	public StringName SpellKey { get; private set; }
	public ulong SpawnSequence { get; private set; }
	public Vector3 Center { get; private set; }
	public Vector3 StripRight { get; private set; }
	public Vector3 StripForward { get; private set; }
	public float StripHalfWidth { get; private set; }
	public float StripHalfDepth { get; private set; }

	public override void _Ready()
	{
		ProcessPhysicsPriority = CombatPhysics.Damage;
		if (HoldVisual != null) _holdVisualScale = HoldVisual.Scale;
		if (IsHoldPatch)
		{
			if (!Effect.AreValid(HeldEffects)) GD.PushError($"{Name}: assign valid HeldEffects.");
			RestartHoldPatch();
		}
		else if (Definition == null)
		{
			SetPhysicsProcess(false);
		}
	}

	public void OnSpawnedFromPool()
	{
		_ended = false;
		Visible = true;
		ResetClock();
		if (IsHoldPatch) RestartHoldPatch();
	}

	public void OnDespawnedToPool()
	{
		ReleaseHold();
		_cachedHoldHero = null;
		ClearSpellState();
		SetPhysicsProcess(false);
	}

	private void ResetClock()
	{
		Clock = 0;
		_sharedNextTick.Clear();
	}

	public void Configure(LingeringAreaSpell source, AreaCastLifecycle.Cast cast, LingeringAreaDefinition definition, in SpellPower power, VisualEffectInstance visual)
	{
		ConfigureInternal(source, cast, definition, definition.Delivery, power.ResolveDamage(definition.DamageScaleByLevel[power.Level - 1]),
			power.Level, cast.Origin, definition.RadiusByLevel[power.Level - 1], 0f, definition.GroundBorne, visual, null, worldOwned: false, ownsVisual: false);
	}

	private void ConfigureInternal(Node source, in AreaCastLifecycle.Cast cast, SpellContactDefinition definition, LingeringDelivery delivery,
		AttackStats hit, int level, Vector3 center, float radius, float duration, bool groundBorne, VisualEffectInstance visual, AreaVisibility visibility,
		bool worldOwned, bool ownsVisual)
	{
		_ended = false;
		Visible = true;
		ResetClock();
		_source = source;
		Cast = cast;
		Definition = definition;
		_delivery = delivery;
		CastHit = hit;
		Level = level;
		Radius = radius;
		Duration = duration;
		_groundBorne = groundBorne;
		Visual = visual;
		Visibility = visibility;
		_front = visual?.Front ?? AreaFront.Instant;
		WorldOwned = worldOwned;
		_ownsVisual = ownsVisual;
		CasterId = GodotObject.IsInstanceValid(cast.Caster) ? cast.Caster.GetInstanceId() : 0;
		CasterFaction = HurtBoxComponent.GetDamageSource(cast.Caster);
		IsPlayerSide = CombatAllegiance.IsPlayerAllied(cast.Caster);
		SpellKey = definition?.SpellName ?? "";
		SpawnSequence = ++_nextSpawnSequence;
		Center = center;
		_isActive ??= IsFieldActive;
		if (worldOwned && !IsHoldPatch && !IsInGroup(StandingGroundCap.GroupName))
			AddToGroup(StandingGroundCap.GroupName);
		_contacts = delivery.Start(this);
		SetPhysicsProcess(true);
	}

	private bool IsFieldActive() => !_ended && IsInsideTree();

	public double NextSharedTickFor(Node3D target) => _sharedNextTick.TryGetValue(target, out double next) ? next : 0d;
	public void RecordSharedTick(Node3D target, double nextTime) => _sharedNextTick[target] = nextTime;

	public override void _PhysicsProcess(double delta)
	{
		if (IsHoldPatch)
		{
			TickHoldPatch(delta);
			return;
		}
		if (_ended || Definition == null) { End(); return; }
		if (!WorldOwned && (!IsInstanceValid(_source) || !_source.IsInsideTree() || !IsInstanceValid(Cast.Caster) || !Cast.Caster.IsInsideTree()))
		{
			End();
			return;
		}
		if (Visual != null && (!IsInstanceValid(Visual) || Visual.IsQueuedForDeletion()))
		{
			End();
			return;
		}
		Clock += delta;
		if (Duration > 0 && Clock >= Duration)
		{
			End();
			return;
		}
		float reach = _front.Reach((float)Clock);
		if (reach <= 0) return;
		Node excludedCaster = IsInstanceValid(Cast.Caster) ? Cast.Caster : null;
		bool playerSide = excludedCaster != null ? CombatAllegiance.IsPlayerAllied(excludedCaster) : IsPlayerSide;
		AreaSpellTargets.CaptureInto(this, playerSide, Center, Radius * reach, Cast.World, _candidates, excludedCaster, _groundBorne);
		_contacts.Tick(_candidates, (float)delta);
	}

	/// <summary>
	/// Hits each visible target from <paramref name="origin"/> with one field contact of the spell's element, which armor
	/// never softens, shaped by the delivery (<see cref="LingeringDelivery.Contact"/>).
	/// </summary>
	public void Resolve(IReadOnlyList<Node3D> targets, Vector3 origin, Action<Node3D> afterContact = null, float damageShare = 1f)
	{
		AttackStats hit = Mathf.IsEqualApprox(damageShare, 1f) ? CastHit : CastHit.Scaled(damageShare);
		Node caster = IsInstanceValid(Cast.Caster) ? Cast.Caster : null;
		DamageContext raw = new()
		{
			ExecutionId = new AttackIdentity(CasterId, ++_sequence),
			Parent = Cast.Parent,
			SourceNode = _source ?? this,
			OwnerNode = caster,
			Faction = CasterFaction,
			Random = Cast.Random,
			DefenseTraits = AttackDefenseTraits.Guardable,
			DeliveryKind = DamageDeliveryKind.AreaImpact,
			Element = Definition.Element
		};
		var contact = Definition.PayloadAt(Level).Carry(_delivery.Contact(in raw));
		AreaSpellTargets.Resolve(targets, Cast.World, origin, Cast.Facing, contact, hit, _isActive, afterContact);
	}

	/// <summary>Spawns a pooled world-owned circular standing-ground field at <paramref name="position"/>.</summary>
	public static LingeringAreaField SpawnStandingGround(Node3D caster, Node owner, in AreaCastLifecycle.Cast cast,
		SpellContactDefinition definition, StandingGroundProfile profile, in SpellPower power, Vector3 position, Vector3 facing,
		PackedScene visualOverride = null, AreaVisibility sharedVisibility = null)
	{
		if (profile == null || definition == null || !profile.IsValidLevel(power.Level)) return null;
		PackedScene visualScene = visualOverride ?? profile.VisualScene;
		if (visualScene == null || visualScene.Instantiate() is not VisualEffectInstance visual) return null;
		int level = power.Level;
		float radius = profile.RadiusAt(level);
		StandingGroundDelivery delivery = profile.CircleDelivery;
		if (!delivery.ConfigureVisual(visual, level, radius))
		{
			visual.Free();
			return null;
		}
		AreaVisibility visibility = sharedVisibility
			?? AreaVisibility.Capture(cast.World, position, radius, radius <= 3f ? AreaVisibility.SmallPatchSamples : AreaVisibility.DefaultSamples);
		AreaCastLifecycle.Cast positionedCast = cast with { Origin = position, Facing = facing };
		return SpawnPooledField(caster, owner, positionedCast, definition, delivery, profile, power, visual, position, radius, visibility);
	}

	/// <summary>Spawns a pooled world-owned strip standing-ground field (used by <see cref="StandingGroundDelivery"/>).</summary>
	public static LingeringAreaField SpawnStandingGroundStrip(Node3D caster, Node owner, in AreaCastLifecycle.Cast cast,
		SpellContactDefinition definition, StandingGroundDelivery delivery, StandingGroundProfile profile, in SpellPower power,
		VisualEffectInstance visual, Vector3 center, Vector3 stripRight, Vector3 stripForward, float halfWidth, float halfDepth,
		AreaVisibility visibility)
	{
		float boundingRadius = Mathf.Sqrt(halfWidth * halfWidth + halfDepth * halfDepth);
		LingeringAreaField field = SpawnPooledField(caster, owner, cast, definition, delivery, profile, power, visual, center, boundingRadius, visibility);
		if (field == null) return null;
		field.StripRight = stripRight;
		field.StripForward = stripForward;
		field.StripHalfWidth = halfWidth;
		field.StripHalfDepth = halfDepth;
		return field;
	}

	private static LingeringAreaField SpawnPooledField(Node3D caster, Node owner, in AreaCastLifecycle.Cast cast,
		SpellContactDefinition definition, StandingGroundDelivery delivery, StandingGroundProfile profile, in SpellPower power,
		VisualEffectInstance visual, Vector3 position, float boundingRadius, AreaVisibility visibility)
	{
		Node parent = AreaCastLifecycle.WorldEffectsParent(caster);
		if (!GodotObject.IsInstanceValid(parent))
		{
			visual.Free();
			return null;
		}
		StandingGroundCap.Enforce(caster.GetTree(), caster);
		var field = ScenePool.Spawn<LingeringAreaField>(GetFieldScene(), parent);
		field.GlobalPosition = position;
		field.ResetPhysicsInterpolation();
		field.AddChild(visual);
		visual.Position = Vector3.Zero;
		visual.ResetPhysicsInterpolation();
		visual.SetVisibility(visibility);
		AttackStats resolvedHit = power.ResolveDamage(definition.DamageScaleAt(power.Level));
		field.ConfigureInternal(owner, cast, definition, delivery, resolvedHit, power.Level, position, boundingRadius,
			profile.DurationAt(power.Level), profile.GroundBorne, visual, visibility, worldOwned: true, ownsVisual: true);
		return field;
	}

	private static PackedScene GetFieldScene() => _fieldScene ??= GD.Load<PackedScene>(FieldScenePath);

	private void TickHoldPatch(double delta)
	{
		_holdAge += delta;
		if (_holdAge >= HoldLifetime)
		{
			ReleaseHold();
			SetPhysicsProcess(false);
			ReturnToPoolOrFree();
			return;
		}
		if (HoldVisual != null && ShrinkTime > 0)
			HoldVisual.Scale = _holdVisualScale * (float)Mathf.Clamp((HoldLifetime - _holdAge) / ShrinkTime, 0.05, 1);
		if (!GodotObject.IsInstanceValid(_cachedHoldHero) || !_cachedHoldHero.IsInsideTree())
			_cachedHoldHero = GetTree().GetFirstNodeInGroup(CombatAllegiance.PlayerGroup) as Node3D;
		BuffController inside = _cachedHoldHero is IBuffTarget { Buffs: { } statuses } target
			&& target.Health?.IsDead != true && ContainsHoldPoint(_cachedHoldHero.GlobalPosition)
			? statuses : null;
		if (inside == _holding) return;
		ReleaseHold();
		if (inside == null) return;
		foreach (LastingEffect effect in HeldEffects) inside.Hold(effect, this, true, narrate: false);
		_holding = inside;
	}

	private bool ContainsHoldPoint(Vector3 point)
	{
		Vector3 offset = point - GlobalPosition;
		return Mathf.Abs(offset.Y) < 1.5f && (offset with { Y = 0 }).Length() <= HoldRadius;
	}

	private void RestartHoldPatch()
	{
		ReleaseHold();
		_holdAge = 0;
		if (HoldVisual != null) HoldVisual.Scale = _holdVisualScale;
		SetPhysicsProcess(true);
	}

	private void ReleaseHold()
	{
		if (GodotObject.IsInstanceValid(_holding) && _holding.IsInsideTree())
			_holding.RemoveStatuses(this);
		_holding = null;
	}

	private void ClearSpellState()
	{
		if (IsInGroup(StandingGroundCap.GroupName)) RemoveFromGroup(StandingGroundCap.GroupName);
		if (_ownsVisual && GodotObject.IsInstanceValid(Visual))
		{
			if (Visual.GetParent() == this) RemoveChild(Visual);
			Visual.QueueFree();
		}
		Visual = null;
		_ownsVisual = false;
		_source = null;
		Definition = null;
		_delivery = null;
		_contacts = null;
		Visibility = null;
		WorldOwned = false;
		_sharedNextTick.Clear();
	}

	public void End()
	{
		if (_ended) return;
		_ended = true;
		ReleaseHold();
		Visible = false;
		SetPhysicsProcess(false);
		ClearSpellState();
		ReturnToPoolOrFree();
	}

	private void ReturnToPoolOrFree()
	{
		if (ScenePool.IsTracked(this)) ScenePool.Despawn(this);
		else QueueFree();
	}

	public override void _ExitTree()
	{
		ReleaseHold();
		ClearSpellState();
	}
}
