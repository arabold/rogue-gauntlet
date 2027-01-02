using System.Linq;
using Godot;

/// <summary>An item that acts on its user through entries of the one effect list: potions, food, scrolls and equipment.</summary>
[Tool]
[GlobalClass]
public partial class BuffedItem : Item
{
	/// <summary>What using or wearing the item does: a heal, a cure, poison, a stat change, a state.</summary>
	[Export] public Effect[] Effects { get; set => SetValue(ref field, value ?? []); } = [];

	/// <summary>Applies <paramref name="effects"/>, the item's own or what else it does, to <paramref name="player"/> once.</summary>
	protected void Apply(Effect[] effects, Player player) =>
		Effect.ApplyAll(effects, player, new EffectContext(Credit: DamageCredit.Of(this)));

	/// <summary>Holds the lasting entries on <paramref name="player"/> while the item is worn, or lets them go.</summary>
	protected void HoldEffects(Player player, bool held)
	{
		foreach (var effect in Effects.OfType<LastingEffect>()) player.BuffController?.Hold(effect, this, held, credit: DamageCredit.Of(this));
	}
}
