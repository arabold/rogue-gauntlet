using Godot;

/// <summary>
/// Runtime GPU blend-shape eye controller for <see cref="HeroShowcase"/> models. Identifies the character mesh's
/// glossy button-eye surface, injects normalized <c>"blink"</c>, <c>"squint"</c>, and <c>"look_down"</c> blend
/// shapes onto an instance-local <see cref="ArrayMesh"/>, and animates deterministic blinks and skeptical squints
/// using simulated frame deltas.
/// </summary>
public sealed class HeroEyeAnimator
{
	private const int BlinkShapeIndex = 0;
	private const int SquintShapeIndex = 1;
	private const int LookDownShapeIndex = 2;

	private static readonly double[] AutoBlinkCadence = [3.1, 2.3, 4.0, 2.7];

	private MeshInstance3D _bodyMesh;
	private float _targetSquint;
	private float _targetLookDown;
	private float _squintWeight;
	private float _lookDownWeight;
	private float _blinkWeight;
	private float _blinkElapsed = -1f;
	private float _blinkDuration = 0.16f;
	private double _untilAutoBlink = 2.4;
	private int _blinkCycle;
	private bool _weightsDirty;

	/// <summary>True when a valid character body mesh with button-eye blend shapes is bound.</summary>
	public bool HasEyes => _bodyMesh != null && GodotObject.IsInstanceValid(_bodyMesh);
	/// <summary>Current normalized blink weight in <c>[0, 1]</c>.</summary>
	public float CurrentBlink => _blinkWeight;
	/// <summary>Current normalized skeptical squint weight in <c>[0, 1]</c>.</summary>
	public float CurrentSquint => _squintWeight;
	/// <summary>Current normalized downward gaze weight in <c>[0, 1]</c>.</summary>
	public float CurrentLookDown => _lookDownWeight;
	/// <summary>Whether natural periodic auto-blinking runs during <see cref="Update"/>.</summary>
	public bool AutoBlink { get; set; } = true;

	/// <summary>Finds the button-eye surface on <paramref name="modelRoot"/> and binds eye blend shapes.</summary>
	public void Attach(Node3D modelRoot)
	{
		Clear();
		if (modelRoot != null && TryFindEyeMesh(modelRoot, out MeshInstance3D meshInstance, out ArrayMesh srcMesh, out int eyeSurface))
		{
			BindBlendShapes(meshInstance, srcMesh, eyeSurface);
		}
	}

	private static bool TryFindEyeMesh(Node root, out MeshInstance3D foundMesh, out ArrayMesh foundArrayMesh, out int foundSurface)
	{
		foreach (Node child in root.GetChildren())
		{
			if (child is MeshInstance3D { Mesh: ArrayMesh srcMesh } meshInstance)
			{
				int eyeSurface = FindEyeSurface(srcMesh);
				if (eyeSurface >= 0)
				{
					foundMesh = meshInstance;
					foundArrayMesh = srcMesh;
					foundSurface = eyeSurface;
					return true;
				}
			}

			if (TryFindEyeMesh(child, out foundMesh, out foundArrayMesh, out foundSurface))
			{
				return true;
			}
		}

		foundMesh = null;
		foundArrayMesh = null;
		foundSurface = -1;
		return false;
	}

	/// <summary>Sets the target skeptical squint and downward gaze weights in <c>[0, 1]</c>.</summary>
	public void SetExpression(float squint, float lookDown, bool immediate = false)
	{
		_targetSquint = Mathf.Clamp(squint, 0f, 1f);
		_targetLookDown = Mathf.Clamp(lookDown, 0f, 1f);
		if (immediate)
		{
			_squintWeight = _targetSquint;
			_lookDownWeight = _targetLookDown;
			ApplyWeights();
		}
	}

	/// <summary>Starts a crisp blink cycle and resets the auto-blink countdown.</summary>
	public void TriggerBlink(float duration = 0.16f)
	{
		_blinkDuration = Mathf.Max(0.06f, duration);
		_blinkElapsed = 0f;
		_untilAutoBlink = NextAutoBlinkInterval();
	}

	/// <summary>Detaches from the current hero mesh and resets expression weights.</summary>
	public void Clear()
	{
		_bodyMesh = null;
		_targetSquint = 0f;
		_targetLookDown = 0f;
		_squintWeight = 0f;
		_lookDownWeight = 0f;
		_blinkWeight = 0f;
		_blinkElapsed = -1f;
		_untilAutoBlink = 2.4;
		_blinkCycle = 0;
		_weightsDirty = false;
	}

	/// <summary>Advances squint, downward gaze, and deterministic blink weights using simulated <paramref name="delta"/>.</summary>
	public void Update(double delta)
	{
		if (!HasEyes || delta <= 0)
		{
			return;
		}

		float dt = (float)delta;
		float prevSquint = _squintWeight;
		float prevLookDown = _lookDownWeight;
		float prevBlink = _blinkWeight;

		_squintWeight = Mathf.MoveToward(_squintWeight, _targetSquint, 6.5f * dt);
		_lookDownWeight = Mathf.MoveToward(_lookDownWeight, _targetLookDown, 6.5f * dt);

		if (AutoBlink && _blinkElapsed < 0f)
		{
			_untilAutoBlink -= delta;
			if (_untilAutoBlink <= 0)
			{
				TriggerBlink();
			}
		}

		if (_blinkElapsed >= 0f)
		{
			_blinkElapsed += dt;
			float u = _blinkElapsed / _blinkDuration;
			if (u >= 1f)
			{
				_blinkElapsed = -1f;
				_blinkWeight = 0f;
			}
			else if (u < 0.38f)
			{
				_blinkWeight = Mathf.SmoothStep(0f, 1f, u / 0.38f);
			}
			else if (u < 0.52f)
			{
				_blinkWeight = 1f;
			}
			else
			{
				_blinkWeight = 1f - Mathf.SmoothStep(0f, 1f, (u - 0.52f) / 0.48f);
			}
		}

		if (_weightsDirty
			|| !Mathf.IsEqualApprox(_squintWeight, prevSquint)
			|| !Mathf.IsEqualApprox(_lookDownWeight, prevLookDown)
			|| !Mathf.IsEqualApprox(_blinkWeight, prevBlink))
		{
			_weightsDirty = false;
			ApplyWeights();
		}
	}

	private double NextAutoBlinkInterval() => AutoBlinkCadence[_blinkCycle++ % AutoBlinkCadence.Length];

	private void ApplyWeights()
	{
		if (!HasEyes)
		{
			return;
		}

		_bodyMesh.SetBlendShapeValue(BlinkShapeIndex, _blinkWeight);
		_bodyMesh.SetBlendShapeValue(SquintShapeIndex, _squintWeight * (1f - _blinkWeight));
		_bodyMesh.SetBlendShapeValue(LookDownShapeIndex, _lookDownWeight * (1f - _blinkWeight * 0.5f));
	}

	private static int FindEyeSurface(ArrayMesh mesh)
	{
		for (int s = 0; s < mesh.GetSurfaceCount(); s++)
		{
			if (mesh.SurfaceGetMaterial(s) is not BaseMaterial3D { Roughness: < 0.25f })
			{
				continue;
			}

			Godot.Collections.Array arrays = mesh.SurfaceGetArrays(s);
			Vector3[] verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
			if (verts.Length == 0)
			{
				continue;
			}

			float minY = float.MaxValue;
			float maxY = float.MinValue;
			float maxZ = float.MinValue;
			for (int i = 0; i < verts.Length; i++)
			{
				Vector3 v = verts[i];
				if (v.Y < minY) minY = v.Y;
				if (v.Y > maxY) maxY = v.Y;
				if (v.Z > maxZ) maxZ = v.Z;
			}

			if (minY >= 1.35f && maxY <= 1.85f && maxZ >= 0.25f)
			{
				return s;
			}
		}

		return -1;
	}

	private void BindBlendShapes(MeshInstance3D bodyMesh, ArrayMesh srcMesh, int eyeSurface)
	{
		int surfaceCount = srcMesh.GetSurfaceCount();
		var overrides = new Material[surfaceCount];
		for (int s = 0; s < surfaceCount; s++)
		{
			overrides[s] = bodyMesh.GetSurfaceOverrideMaterial(s);
		}

		var newMesh = new ArrayMesh { BlendShapeMode = Mesh.BlendShapeMode.Normalized };
		newMesh.AddBlendShape("blink");
		newMesh.AddBlendShape("squint");
		newMesh.AddBlendShape("look_down");

		for (int s = 0; s < surfaceCount; s++)
		{
			Godot.Collections.Array arrays = srcMesh.SurfaceGetArrays(s);
			Vector3[] verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();

			Vector3[] blinkVerts;
			Vector3[] squintVerts;
			Vector3[] lookDownVerts;
			if (s == eyeSurface)
			{
				BuildEyeTargets(verts, out blinkVerts, out squintVerts, out lookDownVerts);
			}
			else
			{
				blinkVerts = verts;
				squintVerts = verts;
				lookDownVerts = verts;
			}

			var blendShapes = new Godot.Collections.Array<Godot.Collections.Array>
			{
				MakeBlendArray(arrays, blinkVerts),
				MakeBlendArray(arrays, squintVerts),
				MakeBlendArray(arrays, lookDownVerts),
			};

			newMesh.AddSurfaceFromArrays(srcMesh.SurfaceGetPrimitiveType(s), arrays, blendShapes);
			newMesh.SurfaceSetMaterial(s, srcMesh.SurfaceGetMaterial(s));
		}

		bodyMesh.Mesh = newMesh;
		for (int s = 0; s < surfaceCount; s++)
		{
			if (overrides[s] != null)
			{
				bodyMesh.SetSurfaceOverrideMaterial(s, overrides[s]);
			}
		}

		_bodyMesh = bodyMesh;
		ApplyWeights();
	}

	private static Godot.Collections.Array MakeBlendArray(Godot.Collections.Array baseArrays, Vector3[] targetVerts)
	{
		var bs = new Godot.Collections.Array();
		bs.Resize((int)Mesh.ArrayType.Max);
		bs[(int)Mesh.ArrayType.Vertex] = targetVerts;
		if (baseArrays[(int)Mesh.ArrayType.Normal].VariantType != Variant.Type.Nil)
		{
			bs[(int)Mesh.ArrayType.Normal] = baseArrays[(int)Mesh.ArrayType.Normal];
		}
		if (baseArrays[(int)Mesh.ArrayType.Tangent].VariantType != Variant.Type.Nil)
		{
			bs[(int)Mesh.ArrayType.Tangent] = baseArrays[(int)Mesh.ArrayType.Tangent];
		}
		return bs;
	}

	private static void BuildEyeTargets(Vector3[] verts, out Vector3[] blinkVerts, out Vector3[] squintVerts, out Vector3[] lookDownVerts)
	{
		float minY = float.MaxValue;
		float maxY = float.MinValue;
		float leftMinX = float.MaxValue;
		float leftMaxX = float.MinValue;
		float rightMinX = float.MaxValue;
		float rightMaxX = float.MinValue;
		bool hasLeft = false;
		bool hasRight = false;

		for (int i = 0; i < verts.Length; i++)
		{
			Vector3 v = verts[i];
			if (v.Y < minY) minY = v.Y;
			if (v.Y > maxY) maxY = v.Y;
			if (v.X >= 0f)
			{
				hasLeft = true;
				if (v.X < leftMinX) leftMinX = v.X;
				if (v.X > leftMaxX) leftMaxX = v.X;
			}
			else
			{
				hasRight = true;
				if (v.X < rightMinX) rightMinX = v.X;
				if (v.X > rightMaxX) rightMaxX = v.X;
			}
		}

		float eyeCenterY = (minY + maxY) * 0.5f;
		float halfH = Mathf.Max(0.01f, (maxY - minY) * 0.5f);
		float leftCx = hasLeft ? (leftMinX + leftMaxX) * 0.5f : 0.15f;
		float rightCx = hasRight ? (rightMinX + rightMaxX) * 0.5f : -0.15f;
		float leftHalfW = hasLeft ? (leftMaxX - leftMinX) * 0.5f : 0.04f;
		float rightHalfW = hasRight ? (rightMaxX - rightMinX) * 0.5f : 0.04f;
		float eyeHalfW = Mathf.Max(0.01f, Mathf.Max(leftHalfW, rightHalfW));

		blinkVerts = new Vector3[verts.Length];
		squintVerts = new Vector3[verts.Length];
		lookDownVerts = new Vector3[verts.Length];

		for (int i = 0; i < verts.Length; i++)
		{
			Vector3 v = verts[i];
			float dy = v.Y - eyeCenterY;
			bool isLeftSide = v.X >= 0f;
			float cx = isLeftSide ? leftCx : rightCx;
			float dx = v.X - cx;

			blinkVerts[i] = new Vector3(v.X, eyeCenterY + dy * 0.04f, v.Z - 0.012f);

			float innerFrac = Mathf.Clamp(1f - (Mathf.Abs(v.X) - Mathf.Abs(cx) + eyeHalfW) / (2f * eyeHalfW), 0f, 1f);
			float upperScale = isLeftSide ? 0.34f : 0.26f;
			float browSlant = -0.004f * innerFrac * (dy / halfH);
			float squintY = dy > 0f
				? eyeCenterY + dy * upperScale + browSlant
				: eyeCenterY + dy * 0.22f;
			squintVerts[i] = new Vector3(cx + dx * 1.14f, squintY, v.Z + 0.003f);

			lookDownVerts[i] = new Vector3(v.X, v.Y - 0.010f, v.Z - 0.003f);
		}
	}
}