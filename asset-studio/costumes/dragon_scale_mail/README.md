# Dragonscale Mail

A Tier 3 medium variant of [Scale Mail](../scale_mail/README.md). The design shares the segmented torso and shoulder saddles, adding two short bone spurs carried by the shoulder caps. The scale faces range from green to jade, and the edges shade toward violet. A separate coat over the scale material catches the light as the viewing angle changes. The cloth, backing, and bone share the KayKit dungeon atlas.

The editable [Blender source](dragon_scale_mail.blend) contains the named armor parts and the two materials. Stage the worn and torso display exports with Asset Studio's pinned runner.

```bash
./.venv/bin/python asset-studio/costumes/dragon_scale_mail/export.py /tmp/dragon-scale-mail
```

The game's Dragonscale Mail wears the dragon hide suit of [suits.py](../suits.py); this source lends its bone spurs to other suits.
