using Godot;

/// <summary>Scale the root canvas before menus load. Use physical window dimensions so scaling
/// the logical viewport cannot change which format is selected.</summary>
public partial class UiScale : Node
{
	public static bool TouchEnabled => DisplayServer.IsTouchscreenAvailable()
		|| System.Array.Exists(OS.GetCmdlineUserArgs(), arg => arg == "--preview-touch");

	public override void _Ready()
	{
		if (!TouchEnabled) return;
		Window window = GetTree().Root;
		this.SubscribeUntilExit(window, w => w.SizeChanged += Apply, w => w.SizeChanged -= Apply);
		Apply();

		void Apply()
		{
			if (window.Size.X <= 0 || window.Size.Y <= 0) return;
			float aspect = (float)window.Size.X / window.Size.Y;
			string setting = aspect >= 1.7f
				? "gui/touch/phone_scale" : "gui/touch/tablet_scale";
			// Canvas Items with Expand preserves both design dimensions. Leave room for the
			// two-column mixer, the Runs grid and the hero picker at the largest touch scale.
			Vector2I design = window.ContentScaleSize;
			float width = Mathf.Max(design.X, design.Y * aspect);
			float height = Mathf.Max(design.Y, design.X / aspect);
			float limit = Mathf.Max(1f, Mathf.Min(width / 1568f, height / 800f));
			float scale = Mathf.Clamp(ProjectSettings.GetSetting(setting, 1f).AsSingle(), 1f, limit);
			if (!Mathf.IsEqualApprox(window.ContentScaleFactor, scale))
				window.ContentScaleFactor = scale;
		}
	}
}