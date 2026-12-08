using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Data for a Possession spell: it turns up to a level's count of the nearest monsters in reach to the hero's side. Its
/// entries carry the Possessed state (<see cref="ActorState.Possessed"/>) and its seconds, which bosses shrug off.
/// </summary>
[Tool]
[GlobalClass]
public partial class PossessionDefinition : SpellContactDefinition
{
	[Export] public int[] TargetsByLevel { get; set; } = [1, 2, 3, 4, 5];
	[Export] public float[] RangeByLevel { get; set; } = [9.5f, 10.5f, 11.5f, 12.5f, 13.5f];

	public int LevelCount => System.Math.Min(SpellLevels.Max, System.Math.Min(TargetsByLevel?.Length ?? 0, RangeByLevel?.Length ?? 0));

	public bool IsValidLevel(int level)
	{
		int i = level - 1;
		return IsNamed && Effects is { Length: > 0 } && IsValidPayload
			&& i >= 0 && i < LevelCount
			&& TargetsByLevel[i] >= 1
			&& float.IsFinite(RangeByLevel[i]) && RangeByLevel[i] > 0;
	}

	/// <summary>Whether any of its entries can take hold of <paramref name="target"/>: never a boss, as possession incapacitates.</summary>
	public bool CanAffect(IBuffTarget target) => Effects.OfType<LastingEffect>().Any(effect => effect.CanApplyTo(target));

	public IEnumerable<string> DescribeLevel(in SpellPower power)
	{
		if (!IsValidLevel(power.Level)) return [];
		int count = TargetsByLevel[power.Level - 1];
		return [$"Up to {count} {(count == 1 ? "monster" : "monsters")} within {RangeByLevel[power.Level - 1]:0.#} m",
			.. Effect.DescribeAll(Effects, power.Level)];
	}
}
