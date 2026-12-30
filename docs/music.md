# Music

Rogue Gauntlet's score is one short theme of our own, arranged differently for each place and fight. The title and the story have their own arrangements; one exploration and one battle track cover every floor for now. The [game-music skill](../.agents/skills/game-music/SKILL.md) holds the commands and prompt rules, and the [audio system](audio-system.md#components-and-mix) describes playback.

## Theme

Eight bars in D Dorian, a minor scale with one brighter note that sounds old rather than sad. It rises a fifth, settles, climbs to C and answers itself on the way down:

```text
D – A – | G – A – | C – – B | A – – – | D – A – | G – F – | E – – C | D – – –
```

[`theme.json`](../.agents/skills/game-music/tracks/theme.json) is the source of its notes and chords. Tracks play the theme or its first half, then leave at least as much time with chords only.

## Current tracks

| Track | Sound | Plays |
| --- | --- | --- |
| [Title](../.agents/skills/game-music/tracks/title_theme.json) (2:54) | Wordless choir with quiet organ, low strings, one soft deep drum. 88 BPM. | The title screen |
| [Opening](../.agents/skills/game-music/tracks/opening_chronicle.json) (3:12) | Solo cello, low strings, soft harp, distant wordless choir. 80 BPM. | The opening story, until the first floor loads |
| [Closing](../.agents/skills/game-music/tracks/closing_dawn.json) (3:03) | Warm solo horn, strings, soft harp, wordless choir. 84 BPM. | The ending story and the Victory Record |
| [Exploration](../.agents/skills/game-music/tracks/theme_exploration.json) (2:54) | Quiet organ, low strings, distant wordless choir, one soft deep drum. 88 BPM. | Every floor |
| [Battle](../.agents/skills/game-music/tracks/theme_battle.json) (1:47) | Organ and choir over fast low strings and war drums. 144 BPM. | Every gatekeeper |

All were made with Google Lyria 4 from our own notes. The exploration track is the Cathedral arrangement with its drum turned down by up to 8 dB. The story tracks leave open space for the narrator, and the mix dips them further while the narrator speaks.

## Library

Finished takes the game does not use yet are in [`assets/custom-music/library/`](../assets/custom-music/library/) (about 33 MB). A `.gdignore` keeps them out of the game and its exports. Listen here before paying for a new take, because no take can be made again.

| Track | Sound | Theme | Heard so far |
| --- | --- | --- | --- |
| [Title horn](../assets/custom-music/library/title_horn.ogg) (2:54) | Solo horn, low strings, distant choir, soft deep drum. 88 BPM. | Ours | Not chosen for the title |
| [Title lute](../assets/custom-music/library/title_lute.ogg) (2:47) | Lute, fiddle, low strings, frame drum. 92 BPM. | Ours | Liked; meant for a realm |
| [Garrison exploration](../assets/custom-music/library/garrison_exploration.ogg) (3:03) | Solo horn, pulsing cellos, soft frame drum. 84 BPM. | Ours | Theme clear |
| [Sewer exploration](../assets/custom-music/library/sewer_exploration.ogg) (3:12) | Bass clarinet, plucked strings, celesta, hollow wood. 80 BPM. | Ours | Theme weaker |
| [Epic with choir](../assets/custom-music/library/epic_choir.ogg) (2:09) | Low strings, distant horn, humming male choir, taiko. 66 BPM. | No | Best of round 1, but slow and sad |
| [Intimate folk](../assets/custom-music/library/intimate_folk.ogg) (2:40) | Cello, viola da gamba, lute, dulcimer. 72 BPM. | No | Close second of round 1, but slow and sad |
| [Gothic dread](../assets/custom-music/library/gothic_dread.ogg) (1:52) | Twelve-string guitar, bass drone, bowed metal. 60 BPM. | No | Slow and sad |
| [Vanguard march](../assets/custom-music/library/vanguard_march.ogg) (2:11) | Pulsing strings, horns, male choir, frame drum. 88 BPM. | No | Good, but not right |
| [Old road](../assets/custom-music/library/old_road.ogg) (2:26) | Lute and dulcimer over full strings, low whistle. 92 BPM. | No | Too many instruments |
| [Great halls](../assets/custom-music/library/great_halls.ogg) (2:51) | Full orchestra and mixed choir, deep drums. 90 BPM. | No | Too many instruments |

All loop and are leveled like the tracks in use. To use one, move it to `assets/custom-music/`, change `output` in its track file, and [wire it in](../.agents/skills/game-music/SKILL.md#wire-it-in). The six without our theme have their prompts in [`early_takes.json`](../.agents/skills/game-music/tracks/early_takes.json); they are not variations of one melody, so mixing them with the theme is a choice to make by ear.

## Direction

Settled:

- Dark fantasy exploration, with a sense of moving forward rather than mourning.
- One theme across all realms, with three or four instruments chosen for each place.
- Wordless choir is welcome, lyrics are not.
- Boss fights are fast and pressing.

Open: whether this is the final style. The maintainer picked the Cathedral version as the most interesting so far and is still looking for the right sound. Judge the exploration and battle tracks over ten minutes of play before making more.

Ideas for later arrangements:

| Realm | Exploration | Gatekeeper |
| --- | --- | --- |
| Garrison | Solo horn, pulsing cellos, soft frame drum | Warden: war drums, brass |
| Prison | Hollow drums, chains, low strings | Minotaur: charging, uneven rhythm |
| Sewer | Bass clarinet, plucked strings, out-of-tune celesta | Cube: heavy, lurching |
| Mines | Hammered metal, deep brass | Golem: huge, pounding beats |
| Cathedral | The current exploration track | Vampire: fast, elegant strings and organ |
| Sanctum | The theme, twisted and burning | Demon: the theme at its largest |

The Garrison and Sewer versions were tried. The theme was clear in the Garrison and weaker in the Sewer.

## What we tried

| Round | Approach | Outcome |
| --- | --- | --- |
| 1 | Lyria wrote its own music: epic with choir, folk, gothic. 60–72 BPM. | Epic liked best, folk close. All too slow and sad. |
| 2 | Faster (88–92 BPM) and fuller, a motif described in words, six to eight instruments. | The horn-led march was good, but not right. Too many instruments. |
| 3 | Our own theme as a sketch, arranged for three realms with three or four instruments. | The Cathedral won. This is the method now. |
| 4 | The theme for the title screen: solo horn, choir, or lute and fiddle. | The choir won. Lute and fiddle were liked too and wait in the library for a realm. |

Suno was considered and not tried. Songs from its free plan cannot be used in the game. Ready-made packs and a composer remain fallbacks.
