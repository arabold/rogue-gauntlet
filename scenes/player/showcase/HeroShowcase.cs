using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// A hero on display: a class's model wearing whatever an inventory has equipped, idling and every so often showing
/// off what it carries: an attack with the held weapon, a guard with the shield, a cheer. Equipping something shows
/// at once and plays that item's flourish. Given <see cref="Poses"/>, a hero that is only waiting strikes one of those
/// at random instead: nobody swings a weapon at nothing while standing at the dungeon's door. It is a model and its animations, never a <see cref="Player"/>: nothing
/// here fights, moves or takes input, so menus can show it freely.
/// </summary>
[GlobalClass]
public partial class HeroShowcase : Node3D
{
	private static readonly StringName WeaponFlourishClip = "weapon_flourish";

	/// <summary>Dresses the model from the inventory, with the game's own grips and mounts.</summary>
	[Export] public PackedScene AttachmentManagerScene { get; set; }
	/// <summary>Maps a weapon's attack style to the rig's clip, as the player's attacks do.</summary>
	[Export] public AttackAnimationProfile Animations { get; set; }
	/// <summary>Seconds of idling between flourishes.</summary>
	[Export(PropertyHint.Range, "1,30,0.5,suffix:s")] public float FlourishInterval { get; set; } = 4.5f;
	[Export(PropertyHint.Range, "0,1,0.05,suffix:s")] public float BlendSeconds { get; set; } = 0.2f;
	/// <summary>The clip for a held shield.</summary>
	[Export] public StringName GuardClip { get; set; } = "Block";
	/// <summary>The clip for worn armor, and for a hero with nothing to show off.</summary>
	[Export] public StringName CheerClip { get; set; } = "Cheer";
	/// <summary>When false, suppresses automatic idle poses/flourishes so scripted cutscenes own the pose.</summary>
	[Export] public bool AutoFlourish { get; set; } = true;
	/// <summary>
	/// What an idle hero does every <see cref="FlourishInterval"/>, one picked at random and never the same twice
	/// running. Empty, it shows off its gear in turn instead. Newly equipped gear is shown off either way.
	/// </summary>
	[Export] public ShowcasePose[] Poses { get; set; } = [];

	/// <summary>The inventory the hero wears; null until a hero is shown.</summary>
	public Inventory Inventory { get; private set; }
	/// <summary>The clip playing now: the idle, or the current flourish.</summary>
	public StringName CurrentClip => _animation?.CurrentAnimation ?? "";
	/// <summary>True while a scripted skeleton pose override (such as <see cref="ApplyStandoffPose"/>) owns the bones.</summary>
	public bool IsCustomPoseActive { get; private set; }
	/// <summary>Runtime blend-shape eye animator bound to the shown character model.</summary>
	public HeroEyeAnimator Eyes { get; } = new();

	private CharacterClass _class;
	private Node3D _model;
	private AnimationPlayer _animation;
	private Action _unsubscribe = () => { };
	private double _untilFlourish;
	private double _flourishRemaining;
	private int _nextFlourish;
	private ShowcasePose _lastPose;
	private StringName _loopClip = "";
	private float _loopSpeed = 1f;
	/// <summary>The clips still to play of the pose under way.</summary>
	private readonly Queue<StringName> _poseClips = new();

	/// <summary>
	/// Shows <paramref name="characterClass"/>'s hero wearing what <paramref name="inventory"/> has equipped, and keeps
	/// following that inventory.
	/// </summary>
	public void Show(CharacterClass characterClass, Inventory inventory)
	{
		Clear();
		_class = characterClass;
		Inventory = inventory;

		_model = CharacterModel.Instantiate(characterClass);
		AddChild(_model);
		_animation = CharacterModel.FindAnimationPlayer(_model);
		Eyes.Attach(_model);
		var attachments = AttachmentManagerScene.Instantiate<BoneAttachmentManager>();
		attachments.Subject = _model;
		attachments.Inventory = inventory;
		attachments.AttachmentNodes = new Godot.Collections.Dictionary<AttachmentType, BoneAttachment3D>(
			CharacterModel.ResolveAttachments(_model, characterClass));
		_model.AddChild(attachments);
		_unsubscribe = this.SubscribeUntilExit(inventory, i => i.ItemEquipped += OnItemEquipped, i => i.ItemEquipped -= OnItemEquipped);

		_nextFlourish = 0;
		PlayIdle();
	}

	/// <summary>
	/// Takes the hero off display: its model goes and it stops following the inventory, so a showcase nobody is
	/// looking at neither animates nor dresses itself as gear changes.
	/// </summary>
	public void Clear()
	{
		ClearCustomPose();
		Eyes.Clear();
		_unsubscribe();
		_unsubscribe = () => { };
		_poseClips.Clear();
		_loopClip = "";
		if (_model != null)
		{
			RemoveChild(_model);
			_model.QueueFree();
		}
		_model = null;
		_animation = null;
		Inventory = null;
	}

	/// <summary>A class's starting kit with everything wearable worn, as a new run begins.</summary>
	public static Inventory StartingGear(CharacterClass characterClass)
	{
		Inventory inventory = characterClass.CreateStartingInventory();
		inventory.EquipAll();
		return inventory;
	}

	/// <summary>Plays a named animation clip (or <c>"weapon_flourish"</c> for the held weapon's attack) on demand.</summary>
	public void PlayClip(StringName clip, bool loop = false, float speed = 1f)
	{
		if (_animation == null || clip.IsEmpty)
		{
			return;
		}

		ClearCustomPose();
		_poseClips.Clear();
		_loopClip = "";
		if (clip == WeaponFlourishClip)
		{
			if (Inventory?.EquippedWeapon is { } weapon && AttackOf(weapon) is { } attack)
			{
				Flourish(attack.Clip, attack.Speed);
			}
			else
			{
				Flourish(CheerClip, 1f);
			}
			return;
		}

		if (!_animation.HasAnimation(clip))
		{
			return;
		}

		float playbackSpeed = Mathf.Max(0.1f, speed);
		_animation.Play(clip, BlendSeconds, playbackSpeed);
		if (loop)
		{
			_loopClip = clip;
			_loopSpeed = playbackSpeed;
			_flourishRemaining = float.PositiveInfinity;
		}
		else
		{
			_flourishRemaining = _animation.GetAnimation(clip).Length / playbackSpeed;
		}
	}

	/// <summary>Returns the hero to its default idle clip.</summary>
	public void PlayIdlePose()
	{
		ClearCustomPose();
		PlayIdle();
	}

	/// <summary>Applies the shared 43-joint low-angle standoff pose across all hero classes.</summary>
	public void ApplyStandoffPose()
	{
		if (_model == null)
		{
			return;
		}

		_poseClips.Clear();
		_loopClip = "";
		_flourishRemaining = 0;
		if (_animation != null)
		{
			_animation.Stop(true);
			_animation.Active = false;
		}
		HeroStandoffPose.Apply(CharacterModel.FindSkeleton(_model));
		IsCustomPoseActive = true;
	}

	/// <summary>Restores normal AnimationPlayer bone driving after a custom pose override.</summary>
	public void ClearCustomPose()
	{
		if (!IsCustomPoseActive)
		{
			return;
		}

		IsCustomPoseActive = false;
		if (_model != null)
		{
			CharacterModel.FindSkeleton(_model)?.ResetBonePoses();
		}
		if (_animation != null)
		{
			_animation.Active = true;
		}
	}

	/// <summary>Sets the hero's eye squint and downward gaze weights in <c>[0, 1]</c>.</summary>
	public void SetEyeExpression(float squint, float lookDown, bool immediate = false) =>
		Eyes.SetExpression(squint, lookDown, immediate);

	/// <summary>Triggers a crisp button-eye blink cycle.</summary>
	public void TriggerBlink(float duration = 0.16f) => Eyes.TriggerBlink(duration);

	public override void _Process(double delta)
	{
		Eyes.Update(delta);
		if (_animation == null)
		{
			return;
		}

		if (!_loopClip.IsEmpty)
		{
			if (!_animation.IsPlaying() && _animation.HasAnimation(_loopClip))
			{
				_animation.Play(_loopClip, BlendSeconds, _loopSpeed);
			}
			return;
		}

		if (_flourishRemaining > 0)
		{
			_flourishRemaining -= delta;
			if (_flourishRemaining <= 0 && !PlayNextPoseClip())
			{
				PlayIdle();
			}
			return;
		}

		if (!AutoFlourish)
		{
			return;
		}

		_untilFlourish -= delta;
		if (_untilFlourish <= 0 && Poses.Length > 0)
		{
			StrikePose();
		}
		else if (_untilFlourish <= 0)
		{
			// Each flourish in turn, so a hero with a weapon and a shield shows both.
			List<(StringName Clip, float Speed)> flourishes = Flourishes();
			var (clip, speed) = flourishes[_nextFlourish++ % flourishes.Count];
			Flourish(clip, speed);
		}
	}

	/// <summary>Putting something on shows it off at once; jewelry does not show on the body.</summary>
	private void OnItemEquipped(EquipableItem item, EquipmentSlot slot)
	{
		_poseClips.Clear();
		switch (item)
		{
			case Weapon weapon when AttackOf(weapon) is { } attack:
				Flourish(attack.Clip, attack.Speed);
				break;
			case Armor when slot == EquipmentSlot.ShieldHand:
				Flourish(GuardClip, 1);
				break;
			case Armor:
				Flourish(CheerClip, 1);
				break;
		}
	}

	/// <summary>What the hero can show off right now, in the order it does.</summary>
	private List<(StringName Clip, float Speed)> Flourishes()
	{
		var flourishes = new List<(StringName, float)>();
		if (Inventory.EquippedWeapon is { } weapon && AttackOf(weapon) is { } attack)
		{
			flourishes.Add(attack);
		}
		if (Inventory.EquippedItems[EquipmentSlot.ShieldHand]?.Item is Armor)
		{
			flourishes.Add((GuardClip, 1));
		}
		if (flourishes.Count == 0)
		{
			flourishes.Add((CheerClip, 1));
		}
		return flourishes;
	}

	/// <summary>The weapon's attack on this rig, sped to the weapon's own swing time; null if the rig has no clip for it.</summary>
	private (StringName Clip, float Speed)? AttackOf(Weapon weapon)
	{
		if (Animations == null || !Animations.TryGetBinding(weapon.AttackStyle, out AttackAnimationBinding binding)
			|| !_animation.HasAnimation(binding.Clip))
		{
			return null;
		}

		float length = (float)_animation.GetAnimation(binding.Clip).Length;
		return (binding.Clip, Mathf.Clamp(length / Mathf.Max(0.1f, (float)weapon.PerformDuration), 0.75f, 1.75f));
	}

	/// <summary>Starts a pose picked at random from those the rig can play, never the one just struck.</summary>
	private void StrikePose()
	{
		ShowcasePose[] playable = [.. Poses.Where(pose => pose != null && pose.Clips.Length > 0 && pose.Clips.All(clip => _animation.HasAnimation(clip)))];
		ShowcasePose[] fresh = [.. playable.Where(pose => pose != _lastPose)];
		ShowcasePose[] choices = fresh.Length > 0 ? fresh : playable;
		if (choices.Length == 0)
		{
			_untilFlourish = FlourishInterval;
			return;
		}

		_lastPose = choices[GD.RandRange(0, choices.Length - 1)];
		foreach (StringName clip in _lastPose.Clips)
		{
			_poseClips.Enqueue(clip);
		}
		PlayNextPoseClip();
	}

	private bool PlayNextPoseClip()
	{
		if (!_poseClips.TryDequeue(out StringName clip))
		{
			return false;
		}

		Flourish(clip, 1);
		return true;
	}

	private void Flourish(StringName clip, float speed)
	{
		if (!_animation.HasAnimation(clip))
		{
			return;
		}

		_animation.Play(clip, BlendSeconds, speed);
		_flourishRemaining = _animation.GetAnimation(clip).Length / speed;
	}

	private void PlayIdle()
	{
		_poseClips.Clear();
		_loopClip = "";
		_flourishRemaining = 0;
		_untilFlourish = FlourishInterval;
		if (_animation.HasAnimation(_class.PreviewAnimation))
		{
			_animation.Play(_class.PreviewAnimation, BlendSeconds);
		}
	}
}
