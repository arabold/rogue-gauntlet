using Godot;

/// <summary>
/// Pooled faceted rock/crystal debris simulator shared by <see cref="WorldAnchorClimaxVfx"/> and
/// <see cref="CutsceneStage"/>. Caches shapes and shared materials once so repeated beats allocate zero nodes or
/// meshes and update material alpha only when it changes.
/// </summary>
public sealed class FacetedDebrisBurst
{
	public struct SpawnPiece
	{
		public Vector3 Position;
		public Vector3 Rotation;
		public Vector3 Velocity;
		public Vector3 AngularVelocity;
		public float Scale;
		public float Delay;
		public float FloorHeight;
		public int MaterialIndex;
	}

	private sealed class PieceState
	{
		public MeshInstance3D Mesh;
		public Vector3 Velocity;
		public Vector3 AngularVelocity;
		public float Delay;
		public float FloorHeight;
		public bool Settled;
	}

	private readonly StandardMaterial3D[] _materials;
	private readonly float[] _baseEmissions;
	private readonly PieceState[] _pieces;
	private readonly float _gravity;
	private readonly float _bounceFactor;
	private readonly float _horizDamping;
	private readonly float _angularDamping;
	private readonly float _settleThreshold;
	private float _lastAlpha = -1f;

	public FacetedDebrisBurst(
		Node3D parent,
		int count,
		(Vector3 Size, int Seed)[] shapeSpecs,
		StandardMaterial3D[] sharedMaterials,
		float gravity,
		float bounceFactor,
		float horizDamping,
		float angularDamping,
		float settleThreshold,
		string namePrefix,
		GeometryInstance3D.ShadowCastingSetting shadowCasting = GeometryInstance3D.ShadowCastingSetting.On)
	{
		_materials = sharedMaterials;
		_baseEmissions = new float[sharedMaterials.Length];
		for (int i = 0; i < sharedMaterials.Length; i++)
		{
			_baseEmissions[i] = sharedMaterials[i].EmissionEnabled ? sharedMaterials[i].EmissionEnergyMultiplier : 0f;
		}

		var shapes = new Mesh[shapeSpecs.Length];
		for (int i = 0; i < shapeSpecs.Length; i++)
		{
			shapes[i] = FacetedRockMesh.Create(shapeSpecs[i].Size, (ulong)shapeSpecs[i].Seed, null);
		}

		_gravity = gravity;
		_bounceFactor = bounceFactor;
		_horizDamping = horizDamping;
		_angularDamping = angularDamping;
		_settleThreshold = settleThreshold;

		_pieces = new PieceState[count];
		for (int i = 0; i < count; i++)
		{
			var meshNode = new MeshInstance3D
			{
				Name = $"{namePrefix}_{i}",
				Visible = false,
				Mesh = shapes[i % shapes.Length],
				CastShadow = shadowCasting,
			};
			parent.AddChild(meshNode);
			_pieces[i] = new PieceState { Mesh = meshNode };
		}
	}

	public int Count => _pieces.Length;

	/// <summary>Resets a pooled debris piece to a newly spawned trajectory.</summary>
	public void ConfigurePiece(int index, in SpawnPiece spec)
	{
		PieceState piece = _pieces[index];
		piece.Velocity = spec.Velocity;
		piece.AngularVelocity = spec.AngularVelocity;
		piece.Delay = spec.Delay;
		piece.FloorHeight = spec.FloorHeight;
		piece.Settled = false;

		MeshInstance3D mesh = piece.Mesh;
		mesh.Visible = spec.Delay <= 0f;
		mesh.Position = spec.Position;
		mesh.Rotation = spec.Rotation;
		mesh.Scale = Vector3.One * spec.Scale;
		mesh.MaterialOverride = _materials[Mathf.Clamp(spec.MaterialIndex, 0, _materials.Length - 1)];
	}

	/// <summary>Resets cached alpha tracking so the first simulation step applies full visibility.</summary>
	public void BeginBurst() => _lastAlpha = -1f;

	/// <summary>Advances active debris pieces and updates shared material opacity when changed.</summary>
	public void Update(float dt, float elapsed, float fadeAlpha)
	{
		if (Mathf.Abs(fadeAlpha - _lastAlpha) > 0.002f)
		{
			_lastAlpha = fadeAlpha;
			for (int i = 0; i < _materials.Length; i++)
			{
				StandardMaterial3D mat = _materials[i];
				Color col = mat.AlbedoColor;
				col.A = fadeAlpha;
				mat.AlbedoColor = col;
				if (mat.EmissionEnabled)
				{
					mat.EmissionEnergyMultiplier = _baseEmissions[i] * fadeAlpha;
				}
			}
		}

		for (int i = 0; i < _pieces.Length; i++)
		{
			PieceState piece = _pieces[i];
			if (!GodotObject.IsInstanceValid(piece.Mesh) || elapsed < piece.Delay)
			{
				continue;
			}

			piece.Mesh.Visible = true;
			if (piece.Settled)
			{
				continue;
			}

			piece.Velocity.Y -= _gravity * dt;
			Vector3 pos = piece.Mesh.Position + piece.Velocity * dt;
			if (pos.Y <= piece.FloorHeight)
			{
				pos.Y = piece.FloorHeight;
				piece.Velocity.Y = Mathf.Abs(piece.Velocity.Y) * _bounceFactor;
				piece.Velocity.X *= _horizDamping;
				piece.Velocity.Z *= _horizDamping;
				piece.AngularVelocity *= _angularDamping;
				if (_settleThreshold > 0f && piece.Velocity.Y < _settleThreshold)
				{
					piece.Velocity = Vector3.Zero;
					piece.AngularVelocity = Vector3.Zero;
					piece.Settled = true;
				}
			}
			piece.Mesh.Position = pos;
			piece.Mesh.Rotation += piece.AngularVelocity * dt;
		}
	}

	/// <summary>Hides all pooled debris nodes without freeing meshes or materials.</summary>
	public void Hide()
	{
		for (int i = 0; i < _pieces.Length; i++)
		{
			if (GodotObject.IsInstanceValid(_pieces[i].Mesh))
			{
				_pieces[i].Mesh.Visible = false;
			}
		}
	}
}