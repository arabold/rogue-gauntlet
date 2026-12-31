using Godot;

/// <summary>
/// Applies live audio changes and saves them independently from run save slots. The title's page and the run menu's System
/// tab host it and own Back; opening and closing it here keeps the sliders and the save file in step.
/// </summary>
[GlobalClass]
public partial class AudioSettingsPanel : Control
{
	[Export] public HSlider MasterSlider { get; set; }
	[Export] public HSlider MusicSlider { get; set; }
	[Export] public HSlider EffectsSlider { get; set; }
	[Export] public HSlider UiSlider { get; set; }
	[Export] public HSlider VoiceSlider { get; set; }
	[Export] public Label MasterValue { get; set; }
	[Export] public Label MusicValue { get; set; }
	[Export] public Label EffectsValue { get; set; }
	[Export] public Label UiValue { get; set; }
	[Export] public Label VoiceValue { get; set; }
	[Export] public Button StereoButton { get; set; }
	[Export] public Button MonoButton { get; set; }
	/// <summary>Reports settings that could not be saved; the changes still apply until the game closes.</summary>
	[Export] public Label StatusLabel { get; set; }

	private (HSlider Slider, Label Value, AudioChannel Channel)[] _channels = [];
	private bool _dirty;
	private bool _valid;

	public override void _Ready()
	{
		if (MasterSlider == null || MusicSlider == null || EffectsSlider == null || UiSlider == null || VoiceSlider == null
			|| MasterValue == null || MusicValue == null || EffectsValue == null || UiValue == null || VoiceValue == null
			|| StereoButton == null || MonoButton == null || StatusLabel == null)
		{
			GD.PushError("AudioSettingsPanel requires all sliders, readouts, output buttons and StatusLabel.");
			return;
		}

		_valid = true;
		_channels =
		[
			(MasterSlider, MasterValue, AudioChannel.Master),
			(MusicSlider, MusicValue, AudioChannel.Music),
			(EffectsSlider, EffectsValue, AudioChannel.Effects),
			(UiSlider, UiValue, AudioChannel.UI),
			(VoiceSlider, VoiceValue, AudioChannel.Voice),
		];
		foreach (var (slider, value, channel) in _channels) BindSlider(slider, value, channel);
		MonoButton.Toggled += OnMonoToggled;
		Visible = false;
	}

	/// <summary>Refreshes from the live buses without emitting change notifications.</summary>
	public void Open()
	{
		if (!_valid) return;
		StatusLabel.Text = "";
		foreach (var (slider, value, channel) in _channels)
		{
			float gain = AudioPreferences.ReadGain(channel);
			slider.SetValueNoSignal(gain);
			UpdateReadout(value, gain);
		}
		bool mono = AudioPreferences.ReadMono();
		MonoButton.SetPressedNoSignal(mono);
		StereoButton.SetPressedNoSignal(!mono);
		Visible = true;
		MasterSlider.GrabFocus();
	}

	/// <summary>Saves pending slider changes and hides; the owning menu shows what comes next.</summary>
	public void Close()
	{
		SaveIfDirty();
		Visible = false;
	}

	public override void _ExitTree()
	{
		SaveIfDirty();
		base._ExitTree();
	}

	private void BindSlider(HSlider slider, Label valueLabel, AudioChannel channel)
	{
		slider.ValueChanged += value => OnGainChanged(value, valueLabel, channel);
		slider.DragEnded += changed => { if (changed) SaveIfDirty(); };
		slider.FocusExited += SaveIfDirty;
	}

	private void OnGainChanged(double value, Label valueLabel, AudioChannel channel)
	{
		float gain = Mathf.Clamp((float)value, 0f, 1f);
		UpdateReadout(valueLabel, gain);
		AudioPreferences.SetGain(channel, gain);
		_dirty = true;
	}

	private void OnMonoToggled(bool enabled)
	{
		AudioPreferences.SetMono(enabled);
		_dirty = true;
		SaveIfDirty();
	}

	private static void UpdateReadout(Label valueLabel, float gain) => valueLabel.Text = $"{Mathf.RoundToInt(gain * 100f)}%";

	private void SaveIfDirty()
	{
		if (!_dirty) return;

		Error error = AudioPreferences.Save();
		StatusLabel.Text = error == Error.Ok
			? ""
			: "Could not save audio settings; they apply until the game closes.";
		_dirty = error != Error.Ok;
	}
}