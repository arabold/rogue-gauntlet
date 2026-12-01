using Godot;

/// <summary>One actor-local billboard for the current wind-up's authored icon.</summary>
[GlobalClass]
public partial class AttackCueComponent : Sprite3D
{
	[Export] public WorldEffectHost Host { get; set; }

	public override void _Ready()
	{
		VisualHelper.Mark(this);
		Clear();
		if (Host != null) this.SubscribeUntilExit(Host, host => host.GateChanged += SyncVisibility, host => host.GateChanged -= SyncVisibility);
	}

	public void Begin(Texture2D icon)
	{
		Texture = icon;
		SyncVisibility();
	}

	public void Clear()
	{
		Hide();
		Texture = null;
	}

	private void SyncVisibility() => Visible = Texture != null && Host?.IsSuppressed != true;
}
