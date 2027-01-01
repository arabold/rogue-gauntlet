using Godot;

/// <summary>
/// A small clutch of eggs. Until it hatches nothing points it out: no name, no outline, and aim-assist and
/// seeking spells pass it over (<see cref="ICombatTarget.IsConcealed"/>), though a hero who spots it can hit it with anything aimed at
/// it. One blow that takes all its health destroys it with everything inside. Any weaker hit bursts it, and so does a hero
/// who comes close, like a lurking monster (<see cref="AmbushComponent"/>). Its empty shells stay behind.
/// </summary>
public partial class EggClutch : HatchingNest
{
	/// <summary>Seconds the hero may stay that close, so running past does not always set it off.</summary>
	[Export(PropertyHint.Range, "0,10,0.05,suffix:s")] public float WakeDelay { get; set; } = .3f;
	[Export] public Node3D Eggs { get; set; }
	[Export] public Node3D Shells { get; set; }
	/// <summary>How the eggs burst open; <see cref="MonsterNest.Death"/> is how they are crushed.</summary>
	[Export] public NestDeath Hatching { get; set; }

	public override bool IsConcealed => !HasHatched;

	public override void _Ready()
	{
		base._Ready();
		if (Shells != null) Shells.Visible = false;
		if (HurtBoxComponent != null) HurtBoxComponent.DamageResolved += OnDamageResolved;
	}

	public override void _PhysicsProcess(double delta)
	{
		if (World != null && !HasHatched && NoticesHero(delta, WakeDelay, WorldSight.Blockers)) Hatch();
	}

	private void OnDamageResolved(int outcome, float amount, int emphasis)
	{
		// Bodies cannot enter the world from inside a contact's physics callback.
		if (amount > 0 && !HealthComponent.IsDead) Callable.From(Hatch).CallDeferred();
	}

	protected override void OnHatched() => Hatching?.Play();

	protected override void Empty()
	{
		base.Empty();
		Pulse?.SetProcess(false);
		if (Eggs != null) Eggs.Visible = false;
		if (Shells != null) Shells.Visible = true;
	}
}
