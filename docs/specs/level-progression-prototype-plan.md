# Dungeon progression: remaining implementation

Status: partly implemented. Realms, room schedules with headlines and motifs, floor plans, room groups with must-traverse members (the boss and gauntlet approaches), generated locks and room-owned secrets are delivered ([level design](../level-design.md), [door access](../door-access.md)). One piece of [dungeon design](../dungeon-exploration-design.md) remains: a visible encounter seal on the descent. Guaranteed locations per floor were dropped on 2026-11-30: a floor guarantees only its entrance, its descent and the gatekeeper's hall, and every other room is a probability ([floor progression](floor-progression-plan.md)), so a floor always builds.

## Visible encounter seal

The gatekeeper's defeat already gates the descent: `RealmEncounterController` keeps it sealed until the gatekeeper dies, a label over the stairs states the objective, and both the stairs' `LevelTransitionTrigger` and `GameSession` travel check `Level.CanDescend`. What remains is a readable barrier on the down-stairs, bound to the same cleared-gatekeeper state, that blocks physical passage and lifts on the kill.

- Reuse the access and interaction boundary of [door access](../door-access.md) instead of a competing door list or timer; no global registry. Ordinary picks and keys never bypass it.
- Acceptance: the seal holds and lifts correctly through death, revisits, reloads and every travel path.
