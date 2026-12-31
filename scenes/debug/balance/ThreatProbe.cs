using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// Headless probe behind the balance model's measured threat (<c>simulate.py measure</c>, <c>scripts/balance/measured.py</c>).
/// It plays a list of trials in the combat arena: a party of monsters fights a hero who never dodges or guards, wears no
/// armor and has more health than anything can take, standing still or walking up to the nearest of them, and the probe
/// adds up what reaches that hero. A trial either lets the whole party live for a set time, or lands a stand-in hero's
/// blows on the party, nearest first, until it is dead, so kill order, healing, summons, revives and health phases all
/// count. Every trial gets a fresh arena, so none leaves summons or pools to the next.
/// <code>godot --headless --fixed-fps 60 --path . res://scenes/debug/balance/threat_probe.tscn -- --threat-trials=FILE --threat-out=FILE</code>
/// </summary>
public partial class ThreatProbe : Node
{
	/// <summary>Far beyond any trial's damage, so the hero never dies and no hit is large enough to interrupt them.</summary>
	private const float HeroHealth = 1e6f;
	/// <summary>Metres from a monster at which the hero stops walking up to it: a melee hero's reach.</summary>
	private const float Reach = 2.5f;

	/// <summary>Metres from which a pack comes at a class's hero, and the share of the circle it comes from: together, as on a floor.</summary>
	private const float PackDistance = 10f, PackArc = .2f;

	/// <summary>Metres from the wall behind them at which the hero of a walled fight starts, as if just through its door.</summary>
	private const float Entrance = 1.5f;

	[Export] public PackedScene ArenaScene { get; set; }

	private DebugArena _arena;
	private Player _hero;
	private MonsterTool _monsters;
	/// <summary>The trial's own monsters, without whatever they summon.</summary>
	private EnemyBase[] _party = [];
	private HeroBot _bot;

	/// <summary>
	/// One fight to play. <c>Hit</c> 0 lets the party live; <c>LeadHealth</c> below 1 starts its first monster hurt, in a
	/// later phase; with <c>Approach</c> the hero walks up to the nearest. With a <c>Bot</c> the <see cref="HeroBot"/> plays the
	/// hero expected at <c>Depth</c> instead, with that hero's own weapon and health, until the party is dead. <c>Trace</c>
	/// names a file for the fight's combat trace, which reads like a recorded playtest. With a <c>Class</c> the bot plays
	/// that class, wielding a <c>Weapon</c> of the kind named and wearing the class's armor, and uses its class move unless
	/// <c>ClassMove</c> is off; it starts with a <c>Mana</c> share of its pool. A <c>Room</c> of so many metres a side walls the
	/// fight in, more than twice <see cref="Entrance"/>, the hero at one wall and the party inside; 0 leaves the arena open.
	/// </summary>
	private sealed record Trial(string[] Scenes, ulong Seed, bool Approach, float LeadHealth, float Warmup, float Seconds, float Hit, float HitInterval,
		HeroBotSkill Bot = null, uint Depth = 1, string Trace = null, string Class = null, string Weapon = null, bool ClassMove = true, float Mana = 1,
		float Room = 0);

	/// <summary>What reached the hero: total damage, and hits and damage by delivery and element.</summary>
	private sealed class Tally
	{
		public double Seconds { get; set; }
		public bool Killed { get; set; }
		public double Damage { get; set; }
		/// <summary>Health a bot's hero lost, poison and burns included and what a ward took left out.</summary>
		public double Lost { get; set; }
		/// <summary>The bot's hero's maximum health.</summary>
		public double Health { get; set; }
		public Dictionary<string, double[]> Kinds { get; } = [];

		public void Add(in CombatContactFeedback contact)
		{
			if (contact.Outcome != DamageOutcome.Damaged) return;
			string kind = contact.Context.Element == DamageElement.None
				? contact.Context.DeliveryKind.ToString() : $"{contact.Context.DeliveryKind}:{contact.Context.Element}";
			if (!Kinds.TryGetValue(kind, out double[] sum)) Kinds[kind] = sum = [0, 0];
			sum[0]++;
			sum[1] += contact.Damage;
			Damage += contact.Damage;
		}
	}

	public override async void _Ready()
	{
		try
		{
			var args = OS.GetCmdlineUserArgs().Select(arg => arg.Split('=', 2)).Where(pair => pair.Length == 2)
				.ToDictionary(pair => pair[0].TrimStart('-'), pair => pair[1]);
			var trials = JsonSerializer.Deserialize<Trial[]>(File.ReadAllText(args["threat-trials"]));
			var results = new List<Tally>();
			foreach (Trial trial in trials)
			{
				try { results.Add(await Play(trial)); }
				catch (Exception error) { throw new InvalidOperationException($"{string.Join(", ", trial.Scenes)}, seed {trial.Seed}", error); }
			}
			File.WriteAllText(args["threat-out"], JsonSerializer.Serialize(results));
			GetTree().Quit();
		}
		catch (Exception error)
		{
			GD.PushError($"ThreatProbe: {error}");
			GetTree().Quit(1);
		}
	}

	private async Task<Tally> Play(Trial trial)
	{
		PackedScene[] scenes = await Stage(trial);
		// In a room the party stands inside its walls, whoever fights it.
		var placed = trial.Room > 0 ? _monsters.SpawnParty(scenes, Mathf.Min(PackDistance, trial.Room - 2 * Entrance), arc: PackArc)
			: trial.Class != null ? _monsters.SpawnParty(scenes, PackDistance, arc: PackArc)
			: _monsters.SpawnParty(scenes);
		if (placed == null || _monsters.Spawned.Count != scenes.Length)
			throw new InvalidOperationException($"could not spawn {string.Join(", ", trial.Scenes)}");
		_party = [.. _monsters.SpawnedMonsters];
		await Ticks(1);
		if (trial.LeadHealth < 1)
		{
			HealthComponent lead = _party[0].HealthComponent;
			lead.SetHealth(lead.MaxHealth * trial.LeadHealth, lead.MaxHealth);
		}

		int tickRate = Engine.PhysicsTicksPerSecond;
		await Ticks(Mathf.RoundToInt(trial.Warmup * tickRate), trial.Approach);
		var tally = new Tally();
		CombatContactFeedbackHandler record = (in CombatContactFeedback contact) => tally.Add(in contact);
		_hero.HurtBoxComponent.ContactResolved += record;
		int limit = Mathf.RoundToInt(trial.Seconds * tickRate), tick = 0;
		float nextHit = trial.HitInterval * tickRate;
		while (tick < limit && !tally.Killed)
		{
			await Ticks(1, trial.Approach);
			tick++;
			if (trial.Bot != null)
			{
				// Whatever got through is counted, so the hero fights on unhurt.
				tally.Health = _hero.Stats.MaxHealth;
				tally.Lost += Math.Max(0, tally.Health - _hero.HealthComponent.CurrentHealth);
				_hero.HealthComponent.SetHealth(_hero.Stats.MaxHealth, _hero.Stats.MaxHealth);
				tally.Killed = !_party.Any(Lives);
			}
			if (trial.Hit <= 0 || tick < nextHit) continue;
			nextHit += trial.HitInterval * tickRate;
			Strike(trial.Hit);
			tally.Killed = !_party.Any(Lives);
		}
		_hero.HurtBoxComponent.ContactResolved -= record;
		tally.Seconds = (double)tick / tickRate;
		if (_hero.IsDead) throw new InvalidOperationException($"the hero died to {string.Join(", ", trial.Scenes)}");
		return tally;
	}

	/// <summary>Replaces the arena with a fresh one, holding only the bare hero, and loads the trial's monsters.</summary>
	private async Task<PackedScene[]> Stage(Trial trial)
	{
		if (trial.Room is < 0 or (> 0 and <= 2 * Entrance))
			throw new InvalidOperationException($"a room of {trial.Room} m leaves the party no space; use more than {2 * Entrance} m, or 0 for the open arena");
		if (_arena != null)
		{
			_arena.QueueFree();
			await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		}
		_party = [];
		_bot = null;
		PackedScene[] scenes = ResourceCacheGuard.LoadProtected(() =>
		{
			_arena = ArenaScene.Instantiate<DebugArena>();
			return trial.Scenes.Select(path => ResourceLoader.Load<PackedScene>(path)).ToArray();
		});
		var harness = _arena.GetNode<CombatHarness>("Instructions");
		harness.Seed = trial.Seed;
		if (trial.Class != null)
			harness.Player.Class = CharacterCatalog.LoadDefault()?.FindById(trial.Class) ?? throw new InvalidOperationException($"there is no class {trial.Class}");
		if (trial.Bot == null || trial.Class != null) harness.StartingWeapon = null;
		_arena.Depth = trial.Depth;
		if (trial.Trace != null)
		{
			harness.TracePath = trial.Trace;
			harness.Recorder.CaptureFrames = false;
			harness.Recorder.IgnoredEventPrefixes = ["effect."];
		}
		Rect2 room = trial.Room > 0 ? WallIn(trial.Room) : _arena.Bounds;
		AddChild(_arena);
		await Ticks(1);
		_hero = harness.Player;
		_monsters = harness.Monsters;
		_monsters.Clear();
		_monsters.AIEnabled = true;
		_monsters.RiposteEnabled = true;
		_hero.HurtBoxComponent.Invulnerable = false;
		_hero.InputComponent.DeviceEnabled = false;
		if (trial.Bot != null)
		{
			if (trial.Class != null) Wield(harness.Items, trial.Weapon);
			if (!harness.Hero.UpgradeToMatchFloor()) throw new InvalidOperationException("the hero could not be fitted to the floor");
			_hero.ManaComponent.CurrentMana = _hero.Stats.MaxMana * trial.Mana;
			if (trial.Class == null) _hero.Stats.BaseArmor -= _hero.Stats.Armor;
			_arena.AddChild(_bot = new HeroBot(_hero, trial.Bot, Nearest, room, trial.Seed)
			{ PlaysClass = trial.Class != null, UsesClassMove = trial.Class != null && trial.ClassMove });
			return scenes;
		}
		// Through the hero's sheet, which writes its health and armor to the components on every change.
		_hero.Stats.BaseMaxHealth = HeroHealth;
		_hero.Stats.Health = _hero.Stats.MaxHealth;
		_hero.Stats.BaseArmor -= _hero.Stats.Armor;
		if (_hero.HealthComponent.CurrentHealth < HeroHealth || _hero.HurtBoxComponent.Armor != 0)
			throw new InvalidOperationException($"the hero has {_hero.HealthComponent.CurrentHealth} health and {_hero.HurtBoxComponent.Armor} armor");
		return scenes;
	}

	/// <summary>
	/// Walls in a square room of <paramref name="size"/> metres ahead of the hero, who starts at the arena's middle facing -Z.
	/// Goes before the arena enters the tree, whose navigation reads its walls as it starts.
	/// </summary>
	private Rect2 WallIn(float size)
	{
		const float thickness = 1, height = 4;
		var room = new Rect2(-size / 2, Entrance - size, size, size);
		Vector2 middle = room.GetCenter();
		foreach (Vector2 side in new[] { Vector2.Up, Vector2.Down, Vector2.Left, Vector2.Right })
		{
			Vector2 at = middle + side * (size + thickness) / 2;
			float along = size + 2 * thickness;
			var wall = new StaticBody3D { Position = new Vector3(at.X, height / 2, at.Y), CollisionLayer = CollisionOutlines.WallLayer, CollisionMask = 0 };
			wall.AddChild(new CollisionShape3D { Shape = new BoxShape3D
				{ Size = side.X == 0 ? new Vector3(along, height, thickness) : new Vector3(thickness, height, along) } });
			_arena.AddChild(wall);
		}
		return room;
	}

	/// <summary>Puts a <paramref name="path"/> weapon in the hero's hand; a wand or staff gets the crystal the class starts with.</summary>
	private void Wield(ItemSpawnTool items, string path)
	{
		SpellCrystal crystal = _hero.Inventory.Items.Select(entry => entry.Item).OfType<MagicStaff>().FirstOrDefault()?.Crystal;
		var weapon = ItemFactory.Create(ResourceLoader.Load<Weapon>(path));
		if (weapon is MagicStaff staff) staff.Crystal = crystal;
		if (!items.Give(weapon, equip: true) || _hero.Inventory.EquippedWeapon != weapon)
			throw new InvalidOperationException($"the hero could not wield {path}");
	}

	/// <summary>
	/// Advances the fight, the hero turning to the nearest monster and, if asked, walking up to it, which draws out the
	/// close moves of one that keeps its distance.
	/// </summary>
	private async Task Ticks(int count, bool approach = false)
	{
		for (int i = 0; i < count; i++)
		{
			await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
			if (_bot != null) continue;
			if (_hero == null || !IsInstanceValid(_hero)) continue;
			Vector3 walk = Vector3.Zero;
			if (Nearest() is { } monster && (monster.GlobalPosition - _hero.GlobalPosition).TryNormalizeHorizontal(out Vector3 toward))
			{
				_hero.MovementComponent.SetLookAtDirection(toward);
				if (approach && monster.GlobalPosition.HorizontalDistanceTo(_hero.GlobalPosition) > Reach) walk = toward;
			}
			_hero.InputComponent.InputDirection = walk;
			_hero.MovementComponent.SetInputDirection(walk);
		}
	}

	private static bool Lives(EnemyBase monster) => IsInstanceValid(monster) && !monster.IsDead;

	/// <summary>The nearest of the party that can be hurt. Summons do not count: a hero who chases them never reaches their master.</summary>
	private EnemyBase Nearest() => _party.Where(monster => Lives(monster) && !monster.HurtBoxComponent.Invulnerable)
		.MinBy(monster => monster.GlobalPosition.DistanceSquaredTo(_hero.GlobalPosition));

	/// <summary>
	/// Lands the stand-in hero's blow on the nearest of the party. The monster's armor counts; the blow sets
	/// off no flinch, stagger or guard, so it changes how long the monster lives and nothing else.
	/// </summary>
	private void Strike(float hit)
	{
		if (Nearest() is not { } monster) return;
		monster.HurtBoxComponent.ResolveDamage(new DamageContext
		{
			SourceNode = this, OwnerNode = _hero, Credit = DamageCredit.Of(_hero), Faction = DamageSourceFlags.Player, Amount = hit,
			IncomingDirection = _hero.GlobalPosition.DirectionTo(monster.GlobalPosition),
			DeliveryKind = DamageDeliveryKind.AreaImpact, SuppressHitReaction = true,
		});
	}
}