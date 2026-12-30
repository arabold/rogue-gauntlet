using Godot;

/// <summary>
/// A single poison hazard along a blob's path. The same ring of stamps drives both the floor mesh and occupancy,
/// so overlapping footprints never multiply damage. Gameplay is independent of the cosmetic decal switch.
/// </summary>
[GlobalClass]
public partial class AcidTrailComponent : MultiMeshInstance3D
{
	[Export] public bool Enabled { get; set; } = true;
	[Export] public MovementComponent Movement { get; set; }
	[Export] public HealthComponent Health { get; set; }
	[Export] public HealthOverTime Poison { get; set; }
	[Export(PropertyHint.Range, "0.1,1,0.05,suffix:m")] public float Spacing { get; set; } = .45f;
	[Export(PropertyHint.Range, "0.25,2,0.05,suffix:m")] public float Radius { get; set; } = .5f;
	[Export(PropertyHint.Range, "0.1,15,0.1,suffix:s")] public float Lifetime { get; set; } = 6;
	[Export(PropertyHint.Range, "1,64,1")] public int Capacity { get; set; } = 32;

	private (Vector3 Center, float Remaining)[] _stamps = [];
	private int _next;
	private Vector3 _previous;
	private float _distance;
	private Player _hero;
	private BuffController _occupant;
	private ExplorationVisibility _exploration;

	public override void _Ready()
	{
		if (!Enabled) { SetPhysicsProcess(false); return; }
		if (Movement?.Actor == null || Health == null || Poison?.IsValid != true || MaterialOverride == null)
		{
			GD.PushError("An acid trail requires movement, health, poison and a floor material.");
			SetPhysicsProcess(false);
			return;
		}
		ProcessPhysicsPriority = CombatPhysics.Damage;
		_exploration = new ExplorationVisibility(this);
		_stamps = new (Vector3, float)[Capacity];
		Multimesh = new MultiMesh
		{
			TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true,
			Mesh = new PlaneMesh { Size = Vector2.One * Radius * 2.2f }, InstanceCount = Capacity,
			VisibleInstanceCount = 0
		};
		TopLevel = true;
		GlobalTransform = Transform3D.Identity;
		ResetPhysicsInterpolation();
		_previous = Movement.Actor.GlobalPosition;
	}

	public override void _PhysicsProcess(double delta)
	{
		Vector3 position = Movement.Actor.GlobalPosition;
		float step = position.HorizontalDistanceTo(_previous);
		_previous = position;
		if (step > Spacing) _distance = 0; // A teleport never paints a path.
		else if (step > 0 && !Health.IsDead && Movement.Actor.IsOnFloor())
		{
			_distance += step;
			if (_distance >= Spacing)
			{
				_distance -= Spacing;
				if (_exploration.IsRevealed(position)) Place(position);
			}
		}

		if (!IsInstanceValid(_hero) || !_hero.IsInsideTree())
			_hero = GetTree().GetFirstNodeInGroup(CombatAllegiance.PlayerGroup) as Player;
		bool canTouch = IsVisibleInTree() && _hero != null && !_hero.HealthComponent.IsDead;
		bool inside = false;
		bool live = false;
		for (int i = 0; i < Multimesh.VisibleInstanceCount; i++)
		{
			ref var stamp = ref _stamps[i];
			if (stamp.Remaining <= 0) continue;
			stamp.Remaining -= (float)delta;
			if (stamp.Remaining < .5f)
				Multimesh.SetInstanceCustomData(i, new Color(Mathf.Clamp(stamp.Remaining * 2, 0, 1), 0, 0));
			live |= stamp.Remaining > 0;
			if (!canTouch || inside || stamp.Remaining <= 0) continue;
			Vector3 offset = _hero.GlobalPosition - stamp.Center;
			inside = Mathf.Abs(offset.Y) < 1.5f && offset.Horizontal().LengthSquared() <= Radius * Radius;
		}
		if (!live && Multimesh.VisibleInstanceCount > 0)
		{
			_next = 0;
			Multimesh.VisibleInstanceCount = 0;
		}
		SetOccupant(inside ? _hero.BuffController : null);
	}

	private void Place(Vector3 position)
	{
		_stamps[_next] = (position, Lifetime);
		Multimesh.SetInstanceTransform(_next, new Transform3D(Basis.Identity, position));
		Multimesh.SetInstanceCustomData(_next, Colors.White);
		Multimesh.VisibleInstanceCount = Mathf.Max(Multimesh.VisibleInstanceCount, _next + 1);
		_next = (_next + 1) % _stamps.Length;
	}

	private void SetOccupant(BuffController buffs)
	{
		if (buffs == _occupant) return;
		if (IsInstanceValid(_occupant)) _occupant.Hold(Poison, this, false, narrate: false);
		_occupant = buffs;
		_occupant?.Hold(Poison, this, true, narrate: false, DamageCredit.Of(Movement.Actor));
	}

	public override void _ExitTree() => SetOccupant(null);
}