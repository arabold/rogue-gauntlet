using System.Linq;
using Godot;

/// <summary>
/// Makes a water ambusher hunt along the bank: while its <see cref="AmbushComponent"/> waits submerged it swims to the
/// spot nearest to where the hero is heading, its tell giving it away, and once a hero has left its reach it dives and
/// follows again. It never leaves the water it was placed in (<see cref="WaterPool"/>); off a floor's water, as in the
/// combat arena, it only dives and rises in place.
/// </summary>
[GlobalClass]
public partial class WaterLurkerComponent : Node
{
	[Export] public EnemyBase Actor { get; set; }
	[Export(PropertyHint.Range, "0,12,0.1,suffix:m/s")] public float SwimSpeed { get; set; } = 5;
	/// <summary>How near a living hero must be for it to follow them under water.</summary>
	[Export(PropertyHint.Range, "1,30,0.5,suffix:m")] public float SenseRange { get; set; } = 12;
	/// <summary>How far from where it first lurked it follows, so it does not hold a whole lake.</summary>
	[Export(PropertyHint.Range, "0,40,0.5,suffix:m")] public float RoamRange { get; set; } = 14;
	/// <summary>How far it keeps off the banks.</summary>
	[Export(PropertyHint.Range, "0,2,0.05,suffix:m")] public float BankMargin { get; set; } = .7f;
	/// <summary>Seconds the hero must stay out of its reach before it dives.</summary>
	[Export(PropertyHint.Range, "0,10,0.1,suffix:s")] public float DiveDelay { get; set; } = .7f;
	/// <summary>Seconds it stays down before it may strike again: the hero's opening to get past.</summary>
	[Export(PropertyHint.Range, "0,10,0.1,suffix:s")] public float DiveSeconds { get; set; } = 1.5f;
	/// <summary>How far ahead of a moving hero it swims.</summary>
	[Export(PropertyHint.Range, "0,2,0.05,suffix:s")] public float LeadSeconds { get; set; } = .4f;

	private Level _level;
	private WaterPool _pool;
	private bool _settled;
	private float _away;

	public override void _EnterTree() => _level = this.GetAncestorOrNull<Level>();

	public override void _PhysicsProcess(double delta)
	{
		if (Actor?.AmbushComponent is not { } ambush || Actor.IsDead) return;
		if (!_settled) Settle();
		var hero = ambush.ClosestPlayer();
		if (ambush.State == AmbushState.Waiting)
		{
			if (!ambush.IsTravelling && !ambush.HoldsSite) Follow(hero, (float)delta);
		}
		else if (ambush.State == AmbushState.Hunting) DiveWhenAlone(ambush, hero, (float)delta);
	}

	/// <summary>Finds its water on its first tick, once whoever spawned it has put it in place.</summary>
	private void Settle()
	{
		_settled = true;
		if (_level?.Floor is not { } floor || !floor.IsWater(floor.Map.WorldToTile(Actor.GlobalPosition))) return;
		_pool = new WaterPool(floor, Actor.GlobalPosition, RoamRange, BankMargin);
		// A room can hold several basins; a dive must not cross the dry ground between them.
		var ambush = Actor.AmbushComponent;
		ambush.LurkSites = [.. ambush.LurkSites.Where(site => _pool.Contains(site.Origin))];
	}

	private void Follow(Player hero, float delta)
	{
		if (hero == null || hero.Invisibility?.IsInvisible == true
			|| hero.GlobalPosition.HorizontalDistanceTo(Actor.GlobalPosition) > SenseRange) return;
		Vector3 heading = TargetLead.Predict(hero, LeadSeconds);
		// A hero already in reach and sight is waited for, so a dive ends where it came up instead of back where it began.
		if (_pool != null && !Actor.AmbushComponent.IsInWakeReach(hero))
		{
			Vector3 next = _pool.Swim(Actor.GlobalPosition, heading, SwimSpeed * delta);
			if (!Actor.AmbushComponent.IsTaken(next, Actor.GlobalPosition)) Actor.GlobalPosition = next;
		}
		Actor.MovementComponent.FaceDirection(heading - Actor.GlobalPosition);
	}

	private void DiveWhenAlone(AmbushComponent ambush, Player hero, float delta)
	{
		bool idle = Actor.EnemyBehaviorComponent.CurrentAction == EnemyAction.None && Actor.ActionGate?.IsBusy != true;
		bool alone = hero == null || hero.GlobalPosition.HorizontalDistanceTo(Actor.GlobalPosition) > ambush.WakeRadius;
		_away = idle && alone ? _away + delta : 0;
		if (_away < DiveDelay) return;
		_away = 0;
		ambush.LieLow(DiveSeconds);
	}
}