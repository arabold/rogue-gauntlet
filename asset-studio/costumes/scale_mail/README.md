# Scale Mail

Tier 3 medium armor on the shared Barbarian bind. The [silver scale study](../scale/README.md) informed the pointed profiles and dark backing. The chest and back each use ten broad scales in three overlapping courses. Three more scales on each shoulder saddle follow the existing shoulder-cap bones. The leather hip guards and blue front fall keep the lower silhouette distinct from Steel Plate and Oathbreaker.

The editable [Blender source](scale_mail.blend) retains the scales, backing, garment layers, and limbs as named parts. The torso scales seat on a warm brown leather backing. [Dragonscale Mail](../dragon_scale_mail/README.md) shares the construction with green scales and paired shoulder spurs. Per-corner height-and-slope gradients and crease-aware normals use the shared dungeon atlas.

Stage the saved source with Asset Studio's pinned Blender runner.

```bash
./.venv/bin/python asset-studio/costumes/scale_mail/export.py /tmp/scale-mail
```

The game wears [newer looks](../README.md#looks-of-the-ordinary-armor), so the export only stages.
