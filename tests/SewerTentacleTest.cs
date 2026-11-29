namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The sewer tentacle lies hidden in its pool, given away only by faint bubbles, until the hero comes to the bank; then
/// it erupts straight into a slam like a trap, leaving a quick hero only a moment to dodge, and afterwards stays up
/// and keeps striking from where it is rooted.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class SewerTentacleTest
{
	private const string Tentacle = "res://scenes/enemies/tentacle/sewer_tentacle.tscn";

	[TestCase]
	public async Task TentacleWaitsHiddenThenStrikesTheHeroAtTheBankAndKeepsStrikingFromItsPool()
	{
		var (runner, harness, tentacle) = await TestFactories.StageHarnessMonster(Tentacle, 7);
		using var _ = runner;
		var player = harness.Player;
		Vector3 root = tentacle.GlobalPosition;
		float health = player.HealthComponent.CurrentHealth;

		// Out of reach it stays submerged and out of sight, however long the hero lingers.
		await TestFactories.AwaitPhysicsSeconds(runner, 1.5f);
		AssertBool(tentacle.AmbushComponent.IsDormant).IsTrue();
		AssertBool(tentacle.IsConcealed).IsTrue();
		AssertBool(tentacle.AmbushComponent.Tell.Visible).IsTrue();
		AssertFloat(player.HealthComponent.CurrentHealth).IsEqual(health);

		// The hero steps up to the bank: it erupts into a slam at once, the bubbles gone, leaving only a moment to react.
		StandAt(player, root, 2.4f);
		await TestFactories.AwaitPhysicsUntil(runner, () => tentacle.AmbushComponent.IsAwake, 1);
		ulong woke = Engine.GetPhysicsFrames();
		AssertBool(tentacle.AmbushComponent.Tell.Visible).IsFalse();
		await TestFactories.AwaitPhysicsUntil(runner, () => player.HealthComponent.CurrentHealth < health, 2);
		float reaction = (Engine.GetPhysicsFrames() - woke) / (float)Engine.PhysicsTicksPerSecond;
		AssertFloat(reaction).OverrideFailureMessage($"struck {reaction:0.00} s after waking").IsBetween(0.25f, 0.7f);

		// It stays up and strikes the hero again at the bank, never leaving its pool.
		StandAt(player, root, 2.4f);
		float hurt = player.HealthComponent.CurrentHealth;
		await TestFactories.AwaitPhysicsUntil(runner, () => player.HealthComponent.CurrentHealth < hurt, 5);
		AssertBool(tentacle.AmbushComponent.IsDormant).IsFalse();
		AssertFloat(tentacle.GlobalPosition.DistanceTo(root)).IsLess(0.05f);
	}

	/// <summary>Puts the hero <paramref name="distance"/> from the tentacle's root, on the side they stand.</summary>
	private static void StandAt(Player player, Vector3 root, float distance) =>
		TestFactories.PlaceAt(player, root + ((player.GlobalPosition - root) with { Y = 0 }).Normalized() * distance);
}
