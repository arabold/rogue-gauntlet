using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Clicks for every button under <see cref="ButtonRoot"/>, before the owning screen handles navigation or scene changes.
/// Buttons a screen makes as it goes, such as an item's actions or the bestiary's slots, are bound as they enter the tree.
/// </summary>
[GlobalClass]
public partial class UiAudioComponent : Node
{
	[Export] public Control ButtonRoot { get; set; }
	[Export] public SoundCueProfile PressedCue { get; set; }

	/// <summary>How to unhook each watched control, buttons and containers alike.</summary>
	private readonly Dictionary<Node, Action> _watched = [];

	public override void _Ready()
	{
		if (ButtonRoot == null)
		{
			GD.PushError("UiAudioComponent requires an explicitly wired ButtonRoot.");
			return;
		}

		Watch(ButtonRoot);
	}

	public override void _ExitTree()
	{
		foreach (var (node, unhook) in _watched)
		{
			if (IsInstanceValid(node)) unhook();
		}
		_watched.Clear();
	}

	/// <summary>Follows <paramref name="node"/> and its children, once each however often they are announced.</summary>
	private void Watch(Node node)
	{
		if (node is not Control || _watched.ContainsKey(node)) return;

		Action press = null;
		if (node is BaseButton button)
		{
			press = () => SignalBus.EmitUiSoundEmitted(PressedCue, button);
			button.Pressed += press;
		}
		node.ChildEnteredTree += Watch;
		node.ChildExitingTree += Unwatch;
		_watched.Add(node, () =>
		{
			if (press != null) ((BaseButton)node).Pressed -= press;
			node.ChildEnteredTree -= Watch;
			node.ChildExitingTree -= Unwatch;
		});

		foreach (Node child in node.GetChildren()) Watch(child);
	}

	private void Unwatch(Node node)
	{
		if (_watched.Remove(node, out Action unhook)) unhook();
	}
}