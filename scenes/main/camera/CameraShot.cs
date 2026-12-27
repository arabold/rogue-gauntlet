using Godot;

/// <summary>
/// A staged view of something other than the hero (<see cref="GameCameraRig.Stage"/>): what it looks at, the way that
/// faces, the visible height in metres, and how far off that front, in degrees, the player's own view may stand before the
/// camera turns.
/// </summary>
public readonly record struct CameraShot(Vector3 Center, Vector3 Front, float Size, float MaxAngle);