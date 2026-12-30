using Godot;
using System;

/// <summary>
/// A crossbow: its primary shoots plain bolts that never run out, and its heavy shot fires the hero's loaded special bolts
/// (<see cref="BoltShotAction"/>) as a plain shot. The bolt's kind sets the shot's strength, so the heavy attack's timing
/// and multiplier do not apply and stay out of the Inspector, and it has no melee contact.
/// </summary>
[Tool]
[GlobalClass]
public partial class RangedWeapon : Weapon
{
    [Export] public float ProjectileSpeed { get; set => SetValue(ref field, value); } = 7.0f;
    [Export] public float Range { get; set => SetValue(ref field, value); } = 20.0f;
    [Export] public float AimingAngle { get; set => SetValue(ref field, value); } = 45.0f;

    /// <summary>
    /// A crossbow stays raised between shots, so the next one starts where the shot clip allows it
    /// (<see cref="AttackAnimationBinding.RefireStart"/>, which an item cannot reach; a test keeps the two equal).
    /// </summary>
    public override float SustainedShare => 0.7f;

    public override void _ValidateProperty(Godot.Collections.Dictionary property)
    {
        StringName name = property["name"].AsStringName();
        if (name == PropertyName.SecondaryDelay || name == PropertyName.SecondaryPerformDuration
            || name == PropertyName.SecondaryCooldownDuration || name == PropertyName.SecondaryDamageMultiplier)
        {
            property["usage"] = (int)(property["usage"].As<PropertyUsageFlags>() & ~PropertyUsageFlags.Editor);
        }
    }

    public override ICombatAttackAction CreateSecondaryAction() => new BoltShotAction(this);

    public override bool Accepts(Item load) => load is CrossbowBolt;

    public override string LoadName => "Bolts";

    public override MeleeAttackProfile GetEffectiveSecondaryMeleeContact(MeleeAttackProfile fallback = null) => null;

    public override void PerformAction(Player player)
    {
        GD.Print($"{player.Name} is performing a ranged attack with {Name}");
        player.RangedAttack();
    }
}
