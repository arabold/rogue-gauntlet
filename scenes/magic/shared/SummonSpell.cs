using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>Releases transient monsters into clear spaces near the caster and owns their lifetime.</summary>
public partial class SummonSpell : Node, ICombatSpell
{
	private static readonly StringName PlayerGroup = "player";
	private static readonly StringName EnemyGroup = "enemy";
	[Export] public SummonProfile Profile { get; set; }
	public string DisplayName => Profile?.ResourceName ?? "";
	public int LevelCount => 1;
	private readonly List<EnemyBase> _summons = [];
	private int LivingCount => _summons.Count(IsAlive);

	public IEnumerable<string> DescribeLevel(in SpellPower power) =>
		Profile == null ? [] : [$"Summon up to {Profile.BatchSize}"];

	// Placement is harmless. Only the summoned actors' own attacks mark danger.
	public AttackWarning Warning(int level) => default;

	public bool CanCast(in SpellCastContext context) => TryGetPlacement(in context, out _, out _, out _);

	private bool TryGetPlacement(in SpellCastContext context, out IActorSpawnWorld world, out FloorNavigation navigation, out int count)
	{
		world = null;
		navigation = null;
		count = 0;
		var caster = context.Caster;
		if (context.Power.Level != 1 || Profile?.IsValid != true || !IsInstanceValid(caster) || !caster.IsInsideTree())
			return false;
		count = Mathf.Min(Profile.MaximumAlive - LivingCount, Profile.BatchSize);
		if (count <= 0) return false;
		world = caster.GetAncestorOrNull<IActorSpawnWorld>();
		navigation = world?.NavigationFor(NavigationLayer.Ground);
		return navigation != null;
	}

	public bool Cast(in SpellCastContext context, RandomNumberGenerator random)
	{
		if (random == null || !TryGetPlacement(in context, out var world, out var navigation, out int count)) return false;
		var caster = context.Caster;
		var occupied = OccupiedByActors(caster, world);
		int spawned = 0;
		_summons.RemoveAll(summon => !IsInstanceValid(summon));
		for (int i = 0; i < count; i++)
		{
			Node node = Profile.Monster.Instantiate();
			if (node is not EnemyBase { DeathComponent: not null } summon)
			{
				node.Free();
				break;
			}
			float radius = summon.BodyRadius;
			if (!TryFindPosition(caster.GlobalPosition, navigation, radius, occupied, random, Profile.MinimumDistance, Profile.MaximumDistance, out Vector3 position))
			{
				summon.Free();
				break;
			}
			summon.DeathComponent.RewardsEnabled = false;
			if (summon.EnemyBehaviorComponent.SpawnAnimation is { } entrance)
			{
				entrance.BatchIndex = spawned;
				entrance.SummonerPosition = caster.GlobalPosition;
			}
			world.AddWorldNode(summon, position);
			if (!summon.DefinitionValid)
			{
				summon.QueueFree();
				break;
			}
			// Face the target from this summon's own position. Self-casts inherit the caster's facing.
			Vector3 facing = IsInstanceValid(context.Target) && context.Target != caster
				? context.Target.GlobalPosition - position : -caster.GlobalBasis.Z;
			summon.MovementComponent.SnapLookAtDirection(facing);
			summon.EnemyBehaviorComponent.PlayEntrance(spawned);
			summon.ResetPhysicsInterpolation();
			summon.ConfigureCombatRandom(random.Randi(), "summon");
			_summons.Add(summon);
			occupied.Add((summon.GlobalPosition.Xz(), radius));
			spawned++;
		}
		return spawned > 0;
	}

	internal static List<(Vector2 Position, float Radius)> OccupiedByActors(Node3D caster, IActorSpawnWorld world)
	{
		var occupied = new List<(Vector2 Position, float Radius)>();
		var tree = caster.GetTree();
		foreach (var node in tree.GetNodesInGroup(PlayerGroup))
			if (node is Node3D actor && ReferenceEquals(actor.GetAncestorOrNull<IActorSpawnWorld>(), world))
				occupied.Add((actor.GlobalPosition.Xz(), EnemyBase.DefaultBodyRadius));
		foreach (var node in tree.GetNodesInGroup(EnemyGroup))
			if (node is EnemyBase enemy && IsAlive(enemy) && ReferenceEquals(enemy.GetAncestorOrNull<IActorSpawnWorld>(), world))
				occupied.Add((enemy.GlobalPosition.Xz(), enemy.BodyRadius));
		return occupied;
	}

	internal static bool TryFindPosition(Vector3 origin, FloorNavigation navigation, float radius,
		List<(Vector2 Position, float Radius)> occupied, RandomNumberGenerator random, float minimum, float maximum, out Vector3 position, bool preferCenter = false)
	{
		const int Attempts = 16;
		for (int i = 0; i < Attempts; i++)
		{
			float angle = random.RandfRange(0, Mathf.Tau);
			float distance = preferCenter && i == 0 ? 0 : random.RandfRange(minimum, maximum);
			var candidate = origin + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * distance;
			if (OverlapsActor(candidate.Xz(), radius, occupied)) continue;
			if (!navigation.IsTraversable(candidate, radius) || !navigation.HasClearLine(origin, candidate, radius)) continue;
			position = candidate;
			return true;
		}
		position = default;
		return false;
	}

	private static bool OverlapsActor(Vector2 position, float radius, List<(Vector2 Position, float Radius)> occupied)
	{
		foreach (var actor in occupied)
		{
			float separation = radius + actor.Radius;
			if (position.DistanceSquaredTo(actor.Position) < separation * separation) return true;
		}
		return false;
	}

	private static bool IsAlive(EnemyBase summon) =>
		IsInstanceValid(summon) && !summon.IsQueuedForDeletion() && !summon.IsDead;

	public void Cancel()
	{
		foreach (var summon in _summons)
		{
			if (!IsAlive(summon)) continue;
			summon.StopActing();
			summon.QueueFree();
		}
		_summons.Clear();
	}

	public override void _ExitTree() => Cancel();
}