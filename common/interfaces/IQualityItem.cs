/// <summary>
/// An item instance that carries a rolled <see cref="ItemQuality"/> (equipment and spell crystals). UI tints,
/// tooltips, shop pricing, telemetry, and saves read quality through this contract.
/// </summary>
public interface IQualityItem
{
	ItemQuality Quality { get; set; }
}
