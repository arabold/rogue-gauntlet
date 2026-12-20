using Godot;

/// <summary>
/// Shots whose visual travels to the landing point, where the strike lands as the flight arrives: on the point,
/// splashing those beside it (<see cref="FanDelivery.SplashOnImpact"/>), or on its own monster alone, which escapes it by
/// leaving <see cref="TargetedSpellDefinition.HitRadius"/> of where it stood.
/// </summary>
[GlobalClass]
public partial class TravelingStrikeDelivery : FanDelivery
{
	public override bool CanShow(Node visual) => visual is TravelingEffectVisual { Timeline: not null, Core: not null };

	protected override void Shoot(TargetedVolley volley, int index, Vector3 start, Vector3 landing, Node3D target, float damageScale)
	{
		Vector3 end = landing + Vector3.Up;
		var flight = volley.VisualScene.Instantiate<TravelingEffectVisual>();
		flight.Configure(start, end, volley.Level, volley.Visibility); flight.ImpactGroundHeight = start.Y - 1;
		volley.Group.AddChild(flight);
		double delay = Mathf.Max(.08f, start.DistanceTo(end) / Mathf.Max(flight.Speed, .01f));
		if (SplashOnImpact) volley.ScheduleStrike(landing, delay, damageScale);
		else if (target != null) volley.ScheduleHit(target, volley.Cast.Origin, landing, delay, damageScale);
	}
}
