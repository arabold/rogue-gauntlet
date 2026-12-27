using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Keeps a monster lying in wait until the hero gives it away. While dormant it is concealed
/// (<see cref="EnemyBase.IsConcealed"/>): aim-assist and seeking spells pass it over, it is hidden from the hero so its
/// nameplate (name and health bar) and monster x-ray stay off (<see cref="IHideable"/>), and it does not think or move
/// (<see cref="EnemyBehaviorComponent"/>). Blasts and blows
/// still hit it, which wakes it. It either shows a <see cref="Disguise"/> prop in place of its <see cref="Model"/> (a
/// real chest, gold outline and all, whose "Open Chest" springs the trap), or rests in its <see cref="DormantClip"/>:
/// a coil, or a pose sunk below the floor or into a wall that its <see cref="WakeClip"/> emerges from, or lies
/// <see cref="Buried"/>, out of sight and out of reach, and digs itself out. Using the disguise, coming within
/// <see cref="WakeRadius"/> in its sight for <see cref="WakeDelay"/>, or hitting it wakes it: it drops any disguise,
/// plays its <see cref="WakeClip"/> and goes for the hero. The chest mimic waits disguised; the snake lies coiled and
/// strikes at a hero who comes close, and a zombie waits beside its grave. A monster that can go back into hiding, such
/// as the tentacle, sinks away where it is (<see cref="LieLow"/>) or starts over from another of its
/// <see cref="LurkSites"/> (<see cref="MonsterDiveAction"/>).
/// </summary>
[GlobalClass]
public partial class AmbushComponent : Node
{
	private static readonly StringName PlayerGroup = "player";
	// Every ambusher in the tree: a swimming one checks its spacing each tick, too often to collect a node group for.
	private static readonly List<AmbushComponent> Present = [];
	// Room between two lurkers in the same water, wide enough that their bodies and hitboxes stay apart.
	private const float LurkSpacing = 2;
	// How often a waiting monster looks for the hero; well under any wake delay, and cheaper than every tick.
	private const float ScanInterval = .15f;
	// Shortest way to a new hiding spot: time for the nameplate to fade where the monster vanished
	// instead of pointing to the new one.
	private const float HideFade = .5f;

	[Export] public EnemyBase Actor { get; set; }
	/// <summary>The monster's own model, hidden while a disguise stands in for it.</summary>
	[Export] public Node3D Model { get; set; }
	/// <summary>Optional prop scene shown in the monster's place, such as a chest; using its interaction springs the trap.</summary>
	[Export] public PackedScene Disguise { get; set; }
	[Export] public AnimationPlayer AnimationPlayer { get; set; }
	[Export] public AnimationTree AnimationTree { get; set; }
	/// <summary>The clip an undisguised monster rests in while it waits, such as a coil; none keeps its idle.</summary>
	[Export] public StringName DormantClip { get; set; } = "";
	/// <summary>The clip it wakes with, before its AI takes over; none wakes it at once.</summary>
	[Export] public StringName WakeClip { get; set; } = "Wake";
	/// <summary>
	/// Lies under the ground: unseen, and neither solid nor hit by anything, so only a close hero wakes it. It comes out
	/// with its ordinary entrance (<see cref="EnemyBehaviorComponent.PlayEntrance"/>) instead of a wake clip.
	/// </summary>
	[Export] public bool Buried { get; set; }
	/// <summary>How close the hero must come, horizontally and in its sight, to wake it.</summary>
	[Export(PropertyHint.Range, "0.5,10,0.1,suffix:m")] public float WakeRadius { get; set; } = 1.8f;
	/// <summary>Seconds the hero may stay that close before it wakes; 0 wakes it the moment the hero arrives.</summary>
	[Export(PropertyHint.Range, "0,10,0.1,suffix:s")] public float WakeDelay { get; set; } = 2.5f;
	/// <summary>Optional subtle hint shown only while it waits, such as bubbles over the tentacle's pool.</summary>
	[Export] public Node3D Tell { get; set; }

	public AmbushState State { get; private set; } = AmbushState.Waiting;
	/// <summary>Waiting or waking: the monster's own behavior has not taken over yet.</summary>
	public bool IsDormant => State != AmbushState.Hunting;
	/// <summary>Whether something gave it away; its wake clip may still be playing.</summary>
	public bool IsAwake => State != AmbushState.Waiting;

	/// <summary>
	/// Where the monster may lie in wait, each facing the way it watches; the floor hands a water monster the banks of its
	/// own pool. Empty for one that only ever waits where it spawned.
	/// </summary>
	public IReadOnlyList<Transform3D> LurkSites { get; set; } = [];
	/// <summary>On its unseen way to another site; it stays where it vanished until it gets there.</summary>
	public bool IsTravelling => !_travel.IsReady;
	/// <summary>Hides from the hero at its site until woken, so nothing may move it closer to them.</summary>
	public bool HoldsSite { get; private set; }
	/// <summary>Seconds of play since its own behavior took over; 0 while dormant.</summary>
	public double HuntingSeconds => IsDormant ? 0 : _hunting;

	[Signal] public delegate void WokeEventHandler();
	/// <summary>It went back into hiding after it had woken (<see cref="LieLow"/>, <see cref="Hide"/>).</summary>
	[Signal] public delegate void HidEventHandler();

	/// <summary>Only guards placed together share the first sighting or hit, even across successive packs in one room.</summary>
	internal void JoinFormation(List<AmbushComponent> guards)
	{
		_formation = guards;
		_place = guards.Count;
		guards.Add(this);
	}

	private List<AmbushComponent> _formation;
	private int _place;

	private uint _bodyLayer, _hurtBoxLayer;

	private Node3D _disguise;
	private float _near;
	private Transform3D _site;
	private Cooldown _travel;
	private Cooldown _patience;
	private double _hunting;
	private Cooldown _scan;

	public override void _EnterTree() => Present.Add(this);
	public override void _ExitTree() => Present.Remove(this);

	public override void _Ready()
	{
		if (Actor == null || ((Disguise != null || Buried) && Model == null))
		{
			GD.PushError($"{GetParent()?.Name}/{Name}: assign Actor, and a Model for a Disguise or a burial; the monster does not wait.");
			State = AmbushState.Hunting;
			return;
		}
		Actor.HurtBoxComponent.DamageTaken += OnDamageTaken;
		if (Buried)
		{
			(_bodyLayer, _hurtBoxLayer) = (Actor.CollisionLayer, Actor.HurtBoxComponent.CollisionLayer);
			Actor.CollisionLayer = Actor.HurtBoxComponent.CollisionLayer = 0;
			Model.Visible = false;
			if (AnimationTree != null) AnimationTree.Active = false;
			return;
		}
		// Deferred: the actor is still readying its children, and the disguise must not join the monster's x-ray.
		if (Disguise != null) Callable.From(PutOnDisguise).CallDeferred();
		else Rest();
	}

	/// <summary>Holds the dormant clip, if there is one, in place of the monster's ordinary animation.</summary>
	private void Rest()
	{
		if (string.IsNullOrEmpty(DormantClip) || AnimationPlayer?.HasAnimation(DormantClip) != true) return;
		if (AnimationTree != null) AnimationTree.Active = false;
		AnimationPlayer.Play(DormantClip);
	}

	/// <summary>
	/// Sends an awake monster back into hiding at <paramref name="site"/>. For <paramref name="travel"/> seconds it is on
	/// its way: nothing wakes it, no <see cref="Tell"/> shows, and it stays where it vanished. Once there its tell gives it
	/// away, but for <paramref name="patience"/> more seconds only a hit wakes it, so it does not strike the moment it
	/// arrives. With <paramref name="holdsSite"/> it stays there until woken, whatever the hero does.
	/// </summary>
	public void Hide(Transform3D site, float travel, float patience, bool holdsSite = false)
	{
		if (State != AmbushState.Hunting || Actor.IsDead) return;
		WaitAgain(patience);
		_site = site;
		HoldsSite = holdsSite;
		_travel.Start(Mathf.Max(travel, HideFade));
		Rest();
		if (CombatTrace.Enabled) CombatTrace.Write(Actor, "ambush.hid", ("site", CombatTrace.Vector(site.Origin)), ("travel", travel), ("patience", patience));
		EmitSignalHid();
	}

	private void Arrive()
	{
		Actor.GlobalPosition = _site.Origin;
		Actor.MovementComponent.SnapLookAtDirection(-_site.Basis.Z);
		Actor.ResetPhysicsInterpolation();
		if (Tell != null) Tell.Visible = true;
	}

	private void PutOnDisguise()
	{
		if (State != AmbushState.Waiting || !GodotObject.IsInstanceValid(Actor)) return;
		_disguise = Disguise.Instantiate<Node3D>();
		// Beside the model's pivot, so it stands and faces exactly where the monster does, yet outside the pivot whose
		// meshes the monster's x-ray outlines: the prop shows only its own.
		_disguise.Transform = Model.GetParent<Node3D>().Transform;
		Actor.AddChild(_disguise);
		Model.Visible = false;
		foreach (var body in _disguise.FindChildren("*", "PhysicsBody3D", true, false).OfType<PhysicsBody3D>())
			Actor.AddCollisionExceptionWith(body);
		// The prop wires its own interaction when it is ready; take it over after that.
		if (_disguise.IsNodeReady()) ArmTrap();
		else _disguise.Ready += ArmTrap;
	}

	/// <summary>Using the prop (opening the chest) springs the trap instead; a prop without an interaction has none.</summary>
	private void ArmTrap()
	{
		var interaction = _disguise.FindChildren("*", "", true, false).OfType<InteractiveComponent>().FirstOrDefault();
		if (interaction == null) return;
		interaction.CommitHandler = (reservation, actor) =>
		{
			Wake(reservation.Actor);
			return InteractionCommitResult.Success;
		};
	}

	private void OnDamageTaken(float amount, Vector3 attackDirection) => Wake(ClosestPlayer());

	public override void _PhysicsProcess(double delta)
	{
		if (Actor?.IsDead != false) return;
		if (State == AmbushState.Hunting) _hunting += delta;
		if (State != AmbushState.Waiting) return;
		if (!_travel.IsReady)
		{
			if (_travel.Tick(delta)) Arrive();
			return;
		}
		if (!_patience.IsReady)
		{
			_patience.Tick(delta);
			return;
		}
		if (!_scan.Tick(delta)) return;
		_scan.Start(ScanInterval);
		var player = ClosestPlayer();
		bool near = player != null && IsInWakeReach(player);
		_near = near ? _near + ScanInterval : 0;
		if (near && _near >= WakeDelay) Wake(player);
	}

	/// <summary>Whether <paramref name="player"/> is close enough and in its sight, so staying there wakes it.</summary>
	public bool IsInWakeReach(Player player) => player.GlobalPosition.HorizontalDistanceTo(Actor.GlobalPosition) <= WakeRadius
		&& WorldSight.IsClearPastRailings(Actor.GetWorld3D(), Actor.GlobalPosition + Vector3.Up, player.GlobalPosition + Vector3.Up,
			// From underground only walls keep the hero out of its reach, not the graves it lies among.
			mask: Buried ? WorldSight.Structure : WorldSight.Blockers);

	/// <summary>
	/// Gives the monster away: it drops any disguise, plays its wake clip, then hunts <paramref name="target"/>. It stops
	/// being concealed at once, so <see cref="Woke"/> also tells its actor it may show again.
	/// </summary>
	public void Wake(Node3D target)
	{
		if (State != AmbushState.Waiting || !_travel.IsReady) return;
		State = AmbushState.Waking;
		if (_formation is { } guards)
		{
			foreach (var guard in guards)
			{
				if (!GodotObject.IsInstanceValid(guard) || !guard.IsInsideTree() || guard.Actor.IsDead) continue;
				guard._formation = null;
				if (guard != this) guard.Wake(target);
			}
			guards.Clear();
		}
		SetPhysicsProcess(false);
		if (GodotObject.IsInstanceValid(_disguise)) _disguise.QueueFree();
		if (Model != null) Model.Visible = true;
		if (CombatTrace.Enabled) CombatTrace.Write(Actor, "ambush.woke", ("target", CombatTrace.Identity(target)));
		EmitSignalWoke();
		if (Tell != null) Tell.Visible = false;
		if (Buried)
		{
			(Actor.CollisionLayer, Actor.HurtBoxComponent.CollisionLayer) = (_bodyLayer, _hurtBoxLayer);
			Hunt(target);
			Actor.EnemyBehaviorComponent.PlayEntrance(_place);
			return;
		}
		if (TryOpen(target)) return;
		double duration = AnimationPlayer?.HasAnimation(WakeClip) == true ? AnimationPlayer.GetAnimation(WakeClip).Length : 0;
		if (duration <= 0)
		{
			Hunt(target);
			return;
		}
		if (AnimationTree != null) AnimationTree.Active = false;
		AnimationPlayer.Play(WakeClip);
		GetTree().CreateTimer(duration, false, true).Timeout += () => Hunt(target);
	}

	/// <summary>
	/// Springs straight out with the monster's ambush opening (<see cref="MonsterAction.OpensAmbush"/>) instead of its
	/// wake clip, when the hero is in position for it; false leaves the wake clip to play.
	/// </summary>
	private bool TryOpen(Node3D target)
	{
		var behavior = Actor.EnemyBehaviorComponent;
		if (!GodotObject.IsInstanceValid(target) || !target.IsInsideTree() || behavior == null) return false;
		behavior.SetTarget(target);
		if (!behavior.CanRequestAction(MonsterActionFilter.Opening)) return false;
		Hunt(target);
		return behavior.TryRequestAction(MonsterActionFilter.Opening) == ActorActionRequestResult.Success;
	}

	/// <summary>After the wake clip the monster's own behavior takes over, already on the hero.</summary>
	private void Hunt(Node3D target)
	{
		if (!GodotObject.IsInstanceValid(Actor) || Actor.IsDead) return;
		if (AnimationTree != null) AnimationTree.Active = true;
		State = AmbushState.Hunting;
		_hunting = 0;
		SetPhysicsProcess(true);
		var behavior = Actor.EnemyBehaviorComponent;
		if (GodotObject.IsInstanceValid(target) && target.IsInsideTree())
		{
			behavior.SetTarget(target);
			behavior.SetBehavior(EnemyBehaviorState.Chasing);
		}
	}

	/// <summary>
	/// Goes back into hiding where it is: sinks into its <see cref="DormantClip"/> through its wake clip in reverse and
	/// waits to be woken again, by a close hero only after <paramref name="seconds"/>. For ambushers without a disguise.
	/// </summary>
	internal void LieLow(float seconds)
	{
		if (State != AmbushState.Hunting || Actor.IsDead || Disguise != null) return;
		WaitAgain(seconds);
		if (AnimationTree != null) AnimationTree.Active = false;
		if (AnimationPlayer?.HasAnimation(WakeClip) == true) AnimationPlayer.PlayBackwards(WakeClip);
		if (AnimationPlayer?.HasAnimation(DormantClip) == true) AnimationPlayer.Queue(DormantClip);
		if (Tell != null) Tell.Visible = true;
		EmitSignalHid();
	}

	/// <summary>Forgets the hero and lies in wait, for <paramref name="patience"/> seconds woken only by a hit.</summary>
	private void WaitAgain(float patience)
	{
		State = AmbushState.Waiting;
		HoldsSite = false;
		_near = 0;
		_scan = default;
		_patience.Start(patience);
		Actor.EnemyBehaviorComponent.ForgetTarget();
		SetPhysicsProcess(true);
	}

	/// <summary>
	/// Whether another living ambusher lies too close to <paramref name="spot"/>, or is on its way there; one on its way
	/// still holds the spot it leaves, where its body stays until it arrives. With <paramref name="from"/>, only one the move there would bring it closer to, so two that already crowd each other can part.
	/// </summary>
	public bool IsTaken(Vector3 spot, Vector3? from = null)
	{
		foreach (var other in Present)
		{
			if (other == this || other.Actor?.IsDead != false) continue;
			if (Crowds(other.Actor.GlobalPosition) || (other.IsTravelling && Crowds(other._site.Origin))) return true;
		}
		return false;

		bool Crowds(Vector3 place)
		{
			float distance = place.HorizontalDistanceTo(spot);
			return distance < LurkSpacing && (from is not Vector3 start || distance < place.HorizontalDistanceTo(start));
		}
	}

	/// <summary>The nearest living hero, seen or not; null without one.</summary>
	public Player ClosestPlayer()
	{
		Player closest = null;
		float best = float.PositiveInfinity;
		foreach (Node node in GetTree().GetNodesInGroup(PlayerGroup))
		{
			if (node is not Player { IsDead: false } player) continue;
			float distance = player.GlobalPosition.DistanceSquaredTo(Actor.GlobalPosition);
			if (distance < best) (best, closest) = (distance, player);
		}
		return closest;
	}
}

/// <summary>Where a monster lying in wait is: still waiting, playing its wake clip, or hunting with its own behavior.</summary>
public enum AmbushState
{
	Waiting,
	Waking,
	Hunting,
}