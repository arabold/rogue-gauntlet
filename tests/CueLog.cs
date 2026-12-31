using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Records every sound asked for while it lives, of the world and of menus, and counts the blows an attacker lands.
/// Dispose it, or a failing test leaves its listeners on the bus.
/// </summary>
public sealed class CueLog : IDisposable
{
	private readonly List<(SoundCueProfile Cue, Node Source, float Volume)> _requests = [];
	private readonly SignalBus _bus = SignalBus.Instance;
	private readonly Node _attacker;

	/// <summary>Damaging hits of the attacker the log was made for.</summary>
	public int Contacts { get; private set; }

	public CueLog(Node attacker = null)
	{
		_attacker = attacker;
		_bus.WorldSoundEmitted += OnWorldSound;
		_bus.UiSoundEmitted += OnUiSound;
		SignalBus.CombatContactResolved += OnContact;
	}

	public int Count(SoundCueProfile cue) => _requests.Count(request => request.Cue == cue);
	public int Count(SoundCueProfile cue, Node source) => _requests.Count(request => request.Cue == cue && request.Source == source);
	public int CountFrom(Node source) => _requests.Count(request => request.Source == source);

	/// <summary>How loud the cue was last asked for, as a share of its own loudness.</summary>
	public float LastVolume(SoundCueProfile cue) => _requests.Last(request => request.Cue == cue).Volume;

	private void OnWorldSound(SoundCueProfile cue, Node source, Vector3 position, float volume) => _requests.Add((cue, source, volume));
	private void OnUiSound(SoundCueProfile cue, Node source) => _requests.Add((cue, source, 1f));
	private void OnContact(in CombatContactFeedback contact)
	{
		if (_attacker != null && contact.Context.OwnerNode == _attacker && contact.Outcome == DamageOutcome.Damaged) Contacts++;
	}

	public void Dispose()
	{
		_bus.WorldSoundEmitted -= OnWorldSound;
		_bus.UiSoundEmitted -= OnUiSound;
		SignalBus.CombatContactResolved -= OnContact;
	}
}
