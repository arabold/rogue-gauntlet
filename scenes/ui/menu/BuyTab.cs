using System.Linq;

/// <summary>
/// The trade's Buy tab: the keeper's shelf, one niche per offer the hero could take. A sold offer stays on the shelf,
/// dimmed, so the hero sees what the keeper had; a pack the hero has outgrown leaves it.
/// </summary>
public partial class BuyTab : TradeTab
{
	protected override string Verb => "Buy";
	protected override string Title => Shop.Profile.DisplayName;

	protected override void Fill()
	{
		Item[] offers = [.. Shop.OffersFor(Player)];
		List.SyncSlots(offers.Length);
		for (int i = 0; i < offers.Length; i++)
		{
			Item offer = offers[i];
			ItemSlotPanel panel = List.Panel(i);
			// The same offer again keeps its entry, so the selection stays on it; what the hero wears may have changed.
			panel.SetItem(panel.Slot?.Item == offer ? panel.Slot
				: new InventoryItemSlot { Item = offer, Quantity = Shop.OfferQuantity(offer) }, false, Player);
			panel.Dimmed = Shop.IsSold(offer);
		}
		int left = offers.Count(offer => !Shop.IsSold(offer));
		List.CountLabel.Text = left > 0 ? $"{left} left" : "Sold out";
	}

	protected override (ShopQuote One, ShopQuote Stack) Quote(InventoryItemSlot entry) => (Shop.QuotePurchase(Player, entry.Item), default);

	protected override string Commit(InventoryItemSlot entry, ShopQuote displayed) => Shop.Buy(Player, entry.Item, displayed);
}