using Godot;

public enum StandingGroundShape { Circle, Strip }

/// <summary>
/// Shape, lifetime and behavioral flags for a world-owned standing-ground field spawned directly by
/// <see cref="StandingGroundDelivery"/> or attached to another spell definition. Damage and burn reference hits come
/// from the parent cast's resolved hit.
/// </summary>
[Tool]
[GlobalClass]
public partial class StandingGroundProfile : Resource
{
	private StandingGroundShape _shape = StandingGroundShape.Circle;

	[Export]
	public StandingGroundShape Shape
	{
		get => _shape;
		set
		{
			if (_shape == value) return;
			_shape = value;
			if (Engine.IsEditorHint()) NotifyPropertyListChanged();
		}
	}

	[Export] public PackedScene VisualScene { get; set; }
	[Export] public float[] RadiusByLevel { get; set; } = [];
	[Export] public float[] WidthByLevel { get; set; } = [];
	/// <summary>Maximum half-width per side when a strip tier's width is 0 or negative (extends to walls/edges).</summary>
	[Export(PropertyHint.Range, "4,120,1,suffix:m")] public float MaxUnlimitedHalfWidth { get; set; } = 32.0f;
	[Export(PropertyHint.Range, "0.4,4,0.05,suffix:m")] public float Depth { get; set; } = 1.25f;
	[Export(PropertyHint.Range, "0.5,12,0.1,suffix:m")] public float ForwardOffset { get; set; } = 3.0f;
	[Export] public float[] DurationByLevel { get; set; } = [6.0f];
	[Export(PropertyHint.Range, "0.1,3,0.05,suffix:s")] public float TickInterval { get; set; } = 0.5f;
	/// <summary>Multiplier applied to the parent cast's resolved hit for direct-contact standing-ground ticks.</summary>
	[Export(PropertyHint.Range, "0,2,0.05")] public float ContactDamageShare { get; set; } = 1.0f;
	[Export] public bool AppliesStatusOnly { get; set; }
	[Export] public bool HoldWhileInside { get; set; }
	[Export] public bool GroundBorne { get; set; } = true;
	[Export] public bool ExcludeVulnerableMark { get; set; }
	[Export(PropertyHint.Range, "1,4,1")] public int MaxPerCast { get; set; } = 1;

	public float RadiusAt(int level) => SeriesValue(RadiusByLevel, level, 0f);
	public float DurationAt(int level) => SeriesValue(DurationByLevel, level, 0f);
	public bool IsUnlimitedWidth(int level) => Shape == StandingGroundShape.Strip && WidthByLevel is { Length: > 0 } && SeriesValue(WidthByLevel, level, 0f) <= 0f;
	public float MaxHalfWidth(int level) => IsUnlimitedWidth(level) ? MaxUnlimitedHalfWidth : SeriesValue(WidthByLevel, level, 0f) * 0.5f;

	public bool IsValidLevel(int level)
	{
		if (level < 1 || !float.IsFinite(TickInterval) || TickInterval <= 0 || !float.IsFinite(ContactDamageShare) || ContactDamageShare < 0 || MaxPerCast < 1)
			return false;
		if (DurationByLevel is not { Length: > 0 } || !float.IsFinite(DurationAt(level)) || DurationAt(level) <= 0)
			return false;
		if (Shape == StandingGroundShape.Circle)
			return RadiusByLevel is { Length: > 0 } && float.IsFinite(RadiusAt(level)) && RadiusAt(level) > 0;
		return WidthByLevel is { Length: > 0 } && float.IsFinite(SeriesValue(WidthByLevel, level, -1f)) && SeriesValue(WidthByLevel, level, -1f) >= 0
			&& float.IsFinite(MaxUnlimitedHalfWidth) && MaxUnlimitedHalfWidth > 0
			&& float.IsFinite(Depth) && Depth > 0
			&& float.IsFinite(ForwardOffset) && ForwardOffset > 0;
	}

	private static float SeriesValue(float[] series, int level, float fallback)
	{
		if (series is not { Length: > 0 } || level < 1) return fallback;
		return series[System.Math.Min(level, series.Length) - 1];
	}

	public override void _ValidateProperty(Godot.Collections.Dictionary property)
	{
		StringName name = property["name"].AsStringName();
		bool hide = Shape == StandingGroundShape.Circle
			? name == PropertyName.WidthByLevel || name == PropertyName.MaxUnlimitedHalfWidth || name == PropertyName.Depth || name == PropertyName.ForwardOffset
			: name == PropertyName.RadiusByLevel;
		if (hide) property["usage"] = (int)(property["usage"].As<PropertyUsageFlags>() & ~PropertyUsageFlags.Editor);
	}
}
