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
	/// <summary>The page's area the preview fills, and the point in it, on the pedestal, where every monster stands. The page
	/// sets both from its own layout.</summary>
	public Vector2 Area { get; private set; } = new(800, 660);
	public Vector2 Ground { get; private set; } = new(400, 525);
	/// <summary>Rendered pixels per pixel of <see cref="Area"/>, each way.</summary>
	[Export(PropertyHint.Range, "0.5,2,0.1")] public float Sharpness { get; set; } = 1.2f;
	/// <summary>How tall a two-meter monster stands in <see cref="Area"/>.</summary>
	[Export(PropertyHint.Range, "50,400,1,suffix:px")] public float HeroHeight { get; set; } = 215;
	/// <summary>How far size differences show: 1 keeps true proportions, 0 makes all alike. In between, a rat stays readable
	/// while a boss outgrows the arch.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float SizeContrast { get; set; } = 0.58f;
	/// <summary>The tallest any monster stands, which keeps it below the page's header.</summary>
	[Export(PropertyHint.Range, "50,500,1,suffix:px")] public float MaximumHeight { get; set; } = 370;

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

	/// <summary>Fills <paramref name="stage"/> with the view, in its proportions, and stands the monsters on <paramref name="ground"/>.</summary>
	public void Fill(Control stage, Control ground)
	{
		Area = stage.Size;
		Ground = ground.Position;
		Size = (Vector2I)(Area * Sharpness).Round();
	}

	/// <summary>The size in <see cref="Area"/> of one meter of <paramref name="entry"/>'s monster.</summary>
	private float PixelsPerMeter(BestiaryEntry entry) =>
		Mathf.Min(HeroHeight * Mathf.Pow(entry.Size / 2, SizeContrast), MaximumHeight) / entry.Size;

	/// <summary>Where in <see cref="Area"/> the still covers the staged monster exactly.</summary>
	public Rect2 StillArea(BestiaryEntry entry)
	{
		float scale = PixelsPerMeter(entry);
		Vector3 still = entry.Still;
		Vector2 size = new Vector2(entry.Portrait.GetWidth() / (float)entry.Portrait.GetHeight(), 1) * still.Z * scale;
		Vector2 center = Ground + new Vector2(still.X - entry.Foot.X, entry.Foot.Y - still.Y) * scale;
		return new(center - size / 2, size);
	}

	/// <summary>Points the camera at (X, Y) from the monster's floor point, Z meters high.</summary>
	public void Look(Vector3 view)
	{
		Camera.Position = Camera.Basis * new Vector3(view.X, view.Y, 12);
		Camera.Size = view.Z;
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
		Vector2 aim = (Ground - Area / 2) / PixelsPerMeter(entry);
		Look(new(entry.Foot.X - aim.X, entry.Foot.Y + aim.Y, Area.Y / PixelsPerMeter(entry)));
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