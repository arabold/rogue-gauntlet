using Godot;

[Tool]
[GlobalClass]
public partial class Gold : Item
{
	/// <summary>What picking these coins up counts as; a thief's coins are taken back, not found.</summary>
	[Export] public GoldReason Reason { get; set; } = GoldReason.Found;

	public override void OnPickup(Player player, int quantity)
	{
		player.Stats.AddGold(Value * quantity, Reason);
		GD.Print($"{player.Name} picked up {Value} gold");
	}
}
