using Godot;

[Tool]
[GlobalClass]
public partial class ConsumableItem : IdentifiableItem, IPlayerAction
{
	/// <summary>Shared by every size of a potion or a scroll type. Hidden until the run learns its identity.</summary>
	[Export] public Texture2D Badge { get; set => SetValue(ref field, value); }
	public override Texture2D EffectIcon => Badge;
	public override Color EffectIconTint => TypeId == "potion.healing" ? GamePalette.HealthFill : Colors.White;

	[Export] public StringName UseCue { get; set => SetValue(ref field, value); } = "";
	[Export] public bool AllowQuickUse { get; set => SetValue(ref field, value); } = true;
	[Export] public SpellDefinition Spell { get; set => SetValue(ref field, value); }
	[Export(PropertyHint.Range, "1,5,1")] public int SpellLevel { get; set => SetValue(ref field, value); } = 1;
	/// <summary>The player AnimationTree action played while this item is used.</summary>
	[Export] public string AnimationId { get; protected set => SetValue(ref field, value); } = "drink_potion";
	[Export] public float Delay { get; protected set => SetValue(ref field, value); } = 0f;
	[Export] public float PerformDuration { get; protected set => SetValue(ref field, value); } = 0.5f;
	[Export] public float CooldownDuration { get; protected set => SetValue(ref field, value); } = 0f;

	/// <summary>Check a shared spell item without applying it, consuming it or starting its existing use channel.</summary>
	public virtual bool CanPerformAction(Player player)
	{
		if (Spell == null) return true;
		if (player == null || player.IsDead || player.SpellCaster == null || !Spell.IsValidLevel(SpellLevel)) return false;
		var context = SelfCast(player);
		return player.SpellCaster.TryPrepare(Spell, this, in context, out _);
	}

	/// <summary>The drinker casts the item's spell on itself at the item's level and its own unarmed hit.</summary>
	private SpellCastContext SelfCast(Player player) =>
		new(player, player, SpellTargetIntent.Self, new SpellPower(SpellLevel, player.Stats.ResolveAttack(null)));

	public virtual void PerformAction(Player player)
	{
		GD.Print($"Consuming {Name}");
		if (Spell != null)
		{
			var context = SelfCast(player);
			player.SpellCaster?.CastImmediate(Spell, this, in context);
		}
		else ApplyEffects(player);
	}
}