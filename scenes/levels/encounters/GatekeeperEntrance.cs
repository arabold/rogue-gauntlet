using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The cutscene that brings a gatekeeper into its sealed room. Once the door has slammed and the camera is there, it plays
/// its own entrance (<see cref="EnemyBehaviorComponent.SpawnAnimation"/>) while its company joins it, and the game goes on
/// when all of them stand. Until the room is sealed the gatekeeper is offstage and its company does not exist. Nothing is
/// saved: a run resumed before the gatekeeper is dead plays it again.
/// </summary>
public partial class GatekeeperEntrance : Cutscene
{
	/// <summary>The company arrives one after another, this far apart; the gatekeeper's entrance says when the first does.</summary>
	[Export(PropertyHint.Range, "0,2,0.05,suffix:s")] public float CompanyInterval { get; set; } = .25f;

	/// <summary>How far to the side of its face, in degrees, the gatekeeper may be seen.</summary>
	[Export(PropertyHint.Range, "0,90,1")] public float ShotMaxAngle { get; set; } = 50;

	[ExportGroup("Title")]
	/// <summary>Holds the gatekeeper's name and fades in and out with it.</summary>
	[Export] public Control Title { get; set; }
	[Export] public Label NameLabel { get; set; }
	[Export(PropertyHint.Range, "0.05,2,0.05,suffix:s")] public float TitleFadeSeconds { get; set; } = .4f;

	private EnemyBase _gatekeeper;
	private SpawnAnimationComponent _animation;
	private readonly Queue<SpawnPoint> _waiting = [];
	private readonly List<(EnemyBase Actor, bool AIEnabled)> _cast = [];

	protected override CameraShot? Shot => IsInstanceValid(_gatekeeper) && !_gatekeeper.IsDead
		? new CameraShot(_gatekeeper.ToGlobal(_animation.ShotCenter), -_gatekeeper.GlobalBasis.Z, _animation.ShotSize, ShotMaxAngle)
		: null;

	public override void _Ready()
	{
		base._Ready();
		Title.Modulate = Colors.Transparent;
	}

	/// <summary>Holds <paramref name="gatekeeper"/>, which has an entrance of its own, and its <paramref name="company"/> back until <see cref="Play"/>.</summary>
	public void Prepare(Level level, EnemyBase gatekeeper, IEnumerable<SpawnPoint> company)
	{
		Prepare(level);
		_gatekeeper = gatekeeper;
		_animation = gatekeeper.EnemyBehaviorComponent.SpawnAnimation;
		foreach (var member in company) _waiting.Enqueue(member);
		NameLabel.Text = gatekeeper.Definition.DisplayName;
		gatekeeper.EnemyBehaviorComponent.AwaitEntrance();
	}

	/// <summary>Plays once: a gatekeeper that has entered stays in the fight.</summary>
	public override void Play()
	{
		if (IsInstanceValid(_gatekeeper) && _gatekeeper.EnemyBehaviorComponent.IsAwaitingEntrance) base.Play();
	}

	public override void _Process(double delta)
	{
		base._Process(delta);
		if (IsPlaying)
			Title.Modulate = Title.Modulate with { A = Mathf.MoveToward(Title.Modulate.A, IsPerforming ? 1 : 0, (float)delta / TitleFadeSeconds) };
	}

	protected override void OnBegin()
	{
		Cast(_gatekeeper);
		KeepRunning(_animation.Landmark);
		// The doors that just slammed finish falling shut, and are heard to.
		foreach (var door in Level.Floor.GatekeeperRoom?.Doors ?? []) KeepRunning(door);
	}

	protected override void OnPerform() => _gatekeeper.EnemyBehaviorComponent.PlayEntrance();

	protected override bool Perform()
	{
		while (_waiting.Count > 0 && Elapsed >= _animation.CompanyDelay + CompanyInterval * _cast.Count) Join(_waiting.Dequeue());
		return _waiting.Count == 0 && _cast.All(member => HasArrived(member.Actor));
	}

	protected override void Complete()
	{
		while (_waiting.Count > 0) Join(_waiting.Dequeue());
		foreach (var (actor, _) in _cast)
			if (IsInstanceValid(actor)) actor.EnemyBehaviorComponent.FinishEntrance();
	}

	/// <summary>Lets an actor move through the pause, but not fight in it.</summary>
	private void Cast(EnemyBase actor)
	{
		_cast.Add((actor, actor.EnemyBehaviorComponent.AIEnabled));
		actor.EnemyBehaviorComponent.AIEnabled = false;
		KeepRunning(actor);
	}

	private void Join(SpawnPoint spawn)
	{
		if (spawn.Spawn() is EnemyBase member) Cast(member);
	}

	private static bool HasArrived(EnemyBase actor) =>
		!IsInstanceValid(actor) || actor.EnemyBehaviorComponent.CurrentAction != EnemyAction.Spawning;

	protected override void OnEnd()
	{
		Title.Modulate = Colors.Transparent;
		foreach (var (actor, thinks) in _cast)
		{
			if (!IsInstanceValid(actor)) continue;
			actor.EnemyBehaviorComponent.FinishEntrance();
			actor.EnemyBehaviorComponent.AIEnabled = thinks;
		}
		_cast.Clear();
	}
}