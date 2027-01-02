using Godot;

/// <summary>
/// The measures the run menu's item pages share, between a phone's height (<paramref name="Room"/> 0) and a desktop's (1),
/// so a niche and the item box have the same size and height on all of them.
/// </summary>
public readonly record struct ItemPageLayout(float Room)
{
	private const float WidestCard = 640;

	/// <summary>Left free at both sides of the page.</summary>
	public float Margin => Mathf.Lerp(78, 88, Room);
	public float Top => Mathf.Lerp(158, 224, Room);
	/// <summary>Side of a niche.</summary>
	public float Slot => Mathf.Lerp(110, 136, Room);
	/// <summary>Between the page's parts.</summary>
	public float Gap => Mathf.Lerp(74, 88, Room);

	/// <summary>
	/// Places the list and, right of it, the item box, with <paramref name="before"/> left free for what stands at the
	/// page's left. A page wider than it needs stands in the middle; returns where it starts. With
	/// nothing at the left, the parts share the free width evenly, up to twice the usual gap.
	/// </summary>
	public float Place(ItemListView list, ItemCard card, Vector2 page, float before = 0)
	{
		list.SlotSize = Slot;
		float gap = before > 0 ? Gap : Mathf.Clamp((page.X - list.ContentWidth - WidestCard) / 3, Gap, Gap * 2);
		float cardLeft = before + list.ContentWidth + gap - 20;
		float cardWidth = Mathf.Min(WidestCard, page.X - Margin * 2 - cardLeft);
		float left = (page.X - cardLeft - cardWidth) / 2;
		list.Place(left + before - ItemListView.Padding, Top, list.ContentWidth + 18, page.Y - Top - Mathf.Lerp(30, 60, Room));
		card.Place(left + cardLeft, Top + Mathf.Lerp(0, 38, Room), cardWidth, page.Y - Top);
		card.Arrange(Room);
		return left;
	}
}