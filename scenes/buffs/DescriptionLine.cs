/// <summary>
/// One line of what an item, spell or effect does, and what it is about, for the picture beside it: a stat, or the look of
/// the condition it causes. A line about neither has no picture.
/// </summary>
public readonly record struct DescriptionLine(string Text, StatType? Stat = null, StatusCondition Look = null)
{
	public static implicit operator DescriptionLine(string text) => new(text);

	public override string ToString() => Text;
}