/// <summary>
/// The quality of one equipment instance, rolled once at creation and always visible as its color and quality word.
/// Poor and Superior scale base stats; Magic, Rare and Unique add affixes instead. Ordered worst to best. Unique is never
/// rolled: a definition is authored Unique, and every instance of it stays so (<see cref="UniqueSetProfile"/>).
/// </summary>
public enum ItemQuality
{
	Poor,
	Normal,
	Superior,
	Magic,
	Rare,
	Unique,
}

public static class ItemQualityExtensions
{
	/// <summary>The lowercase quality word for Magic, Rare and Unique items, else null.</summary>
	public static string Word(this ItemQuality quality) => quality switch
	{
		ItemQuality.Magic => "magic",
		ItemQuality.Rare => "rare",
		ItemQuality.Unique => "unique",
		_ => null,
	};
}
