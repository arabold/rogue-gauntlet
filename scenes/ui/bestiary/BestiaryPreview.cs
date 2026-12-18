using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// One isolated portrait stage. Only the equipped model enters the tree, so its actions cannot find a target, emit
/// gameplay signals or alter the paused world. Between idles it shows the attacks and casts the monster's actions use,
/// each timed as in combat, and nothing its animation profile merely binds.
/// </summary>
public partial class BestiaryPreview : SubViewport, ILitWorld
{
	[Export] public WorldLighting Lighting { get; set; }
	[Export] public Camera3D Camera { get; set; }
	/// <summary>Seconds of idle before each attack.</summary>
	[Export(PropertyHint.Range, "1,20,0.5,suffix:s")] public float IdleSeconds { get; set; } = 4;

	/// <summary>One attack as combat plays it: its clips, and the action's duration they stretch over.</summary>
	private readonly record struct Demonstration(AttackPlayback Playback, double Duration);

	private Node3D _model;
	private AnimationPlayer _animation;
	private StringName _idle;
	private Demonstration[] _attacks = [];
	private int _next;
	/// <summary>Seconds into the attack playing, or negative while idling.</summary>
	private double _attackTime = -1;
	private double _untilAttack;

	public bool Active => _model != null;

	public override void _Ready() => Clear();

	public void Clear()
	{
		ProcessMode = ProcessModeEnum.Disabled;
		RenderTargetUpdateMode = UpdateMode.Disabled;
		_model?.Free();
		_model = null;
		_animation = null;
		_attacks = [];
	}

	/// <summary>Stages <paramref name="entry"/>'s monster with its combat rig's idle and attacks. False when the scene or
	/// its idle is missing, which leaves the still portrait.</summary>
	public bool Show(BestiaryEntry entry)
	{
		Clear();
		if (string.IsNullOrEmpty(entry.Scene)) return false;
		var actor = ResourceCacheGuard.LoadProtected(() => GD.Load<PackedScene>(entry.Scene)?.Instantiate<EnemyBase>());
		if (actor == null) return false;
		try
		{
			var rig = actor.AttackController.AnimationComponent;
			var player = rig.GetNodeOrNull<AnimationPlayer>(rig.AnimationPlayerPath);
			var tree = rig.GetNodeOrNull<AnimationTree>(rig.AnimationTreePath);
			if (player?.GetParent() is not Node3D model || tree?.TreeRoot is not AnimationNodeStateMachine states
				|| !states.HasNode(rig.ReturnState) || states.GetNode(rig.ReturnState) is not AnimationNodeAnimation idle
				|| !player.HasAnimation(idle.Animation)) return false;
			_idle = idle.Animation;
			_attacks = Attacks(entry.Monster, rig);
			_animation = player;
			_model = model;
			model.GetParent().RemoveChild(model);
		}
		finally { actor.Free(); }

		AddChild(_model);
		Camera.Position = Camera.Basis * new Vector3(entry.Frame.X, entry.Frame.Y, 12);
		Camera.Size = entry.Frame.Z;
		_animation.Play(_idle);
		_animation.Advance(0);
		_next = 0;
		_attackTime = -1;
		_untilAttack = IdleSeconds;
		RenderTargetUpdateMode = UpdateMode.WhenVisible;
		ProcessMode = ProcessModeEnum.Inherit;
		return true;
	}

	/// <summary>Each distinct attack or cast style among <paramref name="monster"/>'s actions that the rig can play, with the
	/// duration combat gives it. Resolving installs the profile's extra animation libraries, so their clips play too.</summary>
	private static Demonstration[] Attacks(MonsterDefinition monster, CombatAnimationComponent rig) =>
		[.. (monster.Behavior?.Combat?.Actions ?? []).OfType<MonsterTimedAction>()
			.DistinctBy(action => action.ResolvedStyle)
			.Select(action => rig.TryResolve(action.ResolvedStyle, out var playback)
				? new Demonstration(playback, action.Duration > 0 ? action.Duration : playback.ClipLength)
				: default)
			.Where(attack => attack.Playback != null)];

	public override void _Process(double delta)
	{
		if (_attackTime >= 0)
		{
			Perform(delta);
			return;
		}
		_untilAttack -= delta;
		if (_untilAttack <= 0 && _attacks.Length > 0)
		{
			_attackTime = 0;
			Perform(0);
		}
		// Some idle clips are one-shots. Restart them without changing the shared animation library.
		else if (!_animation.IsPlaying()) _animation.Play(_idle, 0.15);
	}

	/// <summary>Samples the attack playing at its own clock, as <see cref="CombatAnimationComponent.Sample"/> does, then
	/// returns to idle and moves on to the next attack.</summary>
	private void Perform(double delta)
	{
		var attack = _attacks[_next];
		_attackTime += delta;
		if (_attackTime >= attack.Duration)
		{
			_attackTime = -1;
			_next = (_next + 1) % _attacks.Length;
			_untilAttack = IdleSeconds;
			_animation.Play(_idle, 0.15);
			return;
		}
		var (clip, seconds) = attack.Playback.ClipTime(_attackTime / attack.Duration);
		if (_animation.AssignedAnimation != clip)
		{
			_animation.Play(clip);
			_animation.Pause();
		}
		_animation.Seek(seconds, true, true);
	}
}