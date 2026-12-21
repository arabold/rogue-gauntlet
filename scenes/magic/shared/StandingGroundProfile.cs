using Godot;
using System.Collections.Generic;

/// <summary>
/// Shape, lifetime and behavioral flags for a world-owned circular standing-ground field spawned by
/// <see cref="LingeringAreaField"/> and attached to a spell definition. Damage and burn reference hits come from the
/// parent cast's resolved hit.
/// </summary>
[Tool]
[GlobalClass]
public partial class StandingGroundProfile : Resource
{
	[Export] public PackedScene VisualScene { get; set; }
	[Export] public float[] RadiusByLevel { get; set; } = [];
	[Export] public float[] DurationByLevel { get; set; } = [6.0f];
	[Export(PropertyHint.Range, "0.1,3,0.05,suffix:s")] public float TickInterval { get; set; } = 0.5f;
	/// <summary>Multiplier applied to the parent cast's resolved hit for direct-contact standing-ground ticks.</summary>
	[Export(PropertyHint.Range, "0,2,0.05")] public float ContactDamageShare { get; set; } = 1.0f;
	/// <summary>When assigned, hold this state for occupancy instead of ticking the cast's damage or effects.</summary>
	[Export] public StateEffect HeldState { get; set; }
	[Export] public bool AppliesStatusOnly { get; set; }
	[Export] public bool GroundBorne { get; set; } = true;
	/// <summary>When true, uses the parent spell's <see cref="SpellContactDefinition.Effects"/>; when false, uses <see cref="Effects"/>.</summary>
	[Export] public bool InheritParentEffects { get; set; } = true;
	/// <summary>Profile-owned effects applied instead of the parent spell's when <see cref="InheritParentEffects"/> is false.</summary>
	[Export] public Effect[] Effects { get; set; } = [];
	[Export(PropertyHint.Range, "1,4,1")] public int MaxPerCast { get; set; } = 1;

	public Effect[] ResolveEffects(SpellContactDefinition parent) =>
		InheritParentEffects ? (parent?.Effects ?? []) : (Effects ?? []);

	public float RadiusAt(int level) => SpellLevels.At(RadiusByLevel, level, 0f);
	public float DurationAt(int level) => SpellLevels.At(DurationByLevel, level, 0f);

	public IEnumerable<string> DescribeAttached(in SpellPower power, AttackStats hit)
	{
		if (!IsValidLevel(power.Level)) return [];
		List<string> lines = [$"Ground patch ({RadiusAt(power.Level):0.#} m) for {DurationAt(power.Level):0.#} s"];
		if (HeldState?.State == ActorState.Slowed)
			lines.Add("Slows enemies while inside");
		else if (!InheritParentEffects && Effects is { Length: > 0 })
			lines.AddRange(Effect.DescribeAll(Effects, power.Level, hit.Scaled(ContactDamageShare), powerScale: power.EffectScale));
		return lines;
	}

	public bool IsValidLevel(int level)
	{
		if (HeldState?.IsValid == false) return false;
		if (level < 1 || !float.IsFinite(TickInterval) || TickInterval <= 0 || !float.IsFinite(ContactDamageShare) || ContactDamageShare < 0 || MaxPerCast < 1)
			return false;
		if (!InheritParentEffects && !Effect.AreValid(Effects))
			return false;
		if (DurationByLevel is not { Length: > 0 } || !float.IsFinite(DurationAt(level)) || DurationAt(level) <= 0)
			return false;
		return RadiusByLevel is { Length: > 0 } && float.IsFinite(RadiusAt(level)) && RadiusAt(level) > 0;
	}
}
