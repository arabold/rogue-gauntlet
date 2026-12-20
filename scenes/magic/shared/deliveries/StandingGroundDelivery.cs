using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Standing-ground delivery supporting <see cref="StandingGroundShape.Circle"/> patches and
/// <see cref="StandingGroundShape.Strip"/> walls/lanes, plus status-only and <see cref="StandingGroundProfile.HoldWhileInside"/>
/// floor pools. World-owned fields spawned through <see cref="LingeringAreaField"/> outlive their focus.
/// </summary>
[GlobalClass]
public partial class StandingGroundDelivery : LingeringDelivery
{
	private const float WallStep = ClearanceGrid.DefaultCellSize * 0.5f;
	private const float WallMargin = 0.15f;
	private const float ForwardMargin = 0.4f;
	private const float MinWallWidth = 0.6f;
	private const float MaxWarningHalfWidth = 12.0f;

	[Export] public StandingGroundProfile Profile { get; set; }

	public override string ContactName => "touch";
	public override bool IsWorldOwned => true;
	public override bool RequiresRadius => Profile?.Shape != StandingGroundShape.Strip;

	public override bool IsValidLevel(int level) => Profile?.IsValidLevel(level) == true;

	public override AttackWarning Warning(int level, LingeringAreaDefinition definition)
	{
		if (Profile == null || !Profile.IsValidLevel(level)) return default;
		if (Profile.Shape == StandingGroundShape.Circle)
			return AttackWarning.Circle(Profile.RadiusAt(level));
		float hw = Mathf.Min(Profile.MaxHalfWidth(level), MaxWarningHalfWidth);
		float zNear = -Profile.ForwardOffset + Profile.Depth * 0.5f;
		float zFar = -Profile.ForwardOffset - Profile.Depth * 0.5f;
		return AttackWarning.Covering([
			new Vector2(-hw, zNear),
			new Vector2(hw, zNear),
			new Vector2(hw, zFar),
			new Vector2(-hw, zFar)
		]);
	}

	public override IEnumerable<string> DescribeLevel(LingeringAreaDefinition definition, in SpellPower power)
	{
		if (Profile == null || definition == null || !definition.IsValidLevel(power.Level)) return [];
		int level = power.Level;
		float duration = Profile.DurationAt(level);
		var lines = new List<string>();
		if (Profile.Shape == StandingGroundShape.Strip)
		{
			AttackStats touch = power.ResolveDamage(definition.DamageScaleByLevel[level - 1] * Profile.ContactDamageShare);
			lines.Add($"{(Profile.IsUnlimitedWidth(level) ? "Wall to wall" : $"{Profile.WidthByLevel[level - 1]:0.#} m wide")} for {duration:0.#} s");
			lines.Add($"{SpellLevels.Damage(touch)} per touch");
			lines.AddRange(Effect.DescribeAll(definition.Effects, level, touch));
			return lines;
		}
		AttackStats hit = power.ResolveDamage(definition.DamageScaleByLevel[level - 1]);
		if (Profile.AppliesStatusOnly)
		{
			lines.Add($"Ground patch for {duration:0.#} s");
			lines.AddRange(Effect.DescribeAll(definition.Effects, level, hit));
			return lines;
		}
		AttackStats contact = hit.Scaled(Profile.ContactDamageShare);
		lines.Add($"{SpellLevels.Damage(contact)} per {ContactName} for {duration:0.#} s");
		lines.AddRange(Effect.DescribeAll(definition.Effects, level, contact));
		return lines;
	}

	public override bool ConfigureVisual(VisualEffectInstance visual, int level, float radius)
	{
		if (Profile == null || visual == null) return false;
		if (Profile.Shape == StandingGroundShape.Strip) return visual is FireWallVisual;
		if (visual is IAreaSpellVisual area && !area.ConfigureArea(level, radius)) return false;
		if (visual.Timeline != null && Profile.DurationAt(level) is > 0 and var duration)
			visual.Timeline.Duration = duration;
		return true;
	}

	public override bool SpawnField(LingeringAreaSpell spell, in AreaCastLifecycle.Cast cast, LingeringAreaDefinition definition, in SpellPower power)
	{
		if (Profile == null || spell?.VisualScene == null) return false;
		int level = power.Level;
		if (Profile.Shape == StandingGroundShape.Circle)
		{
			return LingeringAreaField.SpawnStandingGround(cast.Caster, spell, cast, definition, Profile, power,
				cast.Origin, cast.Facing, spell.VisualScene) != null;
		}

		Node node = spell.VisualScene.Instantiate();
		if (node is not FireWallVisual visual)
		{
			node?.Free();
			return false;
		}

		Vector3 wallForward = cast.Facing;
		Vector3 wallRight = new Vector3(-wallForward.Z, 0f, wallForward.X).Normalized();
		Vector3 eye = Vector3.Up * 0.8f;
		FloorNavigation groundNav = cast.Caster.GetAncestorOrNull<INavigableWorld>()?.NavigationFor(NavigationLayer.Ground);

		float clearAhead = WorldSight.ClearDistance(cast.World, cast.Origin + eye, wallForward, Profile.ForwardOffset + ForwardMargin);
		float maxForward = Mathf.Clamp(clearAhead - ForwardMargin, 0.25f, Profile.ForwardOffset);
		float forwardDist = WalkableSpan(groundNav, cast.Origin, wallForward, maxForward);
		Vector3 anchor = cast.Origin + wallForward * forwardDist;

		float maxHalfWidth = Profile.MaxHalfWidth(level);
		float rightExtent = MeasureExtent(cast.World, groundNav, anchor, eye, wallRight, maxHalfWidth);
		float leftExtent = MeasureExtent(cast.World, groundNav, anchor, eye, -wallRight, maxHalfWidth);
		if (leftExtent + rightExtent < MinWallWidth)
		{
			leftExtent = MinWallWidth * 0.5f;
			rightExtent = MinWallWidth * 0.5f;
		}
		float clippedWidth = leftExtent + rightExtent;
		Vector3 center = anchor + wallRight * ((rightExtent - leftExtent) * 0.5f);
		float duration = Profile.DurationAt(level);

		visual.ConfigureWall(level, clippedWidth, Profile.Depth, duration);
		float visibilityRadius = clippedWidth * 0.5f + Profile.Depth + 0.5f;
		AreaVisibility visibility = AreaVisibility.Capture(cast.World, center, visibilityRadius);

		LingeringAreaField field = LingeringAreaField.SpawnStandingGroundStrip(
			cast.Caster, spell, cast, definition, this, Profile, power, visual, center, wallRight, wallForward,
			clippedWidth * 0.5f, Profile.Depth * 0.5f, visibility);
		if (field == null)
		{
			visual.QueueFree();
			return false;
		}
		visual.GlobalTransform = new Transform3D(Basis.LookingAt(wallForward, Vector3.Up), center);
		visual.ResetPhysicsInterpolation();
		return true;
	}

	public override Contacts Start(LingeringAreaField field) => new StandingContacts(this, field);

	private static float MeasureExtent(World3D world, FloorNavigation groundNav, Vector3 anchor, Vector3 eye, Vector3 direction, float maxExtent)
	{
		float clear = WorldSight.ClearDistance(world, anchor + eye, direction, maxExtent + WallMargin);
		float sightLimit = Mathf.Clamp(clear - WallMargin, 0f, maxExtent);
		return WalkableSpan(groundNav, anchor, direction, sightLimit);
	}

	private static float WalkableSpan(FloorNavigation groundNav, Vector3 origin, Vector3 direction, float maxDistance)
	{
		if (groundNav == null || maxDistance <= 0f || !groundNav.IsTraversable(origin, FloorNavigation.SizeStep))
			return maxDistance;
		float lastValid = 0f;
		for (float d = WallStep; d < maxDistance; d += WallStep)
		{
			if (!groundNav.IsTraversable(origin + direction * d, FloorNavigation.SizeStep))
				return lastValid;
			lastValid = d;
		}
		return groundNav.IsTraversable(origin + direction * maxDistance, FloorNavigation.SizeStep) ? maxDistance : lastValid;
	}

	private sealed class StandingContacts(StandingGroundDelivery delivery, LingeringAreaField field) : Contacts
	{
		private readonly Dictionary<Node3D, double> _nextStatusTick = [];
		private readonly List<Node3D> _due = [];
		private readonly HashSet<IBuffTarget> _held = [];
		private readonly List<IBuffTarget> _released = [];

		public override void Tick(IReadOnlyList<Node3D> targets, float delta)
		{
			StandingGroundProfile profile = delivery.Profile;
			if (profile == null) return;
			if (profile.HoldWhileInside)
			{
				UpdateHeld(targets);
				return;
			}
			if (profile.AppliesStatusOnly)
			{
				ApplyStatusTicks(targets, profile);
				return;
			}
			ResolveDirectTicks(targets, profile);
		}

		private void UpdateHeld(IReadOnlyList<Node3D> targets)
		{
			_released.Clear();
			foreach (IBuffTarget held in _held)
				if (!GodotObject.IsInstanceValid((GodotObject)held) || held.Buffs == null
					|| held is not Node3D node || !targets.Contains(node) || !IsInside(node))
					_released.Add(held);
			for (int i = 0; i < _released.Count; i++)
			{
				IBuffTarget exited = _released[i];
				_held.Remove(exited);
				if (GodotObject.IsInstanceValid((GodotObject)exited)) exited.Buffs?.RemoveStatuses(field);
			}
			for (int i = 0; i < targets.Count; i++)
			{
				Node3D target = targets[i];
				if (!IsInside(target) || target is not IBuffTarget buffTarget || buffTarget.Buffs == null) continue;
				if (!_held.Add(buffTarget)) continue;
				foreach (Effect effect in field.Definition.Effects)
					if (effect is LastingEffect lasting)
						buffTarget.Buffs.Hold(lasting, field, true, narrate: false);
			}
		}

		private void ApplyStatusTicks(IReadOnlyList<Node3D> targets, StandingGroundProfile profile)
		{
			double clock = field.Clock;
			Node casterOrNull = GodotObject.IsInstanceValid(field.Cast.Caster) ? field.Cast.Caster : null;
			for (int i = 0; i < targets.Count; i++)
			{
				Node3D target = targets[i];
				if (!IsInside(target)) continue;
				if (_nextStatusTick.TryGetValue(target, out double next) && clock < next) continue;
				if (!IsVisible(target)) continue;
				if (target is not IBuffTarget { Buffs: not null } buffTarget) continue;
				HurtBoxComponent hurtBox = target is EnemyBase enemy ? enemy.HurtBoxComponent : target is Player player ? player.HurtBoxComponent : null;
				if (hurtBox == null) continue;
				var context = new EffectContext(field.Level, field.CastHit.Average, casterOrNull, field.CasterFaction, field.Cast.Random);
				Effect.ApplyDosed(buffTarget, hurtBox, in context, field.Definition.Effects, field.Definition.Element,
					excludeVulnerable: profile.ExcludeVulnerableMark);
				_nextStatusTick[target] = clock + profile.TickInterval;
			}
		}

		private void ResolveDirectTicks(IReadOnlyList<Node3D> targets, StandingGroundProfile profile)
		{
			_due.Clear();
			double now = FrameClock.Seconds;
			SceneTree tree = field.GetTree();
			for (int i = 0; i < targets.Count; i++)
			{
				Node3D target = targets[i];
				if (!IsInside(target)) continue;
				if (StandingGroundCap.IsOnSharedTickCooldown(tree, field.CasterId, field.SpellKey, target, now)) continue;
				_due.Add(target);
			}
			if (_due.Count == 0) return;
			field.Resolve(_due, field.Center, target => field.RecordSharedTick(target, now + profile.TickInterval), profile.ContactDamageShare);
		}

		private bool IsVisible(Node3D target) =>
			field.Visibility != null
				? field.Visibility.Contains(target.GlobalPosition)
				: AreaSpellTargets.IsVisible(target, field.Cast.World, field.Center);

		private bool IsInside(Node3D target)
		{
			if (delivery.Profile.Shape == StandingGroundShape.Circle) return true;
			Vector3 offset = target.GlobalPosition - field.Center;
			offset.Y = 0f;
			float body = AreaSpellTargets.BodyRadius(target);
			return Mathf.Abs(offset.Dot(field.StripRight)) <= field.StripHalfWidth + body
				&& Mathf.Abs(offset.Dot(field.StripForward)) <= field.StripHalfDepth + body;
		}
	}
}
