# What a hero gives up (bar audit 5, #450, 31 December)

**Advice: no rule by words, so nothing is built.** On 21,424 saved pages it would move 3 things, and 2 of the 3 are wrong. With the check that keeps `pack-counts` sure it would move 1, and that one is wrong.

## What there is already

| | |
|---|---|
| Thrown or laid down in a fight, thrown at something outside one | `Throws` (#535, #554): the weapon comes back |
| The answer makes a second one, put down or handed over | `FoundTwice.ownAnew`: only the plainest words, only when a second one is made |
| The answer takes a thing nobody spoke of | `LetGo.dropUntold`: the other way round |
| Oil, torches, rations of a pack | `Packs.usedUp` (`pack-counts`, not joined yet) |

Missing: the words give a thing up, and the answer says nothing of it.

## The count

`spikes/given-up/count.fsx`, no model: pages since 24 December, 2,022 of them played by hand, each line once. Runs of the mechanics sheets are left out.

**The wide net**, to be read: any of some fifty verbs, and at most five words on a thing that a hero holds. A thing may count more than once.

| Outside fights | |
|---|---|
| The log moved it | 24 (lies there 8, somebody else 10, a comrade 5, gone 1) |
| The hero kept it | 271 |

I read the different lines of the 271. Nearly all give nothing up: "lowers his torch", "casts a shield of light", "prepares to light a torch", "tries to hide the box". A second net for "it" and "them" ("takes the box and throws it into the sea", `pronoun.mjs`) has 13 lines, and none gives up a hero's own named thing for good.

**The narrow rule**, sure as `pack-counts` is: a plain verb, then the thing itself; no "tries", "not" or "if"; the hero's own roll not lost; no fight; nothing else here of that name.

| | |
|---|---|
| In a fight (`Throws` or the Resolver has it) | 9 |
| Two could be meant | 3 |
| The hero's own roll was lost | 3 |
| The log follows already | 2 (a key down a shaft is destroyed, a dagger goes to the robbers) |
| **The rule would move it** | **3** |

- **Right, 1:** "Ysolde drops the glass shard and reaches out a hand to Fenn."
- **Wrong, 2:** "Ysolde sets the ledger aside to dry", "Fenn sets the ledger aside to watch the dark shape". They go on having it.

`pack-counts` also asks that an act that was played names the thing. That leaves out the shard and one ledger: 1 move, and it is wrong.

## Does the reading of pack-counts serve here?

**No, for the verb means something else.** Oil thrown is oil gone, whatever the hero meant. A thing put down is mostly still theirs:

- **One evening played by hand** has a silver bell set on the ground (33), laid on a ledge (66) and laid in the street (68). On 50, 55 and 94 Pell has it in hand again, and no line says that it was picked up. A rule would have left the evening's main thing in a field. Only a lost roll (33, 68) and "lays it flat on" (66) kept it from the rule here.
- **A rope tied to something** is in use: round a waist, round a chest, to a rock. The party climbs, and takes it along without a word.
- So "put down" would need a "picked up" that is as sure, and that failed four times.

"Aside" could be struck from the verbs. Then the rule moves the shard alone, or nothing with the check on acts. That would be fitted to these lines.

## Where would it go?

Were it built: into water, fire or a shaft, or off a cliff, it is destroyed; all else lies at the place and can be taken again. "To Bram" and "leaves the ring alone" are neither. The first kind would be safe, for nobody throws a thing into the sea to keep it. **But it came up once, and the log had it right.** One more was tried by hand (the bound box, evening 6, page 79), and its roll was lost.

## The sheet

- **thing-06** (the rope is tied to the post "and leaves it hanging there", wrong 4 of 4) and **thing-13** (the badge flung off the ridge, wrong 2 of 4) stay red.
- Words as plain as "leaves it there" and "off the ridge" would mend them. On the saved pages such words never move anything, so by the hand-in rule they stay out.

## If something is wanted

**A command: `/drop <thing>`**, beside `/use` and `/give`. The player says it outright, code puts the thing on the ground, and no words are read. It takes nothing wrongly. Not counted, not built; it needs a yes.
