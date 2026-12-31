using Godot;

/// <summary>Adapts a shared effect strategy to the same ICombatSpell contract used by combat spells.</summary>
[Tool]
public partial class EffectSpell : Node, ICombatSpell
{
	[Export] public SpellEffect Effect { get; set; }
	public string DisplayName => Effect?.ResourceName ?? "";
	public int LevelCount => Effect?.LevelCount ?? 0;
	public System.Collections.Generic.IEnumerable<DescriptionLine> DescribeLevel(in SpellPower power) => Effect?.DescribeLevel(power) ?? [];
	public virtual AttackWarning Warning(int level) => default;
	public virtual bool CanCast(in SpellCastContext context) => Effect?.CanCast(in context) == true;
	public virtual bool IsUseful(in SpellCastContext context) => Effect?.IsUseful(in context) == true;
	public virtual bool Cast(in SpellCastContext context, RandomNumberGenerator random) => Effect?.Cast(in context, random) == true;
	public void Cancel() { }
}