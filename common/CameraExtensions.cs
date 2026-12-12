using Godot;

/// <summary>Where a camera looks, for ambient effects that play out where the hero is looking.</summary>
public static class CameraExtensions
{
	/// <summary>
	/// Where the camera's line of sight meets the level plane at <paramref name="height"/>, or the camera's own position when
	/// it does not look down.
	/// </summary>
	public static Vector3 ViewCenterAt(this Camera3D camera, float height)
	{
		Vector3 eye = camera.GlobalPosition, forward = -camera.GlobalBasis.Z;
		return forward.Y < -.01f ? eye + forward * ((height - eye.Y) / forward.Y) : eye;
	}
}