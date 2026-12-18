using Godot;
using System.Linq;

/// <summary>One isolated portrait stage. Only the equipped model enters the tree, so its actions cannot
/// find a target, emit gameplay signals or alter the paused world.</summary>
public partial class BestiaryPreview : SubViewport, ILitWorld
{
	[Export] public WorldLighting Lighting { get; set; }
	[Export] public Camera3D Camera { get; set; }
	[Export(PropertyHint.Range, "2,20,0.5,suffix:s")] public float IdleSeconds { get; set; } = 6;

	private Node3D _model;
	private AnimationPlayer _animation;
	private StringName _idle;
	private StringName _attack;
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
	}

	/// <summary>Borrow the combat rig's authored paths, idle state and first attack binding.
	/// Missing clips leave the still portrait available.</summary>
	public bool ShowMonster(MonsterDefinition entry)
	{
		Clear();
		if (string.IsNullOrEmpty(entry.BestiaryScene)) return false;
		var actor = ResourceCacheGuard.LoadProtected(() => GD.Load<PackedScene>(entry.BestiaryScene)?.Instantiate<EnemyBase>());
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
			_attack = rig.Profile?.Bindings.FirstOrDefault()?.Clip;
			_animation = player;
			_model = model;
			model.GetParent().RemoveChild(model);
		}
		finally { actor.Free(); }

		AddChild(_model);
		Vector3 frame = entry.BestiaryFrame;
		Camera.Position = Camera.Basis * new Vector3(frame.X, frame.Y, 12);
		Camera.Size = frame.Z;
		_animation.Play(_idle);
		_animation.Advance(0);
		_untilAttack = IdleSeconds;
		RenderTargetUpdateMode = UpdateMode.WhenVisible;
		ProcessMode = ProcessModeEnum.Inherit;
		return true;
	}

	public override void _Process(double delta)
	{
		_untilAttack -= delta;
		if (_untilAttack <= 0 && _attack != null && _animation.HasAnimation(_attack))
		{
			_animation.Play(_attack, 0.12);
			_untilAttack = IdleSeconds + _animation.CurrentAnimationLength;
		}
		else if (!_animation.IsPlaying() || (_animation.CurrentAnimation == _attack && _untilAttack <= IdleSeconds))
		{
			// Some idle clips are one-shots. Restart them without changing the shared animation library.
			_animation.Play(_idle, 0.15);
		}
	}
}
