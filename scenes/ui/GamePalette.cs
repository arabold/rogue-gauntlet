using System.Collections.Generic;
using Godot;

/// <summary>
/// The game's meaning-carrying colors, one property per entry of the project theme's <c>GamePalette</c> type that code
/// reads (the builder alone uses the theme's own label and bar colors). The
/// theme is the one source: <c>asset-studio/godot/build_ui_theme.gd</c> writes the entries from its <c>PALETTE</c>
/// table, so change a color there and rebuild, never in a scene or an export. Reading the theme needs the engine, in
/// the editor too, so plain-C# code keeps colors out. See docs/user-interface.md#game-palette.
/// </summary>
public static class GamePalette
{
	private static readonly StringName Type = "GamePalette";
	/// <summary>Colors read in play; the theme does not change during a run, so each is looked up once.</summary>
	private static readonly Dictionary<string, Color> Cache = [];
	private static readonly HashSet<string> Reported = [];

	public static Color NumberDamage => Get("number_damage");
	public static Color NumberCritical => Get("number_critical");
	public static Color NumberVulnerable => Get("number_vulnerable");
	public static Color NumberDefended => Get("number_defended");
	public static Color NumberEvaded => Get("number_evaded");

	public static Color ManaText => Get("mana_text");
	/// <summary>Something refused: a cast without the mana, a prompt that cannot be used now.</summary>
	public static Color Refusal => Get("refusal");
	public static Color CursedText => Get("cursed_text");
	public static Color UncursedText => Get("uncursed_text");

	/// <summary>Color of Normal and Superior items and of everything without a quality: consumables, gold, keys.</summary>
	public static Color QualityNeutral => Get("quality_neutral");
	public static Color QualityPoor => Get("quality_poor");
	public static Color QualityMagic => Get("quality_magic");
	public static Color QualityRare => Get("quality_rare");
	public static Color QualityUnique => Get("quality_unique");
	public static Color GoldGlint => Get("gold_glint");
	public static Color GoldShadow => Get("gold_shadow");
	public static Color GoldEdge => Get("gold_edge");
	public static Color UiGold => Get("ui_gold");
	/// <summary>Words about something that hurts the hero.</summary>
	public static Color HarmText => Get("harm_text");
	public static Color LootGold => Get("loot_gold");

	public static Color ElementFire => Get("element_fire");
	public static Color ElementWater => Get("element_water");
	public static Color ElementAir => Get("element_air");
	public static Color ElementEarth => Get("element_earth");
	/// <summary>Arcane, the element nothing resists; also the cast flare of a spell without an element.</summary>
	public static Color ElementArcane => Get("element_arcane");
	public static Color ElementPoison => Get("element_poison");

	public static Color FeedInfo => Get("feed_info");
	public static Color FeedDiscovery => Get("feed_discovery");
	public static Color FeedExperience => Get("feed_experience");
	public static Color FeedGold => Get("feed_gold");
	public static Color FeedPickup => Get("feed_pickup");
	public static Color FeedEquipment => Get("feed_equipment");
	public static Color FeedWarning => Get("feed_warning");
	public static Color FeedError => Get("feed_error");
	/// <summary>The bold words of a feed line.</summary>
	public static Color FeedKeyword => Get("feed_keyword");

	/// <summary>A Normal attack's warning: a block holds.</summary>
	public static Color WarningBlockable => Get("warning_blockable");
	/// <summary>A Heavy or Unblockable attack's warning, gazes included: a block does not hold.</summary>
	public static Color WarningUnblockable => Get("warning_unblockable");

	public static Color HitFlash => Get("hit_flash");
	/// <summary>A critical or Vulnerable weapon hit's flash.</summary>
	public static Color HitFlashEmphasis => Get("hit_flash_emphasis");
	public static Color Swoosh => Get("swoosh");
	/// <summary>The 360° slam's ring.</summary>
	public static Color SwooshSlam => Get("swoosh_slam");
	/// <summary>A hostile's silhouette through walls (alpha honored).</summary>
	public static Color XrayHostile => Get("xray_hostile");

	public static Color MapFloor => Get("map_floor");
	public static Color MapLake => Get("map_lake");
	public static Color MapLava => Get("map_lava");
	public static Color MapShore => Get("map_shore");
	public static Color MapOutline => Get("map_outline");
	public static Color MapInk => Get("map_ink");
	public static Color MapClosedDoor => Get("map_closed_door");
	public static Color MapHero => Get("map_hero");
	public static Color MapStairs => Get("map_stairs");
	public static Color MapLock => Get("map_lock");
	public static Color MapLoot => Get("map_loot");

	/// <summary>One color per quality, shared by loot beams, slot tints, names and item lines.</summary>
	public static Color Quality(ItemQuality quality) => quality switch
	{
		ItemQuality.Poor => QualityPoor,
		ItemQuality.Magic => QualityMagic,
		ItemQuality.Rare => QualityRare,
		ItemQuality.Unique => QualityUnique,
		_ => QualityNeutral,
	};

	/// <summary>The item's quality color; the quality is never secret, so unidentified items show it too.</summary>
	public static Color Quality(Item item) => item is IQualityItem qualityItem ? Quality(qualityItem.Quality) : QualityNeutral;

	/// <summary>The element's badge tint; white for physical, which keeps an icon as drawn.</summary>
	public static Color Element(DamageElement element) => element switch
	{
		DamageElement.Fire => ElementFire,
		DamageElement.Earth => ElementEarth,
		DamageElement.Air => ElementAir,
		DamageElement.Water => ElementWater,
		DamageElement.Arcane => ElementArcane,
		DamageElement.Poison => ElementPoison,
		_ => Colors.White,
	};

	/// <summary>A spell's own color: its element's, or arcane's for a spell without one.</summary>
	public static Color Spell(DamageElement element) => Element(SpellDefinition.ShownElement(element));

	public static Color Feed(LogSeverity severity) => severity switch
	{
		LogSeverity.Discovery => FeedDiscovery,
		LogSeverity.Experience => FeedExperience,
		LogSeverity.Gold => FeedGold,
		LogSeverity.ItemPickup => FeedPickup,
		LogSeverity.Equipment => FeedEquipment,
		LogSeverity.Warning => FeedWarning,
		LogSeverity.Error => FeedError,
		_ => FeedInfo,
	};

	/// <summary>Two warnings, like most action games: the tiers that both say "don't block" share one color.</summary>
	public static Color Warning(AttackThreatTier tier) => tier == AttackThreatTier.Normal ? WarningBlockable : WarningUnblockable;

	/// <summary>
	/// Reads one entry. A missing entry means the theme was not rebuilt after the builder changed: it is reported once
	/// and shows magenta, so it cannot pass for a real color. The editor reads the theme every time, since it may be
	/// rebuilt while the editor runs.
	/// </summary>
	private static Color Get(string name)
	{
		bool cache = !Engine.IsEditorHint();
		if (cache && Cache.TryGetValue(name, out Color cached)) return cached;
		Theme theme = ThemeDB.GetProjectTheme();
		if (theme == null || !theme.HasColor(name, Type))
		{
			if (Reported.Add(name))
				GD.PushError($"GamePalette: the project theme has no '{name}'; rebuild it with asset-studio/godot/build_ui_theme.gd.");
			return Colors.Magenta;
		}
		Color color = theme.GetColor(name, Type);
		if (cache) Cache[name] = color;
		return color;
	}
}