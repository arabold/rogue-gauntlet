/// <summary>
/// An item that can carry a hidden curse: equipment, and spell crystals, whose curse passes to the wand or staff they are
/// socketed into. Identify, Remove Curse, Detect Magic, names, tooltips and the curse aura read curses through this, since
/// <see cref="EquipableItem"/> and <see cref="SpellCrystal"/> share no base class that could hold them.
/// </summary>
public interface ICursable
{
	CurseProfile Curse { get; set; }
	bool IsBargain { get; set; }
	bool IsCursed { get; }
	/// <summary>Whether the player knows if it is cursed; rolled items start unknown.</summary>
	bool CurseStatusKnown { get; set; }
	/// <summary>Cursed and known to be. Whatever shows a curse asks this, so an unknown one never gives itself away.</summary>
	bool IsKnownCursed => IsCursed && CurseStatusKnown;
	void RevealCurseStatus();
	/// <summary>Lifts any curse and leaves the status known as uncursed, so lifting never reveals a curse it removed.</summary>
	void LiftCurse();
}