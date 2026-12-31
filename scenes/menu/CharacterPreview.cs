using Godot;

/// <summary>
/// A character class playing its preview animation in an isolated world, for a run's card. Deliberately separate from
/// the item-icon Preview tool: this one animates and frames a full-height character instead of baking a static thumbnail.
/// </summary>
public partial class CharacterPreview : SubViewport
{
	/// <summary>Holds the shown model, in front of the camera.</summary>
	[Export] public Node3D Stand { get; set; }

	private Node3D _model;
	private string _classId;

	/// <summary>Shows <paramref name="characterClass"/> in its preview animation; the class already shown keeps its model.</summary>
	public void ShowClass(CharacterClass characterClass)
	{
		if (characterClass.Id == _classId) return;
		_classId = characterClass.Id;
		_model?.QueueFree();
		_model = CharacterModel.Instantiate(characterClass);
		CharacterModel.Dress(_model, characterClass);
		Stand.AddChild(_model);

		AnimationPlayer animationPlayer = CharacterModel.FindAnimationPlayer(_model);
		if (animationPlayer?.HasAnimation(characterClass.PreviewAnimation) == true)
		{
			animationPlayer.Play(characterClass.PreviewAnimation);
		}
	}

	/// <summary>Rests the viewport and its animation while hidden, so the menu doesn't pay for an invisible character.</summary>
	public void SetActive(bool active)
	{
		RenderTargetUpdateMode = active ? UpdateMode.Always : UpdateMode.Disabled;
		ProcessMode = active ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
	}
}