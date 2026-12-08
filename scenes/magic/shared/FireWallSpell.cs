using Godot;
using System.Collections.Generic;

/// <summary>Creates focus-owned static Fire Wall fields and burn activations, canceled with their focus.</summary>
public partial class FireWallSpell : Node, ICombatSpell
{
	private const float WallStep = ClearanceGrid.DefaultCellSize * 0.5f;
	private const float WallMargin = 0.15f;
	private const float ForwardMargin = 0.4f;
	private const float MinWallWidth = 0.6f;
	private const float MaxWarningHalfWidth = 12.0f;

	[Export] public FireWallDefinition Definition { get; set; }
	[Export] public PackedScene VisualScene { get; set; }
	[Export] public Node3D VisualRoot { get; set; }

	private readonly List<FireWallField> _fields = [];
	private readonly Dictionary<BuffController, BurningContact> _burns = [];
	public ulong Generation { get; private set; }

	public string DisplayName => Definition?.SpellName ?? "";
	public int LevelCount => Definition?.LevelCount ?? 0;
	public DamageDeliveryKind? Delivery => DamageDeliveryKind.AreaImpact;
	public IEnumerable<string> DescribeLevel(in SpellPower power) => Definition?.DescribeLevel(power) ?? [];

	public AttackWarning Warning(int level)
	{
		if (Definition?.IsValidLevel(level) != true) return default;
		float hw = Mathf.Min(Definition.MaxHalfWidth(level), MaxWarningHalfWidth);
		float zNear = -Definition.ForwardOffset + Definition.Depth * 0.5f;
		float zFar = -Definition.ForwardOffset - Definition.Depth * 0.5f;
		return AttackWarning.Covering([
			new Vector2(-hw, zNear),
			new Vector2(hw, zNear),
			new Vector2(hw, zFar),
			new Vector2(-hw, zFar)
		]);
	}

	public bool CanCast(in SpellCastContext context) => IsInstanceValid(context.Caster)
		&& Definition?.IsValidLevel(context.Power.Level) == true
		&& VisualScene != null && VisualRoot != null;

	public bool Cast(in SpellCastContext context, RandomNumberGenerator random)
	{
		if (!CanCast(in context)) return false;
		int level = context.Power.Level;
		if (!AreaCastLifecycle.TryCaptureFrame(this, in context, VisualRoot, random, out var cast)) return false;

		var node = VisualScene.Instantiate();
		if (node is not FireWallVisual visual)
		{
			node?.Free();
			return false;
		}

		Vector3 wallForward = cast.Facing;
		Vector3 wallRight = new Vector3(-wallForward.Z, 0f, wallForward.X).Normalized();
		Vector3 eye = Vector3.Up * 0.8f;
		FloorNavigation groundNav = cast.Caster.GetAncestorOrNull<INavigableWorld>()?.NavigationFor(NavigationLayer.Ground);

		float clearAhead = WorldSight.ClearDistance(cast.World, cast.Origin + eye, wallForward, Definition.ForwardOffset + ForwardMargin);
		float maxForward = Mathf.Clamp(clearAhead - ForwardMargin, 0.25f, Definition.ForwardOffset);
		float forwardDist = WalkableSpan(groundNav, cast.Origin, wallForward, maxForward);
		Vector3 anchor = cast.Origin + wallForward * forwardDist;

		float maxHalfWidth = Definition.MaxHalfWidth(level);
		float rightExtent = MeasureExtent(cast.World, groundNav, anchor, eye, wallRight, maxHalfWidth);
		float leftExtent = MeasureExtent(cast.World, groundNav, anchor, eye, -wallRight, maxHalfWidth);
		if (leftExtent + rightExtent < MinWallWidth)
		{
			leftExtent = MinWallWidth * 0.5f;
			rightExtent = MinWallWidth * 0.5f;
		}
		float clippedWidth = leftExtent + rightExtent;
		Vector3 center = anchor + wallRight * ((rightExtent - leftExtent) * 0.5f);

		visual.ConfigureWall(level, clippedWidth, Definition.Depth, Definition.Duration);
		var field = new FireWallField();
		field.Configure(this, cast, Definition, context.Power, visual, center, wallRight, wallForward, clippedWidth, Definition.Depth);
		VisualRoot.AddChild(field);
		field.GlobalPosition = center;
		field.AddChild(visual);
		visual.GlobalTransform = new Transform3D(Basis.LookingAt(wallForward, Vector3.Up), center);
		visual.ResetPhysicsInterpolation();

		float visibilityRadius = clippedWidth * 0.5f + Definition.Depth + 0.5f;
		AreaVisibility visibility = AreaVisibility.Capture(cast.World, center, visibilityRadius);
		visual.SetVisibility(visibility);

		_fields.RemoveAll(f => !IsInstanceValid(f));
		_fields.Add(field);
		return true;
	}

	private static float MeasureExtent(World3D world, FloorNavigation groundNav, Vector3 anchor, Vector3 eye, Vector3 direction, float maxExtent)
	{
		float clear = WorldSight.ClearDistance(world, anchor + eye, direction, maxExtent + WallMargin);
		float sightLimit = Mathf.Clamp(clear - WallMargin, 0f, maxExtent);
		return WalkableSpan(groundNav, anchor, direction, sightLimit);
	}

	private static float WalkableSpan(FloorNavigation groundNav, Vector3 origin, Vector3 direction, float maxDistance)
	{
		if (groundNav == null || maxDistance <= 0f || !groundNav.IsTraversable(origin, FloorNavigation.SizeStep))
			return maxDistance;
		float lastValid = 0f;
		for (float d = WallStep; d < maxDistance; d += WallStep)
		{
			if (!groundNav.IsTraversable(origin + direction * d, FloorNavigation.SizeStep))
				return lastValid;
			lastValid = d;
		}
		return groundNav.IsTraversable(origin + direction * maxDistance, FloorNavigation.SizeStep) ? maxDistance : lastValid;
	}

	/// <summary>Refresh this focus's burn on a surviving target without stacking its own casts.</summary>
	public void Ignite(Node3D caster, Node3D target, RandomNumberGenerator random, float damage)
	{
		ulong generation = Generation;
		BurningContact.Ignite(this, _burns, caster, target, Definition.BurnCondition, random,
			Definition.BurnDuration, Definition.BurnTickSeconds, damage, () => Generation == generation);
	}

	public void Cancel()
	{
		Generation++;
		var fields = _fields.ToArray();
		_fields.Clear();
		foreach (var field in fields)
			if (IsInstanceValid(field)) field.End();
		BurningContact.EndAll(_burns);
	}

	public override void _ExitTree() => Cancel();
}