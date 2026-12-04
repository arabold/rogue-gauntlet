using Godot;
using System.Collections.Generic;

/// <summary>
/// A stack of special crossbow bolts. A crossbow's heavy shot fires the hero's loaded stack (<see cref="Inventory.LoadedBolts"/>),
/// one bolt a shot, while plain bolts on the primary attack never run out. Each kind reshapes the crossbow's own shot, so a
/// bolt keeps the crossbow's hit, range and speed and grows with every better crossbow. Bolts have no tiers or affixes and
/// are known on sight. The balance model prices each kind (<c>BOLTS</c> in <c>scripts/balance/params.py</c>).
/// </summary>
[Tool]
[GlobalClass]
public partial class CrossbowBolt : Item
{
	/// <summary>Damage of each bolt the shot looses, as a multiple of the crossbow's hit.</summary>
	[Export(PropertyHint.Range, "0,5,0.05")] public float DamageScale { get; set => SetValue(ref field, value); } = 1f;
	/// <summary>Bolts one shot looses; more than one fan out across <see cref="SpreadAngle"/>.</summary>
	[Export(PropertyHint.Range, "1,7,1")] public int Count { get; set => SetValue(ref field, Mathf.Max(1, value)); } = 1;
	/// <summary>Degrees between the outermost bolts of a fan.</summary>
	[Export(PropertyHint.Range, "0,90,1")] public float SpreadAngle { get; set => SetValue(ref field, value); }
	/// <summary>Degrees a second the bolt turns toward its target; zero flies straight.</summary>
	[Export(PropertyHint.Range, "0,1440,1")] public float HomingTurnRate { get; set => SetValue(ref field, value); }
	/// <summary>Seconds the bolt flies straight before it starts to turn.</summary>
	[Export(PropertyHint.Range, "0,0.5,0.01")] public float HomingDelay { get; set => SetValue(ref field, value); }
	/// <summary>The bolt's element; any element passes armor, as spells do.</summary>
	[Export] public DamageElement Element { get; set => SetValue(ref field, value); }
	/// <summary>Monsters the bolt passes through, striking each once in full, before the next one stops it.</summary>
	[Export(PropertyHint.Range, "0,5,1")] public int PierceCount { get; set => SetValue(ref field, Mathf.Max(0, value)); }
	/// <summary>Poise damage as a multiple of the crossbow shot's; a high scale staggers what it hits.</summary>
	[Export(PropertyHint.Range, "0,10,0.1")] public float PoiseScale { get; set => SetValue(ref field, value); } = 1f;
	/// <summary>The bolt in flight, with its own fletching, impact effect and blast radius; null keeps the plain bolt.</summary>
	[Export] public PackedScene ProjectileScene { get; set => SetValue(ref field, value); }
	/// <summary>Statuses the bolt lays on what it damages.</summary>
	[Export] public OnHitStatusProfile[] OnHitStatuses { get; set => SetValue(ref field, value ?? []); } = [];
	/// <summary>
	/// What the bolt does, as a line icon in the style of the monsters' attack cues (<c>scenes/combat/cue_icons/</c>):
	/// every slot holding bolts shows it beside their count, as the hand slot does, and the item details above their lines.
	/// </summary>
	[Export] public Texture2D EffectIcon { get; set => SetValue(ref field, value); }

	public CrossbowBolt()
	{
		IsStackable = true;
		MaxStackSize = 20;
	}

	/// <summary>A copy of the crossbow's <paramref name="shot"/> reshaped by this kind; the shot itself stays untouched.</summary>
	public AttackDefinition Shape(AttackDefinition shot)
	{
		var bolt = (AttackDefinition)shot.Duplicate();
		bolt.ProjectileDamageScale *= DamageScale;
		bolt.PoiseDamage *= PoiseScale;
		bolt.ProjectileCount = Count;
		bolt.ProjectilePattern = Count > 1 ? ProjectilePattern.Spread : ProjectilePattern.Single;
		bolt.SpreadAngle = SpreadAngle;
		bolt.HomingTurnRate = HomingTurnRate;
		bolt.HomingDelay = HomingDelay;
		bolt.ProjectilePierceCount = PierceCount;
		bolt.Element = Element;
		if (ProjectileScene != null) bolt.ProjectileScene = ProjectileScene;
		bolt.OnHitStatuses = [.. bolt.OnHitStatuses ?? [], .. OnHitStatuses];
		return bolt;
	}

	/// <summary>What the bolt does, one line each, for the item details.</summary>
	public IEnumerable<string> Describe()
	{
		yield return Count > 1 ? $"{Count} bolts × {DamageScale:0.##} crossbow hit" : $"{DamageScale:0.##}× crossbow hit";
		if (HomingTurnRate > 0) yield return "Seeks its target";
		if (PierceCount > 0) yield return PierceCount == 1 ? "Pierces a monster" : $"Pierces {PierceCount} monsters";
		if (Element != DamageElement.None) yield return $"{Element} damage, passes armor";
		if (PoiseScale > 1) yield return "Staggers";
		foreach (var status in OnHitStatuses)
		{
			if (status?.Effect?.Condition is { } condition) yield return $"Leaves it {condition.ResourceName.ToLowerInvariant()}";
		}
		if (RootProperty(Projectile.PropertyName.ImpactRadius, 0) is > 0 and var radius)
			yield return $"Bursts {radius:0.#} m around, {RootProperty(Projectile.PropertyName.SplashDamageScale, 1):0%} to the rest";
	}

	/// <summary>A value authored on <see cref="ProjectileScene"/>'s root, read without instancing it; <paramref name="unset"/> when it keeps the default.</summary>
	private float RootProperty(StringName property, float unset) =>
		ProjectileScene?.RootProperty(property) is { VariantType: not Variant.Type.Nil } value ? value.AsSingle() : unset;
}
