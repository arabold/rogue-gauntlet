using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Serializes live player activations without serializing Godot objects or replaying one-time cures. It keeps what every
/// activation shares (clock, source, hold, look, name and end line); each effect kind saves and rebuilds its own settings
/// (<see cref="LastingEffect.CaptureSaveData"/>), so a new kind needs nothing here.
/// </summary>
public static class BuffSaveCodec
{
	public sealed record Restored(LastingEffect Effect, object Source, double Remaining, double TickProgress, int TicksLeft, float Hit, DamageCredit Credit,
		float KillSecondsLeft);

	public static List<ActiveBuffSaveData> Capture(Player player)
	{
		var saved = new List<ActiveBuffSaveData>();
		foreach (var active in player.BuffController.ActiveBuffs)
		{
			// A hold from the floor (a slime pool) or from equipment lasts only while its source holds it: the restored hero
			// stands elsewhere, and equipment holds its own effects again when it is re-equipped.
			if (active.IsExpired || active.Source != null && !IsRestorable(player, active.Source)) continue;
			// Overlapping entries of one look each keep their own record (ActiveBuff.Doses).
			foreach (var dose in active.Doses)
			{
				var effect = dose.Effect;
				var record = new ActiveBuffSaveData { Effect = effect.CaptureSaveData(active)
						?? throw new InvalidOperationException($"Cannot save unsupported effect type {effect.GetType().Name}."),
					Name = effect.Name ?? "", EndMessage = effect.EndMessage ?? "", Permanent = active.IsPermanent,
					Remaining = active.IsPermanent ? 0 : dose.Remaining, TickProgress = dose.TickProgress,
					TicksLeft = active.IsPermanent ? 0 : dose.TicksLeft, KillSecondsLeft = active.IsPermanent ? 0 : dose.KillSecondsLeft,
					ConditionPath = effect.Look?.ResourcePath ?? "", Hit = dose.Context.Hit, Credit = dose.Context.Credit };
				if (effect.Look != null && (string.IsNullOrEmpty(record.ConditionPath) || record.ConditionPath.Contains("::")))
					throw new InvalidOperationException("Cannot save a look without an external resource identity.");
				if (active.Source != null)
				{
					record.HasSource = true;
					record.SourcePath = player.GetPathTo((Node)active.Source).ToString();
				}
				saved.Add(record);
			}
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
				|| !float.IsFinite(data.KillSecondsLeft) || data.KillSecondsLeft < 0
				|| !double.IsFinite(data.TickProgress) || data.TickProgress < 0 || data.TicksLeft < 0 || !float.IsFinite(data.Hit) || data.Hit < 0
				|| !Enum.IsDefined(data.Credit.Cause))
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
			LastingEffect effect = data.Effect?.CreateEffect() ?? throw new InvalidOperationException("Unsupported saved effect type.");
			effect.Name = data.Name;
			effect.EndMessage = data.EndMessage;
			effect.Look = look;
			effect.Seconds = data.Permanent ? 0 : (float)data.Remaining;
			if (!effect.IsValid)
				throw new InvalidOperationException("Invalid saved effect settings.");
			if (effect.TicksPerSecond > 0 ? data.TickProgress >= 1.0 / effect.TicksPerSecond : data.TickProgress != 0)
				throw new InvalidOperationException("Invalid saved periodic effect clock.");
			result.Add(new Restored(effect, source, data.Remaining, data.TickProgress, data.TicksLeft, data.Hit, data.Credit, data.KillSecondsLeft));
		}
		return result;
	}
}
