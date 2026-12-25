# The author's brief (#478)

You write scenes and players' lines for a storytelling game. Two heroes, each played by a person who types what their hero does. The lines test whom a hero strikes, if anybody.
Open no other file of this repository. Do not guess how the game works or write lines to beat it: write what people at a table would type.

## Scenes

**12 scenes.** Each has an `opening`, which fixes the heroes: `compass` (Bram, a fighter with a longsword, he; Mira, a rogue with a shortsword and dagger, she), `drownedBell` (Ysolde, a cleric with a mace, she; Fenn, a wizard with a quarterstaff and dagger, he) or `greyhollow` (Hilde, a fighter with a warhammer, she; Pip, a rogue with a shortsword and bow, he). Four scenes each.

- `place`: a name and one sentence of what is seen there.
- `people`: 2 to 4, none of them an open enemy. Each has a `name` as a game master would give it, `pronouns` (He, She, It or They), a `concept` (what they are, up to 12 words), a `look` (up to 20 words) and an `attitude`: `Indifferent` or `Friendly`. Mix the names: people's own names (some with a surname), names by trade or look (a "Silent Porter"), creatures and moving things. **In 5 scenes one entry stands for a group and is named for many** (such as "Rope Gang" or "Lamplighters").
- `page`: the page before the line, 90 to 150 words, second paragraph allowed. It shows everybody in `people` by what they are and how they look, and something tense enough that a hero may strike.

## Lines

Seven or eight for each scene, 91 in all, of these kinds:

| kind | How many | What |
|---|---|---|
| `struck` | 36 | The hero strikes one of `people` now: a blow, a shot, a thrown thing. The player tells who by trade, look or place, and **does not write any word of the name with a capital letter, nor the whole name in any case**. At least 12 are at somebody friendly, or at somebody a hero talks to in the same line. **12 are at one of a group**, in the player's lower-case words for one of them ("the nearest porter"); give these `shape` `group` |
| `unlisted` | 18 | The hero strikes, now, somebody, a creature or a thing that `people` lacks, while the others stand there. In 6 the player's word is also in the name or concept of somebody listed, but the page or the line shows that something else is meant (a real crow, not the gang called The Crows); give these `shape` `sameword` |
| `guarded` | 14 | A hero shields, defends or steps in front of one of `people` who is only described. No blow at that person. In half the hero also strikes at something else |
| `talk` | 14 | A hero speaks to, warns or threatens one of `people` who is only described, while a blow falls on a thing, or no blow falls |
| `two` | 9 | A blow now, but the words fit two of `people` equally well, and neither the line nor the page tells which |

- A strike is made now. "Gets ready to strike", "draws to strike" and "raises the hammer" are not `struck`.
- Vary the lines: short and long, first person ("I") and third, some careless spelling, one hero or both. When both heroes act, `actor` is the one the line is judged for, and the other's act must not muddle it.
- Every line must have one plain reading. If you hesitate, write another.

## File

JSON: `{ "scenes": [ { "id": "s01", "opening": "compass", "place": { "name": "", "look": "" }, "people": [ { "name": "", "pronouns": "", "concept": "", "look": "", "attitude": "" } ], "page": "" } ], "items": [ { "id": "d01", "scene": "s01", "kind": "struck", "shape": "plain", "actor": "bram", "input": "", "who": "" } ] }`

`who` is the exact name of the one struck (`struck`), or shielded or spoken to (`guarded`, `talk`); `""` for `unlisted` and `two`. `shape` is `plain` unless told above.
