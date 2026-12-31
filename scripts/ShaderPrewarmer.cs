#nullable enable
using Godot;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace RogueGauntlet
{
	/// <summary>
	/// Prewarms spell and core combat VFX shaders and GPU particle pipelines once per process during level loading
	/// so the first cast or impact in gameplay does not stall on Vulkan PSO compilation.
	/// </summary>
	public static class ShaderPrewarmer
	{
		private static readonly string[] CoreEffectScenePaths =
		[
			// Core player spells (also recursively discover projectile/impact/ground/residue sub-scenes).
			"res://scenes/magic/fire/fireball_spell.tscn",
			"res://scenes/magic/water/frost_nova_spell.tscn",
			"res://scenes/magic/air/chain_lightning_spell.tscn",
			"res://scenes/magic/earth/tremor_spell.tscn",

			// Falling strikes, standalone spell impacts, magic missiles, and cast flares.
			"res://scenes/magic/fire/meteor_strike.tscn",
			"res://scenes/magic/earth/rockfall.tscn",
			"res://scenes/magic/water/ice_impact.tscn",
			"res://scenes/magic/air/lightning_ball_impact.tscn",
			"res://scenes/magic/missile/magic_missile.tscn",
			"res://scenes/magic/missile/magic_missile_fire.tscn",
			"res://scenes/magic/missile/magic_missile_air.tscn",
			"res://scenes/magic/missile/magic_missile_earth.tscn",
			"res://scenes/magic/missile/magic_missile_water.tscn",
			"res://scenes/magic/shared/cast/spell_cast_flare.tscn",
			"res://scenes/magic/shared/cast/crimson_cast_flare.tscn",

			// Common enemy spell visuals.
			"res://scenes/enemies/sorceress/sorceress_ice_lance.tscn",
			"res://scenes/enemies/cultist/cultist_lightning_orb.tscn",
			"res://scenes/enemies/eye/vigil_eye_flare.tscn",

			// Core combat hit, spark, dust, and telegraph VFX.
			"res://scenes/effects/combat/weapon_hit_flash.tscn",
			"res://scenes/effects/combat/guard_spark_flash.tscn",
			"res://scenes/effects/combat/parry_spark_flash.tscn",
			"res://scenes/effects/combat/claw_slash.tscn",
			"res://scenes/effects/combat/impact_sparks.tscn",
			"res://scenes/effects/combat/impact_bone.tscn",
			"res://scenes/effects/combat/impact_goo.tscn",
			"res://scenes/effects/combat/impact_blood.tscn",
			"res://scenes/effects/combat/impact_blood_dark.tscn",
			"res://scenes/effects/combat/impact_ichor.tscn",
			"res://scenes/effects/combat/impact_stone.tscn",
			"res://scenes/effects/combat/impact_wood.tscn",
			"res://scenes/effects/combat/cut_flare.tscn",
			"res://scenes/effects/combat/impact_fire.tscn",
			"res://scenes/effects/combat/impact_earth.tscn",
			"res://scenes/effects/combat/impact_lightning.tscn",
			"res://scenes/effects/combat/impact_ice.tscn",
			"res://scenes/effects/combat/impact_arcane.tscn",
			"res://scenes/effects/combat/splat_blood.tscn",
			"res://scenes/effects/combat/splat_blood_dark.tscn",
			"res://scenes/effects/combat/splat_ichor.tscn",
			"res://scenes/effects/combat/splat_goo.tscn",
			"res://scenes/effects/ground_dust_ring.tscn",
			"res://scenes/effects/ground_crater.tscn",
			"res://scenes/effects/wall_dust.tscn",
			"res://scenes/combat/strike_landing_marker.tscn",

			// Core world status, buff, and teleport VFX.
			"res://scenes/effects/world/burning/burning.tscn",
			"res://scenes/effects/world/chilled/chilled.tscn",
			"res://scenes/effects/world/frozen/frozen.tscn",
			"res://scenes/effects/world/dazed/dazed.tscn",
			"res://scenes/effects/world/cowering/cowering.tscn",
			"res://scenes/effects/world/paralyzed/paralyzed.tscn",
			"res://scenes/effects/world/healing/healing.tscn",
			"res://scenes/effects/world/mana/mana.tscn",
			"res://scenes/effects/world/rage/rage_burst.tscn",
			"res://scenes/effects/world/rage/rage.tscn",
			"res://scenes/effects/world/rage/bellow.tscn",
			"res://scenes/effects/world/arcane_ward/arcane_ward.tscn",
			"res://scenes/effects/world/teleport_arrival/teleport_arrival.tscn",
			"res://scenes/effects/world/teleport_departure/teleport_departure.tscn",
		];

		private const int PrewarmRenderFrames = 3;
		private const int MaxCameraWaitFrames = 4;

		private static bool _prewarmed;
		private static bool _prewarming;
		private static readonly List<Resource> RetainedResources = [];

		public static async Task PrewarmAsync(Node host, Camera3D? camera = null)
		{
			if (_prewarmed || _prewarming || Engine.IsEditorHint() || DisplayServer.GetName() == "headless"
				|| !GodotObject.IsInstanceValid(host) || !host.IsInsideTree())
			{
				return;
			}

			SceneTree? tree = host.GetTree();
			Viewport? viewport = host.GetViewport();
			if (tree == null || viewport == null)
			{
				return;
			}

			_prewarming = true;
			Node3D? stage = null;
			try
			{
				camera ??= viewport.GetCamera3D();
				for (int attempt = 0; attempt < MaxCameraWaitFrames
					&& (camera == null || !GodotObject.IsInstanceValid(camera) || !camera.IsInsideTree()); attempt++)
				{
					await host.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
					if (!GodotObject.IsInstanceValid(host) || !host.IsInsideTree())
					{
						return;
					}
					camera = host.GetViewport()?.GetCamera3D();
				}

				if (camera == null || !GodotObject.IsInstanceValid(camera) || !camera.IsInsideTree())
				{
					return;
				}

				uint stageLayer = GetLowestSetBit(camera.CullMask != 0 ? camera.CullMask : 1u);
				VisualCollector collector = ResourceCacheGuard.LoadProtected(() =>
				{
					var collected = new VisualCollector(stageLayer);
					foreach (string path in CoreEffectScenePaths)
					{
						collected.CollectScenePath(path);
					}
					collected.CollectExtraMaterials();
					return collected;
				});

				if (collector.StageNodes.Count == 0)
				{
					RetainedResources.AddRange(collector.RetainedResources);
				_prewarmed = true;
					return;
				}

				stage = new Node3D
				{
					Name = "ShaderPrewarmStage",
					ProcessMode = Node.ProcessModeEnum.Always,
				};

				// Provide one omni light so lit effect shaders also compile their omni-light permutation.
				stage.AddChild(new OmniLight3D
				{
					LightEnergy = 0.01f,
					OmniRange = 12f,
					ShadowEnabled = false,
				});

				foreach (Node3D visual in collector.StageNodes)
				{
					stage.AddChild(visual);
				}

				host.AddChild(stage);
				PositionStage(stage, camera);

				// Wait through multiple ProcessFrame boundaries so at least two full frames render on the GPU.
				for (int frame = 0; frame < PrewarmRenderFrames; frame++)
				{
					await host.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
					if (!GodotObject.IsInstanceValid(host) || !host.IsInsideTree())
					{
						return;
					}
					if (GodotObject.IsInstanceValid(camera) && camera.IsInsideTree() && GodotObject.IsInstanceValid(stage))
					{
						PositionStage(stage, camera);
					}
				}

				RetainedResources.AddRange(collector.RetainedResources);
				_prewarmed = true;
			}
			finally
			{
				if (stage != null && GodotObject.IsInstanceValid(stage))
				{
					stage.QueueFree();
				}
				_prewarming = false;
			}
		}

		private static void PositionStage(Node3D stage, Camera3D camera)
		{
			float distance = Mathf.Clamp(5f, camera.Near + 1f, Mathf.Max(camera.Near + 1.5f, camera.Far * 0.5f));
			Basis tilted = camera.GlobalBasis * Basis.FromEuler(new Vector3(0.45f, 0.2f, 0f));
			stage.GlobalTransform = new Transform3D(tilted, camera.GlobalPosition - (camera.GlobalBasis.Z * distance));
			stage.Scale = Vector3.One * 0.15f;
		}

		private static uint GetLowestSetBit(uint mask)
		{
			int signed = unchecked((int)mask);
			return unchecked((uint)(signed & -signed));
		}

		private sealed class VisualCollector
		{
			private readonly uint _layer;
			private readonly QuadMesh _fallbackQuad = new() { Size = Vector2.One };
			private readonly ParticleProcessMaterial _fallbackProcess = new();
			private readonly HashSet<string> _visitedScenePaths = [];
			private readonly HashSet<ulong> _visitedResourceIds = [];
			private readonly HashSet<(ulong Primary, ulong NextPass)> _stagedMeshMaterials = [];
			private readonly HashSet<(ulong ProcessKey, ulong DrawKey)> _stagedParticlePairs = [];
			private readonly HashSet<ulong> _stagedMultiMeshMaterials = [];
			private readonly HashSet<ulong> _retainedIds = [];

			public List<Node3D> StageNodes { get; } = [];
			public List<Resource> RetainedResources { get; } = [];

			public VisualCollector(uint layer)
			{
				_layer = layer;
			}

			public void CollectScenePath(string path)
			{
				if (string.IsNullOrEmpty(path) || !_visitedScenePaths.Add(path) || !ResourceLoader.Exists(path))
				{
					return;
				}

				PackedScene? scene = ResourceLoader.Load<PackedScene>(path);
				if (scene != null)
				{
					CollectPackedScene(scene);
				}
			}

			public void CollectPackedScene(PackedScene? scene)
			{
				if (scene == null || !_visitedResourceIds.Add(scene.GetInstanceId()))
				{
					return;
				}

				if (!string.IsNullOrEmpty(scene.ResourcePath))
				{
					_visitedScenePaths.Add(scene.ResourcePath);
				}

				// Instantiate detached in memory only: never add the gameplay scene root to the SceneTree.
				Node? root = scene.Instantiate();
				if (root == null)
				{
					return;
				}

				try
				{
					CollectNodeRecursive(root);
				}
				finally
				{
					root.Free();
				}
			}

			public void CollectExtraMaterials()
			{
				// Unshaded alpha StandardMaterial3D used procedurally by MeleeSwoosh and MuzzleBurstEffect.
				var unshadedAlpha = new StandardMaterial3D
				{
					ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
					Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
					CullMode = BaseMaterial3D.CullModeEnum.Disabled,
					VertexColorUseAsAlbedo = true,
				};
				StageMeshMaterial(_fallbackQuad, unshadedAlpha);
				StageParticle(_fallbackProcess, unshadedAlpha, _fallbackQuad, GpuParticles3D.TransformAlignEnum.Disabled);
			}

			private void CollectNodeRecursive(Node node)
			{
				CollectNodeVisuals(node);
				CollectLinkedResources(node);

				foreach (Node child in node.GetChildren())
				{
					CollectNodeRecursive(child);
				}
			}

			private void CollectNodeVisuals(Node node)
			{
				if (node is GpuParticles3D particles)
				{
					int passCount = Mathf.Max(1, particles.DrawPasses);
					for (int i = 0; i < passCount; i++)
					{
						Mesh? drawMesh = i < particles.DrawPasses ? particles.GetDrawPassMesh(i) : null;
						StageParticle(particles.ProcessMaterial, particles.MaterialOverride, drawMesh, particles.TransformAlign);
					}
					return;
				}

				if (node is MultiMeshInstance3D multiMeshNode)
				{
					Mesh? mesh = multiMeshNode.Multimesh?.Mesh ?? _fallbackQuad;
					Material? mat = multiMeshNode.MaterialOverride ?? (mesh.GetSurfaceCount() > 0 ? mesh.SurfaceGetMaterial(0) : null);
					if (mat != null)
					{
						StageMultiMesh(mesh, mat);
					}
					return;
				}

				if (node is MeshInstance3D meshNode)
				{
					Mesh mesh = meshNode.Mesh ?? _fallbackQuad;
					if (meshNode.MaterialOverride != null)
					{
						StageMeshMaterial(mesh, meshNode.MaterialOverride);
						return;
					}

					int surfaces = mesh.GetSurfaceCount();
					for (int i = 0; i < surfaces; i++)
					{
						Material? surfaceMat = meshNode.GetSurfaceOverrideMaterial(i) ?? mesh.SurfaceGetMaterial(i);
						if (surfaceMat != null)
						{
							StageMeshMaterial(mesh, surfaceMat);
						}
					}
					return;
				}

				if (node is GeometryInstance3D geometry && geometry.MaterialOverride != null)
				{
					StageMeshMaterial(_fallbackQuad, geometry.MaterialOverride);
				}
			}

			private void CollectLinkedResources(Node node)
			{
				if (node is AreaDamageSpell areaSpell)
				{
					CollectPackedScene(areaSpell.VisualScene);
					CollectPackedScene(areaSpell.Definition?.Ground?.VisualScene);
				}
				else if (node is TargetedSpell targetedSpell)
				{
					CollectPackedScene(targetedSpell.VisualScene);
					CollectPackedScene(targetedSpell.DebrisScene);
					CollectWorldEffect(targetedSpell.HitBurst);
					CollectPackedScene(targetedSpell.Definition?.Ground?.VisualScene);
				}
				else if (node is Projectile projectile)
				{
					CollectPackedScene(projectile.ImpactEffectScene);
				}
				else if (node is FallingMeteorVisual meteor)
				{
					CollectPackedScene(meteor.LandingImpact);
					CollectPackedScene(meteor.GroundCracks);
				}
				else if (node is LightningArc arc)
				{
					CollectPackedScene(arc.ScorchScene);
					CollectWorldEffect(arc.Residue);
				}
				else if (node is WorldEffectInstance worldEffect)
				{
					CollectSurfaceProfile(worldEffect.Surface);
					if (worldEffect is FrozenEffect frozen && frozen.Shard != null)
					{
						Material? shardMat = frozen.Shard.GetSurfaceCount() > 0 ? frozen.Shard.SurfaceGetMaterial(0) : null;
						if (shardMat != null)
						{
							StageMultiMesh(frozen.Shard, shardMat);
						}
					}
				}
				else if (node is QuakingGroundVisual quake)
				{
					StageSpatial(quake.RubbleShader, includeMultiMesh: true, includeParticle: true);
				}
				else if (node is EarthSpellVisual earth)
				{
					StageSpatial(earth.WaveShader, includeMultiMesh: false, includeParticle: false);
					StageSpatial(earth.LipShader, includeMultiMesh: false, includeParticle: false);
					StageSpatial(earth.RubbleShader, includeMultiMesh: true, includeParticle: true);
					if (earth.AreaDustMaterial != null)
					{
						StageParticle(_fallbackProcess, earth.AreaDustMaterial, _fallbackQuad, GpuParticles3D.TransformAlignEnum.Disabled);
					}
					if (earth.DustBankShader != null)
					{
						StageParticleShader(earth.DustBankShader, earth.AreaDustMaterial);
					}
					if (earth.StoneMaterial != null)
					{
						StageMeshMaterial(_fallbackQuad, earth.StoneMaterial);
					}
					CollectPackedScene(earth.CraterScene);
					CollectPackedScene(earth.Ground?.Dust);
					CollectPackedScene(earth.WallDustBurst);
				}
			}

			private void StageSpatial(Shader? shader, bool includeMultiMesh, bool includeParticle)
			{
				if (shader != null)
				{
					StageSpatialShaderVariants(shader, includeMultiMesh, includeParticle);
				}
			}

			private void CollectWorldEffect(WorldEffectDefinition? definition)
			{
				if (definition == null || !_visitedResourceIds.Add(definition.GetInstanceId()))
				{
					return;
				}
				CollectPackedScene(definition.Scene);
				CollectWorldEffect(definition.Wake);
			}

			private void CollectSurfaceProfile(SurfaceAppearanceProfile? profile)
			{
				if (profile?.Material == null || !_visitedResourceIds.Add(profile.GetInstanceId()))
				{
					return;
				}
				StageMeshMaterial(_fallbackQuad, profile.Material);
			}

			private void StageSpatialShaderVariants(Shader shader, bool includeMultiMesh, bool includeParticle)
			{
				if (shader.GetMode() != Shader.Mode.Spatial)
				{
					return;
				}

				var material = new ShaderMaterial { Shader = shader };
				// Ensure ground wave shaders that test wave_front > 0 produce active fragments.
				material.SetShaderParameter("wave_front", 0.5f);
				StageMeshMaterial(_fallbackQuad, material);

				if (includeMultiMesh)
				{
					StageMultiMesh(_fallbackQuad, material);
				}
				if (includeParticle)
				{
					StageParticle(_fallbackProcess, material, _fallbackQuad, GpuParticles3D.TransformAlignEnum.Disabled);
				}
			}

			private void StageParticleShader(Shader shader, Material? drawMaterial)
			{
				if (shader.GetMode() != Shader.Mode.Particles)
				{
					return;
				}

				var process = new ShaderMaterial { Shader = shader };
				StageParticle(process, drawMaterial, _fallbackQuad, GpuParticles3D.TransformAlignEnum.Disabled);
			}

			private void StageMeshMaterial(Mesh mesh, Material material)
			{
				(ulong Primary, ulong NextPass) key = GetMaterialPairKey(material);
				if (!_stagedMeshMaterials.Add(key))
				{
					return;
				}

				Retain(material);
				StageNodes.Add(new MeshInstance3D
				{
					Mesh = mesh,
					MaterialOverride = material,
					CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
					Layers = _layer,
					ExtraCullMargin = 16384f,
				});
			}

			private void StageMultiMesh(Mesh mesh, Material material)
			{
				ulong key = GetSingleMaterialKey(material);
				if (!_stagedMultiMeshMaterials.Add(key))
				{
					return;
				}

				Retain(material);
				var multiMesh = new MultiMesh
				{
					TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
					UseColors = true,
					Mesh = mesh,
					InstanceCount = 1,
					VisibleInstanceCount = 1,
				};
				multiMesh.SetInstanceTransform(0, Transform3D.Identity);
				multiMesh.SetInstanceColor(0, Colors.White);

				StageNodes.Add(new MultiMeshInstance3D
				{
					Multimesh = multiMesh,
					MaterialOverride = material,
					CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
					Layers = _layer,
					ExtraCullMargin = 16384f,
				});
			}

			private void StageParticle(Material? processMaterial, Material? materialOverride, Mesh? drawMesh, GpuParticles3D.TransformAlignEnum align)
			{
				Material effectiveProcess = processMaterial ?? _fallbackProcess;
				Mesh effectiveMesh = drawMesh ?? _fallbackQuad;
				Material? effectiveDrawMat = materialOverride ?? (effectiveMesh.GetSurfaceCount() > 0 ? effectiveMesh.SurfaceGetMaterial(0) : null);

				ulong processKey = GetSingleMaterialKey(effectiveProcess);
				ulong drawKey = effectiveDrawMat != null ? GetSingleMaterialKey(effectiveDrawMat) : 0;
				if (!_stagedParticlePairs.Add((processKey, drawKey)))
				{
					return;
				}

				Retain(effectiveProcess);
				Retain(materialOverride);
				Retain(effectiveDrawMat);
				var particles = new GpuParticles3D
				{
					ProcessMaterial = effectiveProcess,
					MaterialOverride = materialOverride,
					DrawPasses = 1,
					Amount = 2,
					Lifetime = 0.4f,
					OneShot = false,
					Explosiveness = 1f,
					LocalCoords = true,
					Emitting = true,
					TransformAlign = align,
					CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
					Layers = _layer,
					ExtraCullMargin = 16384f,
					VisibilityAabb = new Aabb(new Vector3(-16f, -16f, -16f), new Vector3(32f, 32f, 32f)),
				};
				particles.SetDrawPassMesh(0, effectiveMesh);
				StageNodes.Add(particles);
			}

			private void Retain(Resource? resource)
			{
				if (resource != null && _retainedIds.Add(resource.GetInstanceId()))
				{
					RetainedResources.Add(resource);
				}
			}

			private static (ulong Primary, ulong NextPass) GetMaterialPairKey(Material material)
			{
				ulong primary = GetSingleMaterialKey(material);
				ulong nextPass = material.NextPass != null ? GetSingleMaterialKey(material.NextPass) : 0;
				return (primary, nextPass);
			}

			private static ulong GetSingleMaterialKey(Material material)
			{
				if (material is ShaderMaterial { Shader: { } shader })
				{
					return shader.GetInstanceId();
				}
				return material.GetInstanceId();
			}
		}
	}
}