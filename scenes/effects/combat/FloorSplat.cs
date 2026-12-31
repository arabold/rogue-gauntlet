using Godot;
using System.Collections.Generic;

/// <summary>
/// A short-lived splat of blood, goo or ichor where a blow's drops land: it spreads as they arrive, lies wet for its
/// <see cref="TimedEffect.Lifetime"/> and fades. Only <see cref="MaximumVisible"/> lie about at once; a new one hurries the oldest out.
/// </summary>
[GlobalClass]
public partial class FloorSplat : TimedEffect
{
	/// <summary>Bounds the overdraw of a long fight in one spot.</summary>
	public const int MaximumVisible = 16;
	/// <summary>How fast a splat hurried out by a newer one fades.</summary>
	private const float EvictionDuration = .3f;
	private const int Shapes = 3;
	private static readonly StringName ShapeParam = "shape";
	private static readonly StringName OpacityParam = "opacity";
	private static readonly List<FloorSplat> Lying = [];
	private static readonly RandomNumberGenerator Cosmetic = new();

	[Export] public MeshInstance3D Mark { get; set; }
	/// <summary>Seconds the drops are in the air before the first one lands.</summary>
	[Export(PropertyHint.Range, "0,1,0.01,suffix:s")] public float LandingDelay { get; set; } = .22f;
	[Export(PropertyHint.Range, "0.01,1,0.01,suffix:s")] public float SpreadDuration { get; set; } = .14f;
	[Export(PropertyHint.Range, "0.1,5,0.1,suffix:s")] public float FadeDuration { get; set; } = 2.5f;

	private float _age;
	private float _size = 1;
	private bool _settled;
	private float _fade;

	/// <summary>Starts the splat over at <paramref name="size"/> metres across, turned and shaped at random.</summary>
	public void Play(float size)
	{
		_age = 0;
		_size = size;
		_settled = false;
		_fade = FadeDuration;
		Rotation = new Vector3(0, Cosmetic.RandfRange(0, Mathf.Tau), 0);
		Mark.SetInstanceShaderParameter(ShapeParam, (float)Cosmetic.RandiRange(0, Shapes - 1));
		Mark.Visible = false;
		Lying.Remove(this);
		Lying.Add(this);
		if (Lying.Count <= MaximumVisible) return;
		var oldest = Lying[0];
		Lying.RemoveAt(0);
		if (oldest.Lifetime - oldest._age <= EvictionDuration) return;
		oldest._age = oldest.Lifetime - EvictionDuration;
		oldest._fade = EvictionDuration;
	}

	public override void _Process(double delta)
	{
		_age += (float)delta;
		float spread = Mathf.Clamp((_age - LandingDelay) / SpreadDuration, 0, 1);
		if (!_settled && spread > 0)
		{
			_settled = spread >= 1;
			Mark.Visible = true;
			Mark.Scale = Vector3.One * (_size * Mathf.Lerp(.45f, 1, spread));
			Mark.SetInstanceShaderParameter(OpacityParam, 1f);
		}
		float left = Lifetime - _age;
		if (left < _fade) Mark.SetInstanceShaderParameter(OpacityParam, Mathf.Clamp(left / _fade, 0, 1));
		if (left <= 0) ReturnToPoolOrFree();
	}

	public override void _ExitTree() => Lying.Remove(this);
}
