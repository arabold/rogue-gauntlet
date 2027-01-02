namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>What a blow shows: the material it knocks out of the body, how hard it looks, and that nests answer blows and spells like monsters.</summary>
[TestSuite, RequireGodotRuntime]
public partial class HitImpactTest
{
	private static readonly string[] Nests = ["bone_nest", "bat_roost", "slime_vat"];

	[TestCase]
	public async Task OnlySolidBlowsSpillBlood()
	{
		var (runner, harness, orc) = await TestFactories.StageHarnessMonster("res://scenes/enemies/orc/orc_spearman.tscn", 3, ai: false);
		using var _ = runner;
		// Splats from an earlier suite may still be fading: only new ones count.
		var earlier = Splats(runner.Scene());
		int Left() => Splats(runner.Scene()).Except(earlier).Count();
		var strike = new DamageContext { Amount = 2, Faction = DamageSourceFlags.Player, OwnerNode = harness.Player, IncomingDirection = Vector3.Forward };

		orc.HurtBoxComponent.ResolveDamage(strike with { Element = DamageElement.Fire, DeliveryKind = DamageDeliveryKind.Projectile });
		orc.HurtBoxComponent.ResolveDamage(strike with { DeliveryKind = DamageDeliveryKind.Status });
		AssertInt(Left()).IsEqual(0);

		orc.HurtBoxComponent.ResolveDamage(strike with { DeliveryKind = DamageDeliveryKind.DirectMelee });
		AssertInt(Left()).IsEqual(1);
		// It fades on its own.
		await TestFactories.AwaitPhysicsUntil(runner, () => Left() == 0, 12);
	}

	[TestCase]
	public async Task AHeavierBlowLandsHarderOnTheSideItCameFrom()
	{
		var (runner, harness, orc) = await TestFactories.StageHarnessMonster("res://scenes/enemies/orc/orc_spearman.tscn", 3, ai: false);
		using var _ = runner;
		CombatContactFeedback last = default;
		void Record(in CombatContactFeedback feedback) => last = feedback;
		harness.SubscribeUntilExit(SignalBus.Instance, _ => SignalBus.CombatContactResolved += Record, _ => SignalBus.CombatContactResolved -= Record);
		Vector3 incoming = harness.Player.GlobalPosition.DirectionTo(orc.GlobalPosition).Horizontal().Normalized();
		var strike = new DamageContext { Faction = DamageSourceFlags.Player, OwnerNode = harness.Player, IncomingDirection = incoming,
			DeliveryKind = DamageDeliveryKind.DirectMelee };
		float health = orc.HealthComponent.MaxHealth;

		orc.HurtBoxComponent.ResolveDamage(strike with { Amount = health * .02f });
		float light = last.Weight;
		AssertFloat((last.Position - orc.GlobalPosition).Dot(incoming)).IsLess(-.1f);
		orc.HurtBoxComponent.ResolveDamage(strike with { Amount = health * .3f });
		AssertFloat(last.Weight).IsGreater(light);
		orc.HurtBoxComponent.ResolveDamage(strike with { Amount = health * 5 });
		AssertBool(last.Lethal).IsTrue();
		AssertFloat(last.Weight).IsGreater(light);
	}

	[TestCase]
	public async Task AnElementBurstsFromWhoeverItStrikes()
	{
		var (runner, harness, orc) = await TestFactories.StageHarnessMonster("res://scenes/enemies/orc/orc_spearman.tscn", 3, ai: false);
		using var _ = runner;
		int Bursts(string element) => HitImpactTest.Bursts(runner.Scene(), element).Count();
		var shot = new DamageContext { Amount = 2, IncomingDirection = Vector3.Forward, DeliveryKind = DamageDeliveryKind.Projectile };
		var fromHero = shot with { Faction = DamageSourceFlags.Player, OwnerNode = harness.Player };
		int fire = Bursts("fire"), ice = Bursts("ice"), arcane = Bursts("arcane"), blood = Bursts("blood");

		orc.HurtBoxComponent.ResolveDamage(fromHero with { Element = DamageElement.Fire, DeliveryKind = DamageDeliveryKind.Status });
		AssertInt(Bursts("fire")).IsEqual(fire);
		orc.HurtBoxComponent.ResolveDamage(fromHero with { Element = DamageElement.Fire });
		AssertInt(Bursts("fire")).IsEqual(fire + 1);
		harness.Player.HurtBoxComponent.ResolveDamage(shot with { Faction = DamageSourceFlags.Enemy, OwnerNode = orc, Element = DamageElement.Water });
		AssertInt(Bursts("ice")).IsEqual(ice + 1);
		// A magic shot that deals plain damage still bursts instead of bleeding.
		orc.HurtBoxComponent.ResolveDamage(fromHero with { MagicLook = DamageElement.Arcane });
		AssertInt(Bursts("arcane")).IsEqual(arcane + 1);
		AssertInt(Bursts("blood")).IsEqual(blood);
	}

	/// <summary>A shot a wall stops shows it: an element bursts, a bolt knocks chips loose, and a harder shot throws more.</summary>
	[TestCase]
	public async Task AShotBurstsOffTheWallThatStopsIt()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var root = runner.Scene();
		TestFactories.MovePracticeTargetAway(harness);
		root.AddChild(TestFactories.Box(new Vector3(6, 2, 0), new Vector3(1, 4, 12), CollisionOutlines.WallLayer));
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var bolt = TestFactories.Load<PackedScene>("res://scenes/attacks/projectile.tscn");
		var missile = TestFactories.Load<PackedScene>("res://scenes/magic/missile/magic_missile_fire.tscn");
		HitEffect[] Bursts(string kind) => HitImpactTest.Bursts(root, kind)
			.Where(effect => Mathf.Abs(effect.GlobalPosition.X - 5.4f) < .3f).OrderBy(effect => effect.GlobalPosition.Z).ToArray();
		var cast = new Node3D();
		root.AddChild(cast);
		void Shoot(PackedScene scene, float lane, float damage, DamageElement element)
		{
			var shot = scene.Instantiate<Projectile>();
			root.AddChild(shot);
			shot.Element = element;
			if (element != DamageElement.None) shot.EffectRoot = cast;
			shot.Initialize(new Vector3(3, 1.2f, lane), Vector3.Right, 16, 10, new AttackStats(damage, damage, 0), harness.Player, AttackDefenseTraits.None);
		}

		var knock = TestFactories.Load<SoundCueProfile>("res://scenes/audio/sound_cue_profiles/shot_wall.tres");
		using var sounds = new CueLog();
		Shoot(bolt, -4, 10, DamageElement.None);
		Shoot(bolt, -2, 150, DamageElement.None);
		Shoot(missile, 2, 10, DamageElement.Fire);
		await TestFactories.AwaitPhysicsUntil(runner, () => Bursts("wall_chips").Length == 2 && Bursts("fire").Length == 1, 1);

		// A spell's burst belongs to its cast, which clears it when cancelled.
		AssertObject(Bursts("fire")[0].GetParent()).IsSame(cast);
		var chips = Bursts("wall_chips");
		AssertFloat(chips[0].AmountRatio).IsLess(chips[1].AmountRatio);
		// Each bolt knocks on the wall; the missile is heard through its own impact.
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertInt(sounds.Count(knock)).IsEqual(2);
	}

	[TestCase]
	public async Task AKillingBlowThrowsTheBodyAway()
	{
		var (runner, harness, orc) = await TestFactories.StageHarnessMonster("res://scenes/enemies/orc/orc_spearman.tscn", 3, ai: false);
		using var _ = runner;
		Vector3 incoming = harness.Player.GlobalPosition.DirectionTo(orc.GlobalPosition).Horizontal().Normalized();
		var body = orc.GetNode<CombatVisualMotionComponent>("CombatVisualMotion").VisualOffsetRoot;
		Vector3 stood = body.GlobalPosition;

		orc.HurtBoxComponent.ResolveDamage(new DamageContext { Amount = orc.HealthComponent.MaxHealth * 2, Faction = DamageSourceFlags.Player,
			OwnerNode = harness.Player, IncomingDirection = incoming, DeliveryKind = DamageDeliveryKind.DirectMelee });
		await TestFactories.AwaitPhysicsSeconds(runner, .6f);

		// It stays where it was thrown, back on the floor.
		Vector3 thrown = body.GlobalPosition - stood;
		AssertFloat(thrown.Dot(incoming)).IsGreater(.4f);
		AssertFloat(thrown.Y).IsEqualApprox(0, .02f);
	}

	/// <summary>A struck body freezes for a moment without its animations starting over, which has a skeleton climb out of the ground again.</summary>
	[TestCase("minion"), TestCase("warrior"), TestCase("mage")]
	public async Task AStruckSkeletonNeverClimbsOutOfTheGroundAgain(string kind)
	{
		var (runner, harness, skeleton) = await TestFactories.StageHarnessMonster($"res://scenes/enemies/skeleton/skeleton_{kind}.tscn", 3, ai: false);
		using var _ = runner;
		var states = skeleton.EnemyBehaviorComponent.Locomotion.Get("parameters/playback").As<AnimationNodeStateMachinePlayback>();
		string State() => states.GetCurrentNode();
		await TestFactories.AwaitPhysicsUntil(runner, () => State() == "Idle", 5);
		var strike = new DamageContext { Faction = DamageSourceFlags.Player, OwnerNode = harness.Player, IncomingDirection = Vector3.Forward,
			DeliveryKind = DamageDeliveryKind.DirectMelee };

		foreach (float amount in new[] { .1f, 5 })
		{
			var seen = new System.Collections.Generic.List<string>();
			skeleton.HurtBoxComponent.ResolveDamage(strike with { Amount = skeleton.HealthComponent.MaxHealth * amount });
			if (amount < 1)
			{
				float held = states.GetCurrentPlayPosition();
				await TestFactories.AwaitPhysicsFrames(runner, 2);
				AssertFloat(states.GetCurrentPlayPosition()).OverrideFailureMessage("the blow must freeze the pose").IsEqual(held);
			}
			for (int frame = 0; frame < 45; frame++)
			{
				await TestFactories.AwaitPhysicsFrames(runner);
				if (seen.Count == 0 || seen[^1] != State()) seen.Add(State());
			}
			AssertArray(seen).OverrideFailureMessage($"a blow of {amount} of its health played {string.Join(" > ", seen)}").NotContains("Start", "Spawn");
			if (amount > 1) AssertArray(seen).Contains("Dying");
		}
	}

	[TestCase("Flash Freeze"), TestCase("Tremor"), TestCase("Chain Lightning")]
	public async Task AreaSpellsHitNests(string spell)
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		harness.Player.InputController.SetPhysicsProcess(false);
		harness.Player.MovementComponent.SetPhysicsProcess(false);
		harness.Player.GlobalPosition = Vector3.Zero;
		TestFactories.MovePracticeTargetAway(harness);
		Vector3 ahead = -harness.Player.GlobalBasis.Z;
		var nests = Nests.Select((name, i) =>
		{
			var nest = TestFactories.Load<PackedScene>($"res://scenes/levels/encounters/{name}.tscn").Instantiate<DestructibleNest>();
			nest.Position = ahead.Rotated(Vector3.Up, (i - 1) * 1.1f) * 3;
			runner.Scene().AddChild(nest);
			nest.SetProcess(false);
			return nest;
		}).ToList();
		await TestFactories.AwaitPhysicsFrames(runner, 3);

		AssertBool(TestFactories.CastSpell(harness, spell, 1)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => nests.All(nest => nest.HealthComponent.CurrentHealth < nest.HealthComponent.MaxHealth), 4);
	}

	private static System.Collections.Generic.IEnumerable<HitEffect> Bursts(Node scene, string kind) => scene.GetTree().Root
		.FindChildren("*", "GPUParticles3D", true, false).OfType<HitEffect>()
		.Where(effect => effect.IsVisibleInTree() && effect.SceneFilePath.EndsWith($"impact_{kind}.tscn"));

	private static System.Collections.Generic.List<FloorSplat> Splats(Node root) => root.GetTree().Root.FindChildren("*", "", true, false)
		.OfType<FloorSplat>().Where(splat => splat.IsVisibleInTree()).ToList();
}
