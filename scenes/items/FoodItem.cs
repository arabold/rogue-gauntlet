using Godot;

/// <summary>How much a food heals, sized by the balance model: fruit and drinks are small, bread and cheese medium, meat large.</summary>
public enum FoodPortion
{
	Small,
	Medium,
	Large,
}

[Tool]
[GlobalClass]
public partial class FoodItem : ConsumableItem
{
	/// <summary>Which of the balance model's food heals this restores; <c>simulate.py derive</c> writes its healing from it.</summary>
	[Export] public FoodPortion Portion { get; set => SetValue(ref field, value); }
	/// <summary>Whether the hero drinks it rather than eats it, so the log says what they did.</summary>
	[Export] public bool IsDrink { get; set => SetValue(ref field, value); }
	/// <summary>The chance a portion is spoiled, rolled when it is made, so shops and saves know it.</summary>
	[Export] public float PoisonChance { get; set => SetValue(ref field, value); } = 0.2f;
	/// <summary>What a spoiled portion does besides its own effects: food poisoning.</summary>
	[Export] public Effect[] Spoiled { get; set => SetValue(ref field, value ?? []); } = [];

	/// <summary>What a good portion does, in words: how much it heals in numbers is nothing a player weighs.</summary>
	public string Description => $"Restores {Portion switch
	{
		FoodPortion.Small => "a small amount",
		FoodPortion.Medium => "a fair amount",
		_ => "a large amount",
	}} of health";

	public bool IsPoisoned { get; private set; } = false;

	/// <summary>Only factory creation or save restoration sets contamination; loading a definition never rolls.</summary>
	internal void RestorePoison(bool poisoned) => IsPoisoned = poisoned;

	public override void PerformAction(Player player)
	{
		base.PerformAction(player);
		if (IsPoisoned) Effect.ApplyAll(Spoiled, player, new EffectContext(Credit: DamageCredit.Of(this)));
	}
}