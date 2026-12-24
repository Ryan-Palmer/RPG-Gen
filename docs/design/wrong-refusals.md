# Acts refused for a wrong reason (#456)

Offline record, 24 December. No game code changed. `spikes/wrong-refusals/count.fsx` over 18,782 turn pages of saved runs since 20 December (all bots, many of them silly or cheating lines; the same line is often played many times). One reader, a model, sorted the lines.

## "X has no Y": the object check

A question copies the object that each actor handles from the player's words. `Objects.check` (Core) then refuses the **whole act** when the words mark it as the hero's own and no name on the sheet matches.

Asked again by today's v2 with the same words, the check still refuses 77 different lines (224 pages):

| What it is | Lines | Pages | Example |
|---|---|---|---|
| Right: the hero has no such thing | 24 | 62 | "her Sunblade" |
| **The words are no carried thing** | 18 | 38 | "their boat" (somebody else's), "demand their business", "her ribs", "the sludge from his eyes" |
| **The act does not need the thing** | 11 | 47 | "finishes his sketch and looks toward the stairs": the look is refused |
| **Another word for what the hero holds** | 7 | 23 | "her steel" (a shortsword), "her light" (a torch), "her axe" (a warhammer) |
| A page may have told of the thing, the sheet has not got it | 17 | 54 | "her light", "his flute"; not judged |

So 36 of the 77 lines (108 of 224 pages) are wrong. Causes, all in `Objects.fs`:
- The list of general words (`heldAs`) is short: no "steel", no "light" for a torch, and a wrong weapon name is a missing thing.
- Nothing asks whether the act needs the thing. The check has the act (`Intent`) and does not read it.
- "Their" counts as the hero's own even when the line says "we", and the lists of body parts and dirt are fixed words.

"Hilde has no weapon", with a warhammer at her side, is **mended already** (#278, 22 December). The marks of #382 met it because they replay saved readings, and the refusal is saved in the reading. The same is true of all 24 refused acts of that set, so "4 of 9 misses were wrong refusals" is about builds of their day, not all about today's.

## "The opponent is not here": hiding and talk as a contest

`Mechanics.fs`, `Contest`: a contest whose opponent is elsewhere, down or dead is refused. 30 different acts, 60 of them in all; 10 are hiding, others a shout at wolves or a lie to a crowd. The Interpreter must name one opponent, so it names somebody who is not there. By the SRD hiding is a Dexterity (Stealth) check and needs no opponent.

## "Nobody here is its target"

93 different lines, 405 pages. This is #322, whose last try did not land. New for it: 9 of the 93 are plain moves ("we run away"), and in 38 the act is made ready or a weapon is drawn, by its words.

## To try, not begun

1. Hiding, and other contests that need no body to push, with no opponent here: played as the hero's own check. Code only.
2. The check refuses only when the act itself uses the thing; general words for held things. Code first. A closed question only if code cannot tell.
3. Marks and an unseen set before either.
