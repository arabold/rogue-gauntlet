using Godot;

/// <summary>Applies a spell effect once when a visible target meets the caster's gaze.</summary>
public partial class GazeSpell : EffectSpell
{
	[Export(PropertyHint.Range, "0.1,30,0.05")] public float Reach { get; set; } = 6;
	[Export(PropertyHint.Range, "1,180,1")] public float SectorAngle { get; set; } = 120;
	[Export(PropertyHint.Range, "1,180,1")] public float FacingTolerance { get; set; } = 90;
	[Export(PropertyHint.Range, "0.1,10,0.05")] public float SightHeight { get; set; } = 1.4f;
	[Export] public PackedScene FlashScene { get; set; }
	[Export] public float EyeHeight { get; set; } = 1.65f;
	[Export] public float TargetHeight { get; set; } = 1.35f;

	public override AttackWarning Warning(int level) => AttackWarning.Covering(SectorOutline());

	private static bool HasHostileTarget(in SpellCastContext context) =>
		context.Intent == SpellTargetIntent.Hostile
		&& IsInstanceValid(context.Caster) && context.Caster.IsInsideTree()
		&& IsInstanceValid(context.Target) && context.Target.IsInsideTree()
		&& !ReferenceEquals(context.Target, context.Caster);

	public override bool CanCast(in SpellCastContext context) => HasHostileTarget(in context) && base.CanCast(in context);
	public override bool IsUseful(in SpellCastContext context) => HasHostileTarget(in context) && base.IsUseful(in context);

	public override bool Cast(in SpellCastContext context, RandomNumberGenerator random)
	{
		if (!IsUseful(in context)) return false;
		var caster = context.Caster;
		var target = context.Target;
		Vector3 toward = target.GlobalPosition - caster.GlobalPosition;
		if (toward.Xz().LengthSquared() > Reach * Reach || !toward.TryNormalizeHorizontal(out Vector3 direction)) return false;
		if ((-caster.GlobalBasis.Z).HorizontalAngleTo(direction) > SectorAngle * .5f
			|| (-target.GlobalBasis.Z).HorizontalAngleTo(-direction) >= FacingTolerance) return false;
		var eyeOffset = Vector3.Up * SightHeight;
		if (!WorldSight.IsClear(caster.GetWorld3D(), caster.GlobalPosition + eyeOffset, target.GlobalPosition + eyeOffset)
			|| !base.Cast(in context, random)) return false;

		// The flash confirms eye contact. Looking away or breaking sight never produces a hit visual.
		if (FlashScene != null)
			Flash(caster, target);
		return true;
	}

	/// <summary>Span both faces with a camera-facing ribbon. Its shader sends the pulse along local X.</summary>
	private void Flash(Node3D caster, Node3D target)
	{
		Vector3 start = caster.GlobalPosition + Vector3.Up * EyeHeight;
		Vector3 end = target.GlobalPosition + Vector3.Up * TargetHeight;
		Vector3 along = (end - start).Normalized();
		Vector3 view = caster.GetViewport().GetCamera3D()?.GlobalBasis.Z ?? Vector3.Back;
		Vector3 across = view.Cross(along);
		if (across.IsZeroApprox()) across = Vector3.Up.Cross(along);
		across = across.Normalized();
		var basis = new Basis(along * start.DistanceTo(end), across, along.Cross(across));
		var flash = ScenePool.Spawn<Node3D>(FlashScene, AreaCastLifecycle.WorldEffectsParent(caster));
		flash.GlobalTransform = new Transform3D(basis, (start + end) * .5f);
		flash.ResetPhysicsInterpolation();
	}

	private Vector2[] SectorOutline()
	{
		const int Segments = 24;
		var points = new Vector2[Segments + 2];
		float half = Mathf.DegToRad(SectorAngle * .5f);
		for (int i = 0; i <= Segments; i++)
		{
			float angle = Mathf.Lerp(-half, half, i / (float)Segments);
			points[i + 1] = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle)) * Reach;
		}
		return points;
	}
}
