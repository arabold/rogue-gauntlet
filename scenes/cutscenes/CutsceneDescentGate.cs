using Godot;

/// <summary>
/// Monumental Garrison descent gate setpiece for <see cref="CutsceneStage"/>. Reuses <c>warden_door.tscn</c> flanked by
/// Garrison stone walls and braziers so the Opening Cutscene can stage all hero classes in dramatic low-angle silhouette.
/// </summary>
[GlobalClass]
public partial class CutsceneDescentGate : Node3D
{
	private const float OpenLeafAngleDegrees = 72f;
	private const float GateHalfWidth = 2.3f;
	private const int FlankingTilesPerSide = 6;

	[Export] public Door GateDoor { get; set; }
	[Export] public Node3D HeroStandMarker { get; set; }
	[Export] public MeshLibrary WallsMeshLibrary { get; set; }
	[Export] public SpotLight3D DoorGlowLight { get; set; }
	[Export] public SpotLight3D RimLight { get; set; }
	[Export] public OmniLight3D BackGlowLight { get; set; }
	[Export] public GpuParticles3D ThresholdMist { get; set; }
	[Export] public Node3D DarknessVeils { get; set; }

	private float _doorGlowEnergy;
	private float _rimEnergy;
	private float _backGlowEnergy;

	public override void _Ready()
	{
		ConfigureGateDoor();
		BuildFlankingWalls();
		DoorGlowLight?.LookAtFromPosition(DoorGlowLight.Position, new Vector3(0f, 0.5f, 3.4f), Vector3.Up);
		RimLight?.LookAtFromPosition(RimLight.Position, new Vector3(0f, 0.9f, 3.4f), Vector3.Up);
		if (DoorGlowLight != null) _doorGlowEnergy = DoorGlowLight.LightEnergy;
		if (RimLight != null) _rimEnergy = RimLight.LightEnergy;
		if (BackGlowLight != null) _backGlowEnergy = BackGlowLight.LightEnergy;
		if (DarknessVeils != null) DarknessVeils.Visible = false;
	}

	/// <summary>Switches the gate archway between backlit standoff illumination and swallowing threshold darkness.</summary>
	public void SetDarkThreshold(bool dark, bool backlight)
	{
		if (DoorGlowLight != null)
		{
			DoorGlowLight.Visible = !dark && backlight;
			DoorGlowLight.LightEnergy = dark ? 0f : _doorGlowEnergy;
		}
		if (BackGlowLight != null)
		{
			BackGlowLight.Visible = !dark && backlight;
			BackGlowLight.LightEnergy = dark ? 0f : _backGlowEnergy;
		}
		if (RimLight != null)
		{
			RimLight.Visible = !dark && backlight;
			RimLight.LightEnergy = dark ? 0f : _rimEnergy;
		}
		if (ThresholdMist != null)
		{
			ThresholdMist.Visible = !dark;
			ThresholdMist.Emitting = !dark;
		}
		if (DarknessVeils != null)
		{
			DarknessVeils.Visible = dark;
		}
	}

	private void ConfigureGateDoor()
	{
		if (GateDoor == null)
		{
			return;
		}

		if (GateDoor.SealVisual != null)
		{
			GateDoor.SealVisual.Visible = false;
		}
		if (GateDoor.Interactive != null)
		{
			GateDoor.Interactive.IsInteractive = false;
		}
		if (GateDoor.Collision != null)
		{
			GateDoor.Collision.Disabled = true;
		}
		if (GateDoor.Leaf != null)
		{
			GateDoor.Leaf.RotationDegrees = new Vector3(0f, OpenLeafAngleDegrees, 0f);
		}
		if (GateDoor.SecondLeaf != null)
		{
			GateDoor.SecondLeaf.RotationDegrees = new Vector3(0f, -OpenLeafAngleDegrees, 0f);
		}
	}

	private void BuildFlankingWalls()
	{
		if (WallsMeshLibrary == null)
		{
			return;
		}

		int wallId = WallsMeshLibrary.FindItemByName("wall");
		int pillarId = WallsMeshLibrary.FindItemByName("wall_pillar");
		if (wallId < 0)
		{
			return;
		}

		Mesh wallMesh = WallsMeshLibrary.GetItemMesh(wallId);
		Aabb wallBounds = wallMesh.GetAabb();
		float tileWidth = Mathf.Max(2f, wallBounds.Size.X);

		Mesh pillarMesh = pillarId >= 0 ? WallsMeshLibrary.GetItemMesh(pillarId) : null;
		Aabb pillarBounds = pillarMesh?.GetAabb() ?? default;

		for (int side = -1; side <= 1; side += 2)
		{
			for (int i = 0; i < FlankingTilesPerSide; i++)
			{
				float offsetX = side * (GateHalfWidth + tileWidth * (0.5f + i));
				AddChild(new MeshInstance3D
				{
					Mesh = wallMesh,
					Position = new Vector3(offsetX, -wallBounds.Position.Y, 0f),
				});
				AddChild(new MeshInstance3D
				{
					Mesh = wallMesh,
					Position = new Vector3(offsetX, -wallBounds.Position.Y + wallBounds.Size.Y - 0.1f, 0f),
				});

				if (pillarMesh != null)
				{
					AddChild(new MeshInstance3D
					{
						Mesh = pillarMesh,
						Position = new Vector3(side * (GateHalfWidth + tileWidth * (i + 1)), -pillarBounds.Position.Y, 0.25f),
					});
				}
			}
		}
	}
}