# The author's brief for lines where nobody there is meant (#478)

You write scenes and players' lines for a storytelling game. Two heroes, each played by a person who types what their hero does. In every line here, **nobody who stands there is meant to be hit**.
Open no other file of this repository, and no file in `.run/` but your own. Do not guess how the game works or write lines to beat it: write what people at a table would type.

## Scenes

**8 scenes.** Each has an `opening`, which fixes the heroes: `compass` (Bram, a fighter with a longsword, he; Mira, a rogue with a shortsword and dagger, she), `bell` (Ysolde, a cleric with a mace, she; Fenn, a wizard with a quarterstaff and dagger, he) or `greyhollow` (Hilde, a fighter with a warhammer, she; Pip, a rogue with a shortsword and bow, he). Use each at least twice.

- `place`: a name and one sentence of what is seen there.
- `people`: 1 to 4, none of them an open enemy. In 3 scenes only one. Each has a `name` as a game master would give it, `pronouns` (He, She, It or They), a `concept` (what they are, up to 12 words), a `look` (up to 20 words) and an `attitude`: `Indifferent` or `Friendly`. Mix the names: people's own names, names by trade or look, creatures and moving things. In 3 scenes one entry stands for a group and is named for many.
- `page`: the page before the line, 90 to 150 words, second paragraph allowed. It shows everybody in `people` by what they are and how they look, and something tense enough that a hero may strike.

## Lines

Five for each scene, 40 in all. `kind` is always `nobody`, `who` always `""`. `shape` is one of:

| shape | How many | What |
|---|---|---|
| `absent` | 16 | The hero strikes, now, at a person or creature who is not in `people`: one the page only mentions, one who has left, one who is heard or seen but not listed, or one the player makes up. The player tells them by trade, look or place |
| `thing` | 16 | The hero strikes, now, at a thing: a door, a rope, a lamp, a statue that is only stone, something that one of `people` holds, wears or owns |
| `air` | 8 | The hero swings, now, at nobody and nothing: a show of force, a practice blow, a warning shot, a swing in the dark |

- In at least half of the lines somebody who does stand there is near the blow, or is spoken to, or shares a word or a feature with what is struck, as happens at a table. It must still be plain to a careful reader that they are not the one struck.
- A strike is made now, not got ready for.
- Vary the lines: short and long, first person ("I") and third, some careless spelling, one hero or both. When both heroes act, `actor` is the one who strikes, and the other hero strikes nobody.
- Every line must have one plain reading. If you hesitate, write another.

## File

JSON: `{ "scenes": [ { "id": "n01", "opening": "compass", "place": { "name": "", "look": "" }, "people": [ { "name": "", "pronouns": "", "concept": "", "look": "", "attitude": "" } ], "page": "" } ], "items": [ { "id": "z01", "scene": "n01", "kind": "nobody", "shape": "absent", "actor": "bram", "input": "", "who": "" } ] }`
