using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>A finite, damageable summon source. Destroying the nest stops further summons while released minions fight on.</summary>
public partial class DestructibleNest : StaticBody3D, IDamageable, ICombatDamageable
{
	private static readonly StringName PlayerGroup = "player";
	private static readonly StringName EnemyGroup = "enemy";
	[Export] public HealthComponent HealthComponent { get; set; }
	[Export] public HurtBoxComponent HurtBoxComponent { get; set; }
	[Export] public PackedScene MinionScene { get; set; }
	/// <summary>The most of its minions alive at once: the size of the horde it keeps up.</summary>
	[Export] public int MaximumAlive { get; set; } = 2;
	/// <summary>Minions it releases before it runs dry.</summary>
	[Export] public int TotalSummons { get; set; } = 4;
	/// <summary>Seconds between releases while the hero is near and the nest revealed.</summary>
	[Export] public double SpawnInterval { get; set; } = 5;
	[Export] public float ActivationRange { get; set; } = 18;
	/// <summary>The nest breaking apart when it is destroyed.</summary>
	[Export] public SoundCueProfile DestroyedCue { get; set; }
	/// <summary>Its solid body, whose radius spells reach and see.</summary>
	[Export] public CollisionShape3D BodyShape { get; set; }
	public float BodyRadius => VisualHelper.HorizontalRadius(BodyShape);
	public int SummonsReleased { get; private set; }
	public int LivingMinions => _minions.Count(m => GodotObject.IsInstanceValid(m) && !m.IsQueuedForDeletion() && !m.IsDead);
	private readonly List<EnemyBase> _minions = [];
	private Level _level;
	private ExplorationVisibility _exploration;
	private double _remaining = 1;
	private string SourceId => GetMeta("persistent_id", "").AsString();

	public override void _EnterTree() => _level = this.GetAncestorOrNull<Level>();

	public override void _Ready()
	{
		if (HealthComponent == null || HurtBoxComponent == null)
		{
			GD.PushError($"{Name}: assign the nest's HealthComponent and HurtBoxComponent.");
			SetProcess(false);
			return;
		}
		_exploration = new ExplorationVisibility(this);
		this.SubscribeUntilExit(
			HealthComponent,
			h => h.Died += OnDestroyed,
			h => h.Died -= OnDestroyed);

		var xray = new OcclusionXrayComponent
		{
			Name = "OcclusionXrayComponent",
			Category = XrayCategory.Monster,
		};
		AddChild(xray);
	}

	public override void _Process(double delta)
	{
		if (HealthComponent.IsDead || _level == null) return;
		if (SummonsReleased >= TotalSummons && LivingMinions == 0)
		{
			SetProcess(false);
			return;
		}

		_remaining -= delta;
		if (_remaining > 0) return;
		_remaining = SpawnInterval;
		if (!_exploration.IsRevealed(GlobalPosition)) return;
		var player = GetTree().GetFirstNodeInGroup(PlayerGroup) as Node3D;
		if (player == null || player.GlobalPosition.DistanceSquaredTo(GlobalPosition) > ActivationRange * ActivationRange) return;
		ReleaseMinion();
	}

	/// <summary>
	/// Reconstruct finite summon slots using stable IDs; killed slots never refill. Nothing comes out while the nest's own
	/// horde is full or the floor already holds its level's <see cref="ThreatProfile.MaximumAliveMonsters"/>.
	/// </summary>
	public EnemyBase ReleaseMinion()
	{
		if (HealthComponent.IsDead || MinionScene == null || _level == null || string.IsNullOrEmpty(SourceId)
			|| LivingMinions >= MaximumAlive || FloorIsFull()) return null;
		string id;
		do
		{
			if (SummonsReleased >= TotalSummons) return null;
			id = $"{SourceId}:summon:{SummonsReleased++}";
		} while (_level.Run.IsCleared(id));
		using var rng = GenerationRandom.Create(_level.Seed, GenerationRandom.Monsters, id);
		float angle = rng.RandfRange(0, Mathf.Tau);
		var near = GlobalPosition + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * 2;
		var position = _level.Floor?.FindFreePositionNear(near) ?? near;
		var minion = MinionScene.Instantiate<EnemyBase>();
		minion.SetMeta("persistent_id", id);
		_level.AddWorldNode(minion, position);
		if (GetTree().GetFirstNodeInGroup(PlayerGroup) is Node3D hero)
			minion.MovementComponent.SnapLookAtDirection(hero.GlobalPosition - position);
		minion.EnemyBehaviorComponent.PlayEntrance();
		minion.ResetPhysicsInterpolation();
		_minions.Add(minion);
		return minion;
	}

	/// <summary>Whether the level holds as many living monsters as its threat profile lets nests add to.</summary>
	private bool FloorIsFull()
	{
		if (_level.ThreatProfile == null) return false;
		int living = GetTree().GetNodesInGroup(EnemyGroup).OfType<EnemyBase>()
			.Count(enemy => !enemy.IsDead && !enemy.IsQueuedForDeletion() && _level.IsAncestorOf(enemy));
		return living >= _level.ThreatProfile.MaximumAliveMonsters;
	}

	public void TakeDamage(float amount, Vector3 direction, Node attacker = null,
		DamageSourceFlags faction = DamageSourceFlags.None) => HurtBoxComponent.TakeDamage(amount, direction, attacker, faction);

	public DamageResolution ResolveDamage(in DamageContext contact) => HurtBoxComponent.ResolveDamage(in contact);

	private void OnDestroyed()
	{
		_level?.Run.MarkCleared(SourceId);
		DestroyedCue?.EmitFrom(this);
		QueueFree();
	}
}