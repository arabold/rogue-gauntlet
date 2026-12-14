using System.Collections.Generic;

/// <summary>
/// An item that can carry a hidden curse: equipment, and spell crystals, whose curse passes to the wand or staff they are
/// socketed into. Identify, Remove Curse, Detect Magic, names, tooltips and the curse aura read curses through this, since
/// <see cref="EquipableItem"/> and <see cref="SpellCrystal"/> share no base class that could hold them.
/// </summary>
public interface ICursable
{
	/// <summary>The penalty the curse applies where it takes hold; empty when uncursed.</summary>
	StatModifier[] CursePenalty { get; set; }
	bool IsCursed { get; }
	/// <summary>Whether the player knows if it is cursed; rolled items start unknown.</summary>
	bool CurseStatusKnown { get; set; }
	/// <summary>The curse penalty's stats while cursed.</summary>
	IEnumerable<StatModifier> CurseModifiers { get; }
	void RevealCurseStatus();
	/// <summary>Lifts any curse and leaves the status known as uncursed, so lifting never reveals a curse it removed.</summary>
	void LiftCurse();
}
