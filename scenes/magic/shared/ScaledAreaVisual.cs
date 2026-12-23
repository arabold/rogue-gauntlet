using Godot;

/// <summary>A planar area visual whose authored radius is scaled to match the combat definition.</summary>
public partial class ScaledAreaVisual : VisualEffectInstance, IAreaSpellVisual
{
	[Export] public float AuthoredRadius { get; set; } = 9f;

	public virtual bool ConfigureArea(int level, float radius)
	{
		if (Timeline?.IsDrivableBurst(requireSurfaces: true) != true
			|| !float.IsFinite(AuthoredRadius) || AuthoredRadius <= 0 || !float.IsFinite(radius) || radius <= 0) return false;
		int tier = Mathf.Clamp(level, 1, SpellLevels.Max);
		Scale = new Vector3(radius / AuthoredRadius, 1, radius / AuthoredRadius);
		Timeline.SetLightMultiplier(1f + 0.10f * (tier - 1));
		return true;
	}
	public virtual void SetAreaVisibility(AreaVisibility visibility) => SetVisibility(visibility);
}
