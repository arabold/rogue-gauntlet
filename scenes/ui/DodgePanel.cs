using Godot;
using System.Linq;

/// <summary>
/// The HUD's dodge button, on desktop and touch alike. The gold sector is the refill of the next spent charge; the glyph
/// and its key go dark only while the hero cannot dodge at all, so a bright glyph over a sector means a dodge is left.
/// </summary>
[GlobalClass]
public partial class DodgePanel : RoundSlot
{
	[Export] public RadialCooldown Cooldown { get; set; }
	[Export] public TextureRect Glyph { get; set; }
	[Export] public KeyBinding ActionKey { get; set; }

	private Player _player;

	public override void _Ready()
	{
		this.SubscribeUntilExit(
			SignalBus.Instance,
			sb => sb.PlayerSpawned += OnPlayerSpawned,
			sb => sb.PlayerSpawned -= OnPlayerSpawned);
		_player = GetTree().GetNodesInGroup("player").OfType<Player>().FirstOrDefault();
	}

	private void OnPlayerSpawned(Player player) => _player = player;

	/// <summary>The touch layout presses the whole button, so it names no key.</summary>
	public void UseTouchPresentation()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		ActionKey.Hide();
	}

	public override void _Process(double delta)
	{
		DodgeComponent dodge = IsInstanceValid(_player) ? _player.DodgeComponent : null;
		Cooldown.UpdateTime(dodge?.RechargeRemaining ?? 0, dodge?.RechargeDuration ?? 0);
		bool ready = dodge is { IsPrevented: false, ChargesRemaining: > 0 } && !_player.IsDead;
		Glyph.Modulate = ready ? Colors.White : DimmedColor;
		ActionKey.IsDisabled = !ready;
	}
}