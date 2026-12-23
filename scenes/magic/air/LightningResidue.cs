using Godot;

/// <summary>Fits the residual discharge to the struck actor. The host owns playback, invisibility and death.</summary>
public partial class LightningResidue : WorldEffectInstance
{
	private static readonly StringName ChargeKey = "charge";
	[Export(PropertyHint.Range, "0,1,0.01")] public float Power { get; set; }

	/// <summary>Give stronger strikes more time to discharge and configure only this actor's material copies.</summary>
	public override void Start(WorldEffectHost host, uint seed)
	{
		if (host.OverheadAnchor != null)
		{
			float height = Mathf.Clamp(ToLocal(host.OverheadAnchor.GlobalPosition).Y - .35f, .75f, 4f);
			float radiusScale = Mathf.Clamp(height / 2.2f, .65f, 1.5f);
			Scale = new Vector3(radiusScale, height / 1.95f, radiusScale);
		}
		Duration *= 1f + .35f * Power;
		base.Start(host, seed);
		foreach (var layer in Layers)
			((ShaderMaterial)layer.MaterialOverride).SetShaderParameter(ChargeKey, Power);
	}
}