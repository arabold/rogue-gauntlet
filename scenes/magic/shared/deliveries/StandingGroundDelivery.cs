using Godot;
using System.Collections.Generic;

/// <summary>
/// Standing-ground delivery supporting circular patches and status-only floor pools. World-owned fields spawned
/// through <see cref="LingeringAreaField"/> outlive their focus.
/// </summary>
[GlobalClass]
public partial class StandingGroundDelivery : LingeringDelivery
{
	[Export] public StandingGroundProfile Profile { get; set; }

	public override string ContactName => "touch";
	public override bool IsWorldOwned => true;

	public override bool IsValidLevel(int level) => Profile?.IsValidLevel(level) == true;

	public override Effect[] ResolveEffects(SpellContactDefinition definition) =>
		Profile?.ResolveEffects(definition) ?? base.ResolveEffects(definition);

	public override AttackWarning Warning(int level, LingeringAreaDefinition definition) =>
		Profile != null && Profile.IsValidLevel(level) ? AttackWarning.Circle(Profile.RadiusAt(level)) : default;

	public override IEnumerable<string> DescribeLevel(LingeringAreaDefinition definition, in SpellPower power)
	{
		if (Profile == null || definition == null || !definition.IsValidLevel(power.Level)) return [];
		int level = power.Level;
		float duration = Profile.DurationAt(level);
		var lines = new List<string>();
		AttackStats hit = power.ResolveDamage(definition.DamageScaleByLevel[level - 1]);
		Effect[] effects = Profile.ResolveEffects(definition);
		if (Profile.AppliesStatusOnly)
		{
			lines.Add($"Ground patch for {duration:0.#} s");
			lines.AddRange(Effect.DescribeAll(effects, level, hit, powerScale: power.EffectScale));
			return lines;
		}
		AttackStats contact = hit.Scaled(Profile.ContactDamageShare);
		lines.Add($"{SpellLevels.Damage(contact)} per {ContactName} for {duration:0.#} s");
		lines.AddRange(Effect.DescribeAll(effects, level, contact, powerScale: power.EffectScale));
		return lines;
	}

	public override bool ConfigureVisual(VisualEffectInstance visual, int level, float radius)
	{
		if (Profile == null || visual == null) return false;
		if (visual is IAreaSpellVisual area && !area.ConfigureArea(level, radius)) return false;
		if (visual.Timeline != null && Profile.DurationAt(level) is > 0 and var duration)
			visual.Timeline.Duration = duration;
		return true;
	}

	public override bool SpawnField(LingeringAreaSpell spell, in AreaCastLifecycle.Cast cast, LingeringAreaDefinition definition, in SpellPower power)
	{
		if (Profile == null || spell?.VisualScene == null) return false;
		return LingeringAreaField.SpawnStandingGround(cast.Caster, spell, cast, definition, Profile, power,
			cast.Origin, cast.Facing, spell.VisualScene) != null;
	}

	public override Contacts Start(LingeringAreaField field) => new StandingContacts(this, field);

	private sealed class StandingContacts(StandingGroundDelivery delivery, LingeringAreaField field) : Contacts
	{
		private readonly Dictionary<Node3D, double> _nextStatusTick = [];
		private readonly List<Node3D> _due = [];
		private readonly List<LingeringAreaField> _matchingFields = [];

		public override void Tick(IReadOnlyList<Node3D> targets, float delta)
		{
			StandingGroundProfile profile = delivery.Profile;
			if (profile == null) return;
			if (profile.AppliesStatusOnly)
			{
				ApplyStatusTicks(targets, profile);
				return;
			}
			ResolveDirectTicks(targets, profile);
		}

		private void ApplyStatusTicks(IReadOnlyList<Node3D> targets, StandingGroundProfile profile)
		{
			double clock = field.Clock;
			Node casterOrNull = GodotObject.IsInstanceValid(field.Cast.Caster) ? field.Cast.Caster : null;
			Effect[] effects = profile.ResolveEffects(field.Definition);
			for (int i = 0; i < targets.Count; i++)
			{
				Node3D target = targets[i];
				if (_nextStatusTick.TryGetValue(target, out double next) && clock < next) continue;
				if (!IsVisible(target)) continue;
				if (target is not IBuffTarget { Buffs: not null, HurtBox: { } hurtBox } buffTarget) continue;
				var context = new EffectContext(field.Level, field.CastHit.Average, casterOrNull, field.CasterFaction, field.Cast.Random,
					PowerScale: field.EffectScale);
				Effect.ApplyDosed(buffTarget, hurtBox, in context, effects, field.Definition.Element,
					excludeVulnerable: profile.ExcludeVulnerableMark);
				_nextStatusTick[target] = clock + profile.TickInterval;
			}
		}

		private void ResolveDirectTicks(IReadOnlyList<Node3D> targets, StandingGroundProfile profile)
		{
			_due.Clear();
			double now = FrameClock.Seconds;
			StandingGroundCap.FillMatchingFields(field.GetTree(), field.CasterId, field.SpellKey, _matchingFields);
			for (int i = 0; i < targets.Count; i++)
			{
				Node3D target = targets[i];
				if (StandingGroundCap.IsOnTickCooldown(_matchingFields, target, now)) continue;
				_due.Add(target);
			}
			if (_due.Count == 0) return;
			field.Resolve(_due, field.Center, target => field.RecordSharedTick(target, now + profile.TickInterval), profile.ContactDamageShare);
		}

		private bool IsVisible(Node3D target) =>
			field.Visibility != null
				? field.Visibility.Contains(target.GlobalPosition)
				: AreaSpellTargets.IsVisible(target, field.Cast.World, field.Center);
	}
}
