namespace RogueGauntlet.Tests;

using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Observable audio requests from production execution, handoff, monster actions and resolved movement.</summary>
[TestSuite, RequireGodotRuntime]
public partial class CombatAudioTest
{
	private static SoundCueProfile Cue(string name) => TestFactories.Load<SoundCueProfile>($"res://scenes/audio/sound_cue_profiles/{name}.tres");

	/// <summary>Records presentation requests without relying on an installed audio device.</summary>
	private partial class ProbeSpell : Node, ICombatSpell
	{
		public string DisplayName => "Audio probe";
		public int LevelCount => 1;
		public bool Succeeds { get; set; }
		public Action OnCast { get; set; }
		public int Calls { get; private set; }
		public IEnumerable<DescriptionLine> DescribeLevel(in SpellPower power) => [];
		public bool CanCast(in SpellCastContext context) => true;
		public bool Cast(in SpellCastContext context, RandomNumberGenerator random)
		{
			Calls++;
			OnCast?.Invoke();
			return Succeeds;
		}
		public void Cancel() { }
	}

	/// <summary>A combat-only actor deliberately has no movement, gate or visual capability.</summary>
	private static (CharacterBody3D Actor, AttackController Attack) CombatOnlyActor(Node world)
	{
		var actor = new CharacterBody3D { Name = "CombatOnlyActor" };
		var detector = new MeleeHitDetector();
		var attack = new AttackController { MeleeDetector = detector, EffectsEnabled = false,
			DefaultMeleeContact = TestFactories.Load<MeleeAttackProfile>("res://scenes/attacks/melee_profiles/slash_1h.tres") };
		actor.AddChild(detector);
		actor.AddChild(attack);
		actor.AddChild(new ActorAudioComponent { Actor = actor, Attack = attack });
		world.AddChild(actor);
		return (actor, attack);
	}

	[TestCase]
	public async Task AFrozenEnemysCrystalsBreakApartWhenItDies()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		var orc = TestFactories.SpawnHarnessMonster(harness, "res://scenes/enemies/orc/orc_warrior.tscn");
		using var sounds = new CueLog(null);
		var host = orc.GetChildren().OfType<WorldEffectHost>().Single();
		host.SetSustained(this, TestFactories.Load<WorldEffectDefinition>("res://scenes/effects/world/frozen/frozen.tres"), true, 42);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var ice = host.FindChildren("*", owned: false).OfType<FrozenEffect>().Single();

		orc.HealthComponent.TakeDamage(orc.HealthComponent.MaxHealth * 10);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(GodotObject.IsInstanceValid(ice) && ice.IsVisibleInTree() && ice.IsEnding).IsTrue();
		AssertInt(sounds.Count(Cue("ice_shatter"))).IsEqual(1);
	}

	[TestCase]
	public async Task TheHeroCriesOutAtTrapSteelHeavyBlowsAndDeathOnly()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		var hero = harness.Player;
		SoundCueProfile ouch = Cue("hero_ouch"), strain = Cue("hero_strain"), death = Cue("hero_death");
		using var sounds = new CueLog(null);
		void Strike(DamageSourceFlags from, DamageDeliveryKind delivery, float poise) => hero.HurtBoxComponent.ResolveDamage(new DamageContext
		{
			Amount = 1, Faction = from, DeliveryKind = delivery, PoiseDamage = poise, IncomingDirection = Vector3.Back,
		});
		void Expect(int ouches, int strains, int deaths) =>
			AssertThat((sounds.Count(ouch, hero), sounds.Count(strain, hero), sounds.Count(death, hero))).IsEqual((ouches, strains, deaths));

		Strike(DamageSourceFlags.Enemy, DamageDeliveryKind.DirectMelee, 0);
		Strike(DamageSourceFlags.Trap, DamageDeliveryKind.Projectile, 0);
		Expect(0, 0, 0);
		Strike(DamageSourceFlags.Trap, DamageDeliveryKind.Hazard, 0);
		Expect(1, 0, 0);
		Strike(DamageSourceFlags.Enemy, DamageDeliveryKind.DirectMelee, 10000);
		Expect(1, 1, 0);
		hero.HealthComponent.TakeDamage(hero.HealthComponent.MaxHealth * 10);
		Expect(1, 1, 1);
	}

	[TestCase]
	public void OnlyALockedDoorSoundsItsLock()
	{
		var scene = TestFactories.Load<PackedScene>("res://scenes/props/door.tscn");
		var key = TestFactories.Load<KeyItem>("res://scenes/items/keys/key/key_gold_treasury.tres");
		var unlock = Cue("unlock");
		var actor = TestFactories.AddToSceneTree(new CharacterBody3D { Position = new Vector3(0, 0, -1) });
		var execution = new ActorInteractionComponent { Actor = actor };
		actor.AddChild(execution);
		var inventory = new Inventory();
		inventory.AddItem(key, 1);
		var context = new ActorInteractionContext(actor, new ActorCapabilities { CanOpenDoors = true }, inventory);
		using var sounds = new CueLog(null);
		foreach (bool locked in new[] { true, false })
		{
			var door = scene.Instantiate<Door>();
			TestFactories.AddToSceneTree(door);
			if (locked) door.Lock.Initialize(new DoorLockDefinition { RequiredKey = key, Methods = [new KeyUnlockMethod()] });
			var offer = door.GetNode<InteractiveComponent>("InteractiveComponent").GetOffer(context);
			AssertBool(execution.TryBegin(offer, context) == InteractionRequestResult.Success).IsTrue();
			execution._PhysicsProcess(10);
			AssertBool(door.IsOpen).IsTrue();
			AssertInt(sounds.Count(unlock, door)).IsEqual(locked ? 1 : 0);
			door.Free();
		}
	}

	[TestCase]
	public async Task OnlySolidBlowsClangOnArmor()
	{
		using var runner = TestFactories.LoadCombatHarness();
		await TestFactories.SettleCombatHarness(runner);
		var orc = TestFactories.SpawnHarnessMonster(await TestFactories.SettleCombatHarness(runner), "res://scenes/enemies/orc/orc_warrior.tscn");
		using var sounds = new CueLog(null);
		var armor = Cue("hit_armor");
		void Land(DamageDeliveryKind delivery, DamageElement element) => orc.HurtBoxComponent.ResolveDamage(new DamageContext
		{
			Amount = 1, Faction = DamageSourceFlags.Player, DeliveryKind = delivery, Element = element, SuppressHitReaction = true,
		});

		Land(DamageDeliveryKind.Status, DamageElement.Fire);
		Land(DamageDeliveryKind.Status, DamageElement.None);
		Land(DamageDeliveryKind.AreaImpact, DamageElement.Fire);
		AssertInt(sounds.Count(armor)).IsEqual(0);
		Land(DamageDeliveryKind.DirectMelee, DamageElement.None);
		AssertInt(sounds.Count(armor)).IsEqual(1);
	}

	[TestCase]
	public async Task MissedMeleeSoundsOnceAcrossCancellationSkippedIntervalsAndReentry()
	{
		using var runner = TestFactories.LoadCombatHarness();
		await TestFactories.SettleCombatHarness(runner);
		var (actor, attack) = CombatOnlyActor(runner.Scene());
		using var sounds = new CueLog(actor);
		var windUp = TestFactories.Load<SoundCueProfile>("res://scenes/enemies/forsaken_warden/sounds/warden_windup.tres");
		var release = Cue("attack_release");
		var voice = Cue("curse");
		var definition = new AttackDefinition { HitWindowStart = .03f, HitWindowEnd = .06f, WindUpCue = windUp, ReleaseCue = release };
		AssertBool(attack.TryPrepareAttack(definition, "", .15, out var prepared)).IsTrue();
		prepared = prepared with { VoiceCue = voice };
		AssertBool(attack.StartAttack(prepared, new(1, 1, 0), 0)).IsTrue();
		AssertBool(attack.StartAttack(prepared, new(1, 1, 0), 0)).IsFalse();
		attack.CancelAttack();
		AssertInt(sounds.Count(windUp, actor)).IsEqual(1);
		AssertInt(sounds.Count(release, actor)).IsEqual(0);

		AssertBool(attack.StartAttack(prepared, new(1, 1, 0), 0)).IsTrue();
		attack._PhysicsProcess(.2); // Skip the whole contact window and completion in one tick.
		AssertInt(sounds.Count(release, actor)).IsEqual(1);
		AssertInt(sounds.Contacts).IsEqual(0);
		runner.Scene().RemoveChild(actor);
		runner.Scene().AddChild(actor);
		AssertBool(attack.StartAttack(prepared, new(1, 1, 0), 0)).IsTrue();
		attack._PhysicsProcess(.04);
		attack._PhysicsProcess(.2);
		AssertInt(sounds.Count(release, actor)).IsEqual(2);
		AssertInt(sounds.Count(voice, actor)).IsEqual(3);
	}

	[TestCase]
	public async Task ASwingWithALeadSoundsOnceBeforeItsContact()
	{
		using var runner = TestFactories.LoadCombatHarness();
		await TestFactories.SettleCombatHarness(runner);
		var (actor, attack) = CombatOnlyActor(runner.Scene());
		using var sounds = new CueLog(actor);
		var release = Cue("claw_swipe");
		var definition = new AttackDefinition { HitWindowStart = .3f, HitWindowEnd = .35f, ReleaseCue = release, ReleaseCueLead = .1f };
		AssertBool(attack.TryPrepareAttack(definition, "", .5, out var prepared)).IsTrue();
		AssertBool(attack.StartAttack(prepared, new(1, 1, 0), 0)).IsTrue();
		attack._PhysicsProcess(.15);
		AssertInt(sounds.Count(release, actor)).IsEqual(0);
		attack._PhysicsProcess(.08);
		AssertInt(sounds.Count(release, actor)).IsEqual(1);
		attack._PhysicsProcess(.1);
		AssertInt(sounds.Count(release, actor)).IsEqual(1);
	}

	[TestCase(0)] // Release revalidation rejects without calling the spell.
	[TestCase(1)] // Cast itself fizzles.
	[TestCase(2)] // Successful cast.
	[TestCase(3)] // Successful instant contact interrupts its caster synchronously.
	public async Task SpellReleaseReportsOnlyCommittedCastsAndRetainsTheirSnapshot(int scenario)
	{
		using var runner = TestFactories.LoadCombatHarness();
		await TestFactories.SettleCombatHarness(runner);
		var (actor, attack) = CombatOnlyActor(runner.Scene());
		using var sounds = new CueLog(actor);
		var cue = Cue("cast_arcane");
		var spell = new ProbeSpell { Succeeds = scenario >= 2, OnCast = scenario == 3 ? attack.CancelAttack : null };
		actor.AddChild(spell);
		var caster = new SpellCaster();
		actor.AddChild(caster);
		var context = TestFactories.CastContext(actor, new SpellPower(1, new(1, 1, 0)));
		var definition = new AttackDefinition { IsRanged = true, HitWindowStart = .02f, HitWindowEnd = .04f, ReleaseCue = cue };
		var prepared = new PreparedAttack(definition, null, .1, Spell: new SpellRelease(caster, new SpellDefinition { Cast = definition }, spell, context, _ => scenario != 0));
		AssertBool(attack.StartAttack(prepared, new(1, 1, 0), 0)).IsTrue();
		attack._PhysicsProcess(.03);
		attack._PhysicsProcess(.2);
		AssertInt(spell.Calls).IsEqual(scenario == 0 ? 0 : 1);
		AssertInt(sounds.Count(cue, actor)).IsEqual(scenario >= 2 ? 1 : 0);
	}

	private static MagicStaff Wand(SoundCueProfile release)
	{
		var wand = (MagicStaff)ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/weapons/wand.tres"));
		var crystal = SpellCrystal.Carrying(wand.Crystals, "res://scenes/magic/spells/frost_nova.tres");
		var spell = (SpellDefinition)crystal.Spell.Duplicate();
		spell.Cast = (AttackDefinition)spell.Cast.Duplicate();
		spell.Cast.ReleaseCue = null;
		wand.Crystal = (SpellCrystal)crystal.Duplicate();
		wand.Crystal.Spell = spell;
		wand.SecondaryReleaseCue = release;
		return wand;
	}

	[AfterTest]
	public void ResetOffhandWands() => Inventory.AllowsOffhandWands = false;

	[TestCase]
	public void ASpottedTrapSoundsItsRevealButARestoredOneDoesNot()
	{
		var scene = TestFactories.Load<PackedScene>("res://scenes/props/traps/pressure_plate_spikes.tscn");
		var spotted = TestFactories.AddToSceneTree(scene.Instantiate<PressurePlate>());
		var restored = TestFactories.AddToSceneTree(scene.Instantiate<PressurePlate>());
		using var spottedSounds = new CueLog(spotted.DiscoveryEffect);
		using var restoredSounds = new CueLog(restored.DiscoveryEffect);
		spotted.Reveal();
		restored.RestoreDiscovered(true);
		AssertInt(spottedSounds.Count(Cue("reveal_trap"), spotted.DiscoveryEffect)).IsEqual(1);
		AssertInt(restoredSounds.Count(Cue("reveal_trap"), restored.DiscoveryEffect)).IsEqual(0);
		spotted.QueueFree();
		restored.QueueFree();
	}

	/// <summary>The rocks stand ready from the moment the floor loads, long before anything breaks out of them.</summary>
	[TestCase]
	public async Task ARockBurstSoundsWhenItBurstsAndNotWhenItLoads()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var burst = TestFactories.Load<PackedScene>("res://scenes/props/bosses/rock_burst.tscn").Instantiate<RockBurst>();
		using var sounds = new CueLog(burst);
		harness.AddChild(burst);
		await runner.SimulateFrames(5);
		AssertInt(sounds.Count(burst.BurstCue)).IsEqual(0);
		burst.Play();
		AssertInt(sounds.Count(burst.BurstCue, burst)).IsEqual(1);
	}

	/// <summary>
	/// A pause holds what was sounding, except from what a cutscene keeps moving, and what is asked for during it is heard at
	/// once: the menu equips items while the game stands still.
	/// </summary>
	[TestCase]
	public async Task APauseHoldsSoundsButNotThoseOfWhatStillMovesOrOfTheMenu()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var cue = TestFactories.Load<SoundCueProfile>("res://scenes/enemies/forsaken_warden/sounds/dust_stir.tres");
		var asked = Cue("equip");
		var moving = new Node3D();
		var held = new Node3D();
		harness.AddChild(moving);
		harness.AddChild(held);
		held.GlobalPosition = moving.GlobalPosition = harness.GetViewport().GetAudioListener3D().GlobalPosition;
		var audio = GameSession.Instance.GetNode<AudioController>("AudioController");
		int Heard(SoundCueProfile sound) => audio.WorldVoicesRoot.GetChildren().OfType<WorldSound>()
			.Count(voice => voice.Stream != null && sound.Variants.Contains(voice.Stream) && voice.CanProcess());
		// World sounds only play for the running scene, which the test runner does not set.
		var tree = harness.GetTree();
		var running = tree.CurrentScene;
		tree.CurrentScene = runner.Scene();
		try
		{
			cue.EmitFrom(held);
			cue.EmitFrom(moving);
			AssertInt(Heard(cue)).IsEqual(2);
			// As a cutscene does it: the pause first, then what runs on through it.
			tree.Paused = true;
			SignalBus.EmitGamePaused(true);
			moving.ProcessMode = Node.ProcessModeEnum.Always;
			await TestFactories.AwaitPhysicsFrames(runner, 1);
			AssertInt(Heard(cue)).IsEqual(1);
			asked.EmitFrom(held);
			AssertInt(Heard(asked)).IsEqual(1);
		}
		finally
		{
			tree.Paused = false;
			SignalBus.EmitGamePaused(false);
			audio.StopWorldSounds();
			tree.CurrentScene = running;
		}
	}

	/// <summary>A pack's steps share one wait, and each further blast of a volley starts quieter than the one before.</summary>
	[TestCase]
	public async Task CrowdsPatterAndFurtherBlastsRecede()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		SoundCueProfile steps = Cue("step_claws"), blast = Cue("fire_blast");
		var audio = GameSession.Instance.GetNode<AudioController>("AudioController");
		Vector3 near = harness.GetViewport().GetAudioListener3D().GlobalPosition + Vector3.Right * 3;
		Node3D[] pack = [new(), new(), new()];
		foreach (var member in pack)
		{
			harness.AddChild(member);
			member.GlobalPosition = near;
		}
		WorldSound[] Heard(SoundCueProfile sound) => audio.WorldVoicesRoot.GetChildren().OfType<WorldSound>()
			.Where(voice => voice.Stream != null && sound.Variants.Contains(voice.Stream)).ToArray();
		// World sounds only play for the running scene, which the test runner does not set.
		var tree = harness.GetTree();
		var running = tree.CurrentScene;
		tree.CurrentScene = runner.Scene();
		try
		{
			audio.StopWorldSounds();
			foreach (var member in pack)
			{
				steps.EmitFrom(member);
				blast.EmitFrom(member);
			}
			AssertInt(Heard(steps).Length).IsEqual(1);
			float[] loudness = Heard(blast).Select(voice => voice.VolumeDb).Distinct().ToArray();
			AssertInt(loudness.Length).IsEqual(pack.Length);
			AssertFloat(loudness.Max()).IsEqualApprox(blast.GainDb, .01);
		}
		finally
		{
			audio.StopWorldSounds();
			tree.CurrentScene = running;
		}
	}

	/// <summary>The Minotaur's slam in a fight sounds like the one that ends his entrance.</summary>
	[TestCase]
	public async Task AMinotaursSmashSlamsTheGroundEvenWhenItMisses()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var minotaur = TestFactories.SpawnHarnessMonster(harness, "res://scenes/enemies/minotaur/minotaur.tscn");
		var slam = TestFactories.Load<GroundImpact>("res://scenes/effects/ground_impacts/entrance.tres").Cue;
		var smash = TestFactories.Load<AttackAnimationProfile>("res://scenes/attacks/animation_profiles/minotaur.tres").Bindings
			.Single(binding => binding.Style == "smash");
		using var sounds = new CueLog(minotaur);
		smash.Ground.Play(minotaur, minotaur.GlobalPosition, smash.GroundRadius);
		AssertInt(sounds.Count(slam, minotaur)).IsEqual(1);
	}

	[TestCase]
	public async Task EitherHandUsesItsOwnFocusAndRecoveryHandoffNeverReplaysTheOldRelease()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var player = harness.Player;
		player.InputController.SetPhysicsProcess(false);
		Inventory.AllowsOffhandWands = true;
		player.Stats.BaseMaxMana = 200;
		player.ManaComponent.CurrentMana = 200;
		var mainCue = Cue("cast_arcane");
		var offCue = Cue("cast_dark");
		var main = Wand(mainCue);
		var off = Wand(offCue);
		TestFactories.EquipItem(player, main, EquipmentSlot.WeaponHand);
		TestFactories.EquipItem(player, off, EquipmentSlot.ShieldHand);
		using var sounds = new CueLog(player);
		AssertBool(player.ActionManager.TryPerformClassAction()).IsTrue();
		AssertBool(player.ActionManager.TryPerformSecondary()).IsFalse();
		await TestFactories.AwaitPhysicsUntil(runner, () => player.AttackController.Phase == ActorActionPhase.Recovery);
		AssertInt(sounds.Count(offCue, player)).IsEqual(1);
		AssertBool(player.ActionManager.TryPerformSecondary()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.AttackController.IsAttacking);
		AssertInt(sounds.Count(mainCue, player)).IsEqual(1);
		AssertInt(sounds.Count(offCue, player)).IsEqual(1);
		AssertObject(main.BoundSpell.Cast.ReleaseCue).IsNull();
		AssertObject(off.BoundSpell.Cast.ReleaseCue).IsNull();
	}

	[TestCase(false)]
	[TestCase(true)]
	public async Task PairedMeleeAndStaggeredMissilesHaveOneReleasePerExecution(bool missiles)
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var player = harness.Player;
		player.InputController.SetPhysicsProcess(false);
		player.MovementComponent.SetPhysicsProcess(false);
		player.MovementComponent.FaceDirection(Vector3.Forward);
		var target = (CombatPracticeTarget)harness.PracticeTarget;
		target.GlobalPosition = player.GlobalPosition + Vector3.Forward * 1.3f;
		target.ResetPhysicsInterpolation();
		var main = missiles ? (Weapon)Wand(Cue("cast_arcane"))
			: (Weapon)ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/weapons/shortsword.tres"));
		TestFactories.EquipItem(player, main, EquipmentSlot.WeaponHand);
		if (!missiles) TestFactories.EquipItem(player, ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/weapons/shortsword.tres")), EquipmentSlot.ShieldHand);
		using var sounds = new CueLog(player);
		AssertBool(player.ActionManager.TryPerformPrimary()).IsTrue();
		if (!missiles) AssertString(player.AttackController.CurrentStyle).StartsWith("dualwield.");
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.AttackController.IsAttacking);
		// A missile leaves with the sound of its element, here the ice of the wand's crystal, instead of the weapon's own.
		AssertInt(sounds.Count(missiles ? Cue("cast_ice") : main.PrimaryReleaseCue, player)).IsEqual(1);
		if (!missiles) AssertInt(sounds.Contacts).IsEqual(1);
	}

	[TestCase]
	public async Task DeathCoilLayersOneActionVoiceAndOneReleaseWhileTracking()
	{
		var (runner, harness, mage) = await TestFactories.StageHarnessMonster(TestFactories.MageScene, 7, ai: false);
		using var scope = runner;
		var action = (MonsterAttackAction)mage.Definition.Behavior.Combat.PrimaryOffense;
		using var sounds = new CueLog(mage);
		var context = TestFactories.EnemyContextFor(mage, harness.Player);
		AssertObject(action.TryStart(context, harness.Player, out _)).IsEqual(ActorActionRequestResult.Success);
		await runner.SimulateFrames(2);
		AssertInt(sounds.Count(action.Attack.ReleaseCue, mage)).IsEqual(0);
		await TestFactories.AwaitPhysicsUntil(runner, () => !mage.AttackController.IsAttacking, 3);
		AssertInt(sounds.Count(action.Attack.ReleaseCue, mage)).IsEqual(1);
	}

	[TestCase(false)]
	[TestCase(true)]
	public async Task RaiseMinionSoundsOnlyOnRelease(bool interrupt)
	{
		var (runner, harness, mage) = await TestFactories.StageHarnessMonster(TestFactories.MageScene, 7, ai: false);
		using var scope = runner;
		var action = mage.Definition.Behavior.Combat.Actions.OfType<MonsterSpellAction>().Single(a => a.ResourceName == "Raise Minion");
		using var sounds = new CueLog(mage);
		var context = TestFactories.EnemyContextFor(mage, harness.Player);
		AssertObject(action.TryStart(context, harness.Player, out _)).IsEqual(ActorActionRequestResult.Success);
		if (interrupt) mage.AttackController.CancelAttack();
		await TestFactories.AwaitPhysicsUntil(runner, () => !mage.AttackController.IsAttacking, 3);
		AssertInt(sounds.Count(action.Spell.Cast.ReleaseCue, mage)).IsEqual(interrupt ? 0 : 1);
	}

	[TestCase(0)] // Canceled during wind-up.
	[TestCase(1)] // An accepted dash with no resolved displacement.
	[TestCase(2)] // Normal travel.
	public async Task DashAudioWaitsForMovementAndDoesNotRepeat(int scenario)
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		var vampire = TestFactories.SpawnHarnessMonster(harness, "res://scenes/enemies/vampire_overlord/vampire_overlord.tscn", 6);
		await runner.SimulateFrames(3);
		var cue = Cue("rush");
		using var sounds = new CueLog(vampire);
		var profile = new DashProfile { Style = "vampire.retreat", WindUpDuration = .1f, Distance = 2, TravelDuration = .4f, RecoveryDuration = 0, TravelCue = cue };
		AssertObject(vampire.DashComponent.TryDash(profile, Vector3.Right, out var execution)).IsEqual(ActorActionRequestResult.Success);
		AssertInt(sounds.Count(cue, vampire)).IsEqual(0);
		if (scenario == 0) vampire.DashComponent.Cancel();
		if (scenario == 1) vampire.MovementComponent.SetPhysicsProcess(false);
		await TestFactories.AwaitPhysicsUntil(runner, () => !vampire.DashComponent.IsRunning(execution), 2);
		await runner.SimulateFrames(3);
		AssertInt(sounds.Count(cue, vampire)).IsEqual(scenario == 2 ? 1 : 0);
	}

	[TestCase]
	public async Task AChasingMonsterIsHeardByItsOwnFootfall()
	{
		var (runner, harness, warden) = await TestFactories.StageHarnessMonster("res://scenes/enemies/forsaken_warden/forsaken_warden.tscn", 9, ai: false);
		using var scope = runner;
		using var sounds = new CueLog(warden);
		var step = Cue("step_plate");
		await TestFactories.AwaitPhysicsSeconds(runner, .5f);
		AssertInt(sounds.Count(step, warden)).IsEqual(0);
		warden.EnemyBehaviorComponent.AIEnabled = true;
		await TestFactories.AwaitPhysicsUntil(runner, () => sounds.Count(step, warden) >= 2, 8);
	}

	[TestCase]
	public async Task ALevelUpSoundsOnceAndSilentlyRestoredEffectsDoNot()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		using var sounds = new CueLog(harness.Player);
		harness.Player.Stats.LevelUp();
		await runner.SimulateFrames(3);
		AssertInt(sounds.Count(Cue("level_up"))).IsEqual(1);

		var definition = TestFactories.Load<WorldEffectDefinition>("res://scenes/effects/world/rage/rage.tres");
		harness.Player.WorldEffects.SetSustained(this, definition, true, 1, immediate: true);
		AssertInt(sounds.Count(definition.StartCue)).IsEqual(0);
		harness.Player.WorldEffects.SetSustained(this, definition, false, 1, immediate: true);
		harness.Player.WorldEffects.SetSustained(harness, definition, true, 1);
		AssertInt(sounds.Count(definition.StartCue)).IsEqual(1);
	}

	[TestCase]
	public async Task APooledBlastSoundsOncePerSpawn()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		using var sounds = new CueLog(harness.Player);
		var scene = TestFactories.Load<PackedScene>("res://scenes/magic/water/ice_impact.tscn");
		for (int spawn = 1; spawn <= 2; spawn++)
		{
			var blast = ScenePool.Spawn<Node3D>(scene, harness);
			await runner.SimulateFrames(4);
			AssertInt(sounds.Count(Cue("ice_burst"))).IsEqual(spawn);
			if (GodotObject.IsInstanceValid(blast)) ScenePool.Despawn(blast);
			await runner.SimulateFrames(2);
		}
	}

	[TestCase]
	public void AuthoredCuesAndWeaponReferencesLoadThroughTheGuardedResourcePath()
	{
		// Keep the managed wrappers alive as well as the engine's native cache while walking shared references.
		var retained = new List<Resource>();
		foreach (string path in ResourceFiles.Under("res://scenes/audio/sound_cue_profiles", ".tres")
			.Concat(ResourceFiles.Under("res://scenes/enemies", ".tres").Where(path => path.Contains("/sounds/"))))
		{
			var cue = TestFactories.Load<SoundCueProfile>(path);
			AssertBool(cue.Validate(out string error)).OverrideFailureMessage($"{path}: {error}").IsTrue();
			retained.Add(cue);
		}
		foreach (string path in ResourceFiles.Under("res://scenes/items/weapons", ".tres"))
		{
			var resource = TestFactories.Load<Resource>(path);
			retained.Add(resource);
			if (resource is not Weapon weapon) continue;
			foreach (var cue in new[] { weapon.PrimaryReleaseCue, weapon.SecondaryReleaseCue })
				if (cue != null) AssertBool(cue.Validate(out string error)).OverrideFailureMessage($"{path}: {error}").IsTrue();
		}
		foreach (string path in new[] { "res://scenes/audio/audio_controller.tscn", "res://scenes/debug/audio/audio_harness.tscn",
			"res://scenes/main/camera/game_camera.tscn", "res://scenes/menu/main_menu.tscn", "res://scenes/ui/menu/run_menu.tscn" })
			retained.Add(TestFactories.Load<PackedScene>(path));
		GC.KeepAlive(retained);
	}

	/// <summary>The opening plays its own music from the title until a floor loads, skipped or not, and a sequence without music plays over silence.</summary>
	[TestCase]
	public async Task StorySequencesChooseTheMusicUnderTheNarration()
	{
		using var runner = TestFactories.LoadScene("res://scenes/cutscenes/cutscene_player.tscn");
		var cutscene = (CutscenePlayer)runner.Scene();
		var music = GameSession.Instance.GetNode<MusicController>("AudioController/MusicController");
		SignalBus.EmitMainMenuEntered();
		AssertString(music.CurrentContext).IsEqual("Menu");

		cutscene.Start(cutscene.OpeningSequence, null);
		AssertObject(music.CurrentMusic).IsEqual(cutscene.OpeningSequence.Music);
		AssertString(cutscene.VoicePlayer.Bus.ToString()).IsEqual("Voice");
		cutscene.Skip();
		AssertObject(music.CurrentMusic).IsEqual(cutscene.OpeningSequence.Music);
		SignalBus.EmitLevelLoaded(null);
		AssertString(music.CurrentContext).IsEqual("Exploration");
		SignalBus.EmitMainMenuEntered();
		AssertString(music.CurrentContext).IsEqual("Menu");

		cutscene.Start(new CutsceneSequence { Beats = [new CutsceneBeat { Duration = 1 }] }, null);
		AssertString(music.CurrentContext).IsEqual("Silent");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
	}

	[TestCase]
	public async Task TitleAudioSettingsReturnToTheTitle()
	{
		using var runner = TestFactories.LoadScene("res://scenes/menu/main_menu.tscn");
		await runner.SimulateFrames(2);
		var menu = (MainMenu)runner.Scene();

		menu.AudioSettingsButton.EmitSignal(BaseButton.SignalName.Pressed);
		AssertBool(menu.AudioSettings.IsVisibleInTree()).IsTrue();
		AssertBool(menu.TitleScreen.IsVisibleInTree()).IsFalse();

		menu.AudioScreen.BackButton.EmitSignal(BaseButton.SignalName.Pressed);
		AssertBool(menu.AudioSettings.IsVisibleInTree()).IsFalse();
		AssertBool(menu.TitleScreen.IsVisibleInTree()).IsTrue();
		AssertBool(menu.AudioSettingsButton.HasFocus()).IsTrue();
	}

	/// <summary>Buttons a screen makes while it runs click like authored ones, once each, and not after they are gone.</summary>
	[TestCase]
	public async Task ButtonsAddedLaterClickOnce()
	{
		var screen = new Control();
		var row = new HBoxContainer();
		screen.AddChild(row);
		screen.AddChild(new UiAudioComponent { ButtonRoot = screen, PressedCue = TestFactories.Load<SoundCueProfile>("res://scenes/audio/sound_cue_profiles/ui_click.tres") });
		TestFactories.AddToSceneTree(screen);
		using var sounds = new CueLog();
		try
		{
			var button = new Button();
			var holder = new MarginContainer();
			holder.AddChild(button);
			row.AddChild(holder);
			button.EmitSignal(BaseButton.SignalName.Pressed);
			AssertInt(sounds.CountFrom(button)).IsEqual(1);

			row.RemoveChild(holder);
			button.EmitSignal(BaseButton.SignalName.Pressed);
			AssertInt(sounds.CountFrom(button)).IsEqual(1);
			row.AddChild(holder);
			button.EmitSignal(BaseButton.SignalName.Pressed);
			AssertInt(sounds.CountFrom(button)).IsEqual(2);
		}
		finally
		{
			screen.QueueFree();
		}
		await ((SceneTree)Engine.GetMainLoop()).ToSignal(Engine.GetMainLoop(), SceneTree.SignalName.ProcessFrame);
	}

	[TestCase]
	public async Task ClosingSystemAudioSettingsKeepsTheRunPaused()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		var menu = TestFactories.AddRunMenu(runner.Scene());
		var system = (SystemTab)menu.SystemTab;
		try
		{
			menu.Open(harness.Player, RunMenuPage.System);
			system.AudioSettingsButton.EmitSignal(BaseButton.SignalName.Pressed);
			AssertBool(system.AudioSettings.IsVisibleInTree()).IsTrue();

			menu._UnhandledInput(new InputEventAction { Action = "ui_cancel", Pressed = true });
			AssertBool(system.AudioSettings.IsVisibleInTree()).IsFalse();
			AssertBool(system.AudioSettingsButton.HasFocus()).IsTrue();
			AssertBool(menu.GetTree().Paused).IsTrue();

			// Android's Back leaves the settings too, instead of saving and quitting the run behind them.
			system.AudioSettingsButton.EmitSignal(BaseButton.SignalName.Pressed);
			menu.Notification((int)Node.NotificationWMGoBackRequest);
			AssertBool(system.AudioSettings.IsVisibleInTree()).IsFalse();
			AssertBool(menu.IsOpen && menu.GetTree().Paused).IsTrue();

			system.ResumeButton.EmitSignal(BaseButton.SignalName.Pressed);
			AssertBool(menu.IsOpen).IsFalse();
			AssertBool(menu.GetTree().Paused).IsFalse();
		}
		finally
		{
			menu.Close();
		}
	}

	[TestCase]
	public async Task SharedCameraListenerFollowsTheHeroAndViewWithoutMovingWhenZoomed()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		var rig = (GameCameraRig)runner.Scene().FindChild("GameCamera", true, false);
		rig.SetProcess(false);
		rig.Follow(harness.Player);
		AssertObject(rig.GetViewport().GetAudioListener3D()).IsSame(rig.AudioListener);
		Vector3 expected = harness.Player.GlobalPosition + Vector3.Up * rig.ListeningHeight;
		AssertFloat(rig.AudioListener.GlobalPosition.DistanceTo(expected)).IsLess(.001f);
		rig.PhantomCamera.GlobalBasis = new Basis(Vector3.Up, .5f) * rig.PhantomCamera.GlobalBasis;
		rig.Camera.Size *= 2;
		rig._Process(0);
		AssertFloat(rig.AudioListener.GlobalPosition.DistanceTo(expected)).IsLess(.001f);
		AssertFloat(rig.AudioListener.GlobalBasis.X.DistanceTo(rig.PhantomCamera.GlobalBasis.X)).IsLess(.001f);
	}
}