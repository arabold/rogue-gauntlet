using Godot;

/// <summary>Follows the combined Darkness curse independently of floor lighting and temporary blindness.</summary>
[GlobalClass]
public partial class DarknessCurseDriver : ScreenEffectDriver
{
	private CurseComponent _curses;

	[Export] public CurseComponent Curses
	{
		get => _curses;
		set => SetSource(ref _curses, value);
	}

	[Export(PropertyHint.Range, "0,1,0.01,suffix:s")] public float FadeTime { get; set; } = 0.35f;

	protected override void Bind()
	{
		Rebind(_curses, source => source.DarknessChanged += OnDarknessChanged,
			source => source.DarknessChanged -= OnDarknessChanged);
		Effect?.FadeTo(IsInstanceValid(_curses) ? _curses.DarknessCoverage : 0, 0);
	}

	private void OnDarknessChanged(float coverage) => Effect?.FadeTo(coverage, FadeTime);
}