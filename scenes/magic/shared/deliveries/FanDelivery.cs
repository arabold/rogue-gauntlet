using Godot;

/// <summary>
/// Shots flown ahead: one at each of up to the level's count of monsters in the aiming cone, nearest the centre line
/// first. Shots beyond them fly a fan <see cref="ScatterSpacing"/> apart, centred on the aimed monster or straight ahead
/// without one, and land like any shot on their line at the aimed monster's distance. Nothing turns toward a monster, so
/// a close or big one takes several direct hits and a far one the splashes. A subclass shows each shot.
/// </summary>
[GlobalClass]
public abstract partial class FanDelivery : TargetedDelivery
{
	/// <summary>
	/// Whether each shot strikes the point it lands on, splashing everyone within
	/// <see cref="TargetedSpellDefinition.HitRadius"/>, rather than only its own monster.
	/// </summary>
	[Export] public bool SplashOnImpact { get; set; }

	/// <summary>
	/// Degrees between neighbouring shots of the fan that shots beyond the visible monsters fly, centred on the aimed one:
	/// a close or big monster takes several, a far one the splashes.
	/// </summary>
	[Export(PropertyHint.Range, "0,30,0.5")] public float ScatterSpacing { get; set; } = 8;

	public override bool Splashes => SplashOnImpact;
	public override bool IsValidLevel(int level) => float.IsFinite(ScatterSpacing) && ScatterSpacing >= 0;

	public override void Release(TargetedVolley volley)
	{
		var candidates = volley.Candidates;
		Node3D aimed = candidates.Count > 0 ? candidates[0] : null;
		Vector3 aim = volley.Cast.Facing;
		float distance = float.PositiveInfinity;
		if (aimed != null)
		{
			Vector3 toAimed = (aimed.GlobalPosition - volley.Cast.Origin).Horizontal();
			if (toAimed.TryNormalizeHorizontal(out var flat)) aim = flat;
			distance = toAimed.Length();
		}
		Vector3 start = volley.Cast.Origin + Vector3.Up;
		for (int i = 0; i < volley.Shots; i++)
		{
			Node3D target = i < candidates.Count ? candidates[i] : null;
			// The fan's centre is the aimed monster's own shot, or the first shot when there is none.
			Vector3 landing = target?.GlobalPosition
				?? volley.Ahead(aim.Rotated(Vector3.Up, Mathf.DegToRad(FanAngle(i - candidates.Count + (aimed != null ? 1 : 0)))), distance);
			Shoot(volley, start, landing, target);
		}
	}

	/// <summary>
	/// Shows one shot flying from <paramref name="start"/> to land on the floor point <paramref name="landing"/>, aimed at
	/// <paramref name="target"/> or, in the fan, at no one, and schedules what it lands.
	/// </summary>
	protected abstract void Shoot(TargetedVolley volley, Vector3 start, Vector3 landing, Node3D target);

	/// <summary>Degrees off the fan's centre for its <paramref name="index"/>-th shot: the centre, then one spacing further out on alternate sides.</summary>
	private float FanAngle(int index) => (index + 1) / 2 * (index % 2 == 1 ? 1f : -1f) * ScatterSpacing;
}
