using Godot;

/// <summary>One part of something bursting open. It stands ready in a scene, does nothing until it is played, and is cosmetic.</summary>
[GlobalClass]
public abstract partial class BurstEffect : Node3D
{
	/// <summary>How long it goes on, in seconds.</summary>
	public abstract float Life { get; }
	/// <summary>Seconds since it was played.</summary>
	protected float Age { get; private set; }

	private bool _leaves;

	public override void _Ready() => SetProcess(false);

	/// <summary>
	/// Plays it once where it stands as part of <paramref name="host"/>, and then removes it. For what its owner throws off
	/// and leaves behind: the owner may be gone before it is over.
	/// </summary>
	public void PlayAndLeave(Node host)
	{
		_leaves = true;
		Reparent(host);
		Play();
	}

	/// <summary>Plays it from the start, also while it is still going on.</summary>
	public void Play()
	{
		if (IsProcessing()) End();
		Age = 0;
		Begin();
		SetProcess(true);
		Advance(0);
	}

	public override void _Process(double delta)
	{
		Age += (float)delta;
		Advance((float)delta);
		if (Age < Life) return;
		SetProcess(false);
		End();
		if (_leaves) QueueFree();
	}

	/// <summary>Throws everything out.</summary>
	protected abstract void Begin();
	/// <summary>Moves everything on by <paramref name="step"/> seconds, to <see cref="Age"/>.</summary>
	protected abstract void Advance(float step);
	/// <summary>Clears away what is left.</summary>
	protected abstract void End();

	protected static float Between(Vector2 range) => (float)GD.RandRange(range.X, range.Y);

	/// <summary>Adds the many copies of one mesh a burst moves by itself. <paramref name="bounds"/> must hold them wherever they get.</summary>
	protected MultiMeshInstance3D CreateView(Mesh mesh, Material material, int count, Aabb bounds, bool customData = false)
	{
		var view = new MultiMeshInstance3D
		{
			Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = customData, Mesh = mesh, InstanceCount = count },
			MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off, CustomAabb = bounds,
		};
		AddChild(view);
		return view;
	}
}