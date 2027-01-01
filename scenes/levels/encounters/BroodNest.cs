using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The great nest a nest room is built around. It lies quiet among the brood it already hatched
/// (<see cref="InitialBrood"/>, placed by generation) until a hero sees or hurts it. From then on it breeds without end,
/// also behind a closed door, a whole group at a time, whenever its living brood leaves room for one under
/// <see cref="MaximumAlive"/>. What it breeds while the hero is there pays nothing, so there is no farming it. Destroying
/// it ends the breeding, drops its <see cref="LootTableComponent"/>'s reward once and leaves its remains; the brood fights on.
/// </summary>
public partial class BroodNest : MonsterNest
{
	[ExportGroup("Breeding")]
	/// <summary>Crawlers already in the room when the hero gets there.</summary>
	[Export] public int InitialBrood { get; set; } = 5;
	/// <summary>The most of its brood alive at once, the first ones included.</summary>
	[Export] public int MaximumAlive { get; set; } = 14;
	/// <summary>The fewest and the most that come out together.</summary>
	[Export] public int GroupMin { get; set; } = 3;
	[Export] public int GroupMax { get; set; } = 5;
	/// <summary>
	/// Seconds from one group to the next, the swelling included. About 2.5 to 3 a monster keeps the hero fighting without
	/// drowning them, so a den with larger groups waits longer.
	/// </summary>
	[Export(PropertyHint.Range, "0.5,30,0.1,suffix:s")] public float SpawnInterval { get; set; } = 8;
	[ExportGroup("")]
	[Export] public LootTableComponent LootTableComponent { get; set; }
	/// <summary>Everything that goes when it is destroyed; the rest of the scene stays as its remains.</summary>
	[Export] public Node3D Living { get; set; }

	[ExportGroup("Release")]
	/// <summary>What flies out with each group.</summary>
	[Export] public BurstEffect[] ReleaseBursts { get; set; } = [];
	[Export] public CameraShakeProfile ReleaseShake { get; set; }

	/// <summary>The way it faces whatever way its room was turned: toward the game's camera, where its best side shows.</summary>
	private const float Facing = Mathf.Pi / 4;

	/// <summary>How often it counts the monsters around it: it need not answer a kill sooner.</summary>
	private const float CountInterval = .2f;

	public int LivingBrood => _brood.Count(EnemyBase.IsAlive);

	private readonly List<EnemyBase> _brood = [];
	private int _released, _groups, _pending, _places;
	private Cooldown _count;

	public override void _Ready()
	{
		base._Ready();
		GlobalRotation = new Vector3(0, Facing, 0);
		if (Death != null) Death.Finished += () => Living?.QueueFree();
		if (HurtBoxComponent != null) HurtBoxComponent.DamageTaken += (_, _) => Wake();
	}

	/// <summary>Counts <paramref name="crawler"/> among the brood, for those generation put in the room.</summary>
	internal void Adopt(EnemyBase crawler) => _brood.Add(crawler);

	protected override void Restore()
	{
		if (IsCleared(SourceId)) Collapse();
	}

	public override void _PhysicsProcess(double delta)
	{
		if (World == null || HealthComponent.IsDead || !WatchForHero(delta)) return;
		Remaining -= delta;
		bool counts = _count.Tick(delta);
		if (_pending > 0)
		{
			if (Remaining > 0) return;
			Release();
			Remaining = --_pending > 0 ? GroupSpacing : SpawnInterval;
			return;
		}
		// A full brood holds it just short of swelling, so a kill is answered at once but never without warning.
		if (Remaining <= SwellTime)
		{
			if (counts)
			{
				_places = FreePlaces();
				_count.Start(CountInterval);
			}
			if (_places < GroupMin) Remaining = SwellTime;
		}
		SwellUp();
		if (Remaining > 0) return;
		using var rng = CreateRandom($"{SourceId}:group:{_groups++}");
		_pending = Mathf.Min(rng.RandiRange(GroupMin, GroupMax), FreePlaces());
		if (_pending == 0) return;
		Erupt();
	}

	/// <summary>Bursts open for a group.</summary>
	private void Erupt()
	{
		if (Pulse != null)
		{
			Pulse.Excitement = 0;
			Pulse.Heave();
		}
		ReleaseCue?.EmitFrom(this);
		foreach (var burst in ReleaseBursts) burst.Play();
		ReleaseShake?.EmitAt(GlobalPosition);
	}

	/// <summary>How many more its own brood and the floor have room for.</summary>
	private int FreePlaces()
	{
		int own = MaximumAlive - LivingBrood;
		// Counting the floor's monsters can wait until its own brood leaves room for a group.
		return own < GroupMin || Level == null ? own : Mathf.Min(own, Level.FreeMonsterPlaces);
	}

	/// <summary>The floor does not remember these: the hero who flees finds the nest asleep with its first brood again.</summary>
	private void Release()
	{
		if (MinionScene == null) return;
		string id = $"{SourceId}:brood:{_released++}";
		using var rng = CreateRandom(id);
		// Fanned out before the torn front of the sac, near and far.
		var front = GlobalBasis.Z.Horizontal().Rotated(Vector3.Up, rng.RandfRange(-1.2f, 1.2f));
		_brood.RemoveAll(crawler => !EnemyBase.IsAlive(crawler));
		_brood.Add(Spawn(id, GlobalPosition + front * (BodyRadius + rng.RandfRange(.9f, 2.4f)), remembered: false, rewards: false));
	}

	protected override void OnDestroyed()
	{
		BecomeScenery();
		PlayDeath();
	}

	/// <summary>
	/// The hoard bursts out of it. The floor remembers its death only now, together with the drop, so a run left during
	/// the throes finds the nest whole instead of dead without its reward.
	/// </summary>
	protected override void OnBroke()
	{
		base.OnBroke();
		Level?.Run.MarkCleared(SourceId);
		if (Level != null) LootTableComponent?.DropLoot(WakeTrigger.ClosestPlayer(this)?.Inventory?.Capacity ?? 0);
	}

	private void Collapse()
	{
		BecomeScenery();
		Living?.QueueFree();
	}
}
