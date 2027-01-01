using Godot;
using System.Collections.Generic;

/// <summary>
/// Shows the buffs actors cast on themselves and their allies (Rage, Bloodlust, Bellow, Arcane Ward, Regenerate) and the fear of a
/// monster that cowers: each
/// <see cref="BuffAppearance"/> maps one look to an activation burst and a sustained effect on the actor's effect host.
/// </summary>
[GlobalClass]
public partial class BuffAppearanceComponent : Node
{
	[Export] public BuffController Statuses { get; set; }
	[Export] public WorldEffectHost Host { get; set; }
	[Export] public BuffAppearance[] Appearances { get; set; } = [];

	/// <summary>The appearances showing now, with the seconds since each last burst.</summary>
	private readonly Dictionary<BuffAppearance, float> _shown = [];

	public override void _Ready()
	{
		SetProcess(false);
		if (Statuses == null || Host == null)
		{ GD.PushError($"{Name}: assign the actor's status controller and effect host."); return; }
		this.SubscribeUntilExit(Statuses, s => s.BuffsChanged += OnBuffsChanged, s => s.BuffsChanged -= OnBuffsChanged);
		if (Statuses.Health != null) this.SubscribeUntilExit(Statuses.Health, h => h.Died += OnBuffsChanged, h => h.Died -= OnBuffsChanged);
		// A buff already running when the actor appears only shows that it lasts.
		if (Host.IsNodeReady()) Sync(burst: false);
		else Callable.From(() => Sync(burst: false)).CallDeferred();
	}

	public override void _Process(double delta)
	{
		foreach (var appearance in Appearances)
		{
			if (appearance.PulseSeconds <= 0 || !_shown.TryGetValue(appearance, out float elapsed)) continue;
			elapsed += (float)delta;
			if (elapsed >= appearance.PulseSeconds)
			{
				elapsed -= appearance.PulseSeconds;
				Burst(appearance);
			}
			_shown[appearance] = elapsed;
		}
	}

	private void OnBuffsChanged() => Sync(burst: !Statuses.IsRestoring);

	private void Sync(bool burst)
	{
		if (!IsInstanceValid(Host) || !Host.IsNodeReady()) return;
		bool dead = Statuses.Health?.IsDead == true, pulses = false;
		foreach (var appearance in Appearances)
		{
			bool active = !dead && Statuses.HasCondition(appearance.Condition);
			if (active && _shown.TryAdd(appearance, 0))
			{
				if (burst) Burst(appearance);
				if (appearance.Sustained != null) Host.SetSustained(this, appearance.Sustained, true, Seed, immediate: !burst);
			}
			else if (!active && _shown.Remove(appearance) && appearance.Sustained != null)
			{
				Host.SetSustained(this, appearance.Sustained, false, 0);
			}
			pulses |= active && appearance.PulseSeconds > 0;
		}
		SetProcess(pulses);
	}

	private void Burst(BuffAppearance appearance)
	{
		if (appearance.Activation != null) Host.PlayBurst(appearance.Activation, Seed);
	}

	/// <summary>Differs per actor, so a warband under one Rage does not pulse in step.</summary>
	private uint Seed => (uint)GetInstanceId();

	public override void _ExitTree()
	{
		if (IsInstanceValid(Host) && Host.IsInsideTree())
			foreach (var appearance in _shown.Keys)
				if (appearance.Sustained != null) Host.SetSustained(this, appearance.Sustained, false, 0, immediate: true);
		_shown.Clear();
	}
}
