using Godot;

public static class NodeTreeExtensions
{
	/// <summary>
	/// The value <paramref name="scene"/>'s root is saved with for <paramref name="property"/>, read without instancing the
	/// scene; nil when the root does not save it. An inherited scene that leaves it to its base reads the base's.
	/// </summary>
	public static Variant RootProperty(this PackedScene scene, StringName property)
	{
		for (SceneState state = scene?.GetState(); state != null && state.GetNodeCount() > 0; state = state.GetBaseSceneState())
		{
			for (int i = 0; i < state.GetNodePropertyCount(0); i++)
			{
				if (state.GetNodePropertyName(0, i) == property) return state.GetNodePropertyValue(0, i);
			}
		}
		return default;
	}

	/// <summary>Takes <paramref name="node"/>'s children out at once and frees them, so new ones can follow in their place.</summary>
	public static void ClearChildren(this Node node)
	{
		foreach (Node child in node.GetChildren())
		{
			node.RemoveChild(child);
			child.QueueFree();
		}
	}

	/// <summary>Puts <paramref name="control"/> at a place of its parent, for pages that lay themselves out.</summary>
	public static void Place(this Control control, float x, float y, float width, float height)
	{
		control.Position = new Vector2(x, y);
		control.Size = new Vector2(width, height);
	}

	/// <summary>
	/// Returns the closest ancestor of the requested type, or null when none exists.
	/// </summary>
	public static T GetAncestorOrNull<T>(this Node node) where T : class
	{
		Node current = node.GetParent();
		while (current != null)
		{
			if (current is T typed)
			{
				return typed;
			}

			current = current.GetParent();
		}

		return null;
	}
}