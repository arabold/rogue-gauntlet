using Godot;
using System.Collections.Generic;

/// <summary>
/// One castable spell as a spell weapon carries it: the self-contained spell scene, the cast animation and the mana it
/// costs per level. A wand or staff binds one; its tier picks the level. The authored <c>.tres</c> file is the
/// identity: reference it as an external resource so <c>ItemFactory</c>'s deep duplicate keeps it shared and saves can
/// store its path.
/// </summary>
[Tool]
[GlobalClass]
public partial class SpellDefinition : Resource
{
	/// <summary>The player-facing spell name, e.g. "Brimstone".</summary>
	[Export] public string DisplayName { get; set; } = "";
	/// <summary>The item-name tail of a weapon that carries the spell, e.g. "of Brimstone".</summary>
	[Export] public string ItemTitle { get; set; } = "";
	/// <summary>The spell's element, which also colors the carrying weapon's missiles; None for a spell that deals none.</summary>
	[Export] public DamageElement Element { get; set; }

	/// <summary>The element a spell of <paramref name="element"/> reads and shows as: its own, or arcane for one that deals none.</summary>
	public static DamageElement ShownElement(DamageElement element) => element == DamageElement.None ? DamageElement.Arcane : element;
	/// <summary>A self-contained scene whose root implements <see cref="ICombatSpell"/>.</summary>
	[Export] public PackedScene SpellScene { get; set; }
	/// <summary>
	/// A monster creates the spell as it enters play instead of at its first check: for one that answers events, such as
	/// an ally's death before the monster has noticed the hero.
	/// </summary>
	[Export] public bool ReadyFromStart { get; set; }
	/// <summary>Optional bespoke burst at the casting socket in place of the generic elemental flare.</summary>
	[Export] public PackedScene CastFlare { get; set; }
	/// <summary>Whether a cast flashes at all; off for what is no magic, such as a smoke bomb or a rage.</summary>
	[Export] public bool ShowsCastFlare { get; set; } = true;
	/// <summary>Optional shared effect strategy assigned to the common effect spell scene.</summary>
	[Export] public SpellEffect Effect { get; set; }
	/// <summary>Mana per cast, one entry per level; the spell has as many levels as entries.</summary>
	[Export] public float[] ManaCostByLevel { get; set; } = [];
	/// <summary>
	/// The spell's shape (aimed, area or ward) as an uncolored line icon, which the element tints: the effect icon of its
	/// crystal and of the wand or staff holding it.
	/// </summary>
	[Export] public Texture2D Badge { get; set; }
	/// <summary>Cast timing and animation; it carries no projectile, since the spell releases at its contact time.</summary>
	[Export] public AttackDefinition Cast { get; set; }

	public int LevelCount => System.Math.Min(SpellLevels.Max, ManaCostByLevel?.Length ?? 0);

	/// <summary>Whether the definition can cast at <paramref name="level"/>; the spell scene validates its own levels on cast.</summary>
	public bool IsValidLevel(int level) => level >= 1 && level <= LevelCount && SpellScene != null && Cast != null
		&& (Effect == null || level <= Effect.LevelCount)
		&& float.IsFinite(ManaCostByLevel[level - 1]) && ManaCostByLevel[level - 1] >= 0;

	public float ManaCost(int level) => ManaCostByLevel[level - 1];

	/// <summary>
	/// Tooltip lines for a weapon casting the spell at <paramref name="level"/>: name and level, mana cost, then what
	/// the spell scene says a cast with <paramref name="hit"/> does, which a null hit (unknown stats) leaves out. The
	/// scene is instantiated briefly, outside the tree, to read its definition.
	/// </summary>
	public List<string> Describe(int level, AttackStats? hit, float effectScale = 1f, float manaScale = 1f)
	{
		List<string> lines = [$"{DisplayName} (Level {level})"];
		if (!IsValidLevel(level)) return lines;
		lines.Add($"{ManaCost(level) * manaScale:0.##} mana per cast");
		if (hit is { } known && Instantiate() is { } spell)
		{
			lines.AddRange(spell.DescribeLevel(new SpellPower(level, known, EffectScale: effectScale)));
			((Node)spell).Free();
		}
		return lines;
	}

	/// <summary>A new instance of the spell scene, or null (with nothing left behind) when its root is not a spell.</summary>
	public ICombatSpell Instantiate()
	{
		Node node = SpellScene?.Instantiate();
		if (node is EffectSpell effectSpell) effectSpell.Effect = Effect;
		if (node is ICombatSpell spell) return spell;
		node?.Free();
		return null;
	}
}