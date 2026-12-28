using System.Linq;
using Godot;

/// <summary>
/// Wearer-wide effects. An ordinary duplicate never overwrites a bargain, and a worn item that stopped working
/// (<see cref="Inventory.IsDisabled"/>) keeps its drawback but pays no bargain. All values are rebuilt from gear.
/// </summary>
public readonly record struct WornCurses(float BlockedHealth, float LowHealthDamage, float DodgeDelay, float Armor, float DarknessCoverage, float CriticalDamage, float BrittleBonus, float ArmorLoss);

/// <summary>Applies equipment changes before the stat controller publishes the new sheet.</summary>
[GlobalClass]
public partial class CurseComponent : Node
{
	[Signal] public delegate void DarknessChangedEventHandler(float coverage);
	/// <summary>A curse took its price in health, which no hit reports: what for, and how much really went.</summary>
	public event System.Action<DamageCredit, float> HealthPaid;
	internal void ReportPaid(DamageCredit credit, float amount) => HealthPaid?.Invoke(credit, amount);
	public float DarknessCoverage => Player?.Stats?.Curses.DarknessCoverage ?? 0;

	[Export] public Player Player { get; set; }

	private readonly RandomNumberGenerator _random = new();

	/// <summary>Seeds the armor rolls of Volatility blasts, apart from every other stream, so a run replays the same way.</summary>
	public void ConfigureRandom(ulong seed) => _random.Seed = seed;

	[Export] public PackedScene Warning { get; set; }
	[Export] public PackedScene Impact { get; set; }
	/// <summary>The radius <see cref="Impact"/> is drawn at, so a blast can be scaled to exactly the circle it warned of.</summary>
	[Export(PropertyHint.Range, "0.1,10,0.1,suffix:m")] public float ImpactRadius { get; set; } = 2.4f;

	/// <summary>
	/// The scenes Volatility cannot work without, or null when all are assigned. Without them it never triggers: a blast
	/// the hero cannot see coming would be unfair.
	/// </summary>
	internal string MissingWiring
	{
		get
		{
			string missing = string.Join(", ", new (string Name, PackedScene Value)[]
				{ (nameof(Warning), Warning), (nameof(Impact), Impact) }
				.Where(export => export.Value == null).Select(export => export.Name));
			return missing == "" ? null : missing;
		}
	}

	/// <summary>Runs <paramref name="release"/> after <paramref name="seconds"/> unless the hero is dead by then. The timer
	/// dies with the wearer’s floor, but not when the item is cleansed.</summary>
	internal void After(float seconds, System.Action release)
	{
		var timer = new Timer { OneShot = true, ProcessCallback = Timer.TimerProcessCallback.Physics };
		AddChild(timer);
		timer.Timeout += () =>
		{
			timer.QueueFree();
			if (!Player.IsDead) release();
		};
		timer.Start(seconds);
	}

	internal void ArmBlast(Vector3 center, Weapon weapon, float power)
	{
		if (MissingWiring != null) return;
		var curse = weapon.Curse;
		string instance = weapon.InstanceId;
		// Now, not at the blast: the weapon may be cleansed by then.
		var credit = DamageCredit.OfCurse(weapon);
		CombatTrace.Write(Player, "curse.armed", ("instance", instance), ("power", power));
		var visibility = AreaVisibility.Capture(Player.GetWorld3D(), center, curse.Radius, AreaVisibility.SmallPatchSamples);
		ScenePool.Spawn<StrikeLandingMarker>(Warning, this)
			.Show(center, curse.Radius, 0, curse.Seconds, AttackThreatTier.Unblockable, visibility);
		After(curse.Seconds, () =>
		{
			// Not pooled: a scaled burst must not leak its size into the shared effect.
			var burst = Impact.Instantiate<FireballImpact>();
			AddChild(burst);
			burst.GlobalPosition = center;
			burst.Scale = Vector3.One * (curse.Radius / ImpactRadius);
			burst.ResetPhysicsInterpolation();
			var world = Player.GetWorld3D();
			bool Exposed(Node3D actor) => visibility.ContainsFootprint(actor.GlobalPosition, AreaSpellTargets.BodyRadius(actor));
			var hit = new DamageContext
			{
				SourceNode = this, Credit = credit, DeliveryKind = DamageDeliveryKind.AreaImpact, Faction = DamageSourceFlags.Environment,
				Amount = Player.HealthComponent.MaxHealth * curse.Drawback, BypassArmor = true, Random = _random,
			};
			bool caught = AreaSpellTargets.Reaches(Player, center, curse.Radius) && Exposed(Player);
			float before = Player.HealthComponent.CurrentHealth;
			if (caught) Player.ResolveDamage(hit);
			CombatTrace.Write(Player, "curse.blast", ("instance", instance), ("caught", caught),
				("loss", before - Mathf.Max(0, Player.HealthComponent.CurrentHealth)));
			if (power <= 0) return;
			foreach (var target in AreaSpellTargets.Capture(this, Player, center, curse.Radius, world) ?? [])
				if (target is EnemyBase enemy && Exposed(enemy))
					enemy.ResolveDamage(hit with { OwnerNode = Player, Faction = DamageSourceFlags.Player, Amount = power, BypassArmor = false });
		});
	}

	public int Cracks { get; private set; }
	public double Recovery { get; private set; }
	public EquipableItem Brittle { get; private set; }
	public EquipableItem Restless { get; private set; }

	/// <summary>Whether worn <paramref name="item"/> pays its bargain: it holds one and works.</summary>
	internal bool PaysBargain(EquipableItem item) => item is { IsBargain: true } && !Player.Inventory.IsDisabled(item);

	public override void _Ready()
	{
		SetPhysicsProcess(Recovery > 0);
		if (MissingWiring is { } missing)
			GD.PushError($"{GetPath()}: assign {missing}; Volatility does nothing on this hero.");
		this.SubscribeUntilExit(Player.HurtBoxComponent, box => box.ImpactLostHealth += OnImpact, box => box.ImpactLostHealth -= OnImpact);
	}

	private void OnImpact()
	{
		if (Brittle?.Curse is not { } curse || Player.IsDead) return;
		RestoreArmor(Mathf.Min(Cracks + 1, curse.Count), curse.Seconds);
		CombatTrace.Write(Player, "curse.crack", ("instance", Brittle.InstanceId), ("stacks", Cracks));
	}

	internal void RestoreArmor(int stacks, double remaining)
	{
		Cracks = stacks;
		Recovery = remaining;
		SetPhysicsProcess(remaining > 0);
		Reconcile();
	}

	public override void _PhysicsProcess(double delta)
	{
		Recovery -= delta;
		if (Recovery <= 0.000001) RestoreArmor(0, 0);
	}

	internal bool Restoring { get; set; }

	public void Reconcile()
	{
		WornCurses effects = default;
		Brittle = Restless = null;
		EquipableItem blight = null;
		foreach (var slot in Player.Inventory.EquippedItems.Values)
		{
			if (slot?.Item is not EquipableItem { Curse: { } curse } item) continue;
			bool pays = PaysBargain(item);
			float bonus = pays ? curse.Benefit : 0;
			switch (curse.Family)
			{
				case CurseFamily.Brittleness:
					if (Brittle == null || pays) Brittle = item;
					break;
				case CurseFamily.RestlessDead:
					if (Restless == null || pays) Restless = item;
					break;
				case CurseFamily.Blight:
					blight = item;
					effects = effects with { BlockedHealth = curse.Drawback, LowHealthDamage = Mathf.Max(effects.LowHealthDamage, bonus) };
					break;
				case CurseFamily.Burden:
					effects = effects with { DodgeDelay = curse.Drawback, Armor = Mathf.Max(effects.Armor, bonus) };
					break;
				case CurseFamily.Darkness:
					effects = effects with { DarknessCoverage = curse.Drawback, CriticalDamage = Mathf.Max(effects.CriticalDamage, bonus) };
					break;
			}
		}

		if (Brittle == null)
		{
			Cracks = 0;
			Recovery = 0;
			SetPhysicsProcess(false);
		}
		else effects = effects with { BrittleBonus = PaysBargain(Brittle) ? Brittle.Curse.Benefit : 0, ArmorLoss = Cracks * Brittle.Curse.Drawback };

		var stats = Player.Stats;
		if (effects == stats.Curses)
		{
			Player.StatsController.SyncStats();
			return;
		}
		float before = stats.Health;
		bool clamping = effects.BlockedHealth > stats.Curses.BlockedHealth;
		bool darknessChanged = effects.DarknessCoverage != stats.Curses.DarknessCoverage;
		stats.Curses = effects;
		if (Player.DodgeComponent != null) Player.DodgeComponent.CooldownScale = 1 + effects.DodgeDelay;
		if (darknessChanged) EmitSignalDarknessChanged(effects.DarknessCoverage);
		Player.StatsController.SyncStats();
		if (Restoring || !Player.IsNodeReady()) return;
		if (clamping) Player.HealthComponent.ShowLoss(Mathf.Min(before, stats.MaxHealth) - stats.Health);
		if (clamping && stats.Health < before && CombatTrace.Enabled)
			CombatTrace.Write(Player, "curse.clamp", ("family", blight.Curse.Id), ("variant", blight.IsBargain ? "bargain" : "ordinary"), ("instance", blight.InstanceId),
				("before", before), ("after", stats.Health), ("max_health", stats.MaxHealth));
	}
}

/// <summary>Immutable price at commitment. Cleansing or switching weapons during flight cannot change a shot's cost.</summary>
public readonly record struct CurseCost(DamageCredit Credit, bool Bargain, float Amount)
{
	public static CurseCost Quote(EquipableItem item, CurseFamily family, float maximum) =>
		item?.Curse is { } curse && curse.Family == family
			? new(DamageCredit.OfCurse(item), item.IsBargain, maximum * curse.Drawback) : default;

	public void Pay(Player player, AttackIdentity action, bool display = true)
	{
		if (Amount <= 0 || !GodotObject.IsInstanceValid(player) || player.IsDead) return;
		var health = player.HealthComponent;
		float before = health.CurrentHealth;
		if (before > 1) health.CurrentHealth = Mathf.Max(1, before - Amount);
		float paid = before - health.CurrentHealth;
		if (display) health.ShowLoss(paid);
		if (paid > 0) player.Curses?.ReportPaid(Credit, paid);
		if (CombatTrace.Enabled)
			CombatTrace.Write(player, "curse.hp_cost", ("family", Credit.SourceId), ("variant", Bargain ? "bargain" : "ordinary"),
				("instance", Credit.InstanceId), ("execution", action.Sequence), ("execution_source", action.SourceInstanceId),
				("before", before), ("after", health.CurrentHealth), ("max_health", health.MaxHealth), ("amount", paid));
	}
}

/// <summary>The whole volley shares this single receipt, including projectiles still in flight after recovery.</summary>
public sealed class WeaponCurseReceipt(Weapon first, Weapon second, float maximum, float firstDamage, float secondDamage)
{
	private readonly CurseCost _main = CurseCost.Quote(first, CurseFamily.Bloodthirst, maximum);
	private readonly CurseCost _offhand = CurseCost.Quote(second, CurseFamily.Bloodthirst, maximum);
	private readonly Weapon _volatileMain = first?.Curse?.Family == CurseFamily.Volatility ? first : null;
	private readonly Weapon _volatileSecond = second?.Curse?.Family == CurseFamily.Volatility ? second : null;
	private bool _paid;

	public void RecordHit(Player player, AttackIdentity action, Vector3 position = default)
	{
		if (_paid) return;
		_paid = true;
		var health = player.HealthComponent;
		float before = health.CurrentHealth;
		_main.Pay(player, action, false);
		_offhand.Pay(player, action, false);
		health.ShowLoss(before - health.CurrentHealth);

		// One impact even when both hands complete their cycles on the same enemy.
		Weapon trigger = null;
		float damage = 0;
		void Advance(Weapon weapon, float average)
		{
			if (weapon?.Curse is not { Family: CurseFamily.Volatility } curse || ++weapon.VolatilityHits < curse.Count) return;
			weapon.VolatilityHits = 0;
			float power = weapon.IsBargain ? average * curse.Benefit : 0;
			if (trigger != null && power <= damage) return;
			trigger = weapon;
			damage = power;
		}
		Advance(_volatileMain, firstDamage);
		Advance(_volatileSecond, secondDamage);
		if (trigger != null) player.Curses?.ArmBlast(position, trigger, damage);
	}
}