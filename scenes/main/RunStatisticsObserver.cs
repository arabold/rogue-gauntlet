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
	private readonly Dictionary<AttackIdentity, HeroAttack> _attacks = [];
	private readonly List<ThreatenedDodge> _dodges = [];
	private readonly Queue<(double Time, DamageCredit Credit, float Lost)> _recent = [];

	/// <summary>Whether what happens still belongs to the run: once the hero is dead or has won, its record is written.</summary>
	private bool IsRecording => IsInstanceValid(_hero) && !_hero.IsDead;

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
			bus.ItemStolen += OnItemStolen;
			bus.DoorOpened += OnDoorOpened;
			bus.ItemConsumed += OnItemConsumed;
			bus.WeaponCoated += OnWeaponCoated;
			bus.ItemIdentified += OnItemIdentified;
			SignalBus.CombatContactResolved += OnContactResolved;
		}, bus =>
		{
			bus.PlayerSpawned -= OnPlayerSpawned;
			bus.RunVictory -= OnRunVictory;
			bus.ItemPickedUp -= OnItemPickedUp;
			bus.ItemDropped -= OnItemDropped;
			bus.ItemStolen -= OnItemStolen;
			bus.DoorOpened -= OnDoorOpened;
			bus.ItemConsumed -= OnItemConsumed;
			bus.WeaponCoated -= OnWeaponCoated;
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
			h.DamageTaken += OnDamageTaken;
			h.Healed += OnHealed;
		}, h =>
		{
			h.DamageTaken -= OnDamageTaken;
			h.Healed -= OnHealed;
		});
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
		if (LoadingScreen.Instance?.IsCovering == true || !IsRecording) return;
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

	/// <summary>
	/// Falling into danger counts as survived until the hero dies of it, so a save in between is whole. It counts once, on
	/// the floor where it began, however many floors it lasts.
	/// </summary>
	private void NoteHealth()
	{
		float health = _hero.HealthComponent.Fraction;
		_floor.LowestHealth = Mathf.Min(_floor.LowestHealth, health);
		var statistics = _run.Statistics;
		if (health >= CloseCallHealth) statistics.DangerDepth = 0;
		else if (statistics.DangerDepth == 0)
		{
			statistics.DangerDepth = Level.Depth;
			_floor.CloseCalls++;
		}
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
		_floor.LowestHealth = 0;
		if (_run.Statistics.DangerDepth > 0) _run.Statistics.Floor(_run.Statistics.DangerDepth).CloseCalls--;
		_run.Statistics.DangerDepth = 0;
		_run.Statistics.Death = new DeathReport
		{
			Cause = hit.Credit.Cause,
			SourceId = hit.Credit.SourceId,
			MeansId = hit.Credit.MeansId,
			ByLastingEffect = hit.DeliveryKind == DamageDeliveryKind.Status,
			Element = hit.Element,
			Depth = Level.Depth,
			HealingItemsLeft = _hero.Inventory?.Items.Where(slot => Heals(slot?.Item)).Sum(slot => slot.Quantity) ?? 0,
			Recent = _recent.GroupBy(loss => (loss.Credit.Cause, loss.Credit.SourceId))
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
		var chests = Level.Floor.Chests.Where(IsInstanceValid).ToList();
		_floor.Chests = chests.Count;
		_floor.ChestsOpened = chests.Count(chest => chest.IsOpen);
		var secrets = Level.Floor.DoorBaselines.Values.Select(pair => pair.Door)
			.Where(door => IsInstanceValid(door) && door.Secret?.IsSecret == true).ToList();
		_floor.Secrets = secrets.Count;
		_floor.SecretsFound = secrets.Count(door => door.IsDiscovered);
	}

	/// <summary>A secret door counts once opened, whether or not it has been shut since.</summary>
	private void OnDoorOpened(Node3D node)
	{
		if (IsRecording && node is Door { Secret.IsSecret: true } door && Level.IsAncestorOf(door)
			&& _floor.OpenedSecretIds.Add(door.ConnectionId)) _floor.SecretsOpened++;
	}

	private void OnContactResolved(in CombatContactFeedback contact)
	{
		// A lethal hit's contact arrives after the run is written.
		if (!IsRecording) return;
		if (contact.Target == _hero.HurtBoxComponent)
		{
			if (contact.Context.Credit.Cause == DamageCause.Monster) NoteCombat(in contact);
			if (!contact.Context.IsTick) RecordDefense(contact.Outcome);
		}
		else if (contact.Context.Credit.Cause is DamageCause.Hero or DamageCause.Curse or DamageCause.Item
			&& MonsterId(contact.Target) is { } monster)
		{
			NoteName(contact.Target.GetAncestorOrNull<EnemyBase>());
			NoteCombat(in contact);
			RecordDealt(in contact, monster);
		}
	}

	/// <summary>The monster or nest <paramref name="target"/> belongs to; null for scenery.</summary>
	private static string MonsterId(HurtBoxComponent target) => target.GetParent() switch
	{
		MonsterNest nest => nest.SceneFilePath,
		_ => target.GetAncestorOrNull<EnemyBase>()?.Definition?.Id
	};

	private void NoteName(EnemyBase monster)
	{
		if (monster?.Definition is { } definition) _run.Statistics.MonsterNames.TryAdd(definition.Id, definition.DisplayName);
	}

	private void NoteCombat(in CombatContactFeedback contact)
	{
		if (contact.Context.DeliveryKind != DamageDeliveryKind.Status
			&& contact.Outcome is not (DamageOutcome.Filtered or DamageOutcome.Dodged)) _combatRemaining = CombatSeconds;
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
		bool isTick = contact.Context.IsTick;
		FloorStatistics.Entry(_floor.MonsterDealt, monster).Add(contact.HealthLost, isTick, killed);
		if (credit.Cause != DamageCause.Hero) return;
		TallyOf(credit).Add(contact.HealthLost, isTick, killed);
		if (!isTick && contact.Context.Critical) _floor.CriticalHits++;
	}

	/// <summary>Every loss of the hero's health, the lethal one included, which arrives before the run is written.</summary>
	private void OnDamageTaken(in DamageContext hit, float lost)
	{
		if (_hero == null) return;
		string source = hit.Credit.SourceId.Length > 0 ? hit.Credit.SourceId : FloorStatistics.UnknownSource;
		if (hit.Credit.Cause == DamageCause.Monster) NoteName(hit.OwnerNode as EnemyBase);
		var tallies = hit.Credit.Cause == DamageCause.Monster ? _floor.MonsterTaken : _floor.OtherTaken;
		FloorStatistics.Entry(tallies, source).Add(lost, hit.IsTick, _hero.IsDead);
		_recent.Enqueue((_clock, hit.Credit, lost));
		while (_recent.Peek().Time < _clock - RecentSeconds) _recent.Dequeue();
		AttackIdentity attack = hit.AttackId;
		if (attack != default) _floor.DodgesSuccessful -= _dodges.RemoveAll(dodge => dodge.Threats.Contains(attack));
	}

	/// <summary>The weapon, class move or spell a hero's hit or use is credited to.</summary>
	private UseTally TallyOf(DamageCredit credit)
	{
		if (credit.MeansId.Length == 0) return FloorStatistics.Entry(_floor.Weapons, FloorStatistics.Unarmed);
		if (credit.InstanceId.Length == 0)
			return FloorStatistics.Entry(IsClassMove(credit) ? _floor.ClassMoves : _floor.Spells, credit.MeansId);
		var weapon = FloorStatistics.Entry(_floor.Weapons, credit.InstanceId);
		weapon.Definition = credit.MeansId;
		return weapon;
	}

	private bool IsClassMove(DamageCredit credit) => credit.MeansId == _hero.ClassAction?.Action?.MeansId;

	private void OnAttack(AttackIdentity attack, DamageCredit credit)
	{
		if (!IsRecording) return;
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
		if (IsRecording && credit.Cause == DamageCause.Hero) CountUse(attack, false, TallyOf(credit));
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
		if (!IsRecording) return;
		_floor.Dodges++;
		var threats = GetTree().GetNodesInGroup(CombatAllegiance.EnemyGroup).OfType<EnemyBase>()
			.Where(enemy => !enemy.IsDead && CombatAllegiance.IsMonsterHostile(enemy)
				&& enemy.AttackController is { IsAttacking: true, Phase: not ActorActionPhase.Recovery }
				&& enemy.GlobalPosition.HorizontalDistanceTo(_hero.GlobalPosition) <= ThreatRange)
			.Select(enemy => enemy.AttackController.CurrentExecutionId).ToHashSet();
		foreach (var shot in GetTree().GetNodesInGroup(ProjectileGroup).OfType<Projectile>())
			if (shot.IsInFlight && (shot.AttackerFaction & (DamageSourceFlags.Enemy | DamageSourceFlags.Boss)) != 0) threats.Add(shot.AttackId);
		if (threats.Count == 0) return;
		_floor.DodgesThreatened++;
		_floor.DodgesSuccessful++;
		_dodges.RemoveAll(dodge => dodge.Time < _clock - RecentSeconds);
		_dodges.Add(new ThreatenedDodge(_clock, threats));
	}

	private void OnDodgePerfected()
	{
		if (IsRecording) _floor.DodgesPerfect++;
	}

	private void OnHealed(float amount)
	{
		if (IsRecording) _floor.HealthRestored += amount;
	}

	private void OnItemPickedUp(Player hero, Item item, int quantity)
	{
		if (!IsRecording || hero != _hero || item is Gold || _run.Statistics.LostItemIds.Remove(item.InstanceId)) return;
		_floor.ItemsAcquired += quantity;
	}

	private void OnItemDropped(Player hero, Item item, int quantity)
	{
		if (IsRecording && hero == _hero) _run.Statistics.LostItemIds.Add(item.InstanceId);
	}

	private void OnItemStolen(Player hero, Item item, int quantity, string thief)
	{
		if (item is not Gold) OnItemDropped(hero, item, quantity);
	}

	/// <summary>A potion on a blade is a potion used.</summary>
	private void OnWeaponCoated(Player hero, Weapon weapon, ConsumableItem potion) => OnItemConsumed(hero, potion);

	private void OnItemConsumed(Player hero, ConsumableItem item)
	{
		if (!IsRecording || hero != _hero) return;
		_floor.ItemsUsed[item.DefinitionPath] = _floor.ItemsUsed.GetValueOrDefault(item.DefinitionPath) + 1;
		if (Heals(item)) _floor.HealingItemsUsed++;
	}

	private void OnItemIdentified(string typeId)
	{
		if (IsRecording) _floor.ItemsIdentified++;
	}

	/// <summary>Whether using <paramref name="item"/> gives its user health, at once or over time. A potion heals through the spell it casts.</summary>
	private static bool Heals(Item item) => item is ConsumableItem consumable
		&& consumable.Effects.Concat((consumable.Spell?.Effect as ApplySpellEffect)?.Effects ?? []).Any(effect => effect is HealthEffect { Points: > 0 } or HealthOverTime { Points: > 0 });

	private void OnGoldChanged(int amount, GoldReason reason)
	{
		if (!IsRecording) return;
		switch (reason)
		{
			case GoldReason.Found: _floor.GoldFound += amount; break;
			case GoldReason.Sold: _floor.GoldSold += amount; break;
			case GoldReason.Spent: _floor.GoldSpent += amount; break;
			case GoldReason.Stolen: _floor.GoldStolen += amount; break;
			case GoldReason.Recovered: _floor.GoldRecovered += amount; break;
		}
	}
}
