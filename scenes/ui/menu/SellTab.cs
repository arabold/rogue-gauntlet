/// <summary>
/// The trade's Sell tab: what the hero carries and does not wear, as Inventory shows it. What the keeper would not buy
/// dims; a stack can be sold one by one or whole.
/// </summary>
public partial class SellTab : TradeTab
{
	protected override string Verb => "Sell";
	protected override string Title => "Pack";

	protected override void Fill()
	{
		List.ShowPack(Player);
		foreach (GearSlotPanel panel in List.Panels) panel.Dimmed = panel.Slot != null && !Shop.QuoteSale(Player, panel.Slot, 1).IsAvailable;
	}

	protected override (ShopQuote One, ShopQuote Stack) Quote(InventoryItemSlot entry) =>
		(Shop.QuoteSale(Player, entry, 1), entry.Quantity > 1 ? Shop.QuoteSale(Player, entry, entry.Quantity) : default);

	protected override string Commit(InventoryItemSlot entry, ShopQuote displayed) => Shop.Sell(Player, entry, displayed);
}