using Godot;

/// <summary>
/// A class's own move on L, the same whatever its hands hold: a shared, stateless definition a <see cref="CharacterClass"/>
/// authors. It costs no mana; the hero's <see cref="ClassActionComponent"/> keeps its recharge.
/// </summary>
[Tool]
[GlobalClass]
public abstract partial class ClassAction : Resource
{
	[Export] public string DisplayName { get; set; } = "";
	/// <summary>What the move does, as the player sees it.</summary>
	[Export(PropertyHint.MultilineText)] public string Description { get; set; } = "";
	/// <summary>The gold glyph of its action button.</summary>
	[Export] public Texture2D Glyph { get; set; }
	/// <summary>Seconds from the end of the move until it is ready again.</summary>
	[Export(PropertyHint.Range, "0,60,0.5,suffix:s")] public float Recharge { get; set; } = 10f;
	/// <summary>Seconds the move takes; its animation clip stretches to fit.</summary>
	[Export(PropertyHint.Range, "0.1,3,0.05,suffix:s")] public float Duration { get; set; } = 0.6f;

	/// <summary>What the move's hits and casts are credited to (<see cref="DamageCredit.MeansId"/>), so it is told from weapons and crystal spells.</summary>
	public virtual string MeansId => ResourcePath;

	/// <summary>Metres within which the move catches monsters; 0 for one that only strengthens the hero.</summary>
	public virtual float Reach => 0;

	/// <summary>Validates and captures the move; mutates nothing.</summary>
	public abstract bool TryPrepare(Player player, out PreparedAttack attack);

	/// <summary>Starts a prepared move; false leaves the recharge unspent.</summary>
	public abstract bool StartPrepared(Player player, PreparedAttack attack, ActorActionLease lease);
}