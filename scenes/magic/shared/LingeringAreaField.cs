using Godot;
using System.Collections.Generic;

/// <summary>
/// Resolves world-owned standing ground (<see cref="StandingGroundProfile"/>) and standalone <c>HoldWhileInside</c>
/// monster puddles (slime trails, rot clouds, poison pools) in one <see cref="ScenePool"/>-backed node.
/// </summary>
[GlobalClass]
public partial class LingeringAreaField : Node3D, IPooledNode
{
	private const string FieldScenePath = "res://scenes/magic/shared/lingering_area_field.tscn";
	private static PackedScene _fieldScene;
	private static ulong _nextSpawnSequence;
	private static readonly StringName Dissipated = "dissipated";

	[ExportGroup("Standalone Hold Patch")]
	/// <summary>Lasting effects held on the hero while they stand inside a standalone puddle; empty for spell fields.</summary>
	[Export] public LastingEffect[] HeldEffects { get; set; } = [];
	[Export(PropertyHint.Range, "0.2,5,0.05,suffix:m")] public float HoldRadius { get; set; } = 1.1f;
	[Export(PropertyHint.Range, "0.5,30,0.5,suffix:s")] public float HoldLifetime { get; set; } = 6f;
	[Export(PropertyHint.Range, "0,3,0.05,suffix:s")] public float ShrinkTime { get; set; } = 0.8f;
	/// <summary>Seconds the puddle swells to its full size before it holds anyone: the hero's warning to step out.</summary>
	[Export(PropertyHint.Range, "0,3,0.05,suffix:s")] public float SwellTime { get; set; }
	[Export] public Node3D HoldVisual { get; set; }
	/// <summary>
	/// Gas that thins out in place over the last <see cref="ShrinkTime"/> instead of shrinking, and is harmless once it
	/// starts to; its shader reads the instance uniform <c>dissipated</c>. Optional.
	/// </summary>
	[Export] public GeometryInstance3D HoldCloud { get; set; }

	/// <summary>What left this standalone puddle, set by its spawner; its effects outlive the monster and name it.</summary>
	public DamageCredit HoldCredit { get; set; }

	private HashSet<BuffController> _inside = [];
	private HashSet<BuffController> _previous = [];
	private readonly List<Node3D> _candidates = [];
	private readonly Dictionary<Node3D, double> _nextStatusTick = [];
	private AreaFront _front;
	private StandingGroundProfile _profile;
	private bool _ended;
	private bool _groundBorne;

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
	public float EffectScale { get; private set; } = 1f;
	public float Radius { get; private set; }
	public float Duration { get; private set; }
	public double Clock { get; private set; }
	public bool HasEnded => _ended;
	public bool IsHoldPatch => HeldEffects is { Length: > 0 } && Definition == null;
	public bool IsPlayerSide { get; private set; }
	public ulong SpawnSequence { get; private set; }
	public Vector3 Center { get; private set; }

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
		HoldCredit = default;
		ClearSpellState();
		SetPhysicsProcess(false);
	}

	private void ResetClock()
	{
		Clock = 0;
		_nextStatusTick.Clear();
	}

	private void ConfigureStandingGround(in AreaCastLifecycle.Cast cast, SpellContactDefinition definition,
		StandingGroundProfile profile, AttackStats hit, int level, float effectScale, Vector3 center, float radius,
		float duration, VisualEffectInstance visual, AreaVisibility visibility)
	{
		_ended = false;
		Visible = true;
		ResetClock();
		Cast = cast;
		Definition = definition;
		_profile = profile;
		CastHit = hit;
		Level = level;
		EffectScale = effectScale;
		Radius = radius;
		Duration = duration;
		_groundBorne = profile.GroundBorne;
		Visual = visual;
		Visibility = visibility;
		_front = visual?.Front ?? AreaFront.Instant;
		CasterFaction = HurtBoxComponent.GetDamageSource(cast.Caster);
		IsPlayerSide = CombatAllegiance.IsPlayerAllied(cast.Caster);
		SpawnSequence = ++_nextSpawnSequence;
		Center = center;
		if (!IsHoldPatch && !IsInGroup(StandingGroundCap.GroupName))
			AddToGroup(StandingGroundCap.GroupName);
		SetPhysicsProcess(true);
	}

	public override void _PhysicsProcess(double delta)
	{
		if (IsHoldPatch)
		{
			TickHoldPatch(delta);
			return;
		}
		if (_ended || Definition == null || _profile == null) { End(); return; }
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
		AreaSpellTargets.CaptureInto(this, IsPlayerSide, Center, Radius * reach, Cast.World, _candidates, excludedCaster, _groundBorne);
		if (_profile.HeldState is { } held)
			UpdateOccupants(_candidates, held);
		else
			ApplyStatusTicks(_candidates);
	}

	// Each patch owns its own hold so leaving one overlapping crater cannot cancel another.
	private void UpdateOccupants(IReadOnlyList<Node3D> targets, StateEffect state)
	{
		(_previous, _inside) = (_inside, _previous);
		_inside.Clear();
		for (int i = 0; i < targets.Count; i++)
		{
			Node3D target = targets[i];
			if (target is not IBuffTarget { Buffs: { } buffs, HurtBox: not { Invulnerable: true } } || !IsVisibleTarget(target)) continue;
			if (!_previous.Remove(buffs)) buffs.Hold(state, this, true, narrate: false, Cast.Credit);
			_inside.Add(buffs);
		}
		Release(_previous);
	}

	private void Release(HashSet<BuffController> occupants)
	{
		foreach (var buffs in occupants)
			if (GodotObject.IsInstanceValid(buffs) && buffs.IsInsideTree()) buffs.RemoveStatuses(this);
		occupants.Clear();
	}

	private void ApplyStatusTicks(IReadOnlyList<Node3D> targets)
	{
		Node casterOrNull = GodotObject.IsInstanceValid(Cast.Caster) ? Cast.Caster : null;
		Effect[] effects = _profile.ResolveEffects(Definition);
		for (int i = 0; i < targets.Count; i++)
		{
			Node3D target = targets[i];
			if (_nextStatusTick.TryGetValue(target, out double next) && Clock < next) continue;
			if (!IsVisibleTarget(target)) continue;
			if (target is not IBuffTarget { Buffs: not null, HurtBox: { Invulnerable: false } hurtBox } buffTarget) continue;
			var context = new EffectContext(Level, CastHit.Average, casterOrNull, CasterFaction, Cast.Random, PowerScale: EffectScale, Credit: Cast.Credit);
			Effect.ApplyDosed(buffTarget, hurtBox, in context, effects, Definition.Element);
			_nextStatusTick[target] = Clock + _profile.TickInterval;
		}
	}

	private bool IsVisibleTarget(Node3D target) =>
		Visibility != null
			? Visibility.ContainsFootprint(target.GlobalPosition, AreaSpellTargets.BodyRadius(target))
			: AreaSpellTargets.IsVisible(target, Cast.World, Center);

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
		if (!ConfigureVisual(visual, profile, level, radius))
		{
			visual.Free();
			return null;
		}
		AreaVisibility visibility = sharedVisibility
			?? AreaVisibility.Capture(cast.World, position, radius, radius <= 3f ? AreaVisibility.SmallPatchSamples : AreaVisibility.DefaultSamples);
		AreaCastLifecycle.Cast positionedCast = cast with { Origin = position, Facing = facing };
		return SpawnPooledField(caster, owner, positionedCast, definition, profile, power, visual, position, radius, visibility);
	}

	private static bool ConfigureVisual(VisualEffectInstance visual, StandingGroundProfile profile, int level, float radius)
	{
		if (visual is IAreaSpellVisual area && !area.ConfigureArea(level, radius)) return false;
		if (visual.Timeline != null && profile.DurationAt(level) is > 0 and var duration)
			visual.Timeline.Duration = duration;
		return true;
	}

	private static LingeringAreaField SpawnPooledField(Node3D caster, Node owner, in AreaCastLifecycle.Cast cast,
		SpellContactDefinition definition, StandingGroundProfile profile, in SpellPower power,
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
		field.ConfigureStandingGround(cast, definition, profile, resolvedHit, power.Level, power.EffectScale, position, boundingRadius,
			profile.DurationAt(power.Level), visual, visibility);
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
		ShowHoldAge();
		if (_holdAge < SwellTime) return;
		if (HoldCloud != null && _holdAge >= HoldLifetime - ShrinkTime)
		{
			ReleaseHold();
			return;
		}
		if (!GodotObject.IsInstanceValid(_cachedHoldHero) || !_cachedHoldHero.IsInsideTree())
			_cachedHoldHero = GetTree().GetFirstNodeInGroup(CombatAllegiance.PlayerGroup) as Node3D;
		BuffController inside = _cachedHoldHero is IBuffTarget { Buffs: { } statuses } target
			&& target.Health?.IsDead != true && ContainsHoldPoint(_cachedHoldHero.GlobalPosition)
			? statuses : null;
		if (inside == _holding) return;
		ReleaseHold();
		if (inside == null) return;
		foreach (LastingEffect effect in HeldEffects) inside.Hold(effect, this, true, narrate: false, HoldCredit);
		_holding = inside;
	}

	/// <summary>Swells the puddle out, fast at first, and at the end shrinks it away or thins out its cloud.</summary>
	private void ShowHoldAge()
	{
		float size = _holdAge < SwellTime ? Mathf.Ease((float)_holdAge / SwellTime, .4f) : 1;
		float left = ShrinkTime > 0 ? Mathf.Clamp((float)(HoldLifetime - _holdAge) / ShrinkTime, 0, 1) : 1;
		if (HoldCloud != null) HoldCloud.SetInstanceShaderParameter(Dissipated, 1 - left);
		else size = Mathf.Min(size, left);
		if (HoldVisual != null) HoldVisual.Scale = _holdVisualScale * Mathf.Clamp(size, .05f, 1);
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
		ShowHoldAge();
		if (HoldVisual != null) RestartHoldEmitters(HoldVisual);
		SetPhysicsProcess(true);
	}

	private static void RestartHoldEmitters(Node node)
	{
		if (node is GpuParticles3D emitter)
		{
			emitter.Restart(true);
			emitter.Emitting = true;
		}
		for (int i = 0; i < node.GetChildCount(); i++)
			RestartHoldEmitters(node.GetChild(i));
	}

	private void ReleaseHold()
	{
		if (GodotObject.IsInstanceValid(_holding) && _holding.IsInsideTree())
			_holding.RemoveStatuses(this);
		_holding = null;
	}

	private void ClearSpellState()
	{
		Release(_inside);
		if (IsInGroup(StandingGroundCap.GroupName)) RemoveFromGroup(StandingGroundCap.GroupName);
		if (GodotObject.IsInstanceValid(Visual))
		{
			if (Visual.GetParent() == this) RemoveChild(Visual);
			Visual.QueueFree();
		}
		Visual = null;
		Cast = default;
		Definition = null;
		_profile = null;
		Visibility = null;
		_candidates.Clear();
		_previous.Clear();
		_nextStatusTick.Clear();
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
