using System.Linq;

/// <summary>
/// The entries a contact carries and the spell <paramref name="Level"/> that set them (0 for none, which keeps each entry's
/// own amount): a blow's, a bolt's, a trap's or a spell's. It rides on the contact, so every delivery applies its entries
/// alike once damage lands (<see cref="Carry"/>).
/// </summary>
public readonly record struct ContactPayload(Effect[] Effects, int Level = 0, float EffectScale = 1f)
{
	public bool IsEmpty => Effects is not { Length: > 0 };

	/// <summary>
	/// <paramref name="contact"/> carrying this payload, its other fields as they are: the push and stagger among the entries
	/// roll on the contact's stream and fill it now, the rest ride it to the hurtbox, which applies them once damage lands.
	/// </summary>
	public DamageContext Carry(in DamageContext contact)
	{
		if (IsEmpty) return contact;
		var carried = contact with { Payload = this };
		foreach (var effect in Effects)
			if (effect is { RidesHit: true } && effect.ActsAt(Level) && effect.Rolls(contact.Random))
				carried = effect.Carry(carried, Level, EffectScale);
		return carried;
	}

	/// <summary>
	/// The tooltip line, for a contact of <paramref name="hit"/> (none for a ward's reflection) landing
	/// <paramref name="hits"/> times on one monster; null for none.
	/// </summary>
	public string Describe(AttackStats hit = default, int hits = 1) =>
		Effect.DescribeAll(Effects, Level, hit, hits, EffectScale).ToArray() is { Length: > 0 } lines ? string.Join(". ", lines) : null;
}
