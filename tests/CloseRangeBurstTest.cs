namespace RogueGauntlet.Tests;

using System;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Monsters that punish a hero up close do it with an attack the hero sees coming and can step out of, whatever the hero
/// wields: the acid blob's spatter poisons and the Vigil Eye's flare paralyzes whoever stays in its ring.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class CloseRangeBurstTest
{
	private const string AcidBlobScene = "res://scenes/enemies/slime/acid_blob.tscn";
	private const string VigilEyeScene = "res://scenes/enemies/eye/vigil_eye.tscn";
	private const string Poisoned = "res://scenes/buffs/conditions/poisoned.tres";

	[TestCase]
	public async Task TheAcidBlobsSpatterPoisonsAHeroBesideItAndMissesOneWhoStepsOut()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var poisoned = TestFactories.Load<StatusCondition>(Poisoned);
		var buffs = harness.Player.BuffController;
		AssertBool(await Burst(runner, harness, AcidBlobScene, "blob.spatter", stepOut: true, () => buffs.HasCondition(poisoned)))
			.OverrideFailureMessage("the spatter poisoned a hero who stepped out of its ring").IsFalse();
		// The sidestep missed the burst. Walking back after it still exposes the hero to the pool.
		await TestFactories.AwaitPhysicsUntil(runner, () => buffs.HasCondition(poisoned), 1);
		float health = harness.Player.HealthComponent.CurrentHealth;
		await TestFactories.AwaitPhysicsUntil(runner, () => harness.Player.HealthComponent.CurrentHealth < health, 2);
		var pool = TestFactories.NearestPatch(harness, harness.Player.GlobalPosition);
		AssertObject(pool).IsNotNull();
		await TestFactories.AwaitPhysicsUntil(runner, () => !GodotObject.IsInstanceValid(pool) || !pool.IsPhysicsProcessing(), 6);
		buffs.ClearBuffs();
		await TestFactories.AwaitPhysicsSeconds(runner, .6f);
		AssertBool(buffs.HasCondition(poisoned)).IsFalse();
		AssertBool(await Burst(runner, harness, AcidBlobScene, "blob.spatter", stepOut: false, () => buffs.HasCondition(poisoned)))
			.OverrideFailureMessage("the spatter missed a hero standing beside the blob").IsTrue();
	}

	[TestCase]
	public async Task TheVigilEyesFlareParalyzesAHeroBesideItAndMissesOneWhoStepsOut()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var buffs = harness.Player.BuffController;
		AssertBool(await Burst(runner, harness, VigilEyeScene, "eye.flare", stepOut: true, () => buffs.HasState(ActorState.Stunned)))
			.OverrideFailureMessage("the flare paralyzed a hero who stepped out of its ring").IsFalse();
		AssertBool(await Burst(runner, harness, VigilEyeScene, "eye.flare", stepOut: false, () => buffs.HasState(ActorState.Stunned)))
			.OverrideFailureMessage("the flare missed a hero standing beside the eye").IsTrue();
		// Paralyzed, the hero cannot act until it wears off.
		AssertBool(harness.Player.ActionGate.IsStatusLocked).IsTrue();
		AssertBool(harness.ExecuteCommand("attack")).IsFalse();
	}

	/// <summary>
	/// Spawns a fresh monster from <paramref name="scene"/> 1.4 m ahead of the hero and has it attack, which must be its
	/// burst (<paramref name="style"/>). A hero who steps out is moved 5 m back a quarter second in, well inside the tell.
	/// Returns whether <paramref name="caught"/> holds once the burst has had time to land.
	/// </summary>
	private static async Task<bool> Burst(ISceneRunner runner, CombatHarness harness, string scene, string style, bool stepOut,
		Func<bool> caught)
	{
		var hero = harness.Player;
		hero.BuffController.ClearBuffs();
		var monster = TestFactories.SpawnHarnessMonster(harness, scene, 1.4f);
		TestFactories.FaceOff(harness, monster);
		AssertString(string.Join("; ", MonsterSceneValidator.Validate(monster))).IsEmpty();
		Vector3 start = hero.GlobalPosition;
		await TestFactories.AwaitPhysicsFrames(runner);

		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		AssertString(monster.AttackController.CurrentStyle).IsEqual(style);
		if (stepOut)
		{
			await TestFactories.AwaitPhysicsSeconds(runner, 0.25f);
			TestFactories.PlaceAt(hero, start + Vector3.Back * 5);
		}
		await TestFactories.AwaitPhysicsUntil(runner, () => caught() || !monster.AttackController.IsAttacking, 3);
		// The burst's wave reaches its edge a little after the cast ends.
		if (!caught()) await TestFactories.AwaitPhysicsSeconds(runner, 0.6f);
		bool result = caught();
		TestFactories.PlaceAt(hero, start);
		return result;
	}
}