using Godot;
using System;
using System.Collections.Generic;

/// <summary>Serializes live player activations without serializing Godot objects or replaying one-time cures.</summary>
public static class BuffSaveCodec
{
	public sealed record Restored(LastingEffect Effect, object Source, double Remaining, double TickProgress, float Hit);

	public static List<ActiveBuffSaveData> Capture(Player player)
	{
		var saved = new List<ActiveBuffSaveData>();
		foreach (var active in player.BuffController.ActiveBuffs)
		{
			// A hold from the floor (a slime pool) or from equipment lasts only while its source holds it: the restored hero
			// stands elsewhere, and equipment holds its own effects again when it is re-equipped.
			if (active.IsExpired || active.Source != null && !IsRestorable(player, active.Source)) continue;
			var effect = active.Effect;
			var record = new ActiveBuffSaveData { Name = effect.Name ?? "", EndMessage = effect.EndMessage ?? "", Permanent = active.IsPermanent,
				Remaining = active.IsPermanent ? 0 : active.RemainingDuration, TickProgress = active.TickProgress,
				ConditionPath = effect.Look?.ResourcePath ?? "", Hit = active.Hit };
			if (effect.Look != null && (string.IsNullOrEmpty(record.ConditionPath) || record.ConditionPath.Contains("::")))
				throw new InvalidOperationException("Cannot save a look without an external resource identity.");
			if (active.Source != null)
			{
				record.HasSource = true;
				record.SourcePath = player.GetPathTo((Node)active.Source).ToString();
			}
			switch (effect)
			{
				case HealthOverTime health: record.Kind = "health_over_time"; record.Ticks = health.Ticks; record.Points = health.Points;
					record.HitShare = health.HitShare; record.Element = (int)health.Element; break;
				case StatChange stat: record.Kind = "stat_change"; record.Modifiers = ItemSaveCodec.CaptureModifiers(stat.Modifiers); break;
				case StateEffect state: record.Kind = "state"; record.State = (int)state.State; break;
				case LookOnlyEffect: record.Kind = "look"; break;
				default: throw new InvalidOperationException($"Cannot save unsupported effect type {effect.GetType().Name}.");
			}
			saved.Add(record);
		}
		Prepare(player, saved); // Never write a snapshot that this version would reject on load.
		return saved;
	}

	/// <summary>Whether a source is part of the player, so a restored player can reconnect the activation to it.</summary>
	private static bool IsRestorable(Player player, object source) =>
		source is Node node && GodotObject.IsInstanceValid(node) && IsAuthoredSource(player, node);

	private static bool IsAuthoredSource(Player player, Node source)
	{
		for (Node owner = source; owner != null; owner = owner.Owner)
			if (owner == player) return true;
		return false;
	}

	/// <summary>Resolve and validate everything before clearing the player's existing state.</summary>
	public static List<Restored> Prepare(Player player, List<ActiveBuffSaveData> saved)
	{
		if (saved == null) throw new InvalidOperationException("Missing saved player effects.");
		var result = new List<Restored>();
		foreach (var data in saved)
		{
			if (data == null || !double.IsFinite(data.Remaining) || data.Remaining < 0 || data.Remaining > float.MaxValue
				|| (!data.Permanent && data.Remaining <= 0) || (data.Permanent && data.Remaining != 0)
				|| !double.IsFinite(data.TickProgress) || data.TickProgress < 0 || !float.IsFinite(data.Hit) || data.Hit < 0)
				throw new InvalidOperationException("Invalid saved effect clock.");
			object source = null;
			if (data.HasSource)
			{
				if (string.IsNullOrEmpty(data.SourcePath) || data.SourcePath.StartsWith('/') || data.SourcePath.Contains(".."))
					throw new InvalidOperationException("Invalid saved effect source.");
				source = player.GetNodeOrNull(data.SourcePath) ?? throw new InvalidOperationException("Saved effect source is missing.");
			}
			else if (!string.IsNullOrEmpty(data.SourcePath)) throw new InvalidOperationException("Invalid saved effect source.");
			StatusCondition look = null;
			if (!string.IsNullOrEmpty(data.ConditionPath))
				look = ResourceLoader.Load<StatusCondition>(data.ConditionPath) ?? throw new InvalidOperationException("Saved look is missing.");
			LastingEffect effect = data.Kind switch
			{
				"health_over_time" => new HealthOverTime { Ticks = data.Ticks, Points = data.Points, HitShare = data.HitShare,
					Element = (DamageElement)data.Element },
				"stat_change" => new StatChange { Modifiers = ItemSaveCodec.BuildModifiers(data.Modifiers) },
				"state" => new StateEffect { State = (ActorState)data.State },
				"look" => new LookOnlyEffect(),
				_ => throw new InvalidOperationException("Unsupported saved effect type."),
			};
			effect.Name = data.Name;
			effect.EndMessage = data.EndMessage;
			effect.Look = look;
			effect.Seconds = data.Permanent ? 0 : (float)data.Remaining;
			if (effect is not LookOnlyEffect && !effect.IsValid || effect is LookOnlyEffect && look == null)
				throw new InvalidOperationException("Invalid saved effect settings.");
			if (effect.TicksPerSecond > 0 ? data.TickProgress >= 1.0 / effect.TicksPerSecond : data.TickProgress != 0)
				throw new InvalidOperationException("Invalid saved periodic effect clock.");
			result.Add(new Restored(effect, source, data.Remaining, data.TickProgress, data.Hit));
		}
		return result;
	}
}
