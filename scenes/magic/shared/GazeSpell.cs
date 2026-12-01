using Godot;

/// <summary>Applies a spell effect once when a visible target meets the caster's gaze.</summary>
public partial class GazeSpell : EffectSpell
{
	[Export(PropertyHint.Range, "0.1,30,0.05")] public float Reach { get; set; } = 6;
	[Export(PropertyHint.Range, "1,180,1")] public float SectorAngle { get; set; } = 120;
	[Export(PropertyHint.Range, "1,180,1")] public float FacingTolerance { get; set; } = 90;
	[Export(PropertyHint.Range, "0.1,10,0.05")] public float SightHeight { get; set; } = 1.4f;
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
		return WorldSight.IsClear(caster.GetWorld3D(), caster.GlobalPosition + eyeOffset, target.GlobalPosition + eyeOffset)
			&& base.Cast(in context, random);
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
