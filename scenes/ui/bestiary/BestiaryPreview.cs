using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// One isolated portrait stage. Only the equipped model enters the tree, so its actions cannot find a target, emit
/// gameplay signals or alter the paused world. Between idles it shows the attacks and casts the monster's actions use,
/// each timed as in combat, and nothing its animation profile merely binds. Its first frame, the idle's start, is the
/// entry's still portrait (<c>asset-studio/godot/render_bestiary_portraits.gd</c>), so a selection comes alive without a cut.
/// </summary>
public partial class BestiaryPreview : SubViewport, ILitWorld
{
	[Export] public WorldLighting Lighting { get; set; }
	[Export] public Camera3D Camera { get; set; }
	/// <summary>Seconds of idle before each attack.</summary>
	[Export(PropertyHint.Range, "1,20,0.5,suffix:s")] public float IdleSeconds { get; set; } = 4;
	/// <summary>Frames at least this tall fill the niche. A smaller frame shows its monster smaller, at the square root of
	/// its share, so a rat or a spiderling reads small beside a hero without shrinking out of sight.</summary>
	[Export(PropertyHint.Range, "0.5,6,0.1,suffix:m")] public float FullFrame { get; set; } = 2.4f;

	/// <summary>The staged monster's first frame is drawn, so the viewport's texture can replace the still.</summary>
	[Signal] public delegate void DrawnEventHandler();

	/// <summary>The instance uniform a shader animating on <c>TIME</c> reads in its place when it is not negative, so a
	/// procedural wobble starts from zero here as the still did.</summary>
	private static readonly StringName LocalTime = "local_time";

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
	private GeometryInstance3D[] _surfaces = [];
	private double _localTime;

	public bool Active => _model != null;

	/// <summary>The one-shot hook on the render that draws a staged monster's first frame.</summary>
	private Callable FirstDraw => new(this, MethodName.OnFirstDraw);

	/// <summary>From the first frame on, the viewport renders only while its texture shows.</summary>
	private void OnFirstDraw()
	{
		RenderTargetUpdateMode = UpdateMode.WhenVisible;
		EmitSignalDrawn();
	}

	public override void _Ready() => Clear();

	public void Clear()
	{
		if (RenderingServer.Singleton.IsConnected(RenderingServer.SignalName.FramePostDraw, FirstDraw))
			RenderingServer.Singleton.Disconnect(RenderingServer.SignalName.FramePostDraw, FirstDraw);
		ProcessMode = ProcessModeEnum.Disabled;
		RenderTargetUpdateMode = UpdateMode.Disabled;
		_model?.Free();
		_model = null;
		_animation = null;
		_attacks = [];
		_surfaces = [];
	}

	/// <summary>Stages <paramref name="entry"/>'s monster with its combat rig's idle and attacks, and signals
	/// <see cref="Drawn"/> once its first frame is in the texture. False when the scene or its idle is missing, which leaves
	/// the still portrait.</summary>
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
			// Its materials' finish comes along, dressing the model once both are on the stage.
			if (actor.GetChildren().OfType<ActorSurfaceFinish>().FirstOrDefault() is { } finish)
			{
				actor.RemoveChild(finish);
				finish.Target = model;
				model.AddChild(finish);
			}
		}
		finally { actor.Free(); }

		AddChild(_model);
		// Zooming out about the model's origin keeps its feet where the frame put them.
		float zoom = Mathf.Max(1, Mathf.Sqrt(FullFrame / entry.Frame.Z));
		Camera.Position = Camera.Basis * new Vector3(entry.Frame.X * zoom, entry.Frame.Y * zoom, 12);
		Camera.Size = entry.Frame.Z * zoom;
		_animation.Play(_idle);
		_animation.Advance(0);
		// A skeleton applies a new pose at the next message flush, which Show may run after (the bestiary stages from a
		// tween), so the first frame would draw the rest pose. Apply it now.
		foreach (var skeleton in _model.FindChildren("*", nameof(Skeleton3D), true, false).Cast<Skeleton3D>())
			skeleton.Notification((int)Skeleton3D.NotificationUpdateSkeleton);
		_surfaces = [.. _model.FindChildren("*", nameof(GeometryInstance3D), true, false).Cast<GeometryInstance3D>()];
		_localTime = 0;
		Tick(0);
		_next = 0;
		_attackTime = -1;
		_untilAttack = IdleSeconds;
		// Always, not when visible: the texture shows nowhere until this first frame is drawn.
		RenderTargetUpdateMode = UpdateMode.Always;
		ProcessMode = ProcessModeEnum.Inherit;
		RenderingServer.Singleton.Connect(RenderingServer.SignalName.FramePostDraw, FirstDraw, (uint)ConnectFlags.OneShot);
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

	/// <summary>Advances the clock procedural shaders read instead of <c>TIME</c>.</summary>
	private void Tick(double delta)
	{
		_localTime += delta;
		foreach (var surface in _surfaces) surface.SetInstanceShaderParameter(LocalTime, _localTime);
	}

	public override void _Process(double delta)
	{
		Tick(delta);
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