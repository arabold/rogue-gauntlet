# Realm content pacing

Status: partly implemented. Room and plan windows, headlines, shops in each later realm and floor motifs landed: [realm content](../realm-content.md) describes each realm's arc and [level design](../level-design.md#current-generation) the mechanism. What remains is below.

## Monster habitat preferences

The [spawn profile](../monster-authoring-design.md#strength-placement-and-rewards) is implemented for ordinary land packs. The Ghoul and Zombie Walker use the shared [graveyard profile](../../scenes/enemies/undead/graveyard_spawn.tres). Other monsters below are tuning candidates as the realms' room pools and rosters evolve.

### Suggested starting values

The first two rows are active. The remaining rows are playtest candidates. Room IDs are in preference order. A base multiplier of 1× leaves the formation's own weight in effect before habitat is considered. [Active roster](../monster-catalog/README.md)

| Monster | Preferred rooms, in order | Preferred-room roll | Weight with no match |
| --- | --- | ---: | ---: |
| Ghoul | `graveyard`, `crypt` | 85% | 0.25× |
| Zombie Walker | `graveyard`, `crypt` | 85% | 0.25× |
| Skeleton Minion | `crypt`, `barracks`, `guardroom` | 60% | 1× |
| Skeleton Warrior | `barracks`, `guardroom`, `crypt` | 65% | 1× |
| Skeleton Crossbowman | `guardroom`, `fenced_walkway`, `passage` | 75% | 1× |
| Skeleton Mage | `crypt`, `chapel`, `alchemist` | 75% | 1× |
| Plague Rat | `root_cellar`, `kitchen`, `storage` | 55% | 1× |
| Spiderling | `ruins`, `storage`, `crypt` | 70% | 1× |
| Giant Spider | `ruins`, `crypt` | 80% | 0.70× |
| Giant Bat | `cavern`, `crystal_cavern`, `ruins`, `prison`, `root_passage` | 70% | 1× |
| Nymph | `treasury`, `partitioned_store`, `storage` | 75% | 0.70× |
| Orc Warrior | `barracks`, `guardroom`, `prison` | 65% | 1× |
| Orc Spearman | `fenced_walkway`, `guardroom`, `prison` | 75% | 1× |
| Orc Shaman | `fighting_pit`, `barracks`, `guardroom` | 70% | 1× |
| Orc Captain | `warden_office`, `guardroom`, `barracks` | 75% | 1× |
| Sewer Rat | `rat_king_nest`, `rat_warren`, `drain_tunnel` | 75% | 1× |
| Acid Blob | `outfall_chamber`, `drain_tunnel`, `junction` | 70% | 1× |
| Spitting Slime | `cistern_hall`, `sewer_vault`, `junction` | 75% | 1× |
| Snake | `root_passage`, `ruins`, `drain_tunnel` | 70% | 1× |
| Stone Golem | `temple_hall`, `ruined_shrine`, `ruins`, `ore_chamber` | 75% | 0.70× |

The Prison has bat packs and roosts before the Mines offer caverns. Its prison blocks and later ruins give bats a local fit, and the neutral fallback preserves encounters on other floors. Guardrooms give mixed orc packs a shared option before barracks open. The Zombie Walker's depth 5 encounter can use a crypt after the graveyard's depth 3–4 window closes.

If playtests call for spawning near a graveyard as well as inside it, consider rooms connected by its doorways. When tuning another realm, sample generated floors for actual placements and off-habitat frequency using the current room schedule. Check budgets and limits, and update the save version if tuning changes seeded encounters.

## Open decisions

1. **The Cathedral's gatekeeper.** The [roster plan](realm-monster-roster-plan.md) proposes the lich, which summons the Garrison's skeletons. The [realm arc](../realms-and-monster-design.md#the-realm-arc) makes the Cathedral the temple built around the World-Anchor, held by its undying priest, so [floor progression](floor-progression-plan.md#open-decisions) recommends the existing Vampire Overlord as its gatekeeper and the Anchor's guardian. Choosing him updates the roster plan.
2. **Merchants.** Every realm stands the quartermaster until realm merchants exist. A cheap step between the two would be a reskinned keeper per realm, such as an orc fence in the Prison or a gnome trader in the Mines.
3. **Bridging rooms.** Planned in [realm transitions](realm-transitions-plan.md): descent rooms in the next realm's look, and rooms built in the neighbouring realm's look on the floors around each border.
