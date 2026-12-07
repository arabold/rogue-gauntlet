using Godot;

/// <summary>
/// Composes Thunderstorm's sky-to-ground lightning bolts and strike cracks. Each bolt strikes as the expanding
/// storm front reaches its point, the moment the spell's contact lands there.
/// </summary>
public partial class ThunderstormVisual : VisualEffectInstance, IAreaSpellVisual, IAreaTargetVisual
{
	[Export] public PackedScene ArcScene { get; set; }
	[Export] public PackedScene CracksScene { get; set; }
	private Vector3[] _targets = [];
	private int _level;
	private float _radius;
	public bool ConfigureArea(int level, float radius)
	{
		if (ArcScene == null || CracksScene == null || Timeline == null || Timeline.Sustained
			|| !float.IsFinite(Timeline.Duration) || Timeline.Duration <= 0 || !float.IsFinite(radius) || radius <= 0
			|| Timeline.Surfaces == null || System.Array.Exists(Timeline.Surfaces, surface => surface?.MaterialOverride is not ShaderMaterial)
			|| Timeline.Lights == null || System.Array.Exists(Timeline.Lights, light => light == null)
			|| Timeline.Emitters == null || System.Array.Exists(Timeline.Emitters, emitter => emitter?.MaterialOverride is not ShaderMaterial)) return false;
		_level = level; _radius = radius; Timeline.FreeOnCompletion = false; return true;
	}
	public void ConfigureTargets(Vector3[] positions) => _targets = positions ?? [];
	public void SetAreaVisibility(AreaVisibility visibility)
	{
		SetVisibility(visibility);
		var random = new RandomNumberGenerator { Seed = GetInstanceId() * 7919UL };
		int count = 3 + _level;
		for (int i = 0; i < count; i++)
		{
			float angle = Mathf.Tau * i / count + random.RandfRange(-.35f, .35f);
			float distance = random.RandfRange(Mathf.Max(1.2f, _radius * .25f), _radius * .92f);
			Vector3 point = i < _targets.Length ? _targets[i] : GlobalPosition + new Vector3(Mathf.Cos(angle) * distance, 0, Mathf.Sin(angle) * distance);
			if (!visibility.Contains(point)) continue;
			float strike = Timeline.StartDelay + Front.Arrival(GlobalPosition.HorizontalDistanceTo(point) / _radius);
			if (ArcScene.Instantiate() is LightningArc arc)
			{
				Vector3 toCenter = (GlobalPosition - point) with { Y = 0 };
				Vector3 slant = toCenter.LengthSquared() > .01f
					? toCenter.Normalized() * random.RandfRange(.6f, 2.0f)
					: new Vector3(random.RandfRange(-1.2f, 1.2f), 0, random.RandfRange(-1.2f, 1.2f));
				Vector3 sky = point + slant + Vector3.Up * 14f;
				arc.TopLevel = true; arc.Configure(sky, point + Vector3.Up * .15f, random.Randi());
				arc.Width = .24f + .035f * _level; arc.Timeline.StartDelay = strike + (i % 3) * .035f;
				arc.Timeline.Duration = .42f; arc.Timeline.FadeOutStart = .42f;
				AddChild(arc); arc.Timeline.SetVisibility(visibility);
			}
			if (CracksScene.Instantiate() is VisualEffectInstance cracks)
			{
				cracks.TopLevel = true; cracks.Timeline.StartDelay = strike;
				AddChild(cracks); cracks.GlobalPosition = point; cracks.SetVisibility(visibility);
			}
		}
	}
	public override void _Process(double delta)
	{
		if (Timeline?.FreeOnCompletion == false && Timeline.Progress >= 1 && !HasActiveChildren()) QueueFree();
	}
	private bool HasActiveChildren()
	{
		for (int i = 0, n = GetChildCount(); i < n; i++)
			if (GetChild(i) is LightningArc or VisualEffectInstance) return true;
		return false;
	}
}