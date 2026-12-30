using Godot;

/// <summary>
/// Full-bleed non-pausing realm title banner matching <c>gatekeeper_entrance.tscn</c> (<c>TitleLabel</c> + 440 px
/// <c>HSeparator</c>), fading cleanly in and out as the hero descends onto the first floor of a realm.
/// </summary>
[GlobalClass]
public partial class RealmBanner : VBoxContainer
{
	[Export] public Label NameLabel { get; set; }
	[Export(PropertyHint.Range, "0.05,2,0.05,suffix:s")] public float FadeInSeconds { get; set; } = 0.45f;
	[Export(PropertyHint.Range, "0.2,6,0.1,suffix:s")] public float HoldSeconds { get; set; } = 2.2f;
	[Export(PropertyHint.Range, "0.05,2,0.05,suffix:s")] public float FadeOutSeconds { get; set; } = 0.65f;
	[Export(PropertyHint.Range, "0,3,0.05,suffix:s")] public float DefaultDelaySeconds { get; set; } = 0.35f;
	[Export(PropertyHint.Range, "0,5,0.05,suffix:s")] public float FirstDescentDelaySeconds { get; set; } = 1.45f;

	public bool IsShowing { get; private set; }
	public string DisplayedName => NameLabel?.Text ?? "";

	private Tween _tween;

	public override void _Ready() => HideImmediate();

	/// <summary>Fades <paramref name="displayName"/> in and out after an optional delay in simulated time.</summary>
	public void ShowRealm(string displayName, float? delaySeconds = null)
	{
		if (string.IsNullOrWhiteSpace(displayName) || NameLabel == null)
		{
			HideImmediate();
			return;
		}

		_tween?.Kill();
		NameLabel.Text = displayName;
		Modulate = Colors.Transparent;
		Visible = true;
		IsShowing = true;

		float delay = Mathf.Max(0f, delaySeconds ?? DefaultDelaySeconds);
		_tween = CreateTween();
		if (delay > 0f)
		{
			_tween.TweenInterval(delay);
		}
		_tween.TweenProperty(this, "modulate:a", 1f, Mathf.Max(0.05f, FadeInSeconds));
		_tween.TweenInterval(Mathf.Max(0.05f, HoldSeconds));
		_tween.TweenProperty(this, "modulate:a", 0f, Mathf.Max(0.05f, FadeOutSeconds));
		_tween.TweenCallback(Callable.From(() =>
		{
			IsShowing = false;
			Visible = false;
		}));
	}

	/// <summary>Cancels any active fade and hides the banner immediately.</summary>
	public void HideImmediate()
	{
		_tween?.Kill();
		_tween = null;
		IsShowing = false;
		Modulate = Colors.Transparent;
		Visible = false;
	}
}