using Godot;

/// <summary>
/// Resolves how an item should read and look right now, accounting for the per-run
/// identification state. An identifiable item looks like its type's run appearance model the
/// whole run, identified or not; only its label changes from the disguised descriptor to the
/// true name. Centralizes that logic so world pickups, inventory and action-bar previews and
/// labels stay consistent, and falls back to the item's own data when no game session
/// applies, which keeps the editor working. Disguised types have no model of their own; a crystal's spell is hidden
/// but its model, which shows the element, is its own.
/// </summary>
public static class ItemIdentity
{
	// UI-wide display has no level of its own, so it reads the session's active run: the one documented exception.
	private static IdentificationService Service => GameSession.Instance?.Run.Identification;

	/// <summary>
	/// The run a hero in <paramref name="level"/> learns item types in: the level's, or outside a level (previews,
	/// harnesses) the session's, whose identification names and tooltips show.
	/// </summary>
	public static RunState RunFor(Level level) => level?.Run ?? GameSession.Instance?.Run;

	/// <summary>
	/// The model to show for <paramref name="item"/>: its type's run appearance model for the item's
	/// <see cref="IIdentifiable.AppearanceForm"/>, else the definition's own <see cref="Item.Scene"/>.
	/// Disguised types leave <see cref="Item.Scene"/> empty, so they have no model outside a session; crystals, which have
	/// no run appearance, keep their own.
	/// </summary>
	public static PackedScene ResolveScene(Item item)
	{
		if (item is IIdentifiable identifiable && identifiable.HasIdentity)
		{
			PackedScene model = Service?.GetAppearance(identifiable)?.GetModel(identifiable.AppearanceForm);
			if (model != null)
			{
				return model;
			}
		}

		return item?.Scene;
	}

	/// <summary>The appearance <paramref name="item"/> is disguised as this run (a scroll's glyph), or null outside a session.</summary>
	public static ItemAppearance ResolveAppearance(IIdentifiable item) => Service?.GetAppearance(item);

	/// <summary>The label to show this run; see <see cref="ComposeDisplayName"/>.</summary>
	public static string ResolveDisplayName(Item item) => ComposeDisplayName(item, Service);

	/// <summary>
	/// The label for <paramref name="item"/> under <paramref name="service"/>'s knowledge, composed once and then
	/// capitalized: a revealed curse leads with "cursed"; a hidden type reads as the quality word and disguise ("Shiny
	/// golden ruby ring", "Magic golden ruby ring"); a known type folds in the adjective or the named affixes and, for
	/// jewelry, the signed value ("Vicious Broadsword of the Ox", "Shiny Ring of Strength +4"), whose numbers stay hidden
	/// until known; an unknown spell reads as its element ("Wand of Unknown Fire Magic").
	/// </summary>
	public static string ComposeDisplayName(Item item, IdentificationService service)
	{
		if (item == null)
		{
			return "";
		}

		string baseName = BaseName(item, service);
		string curse = item is ICursable { IsCursed: true, CurseStatusKnown: true } ? "cursed" : null;
		if (item is not EquipableItem equipable)
		{
			return TextExtensions.JoinWords(curse, baseName).UpperFirst();
		}

		// A Rare's own name gives nothing away, so it shows even on jewelry of an unknown type.
		string name = equipable.HasRareName || IsTypeKnown(item, service) ? equipable.ComposeName(baseName, service)
			: TextExtensions.JoinWords(equipable.QualityWord, baseName);
		return TextExtensions.JoinWords(curse, name).UpperFirst();
	}

	/// <summary>The line under a Rare's own name this run; see <see cref="ComposeBaseLine"/>.</summary>
	public static string ResolveBaseLine(Item item) => ComposeBaseLine(item, Service);

	/// <summary>
	/// What a Rare going by its own name is, as far as <paramref name="service"/> knows: "Longsword", "Wand of Fireball",
	/// "Ring of Strength +3" or a disguise ("Golden ruby ring"). Null for any other item, whose name already says it.
	/// </summary>
	public static string ComposeBaseLine(Item item, IdentificationService service)
	{
		if (item is not EquipableItem { HasRareName: true } equipable) return null;
		string baseName = BaseName(item, service);
		return (IsTypeKnown(item, service) ? equipable.ComposeBaseLine(baseName, service) : baseName).UpperFirst();
	}

	/// <summary>The item's base name, or its disguise while its type is unknown.</summary>
	private static string BaseName(Item item, IdentificationService service) =>
		item is IIdentifiable identifiable && service != null ? service.GetDisplayName(identifiable) : item.Name;

	/// <summary>Whether the spell a crystal, wand or staff carries is known this run; true for every other item.</summary>
	public static bool IsSpellKnown(Item item) => IsSpellKnown(item, Service);

	public static bool IsSpellKnown(Item item, IdentificationService service) =>
		item?.HiddenType is not SpellCrystal spell || IsTypeKnown(spell, service);

	/// <summary>
	/// True for items with no hidden type, or once their type is identified this run. Editor/tests without an active
	/// session read as known so nothing appears mysteriously disguised.
	/// </summary>
	public static bool IsTypeKnown(Item item) => IsTypeKnown(item, Service);

	public static bool IsTypeKnown(Item item, IdentificationService service) =>
		item is not IIdentifiable identifiable || service == null || service.IsIdentified(identifiable);

	/// <summary>
	/// Whether every number the item has is known: its type and, for equipment, its affix numbers (unfamiliar Magic and
	/// Rare items hide them).
	/// </summary>
	public static bool AreStatsKnown(Item item) => IsTypeKnown(item) && item is not EquipableItem { AttributesKnown: false };

	/// <summary>Stats, any spell and any curse status are known. The scroll of identify targets anything less.</summary>
	public static bool IsFullyIdentified(Item item) =>
		AreStatsKnown(item) && IsSpellKnown(item) && item is not ICursable { CurseStatusKnown: false };
}