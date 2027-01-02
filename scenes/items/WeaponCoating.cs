using Godot;

/// <summary>
/// What a potion does on a blade or bolt instead of in a stomach: the entry each hit of the coated weapon carries
/// (<see cref="Weapon.Coat"/>), with the chance that it takes hold. All sizes of a potion share one; the bottle only decides
/// how many hits it lasts (<see cref="ConsumableItem.CoatingHits"/>).
/// </summary>
[Tool]
[GlobalClass]
public partial class WeaponCoating : Resource
{
	[Export] public LastingEffect Effect { get; set; }
	/// <summary>What it does to a monster, for the tooltips: "slow", "cause amnesia".</summary>
	[Export] public string Verb { get; set; } = "";

	/// <summary>The entry as <paramref name="weapon"/> deals it (<see cref="global::Effect.ForWeapon"/>).</summary>
	public LastingEffect EffectOn(Weapon weapon) => (LastingEffect)Effect.ForWeapon(weapon);

	/// <summary>The potion's line, as it would coat <paramref name="weapon"/>: "Coating: 6 hits, 50% chance to cause amnesia".</summary>
	public DescriptionLine DescribePotion(int hits, Weapon weapon) => new($"Coating: {hits} hits, "
		+ (PoisonOn(weapon) is { } damage ? $"{damage} poison damage a second" : Chance ?? $"{Verb}s"), Look: Effect.Look);

	/// <summary>What it gives the coated <paramref name="weapon"/>, as one of its bonuses: "50%" and "chance to cause amnesia (6 hits)".</summary>
	public ItemBonus DescribeWeapon(int hits, Weapon weapon)
	{
		(string value, string words) = PoisonOn(weapon) is { } damage ? ($"+{damage}", "poison damage a second")
			: Effect.Chance < 1 ? (Percent, $"chance to {Verb}") : ($"{Verb.Capitalize()}s", "monsters");
		return new(value, $"{words} ({hits} {(hits == 1 ? "hit" : "hits")})", Look: Effect.Look);
	}

	private string Percent => $"{Mathf.RoundToInt(Effect.Chance * 100)}%";
	private string Chance => Effect.Chance < 1 ? $"{Percent} chance to {Verb}" : null;

	private int? PoisonOn(Weapon weapon) => weapon != null && EffectOn(weapon) is HealthOverTime dose ? SpellLevels.Points(dose.LossPerSecond()) : null;
}
