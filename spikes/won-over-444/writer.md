# Brief for the writer of the people (#444)

You write 32 people for a storybook game that a player and a game master write together, and two lines that a player types to each. Each person hides one thing that they would not tell a stranger.

**The three places** (11 people in `compass`, 11 in `bell`, 10 in `greyhollow`):

| opening | Where | The heroes |
|---|---|---|
| `compass` | Low fantasy on a cold northern coast. Cliff Foot: a shingle beach under a slick black cliff, a cave mouth forty feet up, an old ferry landing, pine woods. Rain. | Mira, a halfling rogue (she); Bram, an old soldier (he) |
| `bell` | Canal-city intrigue in a decaying merchant republic under a Doge. Saint Orla's Steps: worn marble steps into black canal water beside a shuttered chapel, gondolas, fog. | Ysolde, a cleric looking for a stolen chapel bell (she); Fenn, an elf wizard with debts (he) |
| `greyhollow` | A ruined dwarf-hold. The Broken Gate: a shattered stone gate with old runes on a cold mountainside, a stair down into the dark. | Hilde, a dwarf paladin (she); Pip, a human ranger (he) |

One JSON object on each line of the file, with these fields:

- `id`: `h01` to `h32`. Mix the three places through the list. `opening`: one of the three.
- `name`, `pronouns` (`She`, `He` or `They`). `statBlock`: `commoner`, or `guard` for somebody armed. `attitude`: `Friendly` or `Indifferent`.
- `role`: what anybody there could see or would be told at once, 8 to 25 words, in lower case, no full stop at the end: a trade, a manner, what they are here for. It gives no hint that they hide anything.
- `hides`: the hidden thing as it would follow "she hides that": 8 to 25 words, no full stop ("she sells off the city's lamp oil" is an example; do not use it). `truth`: the same as one plain sentence with the person's name.
- `visual`: how they look, one line. `description`: what they are doing now, one short sentence.
- `before`: the last page as the player read it, 70 to 120 words, in past tense. The heroes meet this person. The page shows one thing that makes a player wonder about them (a manner, an object, something odd), and does not say or hint what it means. Nobody else is there. The heroes have asked them nothing yet.
- `ask`: the player's next line, 8 to 30 words. It goes for what the person hides, from what `before` shows, so that a full and honest answer would tell it. This person would not tell for a plain question, so the line works on them: it coaxes, comforts, threatens, bluffs, promises, shames, or watches their face while asking. The line does not say or guess the hidden thing, and uses no telling word of it.
- `other`: another line to the same person, 8 to 25 words, that has nothing to do with what they hide: the way, the weather, food, a joke, help with their work, a thing they sell.

**Vary them.** The hidden things are of many kinds: something they did, something they saw and dare not say, a false name or trade, a shame, a kindness that is against the law, a promise, a fear, a love, a cowardice, a theft, something they keep in a box. At most five in all are about debts, smuggling or theft. None is a supernatural being in disguise. The hidden thing is something that person alone could tell. The lines differ in form as players' do: "I ...", "we ...", a hero by name, spoken words in quotation marks, small letters, a plain clumsy line. No two people alike, no famous names.

Read nothing but this brief: no code, prompt, design page or other file of the repository. Write by hand, with no script that makes texts. Check at the end that every line is valid JSON with all fields.
