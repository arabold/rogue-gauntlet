using Godot;
using System.Collections.Generic;

/// <summary>
/// Raises every ally that falls near the caster, from its own body and as often as it falls, for as long as the caster
/// lives. A dying ally is claimed on the spot, so its body lies there glowing until a cast lifts it. When the caster dies,
/// the waiting bodies fade and everything it raised falls with it.
/// </summary>
public partial class RaiseFallenSpell : Node, ICombatSpell
{
	private static readonly StringName Group = "raises_fallen";
	private const float CrumbleSeconds = .5f;

	[Export] public RaiseProfile Profile { get; set; }

	private readonly List<(EnemyBase Body, double FellAt, Node3D Glow)> _bodies = [];
	private readonly List<EnemyBase> _risen = [];
	private EnemyBase _caster;

	public string DisplayName => "Raise the Fallen";
	public int LevelCount => 1;
	public IEnumerable<string> DescribeLevel(in SpellPower power) => ["Raises fallen allies"];

	// Raising harms nobody. Only the risen actors' own attacks mark danger.
	public AttackWarning Warning(int level) => default;

	public override void _EnterTree()
	{
		_caster = this.GetAncestorOrNull<EnemyBase>();
		AddToGroup(Group);
	}

	/// <summary>Offers <paramref name="fallen"/> to the living casters around it; the first in reach holds its body.</summary>
	internal static void Offer(EnemyBase fallen)
	{
		if (fallen.DeathComponent is not { ReturnScene: not null, IsHeld: false }) return;
		foreach (var node in fallen.GetTree().GetNodesInGroup(Group))
			if (node is RaiseFallenSpell spell && spell.TryClaim(fallen)) return;
	}

	private bool TryClaim(EnemyBase body)
	{
		if (Profile?.IsValid != true || !IsInstanceValid(_caster) || _caster.IsDead || _caster.IsPossessed || body == _caster
			|| body.GlobalPosition.HorizontalDistanceTo(_caster.GlobalPosition) > Profile.Radius
			|| !ReferenceEquals(body.GetAncestorOrNull<IActorSpawnWorld>(), _caster.GetAncestorOrNull<IActorSpawnWorld>())) return false;
		body.DeathComponent.HoldBody();
		var glow = Profile.BodyEffect?.Instantiate<Node3D>();
		if (glow != null)
		{
			VisualHelper.Mark(glow);
			body.AddChild(glow);
		}
		_bodies.Add((body, FrameClock.Seconds, glow));
		return true;
	}

	public bool CanCast(in SpellCastContext context)
	{
		_bodies.RemoveAll(entry => !IsPresent(entry.Body));
		return _bodies.Count > 0;
	}

	public bool Cast(in SpellCastContext context, RandomNumberGenerator random)
	{
		if (random == null || !CanCast(in context)) return false;
		var world = context.Caster.GetAncestorOrNull<IActorSpawnWorld>();
		_risen.RemoveAll(risen => !IsPresent(risen) || risen.IsDead);
		foreach (var entry in _bodies.ToArray())
		{
			// One still falling waits for the next cast.
			if (FrameClock.Seconds - entry.FellAt < Profile.SettleTime) continue;
			_bodies.Remove(entry);
			entry.Glow?.QueueFree();
			if (RisenActor.Raise(world, entry.Body, Profile.ReturnHealth, random, Profile.RisenEffect) is not { } risen) continue;
			_risen.Add(risen);
			if (CombatTrace.Enabled) CombatTrace.Write(context.Caster, "spell.raised", ("monster", risen.Definition.Id));
		}
		return true;
	}

	/// <summary>The caster is gone: bodies stay down, and its death takes everything it raised with it.</summary>
	public void Cancel()
	{
		RemoveFromGroup(Group);
		foreach (var (body, _, glow) in _bodies)
		{
			if (!IsPresent(body)) continue;
			glow?.QueueFree();
			body.DeathComponent.ReleaseBody();
		}
		_bodies.Clear();
		// A floor being torn down cancels its casters too, and must not kill anyone.
		if (IsInstanceValid(_caster) && _caster.IsDead)
			foreach (var risen in _risen) Fell(risen);
		_risen.Clear();
	}

	private static void Fell(EnemyBase risen)
	{
		if (!IsPresent(risen) || risen.IsDead) return;
		risen.HealthComponent.TakeDamage(risen.HealthComponent.MaxHealth);
		if (risen.IsDead) return;
		// Caught still getting up, which nothing can kill: it stops there and fades.
		risen.StopActing();
		risen.CollisionLayer = 0;
		foreach (var child in risen.GetChildren())
			if (child is ReviveComponent revive) revive.SetPhysicsProcess(false);
		FadeOutComponent.FadeOutAndFree(risen, CrumbleSeconds);
	}

	private static bool IsPresent(EnemyBase actor) => IsInstanceValid(actor) && !actor.IsQueuedForDeletion();
}
