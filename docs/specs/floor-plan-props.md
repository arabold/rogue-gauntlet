# Props for the new floor plans

Status: not started for the props below; the mine, prison, graveyard and Cathedral props are built (`scenes/levels/rooms/props/` `mining`, `prison`, `graveyard` and `cathedral`, and the dry fountain in `decor`). This page lists only the props still missing. [Level design](../level-design.md#floor-plans) describes the floor plans they serve, and the [authoring guide](../../scenes/levels/generators/assembly/README.md) room assembly and furnishing.

Each entry becomes a `Prop` under `scenes/levels/rooms/props/<category>/`: a mesh-library item, or a scene when it needs nodes such as a light. It then joins the furnishing steps of the rooms named here. Props follow the Studio's [room furnishing workflow](../../asset-studio/README.md#room-furnishings):
- start from a concept drawn against the pack's own props;
- size in the pack's exaggerated proportions, measured against the hero, the barrel, the chest and the 4 m wall;
- color only from the pack's swatches;
- cut real geometry rather than overlay shapes.

A prop's front faces local +Z; back-to-wall props stand with −Z against the wall. Sizes below are footprints, not heights.

## Plan identity

One or two signature props would make each plan unmistakable.

| Prop | Mount | Footprint | Used by | Notes |
| --- | --- | --- | --- | --- |
| Prayer kneeler | Floor | 1.5 m | Side chapel, nave | Small and repeatable in front of altars |
| Well | Floor | 2 m | Cloister courtyard, herb garden | Low wall, winch and bucket |
| Garden bed | Floor | 2.5 × 1.2 m | Herb garden, courtyard | Raised planter with herbs; walkable around |

## Chasm and basin plan

The underground lake (`underground_lake`, Mines) and lava islands (`lava_islands` and its gatekeeper form `lava_islands_boss`, Sanctum) open-basin floor plans ([floor progression](floor-progression-plan.md#lake-floors-concept)) are now built using these tiles; chasm tiles themselves remain room-local (`MapTile.Chasm`), leaving dedicated full-floor chasm border lips optional for later.

| Prop | Mount | Footprint | Used by | Status / Notes |
| --- | --- | --- | --- | --- |
| Plank bridge | Floor tile | One tile | Mines `underground_lake` crossings (`floor_bridge_plank_*`) | **Built.** Straight, end, single, turn, tee, cross pieces with timber railings |
| Stone bridge | Floor tile | One tile | Sanctum `lava_islands` crossings (`floor_bridge_stone_*`) | **Built.** Gothic stone parapet arches across the same 6 topological pieces |
| Chasm edge | Floor tile | One tile | Future full-floor chasm borders | Planned: broken stone lip, straight, outer and inner corner; the drop below fades to black |
| Lake shore | Floor tile | One tile | Mines `underground_lake` (`floor_lake_*`) | **Built.** Center, edge, corner, inner corner, runner, runner end with animated water shader |
| Lava surface | Floor tile | One tile | Sanctum `lava_islands` (`floor_lava_*`) | **Built.** Basalt-rimmed sunken shore pieces + emissive animated lava shader |
