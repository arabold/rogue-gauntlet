using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// One tab of the <see cref="RunMenu"/>. Shortcuts and inline buttons use the same <see cref="Prompts"/> and reach the same
/// <see cref="Invoke"/> method; the menu owns the keys and the banner, and asks the tab for the rest.
/// </summary>
public abstract partial class RunMenuTab : Control
{
	/// <summary>The selection changed what the tab offers; the menu refreshes its shortcuts and the tab's buttons.</summary>
	[Signal] public delegate void PromptsChangedEventHandler();
	/// <summary>A line for the menu's banner. Held lines stay until an empty one clears them; others fade on their own.</summary>
	[Signal] public delegate void NotifiedEventHandler(string message, bool held);
	/// <summary>The tab is done with the menu, e.g. Resume, or a potion the hero now drinks in the world.</summary>
	[Signal] public delegate void CloseRequestedEventHandler();
	/// <summary><see cref="TabIcon"/> changed; the host redraws it.</summary>
	[Signal] public delegate void IconChangedEventHandler();

	protected static readonly StringName Accept = "ui_accept", Alternate = "menu_alternate", Drop = "menu_drop";

	protected Player Player { get; private set; }
	public virtual IEnumerable<MenuPrompt> Prompts => [];
	/// <summary>An icon beside the tab's title, such as an unread marker; null for none.</summary>
	public virtual Texture2D TabIcon => null;

	/// <summary>How roomy the page is, from a phone's 800 pixels of height (0) to a desktop's 1080 (1), for pages that size their parts between the two.</summary>
	protected float Room => Mathf.Clamp(Mathf.Min((Size.Y - 800) / 280, (Size.X - 1700) / 220), 0, 1);

	private readonly List<Action> _unwatch = [];

	public virtual void Open(Player player)
	{
		Player = player;
	}

	public virtual void Close()
	{
		foreach (Action unwatch in _unwatch)
		{
			unwatch();
		}
		_unwatch.Clear();
		Player = null;
	}

	/// <summary>Puts the focus where the tab starts.</summary>
	public abstract void FocusDefault();
	public virtual void Invoke(StringName action) { }
	/// <summary>Backs out of whatever the tab is in the middle of. False when there was nothing, so the menu closes.</summary>
	public virtual bool Cancel() => false;
	/// <summary>Whether the tab is in the middle of something it must be asked to <see cref="Cancel"/> before the menu turns to another tab.</summary>
	public virtual bool HoldsMenu => false;
	/// <summary>Shows the open tab's <paramref name="prompts"/> as buttons of its own, for a tab that has them.</summary>
	public virtual void ShowPrompts(IReadOnlyList<MenuPrompt> prompts) { }
	/// <summary>The player switched between controller and keys: the tab updates the hints it draws itself.</summary>
	public virtual void OnInputDeviceChanged() { }

	/// <summary>
	/// Runs <paramref name="refresh"/> whenever <paramref name="observed"/> changes, until the tab closes. The pack
	/// reports a swap once it is whole, so the tab never draws half of one.
	/// </summary>
	protected void Watch(Resource observed, Action refresh) =>
		_unwatch.Add(this.SubscribeUntilExit(observed, resource => resource.Changed += refresh, resource => resource.Changed -= refresh));
}