using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Records what happens on a floor into the run's <see cref="RunStatistics"/>, whose only writer it is: gameplay raises its
/// events and knows nothing about statistics. It lives in the gameplay scene alone, so harnesses record nothing.
/// Clocks count unpaused physics time and stand still under the loading screen.
/// </summary>
[GlobalClass]
public partial class RunStatisticsObserver : Node
{
	[Export] public Level Level { get; set; }
	/// <summary>Seconds after a hit between the hero and a monster that still count as combat.</summary>
	[Export(PropertyHint.Range, "0,30,0.5,suffix:s")] public float CombatSeconds { get; set; } = 5;
	/// <summary>Seconds of damage before a death that its report breaks down by source.</summary>
	[Export(PropertyHint.Range, "1,60,1,suffix:s")] public float RecentSeconds { get; set; } = 10;
	/// <summary>How near an attacking monster makes a dodge threatened.</summary>
	[Export(PropertyHint.Range, "1,30,0.5,suffix:m")] public float ThreatRange { get; set; } = 8;

	/// <summary>The share of health below which survival was close.</summary>
	public const float CloseCallHealth = 0.2f;

	private static readonly StringName ProjectileGroup = "projectile";

	/// <summary>
	/// One attack or cast of the hero. Its use and its first hit may come in either order, since an instant spell strikes
	/// before its cast is reported.
	/// </summary>
	private sealed class HeroAttack
	{
		public UseTally[] Tallies = [];
		public bool IsWeaponAttack;
		public bool Landed;
	}

	private sealed record ThreatenedDodge(double Time, HashSet<AttackIdentity> Threats);

	/// <summary>The hero being recorded; null before they spawn and once the run is won.</summary>
	private Player _hero;
	private bool _won;
	private RunState _run;
	private FloorStatistics _floor;
	private double _clock;
	private double _combatRemaining;
	/// <summary>The hero's last loss of health, which at a death is what the lethal hit took: its contact is reported too late.</summary>
	private float _lastLoss;
	/// <summary>The hero is below <see cref="CloseCallHealth"/>, which already counts as survived.</summary>
	private bool _inDanger;
	/// <summary>Items the hero dropped, by <see cref="Item.InstanceId"/>: picking one up again acquires nothing.</summary>
	private readonly HashSet<string> _dropped = [];
	private readonly Dictionary<AttackIdentity, HeroAttack> _attacks = [];
	private readonly List<ThreatenedDodge> _dodges = [];
	private readonly Queue<(double Time, DamageCredit Credit, float Lost)> _recent = [];

	public override void _Ready()
	{
		SetPhysicsProcess(false);
		if (Level == null)
		{
			GD.PushError($"{Name}: assign Level; the run records no statistics.");
			return;
		}
		this.SubscribeUntilExit(SignalBus.Instance, bus =>
		{
			bus.PlayerSpawned += OnPlayerSpawned;
			bus.RunVictory += OnRunVictory;
			bus.ItemPickedUp += OnItemPickedUp;
			bus.ItemDropped += OnItemDropped;
			bus.ItemConsumed += OnItemConsumed;
			bus.ItemIdentified += OnItemIdentified;
			SignalBus.CombatContactResolved += OnContactResolved;
		}, bus =>
		{
			bus.PlayerSpawned -= OnPlayerSpawned;
			bus.RunVictory -= OnRunVictory;
			bus.ItemPickedUp -= OnItemPickedUp;
			bus.ItemDropped -= OnItemDropped;
			bus.ItemConsumed -= OnItemConsumed;
			bus.ItemIdentified -= OnItemIdentified;
			SignalBus.CombatContactResolved -= OnContactResolved;
		});
	}

	/// <summary>Spawning can report the same hero more than once, and only the first report counts.</summary>
	private void OnPlayerSpawned(Player hero)
	{
		if (_won || _hero == hero || !Level.IsAncestorOf(hero)) return;
		_hero = hero;
		_floor = Level.Run.Statistics.Floor(Level.Depth);
		if (_run != Level.Run)
		{
			_run = Level.Run;
			this.SubscribeUntilExit(_run, run => run.StatisticsCapturing += Capture, run => run.StatisticsCapturing -= Capture);
		}
		this.SubscribeUntilExit(hero.AttackController, c => c.ContactReached += OnAttack, c => c.ContactReached -= OnAttack);
		this.SubscribeUntilExit(hero.SpellCaster, c => c.Released += OnSpellReleased, c => c.Released -= OnSpellReleased);
		this.SubscribeUntilExit(hero.HealthComponent, h =>
		{
			h.HpLost += OnHealthLost;
			h.Healed += OnHealed;
		}, h =>
		{
			h.HpLost -= OnHealthLost;
			h.Healed -= OnHealed;
		});
		this.SubscribeUntilExit(hero.Curses, c => c.HealthPaid += OnHealthPaid, c => c.HealthPaid -= OnHealthPaid);
		this.SubscribeUntilExit(hero.Stats, s => s.GoldChanged += OnGoldChanged, s => s.GoldChanged -= OnGoldChanged);
		this.SubscribeUntilExit(hero.DodgeComponent, d =>
		{
			d.DodgeStarted += OnDodgeStarted;
			d.DodgePerfected += OnDodgePerfected;
		}, d =>
		{
			d.DodgeStarted -= OnDodgeStarted;
			d.DodgePerfected -= OnDodgePerfected;
		});
		// The session has restored a loaded hero by now.
		if (_floor.LevelOnArrival == 0) _floor.LevelOnArrival = hero.Stats.XpLevel;
		// Danger carried in from a save or the last floor is counted there.
		_inDanger = hero.HealthComponent.Fraction < CloseCallHealth;
		SetPhysicsProcess(true);
	}

	/// <summary>The session has written the won run by now, and what the hero does while the Anchor breaks is not part of it.</summary>
	private void OnRunVictory(Player hero)
	{
		_won = true;
		_hero = null;
		SetPhysicsProcess(false);
	}

	public override void _PhysicsProcess(double delta)
	{
		if (LoadingScreen.Instance?.IsCovering == true || !IsInstanceValid(_hero) || _hero.IsDead) return;
		// Only the debug menu brings a hero back; their next death is reported afresh.
		_run.Statistics.Death = null;
		_clock += delta;
		_floor.Seconds += delta;
		if (_combatRemaining > 0)
		{
			_combatRemaining -= delta;
			_floor.SecondsInCombat += delta;
		}
		if (_hero.MovementComponent is { LastMotionKind: not (MovementMotionKind.None or MovementMotionKind.Push) } movement)
			_floor.Distance += movement.GroundSpeed * delta;
		if (_hero.ActionGate?.IsStaggered == true || _hero.BuffController?.HasState(ActorState.Stunned) == true) _floor.SecondsHeld += delta;
		NoteHealth();
		NoteRoom();
	}

	/// <summary>Falling into danger counts as survived until the hero dies of it, so a save in between is whole.</summary>
	private void NoteHealth()
	{
		float health = _hero.HealthComponent.Fraction;
		_floor.LowestHealth = Mathf.Min(_floor.LowestHealth, health);
		bool inDanger = health < CloseCallHealth;
		if (inDanger && !_inDanger) _floor.CloseCalls++;
		_inDanger = inDanger;
	}

	private void NoteRoom()
	{
		int room = Level.Floor?.RoomIdAt(_hero.GlobalPosition) ?? -1;
		if (room >= 0 && _floor.EnteredRoomIds.Add(room)) _floor.RoomsEntered++;
	}

	/// <summary>Reads what the floor itself knows and, once the hero is dead, reports how. Runs before every save and record.</summary>
	private void Capture()
	{
		if (!IsInstanceValid(_hero)) return;
		CaptureFloor();
		if (!_hero.IsDead || _run.Statistics.Death != null) return;
		DamageContext hit = _hero.HealthComponent.LethalHit;
		RecordTaken(in hit, _lastLoss, lethal: true);
		_floor.LowestHealth = 0;
		if (_inDanger) _floor.CloseCalls = Mathf.Max(0, _floor.CloseCalls - 1);
		_run.Statistics.Death = new DeathReport
		{
			Cause = hit.Credit.Cause,
			SourceId = hit.Credit.SourceId ?? "",
			MeansId = hit.Credit.MeansId ?? "",
			ByLastingEffect = hit.DeliveryKind == DamageDeliveryKind.Status,
			Element = hit.Element,
			Depth = Level.Depth,
			HealingItemsLeft = _hero.Inventory?.Items.Where(slot => Heals(slot?.Item)).Sum(slot => slot.Quantity) ?? 0,
			Recent = _recent.GroupBy(loss => (loss.Credit.Cause, SourceId: loss.Credit.SourceId ?? ""))
				.Select(group => new DamageShare { Cause = group.Key.Cause, SourceId = group.Key.SourceId, Damage = group.Sum(loss => (double)loss.Lost) })
				.OrderByDescending(share => share.Damage).ToList(),
		};
	}

	/// <summary>Reads what the floor and hero know themselves rather than counting it, so a floor left and revisited cannot count anything twice.</summary>
	private void CaptureFloor()
	{
		_floor.LevelOnDeparture = _hero.Stats.XpLevel;
		if (Level.Floor == null) return;
		_floor.Rooms = Level.Floor.Rooms.Count;
		var chests = Level.FindChildren("*", "", true, false).OfType<Chest>().ToList();
		_floor.Chests = chests.Count;
		_floor.ChestsOpened = chests.Count(chest => chest.IsOpen);
		var secrets = Level.Floor.DoorBaselines.Values.Select(pair => pair.Door)
			.Where(door => IsInstanceValid(door) && door.Secret?.IsSecret == true).ToList();
		_floor.Secrets = secrets.Count;
		_floor.SecretsFound = secrets.Count(door => door.IsDiscovered);
		// A door may have fallen shut again since.
		_floor.SecretsOpened = Mathf.Max(_floor.SecretsOpened, secrets.Count(door => door.IsOpen));
	}

	private void OnContactResolved(in CombatContactFeedback contact)
	{
		// The lethal hit is already in the death report by the time its contact arrives.
		if (_hero == null || !IsInstanceValid(_hero) || _hero.IsDead) return;
		if (contact.Target == _hero.HurtBoxComponent)
		{
			if (contact.Context.Credit.Cause == DamageCause.Monster) NoteCombat(in contact);
			if (!IsTick(contact.Context)) RecordDefense(contact.Outcome);
			if (contact.HealthLost > 0) RecordTaken(contact.Context, contact.HealthLost, lethal: false);
		}
		else if (contact.Context.Credit.Cause is DamageCause.Hero or DamageCause.Curse or DamageCause.Item
			&& MonsterId(contact.Target) is { } monster)
		{
			NoteCombat(in contact);
			RecordDealt(in contact, monster);
		}
	}

	/// <summary>The monster or nest <paramref name="target"/> belongs to; null for scenery.</summary>
	private static string MonsterId(HurtBoxComponent target) => target.GetParent() switch
	{
		DestructibleNest nest => nest.SceneFilePath,
		Node node when (node as EnemyBase ?? node.GetAncestorOrNull<EnemyBase>()) is { Definition: { } definition } => definition.Id,
		_ => null
	};

	private void NoteCombat(in CombatContactFeedback contact)
	{
		if (contact.Context.DeliveryKind != DamageDeliveryKind.Status
			&& contact.Outcome is not (DamageOutcome.Filtered or DamageOutcome.Dodged)) _combatRemaining = CombatSeconds;
	}

	private static bool IsTick(in DamageContext hit) => hit.DeliveryKind == DamageDeliveryKind.Status || hit.IsLingering;

	private static T Entry<T>(Dictionary<string, T> tallies, string id) where T : new()
	{
		if (!tallies.TryGetValue(id, out var tally)) tallies[id] = tally = new T();
		return tally;
	}

	private void RecordDefense(DamageOutcome outcome)
	{
		switch (outcome)
		{
			case DamageOutcome.Blocked or DamageOutcome.GuardBroken: _floor.HitsBlocked++; break;
			case DamageOutcome.Parried: _floor.HitsParried++; break;
			case DamageOutcome.Absorbed: _floor.HitsAbsorbed++; break;
		}
	}

	private void RecordDealt(in CombatContactFeedback contact, string monster)
	{
		var credit = contact.Context.Credit;
		if (credit.Cause == DamageCause.Hero && contact.Context.DeliveryKind != DamageDeliveryKind.Status
			&& contact.Outcome is not (DamageOutcome.Filtered or DamageOutcome.Dodged or DamageOutcome.Parried or DamageOutcome.Invulnerable))
			Land(contact.Context.AttackId);
		if (contact.HealthLost <= 0) return;
		// A blow a death guard caught is lethal too, but its victim gets up again.
		bool killed = contact.Lethal && contact.Target.HealthComponent?.IsDead == true;
		Entry(_floor.MonsterDealt, monster).Add(contact.HealthLost, IsTick(contact.Context), killed);
		if (credit.Cause != DamageCause.Hero) return;
		var use = TallyOf(credit);
		use.Damage += contact.HealthLost;
		if (killed) use.Kills++;
		if (IsTick(contact.Context)) return;
		use.Max = Mathf.Max(use.Max, contact.HealthLost);
		if (contact.Context.Critical) _floor.CriticalHits++;
	}

	private void RecordTaken(in DamageContext hit, float lost, bool lethal)
	{
		string source = string.IsNullOrEmpty(hit.Credit.SourceId) ? FloorStatistics.UnknownSource : hit.Credit.SourceId;
		var tallies = hit.Credit.Cause == DamageCause.Monster ? _floor.MonsterTaken : _floor.OtherTaken;
		Entry(tallies, source).Add(lost, IsTick(in hit), lethal);
		AddRecent(hit.Credit, lost);
		AttackIdentity attack = hit.AttackId;
		if (attack != default) _floor.DodgesSuccessful -= _dodges.RemoveAll(dodge => dodge.Threats.Contains(attack));
	}

	private void AddRecent(DamageCredit credit, float lost)
	{
		_recent.Enqueue((_clock, credit, lost));
		while (_recent.Peek().Time < _clock - RecentSeconds) _recent.Dequeue();
	}

	private void OnHealthLost(float amount) => _lastLoss = amount;

	private void OnHealthPaid(DamageCredit credit, float amount)
	{
		Entry(_floor.OtherTaken, credit.SourceId).Add(amount, isTick: false, lethal: false);
		AddRecent(credit, amount);
	}

	/// <summary>The weapon, class move or spell a hero's hit or use is credited to.</summary>
	private UseTally TallyOf(DamageCredit credit)
	{
		if (string.IsNullOrEmpty(credit.MeansId)) return Entry(_floor.Weapons, FloorStatistics.Unarmed);
		if (string.IsNullOrEmpty(credit.InstanceId))
			return Entry(IsClassMove(credit) ? _floor.ClassMoves : _floor.Spells, credit.MeansId);
		var weapon = Entry(_floor.Weapons, credit.InstanceId);
		weapon.Definition = credit.MeansId;
		return weapon;
	}

	private bool IsClassMove(DamageCredit credit) => credit.MeansId == _hero.ClassAction?.Action?.MeansId;

	private void OnAttack(AttackIdentity attack, DamageCredit credit)
	{
		UseTally main = TallyOf(credit);
		bool isWeaponAttack = !IsClassMove(credit);
		// A swing with both hands uses both weapons; its hits are credited to the main hand.
		var offhand = isWeaponAttack ? _hero.AttackController.ActiveOffhandWeapon : null;
		UseTally[] tallies = offhand == null ? [main] : [main, TallyOf(DamageCredit.Of(_hero, offhand.DefinitionPath, offhand.InstanceId))];
		if (isWeaponAttack) _floor.Attacks++;
		CountUse(attack, isWeaponAttack, tallies);
	}

	private void OnSpellReleased(AttackIdentity attack, DamageCredit credit)
	{
		// A scroll's cast is an item used.
		if (credit.Cause == DamageCause.Hero) CountUse(attack, false, TallyOf(credit));
	}

	private void CountUse(AttackIdentity id, bool isWeaponAttack, params UseTally[] tallies)
	{
		foreach (var tally in tallies) tally.Uses++;
		// A spell cast by no attack cannot be told from the next one.
		if (id == default) return;
		var attack = AttackOf(id);
		attack.Tallies = tallies;
		attack.IsWeaponAttack = isWeaponAttack;
		if (attack.Landed) CountLanded(attack);
	}

	private void Land(AttackIdentity id)
	{
		if (id == default) return;
		var attack = AttackOf(id);
		if (attack.Landed) return;
		attack.Landed = true;
		CountLanded(attack);
	}

	private HeroAttack AttackOf(AttackIdentity id)
	{
		if (!_attacks.TryGetValue(id, out var attack)) _attacks[id] = attack = new HeroAttack();
		return attack;
	}

	private void CountLanded(HeroAttack attack)
	{
		foreach (var tally in attack.Tallies) tally.Landed++;
		if (attack.IsWeaponAttack) _floor.AttacksLanded++;
	}

	/// <summary>
	/// A dodge counts as successful from its start and stops counting once an attack that threatened it hurts the hero, so
	/// the numbers are whole whenever they are saved.
	/// </summary>
	private void OnDodgeStarted(Vector3 direction)
	{
		_floor.Dodges++;
		var threats = GetTree().GetNodesInGroup(CombatAllegiance.EnemyGroup).OfType<EnemyBase>()
			.Where(enemy => !enemy.IsDead && CombatAllegiance.IsMonsterHostile(enemy)
				&& enemy.AttackController is { IsAttacking: true, Phase: not ActorActionPhase.Recovery }
				&& enemy.GlobalPosition.HorizontalDistanceTo(_hero.GlobalPosition) <= ThreatRange)
			.Select(enemy => enemy.AttackController.CurrentExecutionId).ToHashSet();
		foreach (var shot in GetTree().GetNodesInGroup(ProjectileGroup).OfType<Projectile>())
			if ((shot.AttackerFaction & (DamageSourceFlags.Enemy | DamageSourceFlags.Boss)) != 0) threats.Add(shot.AttackId);
		if (threats.Count == 0) return;
		_floor.DodgesThreatened++;
		_floor.DodgesSuccessful++;
		_dodges.RemoveAll(dodge => dodge.Time < _clock - RecentSeconds);
		_dodges.Add(new ThreatenedDodge(_clock, threats));
	}

	private void OnDodgePerfected() => _floor.DodgesPerfect++;

	private void OnHealed(float amount) => _floor.HealthRestored += amount;

	private void OnItemPickedUp(Player hero, Item item, int quantity)
	{
		if (hero == null || hero != _hero || item is Gold || _dropped.Remove(item.InstanceId)) return;
		_floor.ItemsAcquired += quantity;
	}

	private void OnItemDropped(Player hero, Item item, int quantity)
	{
		if (hero != null && hero == _hero) _dropped.Add(item.InstanceId);
	}

	private void OnItemConsumed(Player hero, ConsumableItem item)
	{
		if (hero == null || hero != _hero) return;
		_floor.ItemsUsed[item.DefinitionPath] = _floor.ItemsUsed.GetValueOrDefault(item.DefinitionPath) + 1;
		if (Heals(item)) _floor.HealingItemsUsed++;
	}

	private void OnItemIdentified(string typeId)
	{
		if (_hero != null) _floor.ItemsIdentified++;
	}

	/// <summary>Whether using <paramref name="item"/> gives its user health, at once or over time. A potion heals through the spell it casts.</summary>
	private static bool Heals(Item item) => item is ConsumableItem consumable
		&& consumable.Effects.Concat((consumable.Spell?.Effect as ApplySpellEffect)?.Effects ?? []).Any(effect => effect is HealthEffect { Points: > 0 } or HealthOverTime { Points: > 0 });

	private void OnGoldChanged(int amount, GoldReason reason)
	{
		int coins = Mathf.Abs(amount);
		switch (reason)
		{
			case GoldReason.Found: _floor.GoldFound += coins; break;
			case GoldReason.Sold: _floor.GoldSold += coins; break;
			case GoldReason.Spent: _floor.GoldSpent += coins; break;
			case GoldReason.Stolen: _floor.GoldStolen += coins; break;
			case GoldReason.Recovered: _floor.GoldRecovered += coins; break;
		}
	}
}
