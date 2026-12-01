# Medusa encounter

Status: placed. Medusa and her summoned snakes play in the combat harness and spawn alone on every Cathedral floor (the `lone_medusa` pack, at most one a floor), the realm's first pack of its own. [Monster authoring](../monster-authoring-design.md#signature-capabilities) describes both spells, the [monster catalog](../monster-catalog/README.md) her availability, and the [character source](../../asset-studio/characters/medusa/medusa/README.md) holds the approved concept, turnaround and rig. This plan keeps the tuning still to do.

## Remaining

- **Balance.** The balance model cannot derive her: neither the gaze nor the summon deals damage, so her `ThreatLevel` (12) is hand-set to price one Medusa with both snakes. The summoned snake is authored as depth-22 fodder that the model would give 44 health instead of 10, so `audit` reports it off target. Decide whether summons stay outside the model (no archetype) or Medusa's threat derives from her snakes' damage.
- **Room preference.** Favor rooms with space to turn away or duck behind a pillar and open ground for the snakes, through a room tag on such rooms (chapels, side chapels, the nave and temple halls) and a `MonsterSpawnProfile` on her definition.
- **Playtest.** Tune her on a generated Cathedral floor with the stock camera and dark lighting. Check the gaze indicator on room decorations and stairs, the safe turn-away window, snake pathing around doors and pillars, and pressure from the returning packs around her.
