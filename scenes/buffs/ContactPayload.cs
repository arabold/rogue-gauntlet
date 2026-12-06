using System.Linq;

/// <summary>
/// The entries a contact carries and the spell <paramref name="Level"/> that set them (0 for none, which keeps each entry's
/// own amount): a blow's, a bolt's, a trap's or a spell's. It rides on the contact, so every delivery applies its entries
/// alike once damage lands (<see cref="Effect.CarryAll"/>).
/// </summary>
public readonly record struct ContactPayload(Effect[] Effects, int Level = 0)
{
	public bool IsEmpty => Effects is not { Length: > 0 };

	/// <summary><paramref name="contact"/> carrying this payload; its other fields stay as they are.</summary>
	public DamageContext Carry(in DamageContext contact) => Effect.CarryAll(this, contact, contact.Random);

	/// <summary>
	/// The tooltip line, for a contact of <paramref name="hit"/> (none for a ward's reflection) landing
	/// <paramref name="hits"/> times on one monster; null for none.
	/// </summary>
	public string Describe(AttackStats hit = default, int hits = 1) =>
		Effect.DescribeAll(Effects, Level, hit, hits).ToArray() is { Length: > 0 } lines ? string.Join(". ", lines) : null;
}
