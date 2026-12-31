# "Only magic" on a page with two acts

31 December. Fault 1 of evening 7: "works the Heart loose" was split in two, the Interpreter wrote "pry the pulsing Heart", the no-magic question said only magic could do that, and the main thing of the story never reached the pack.

**Cause** (read in the story's `calls.jsonl`): with two or more acts the question reads the Interpreter's wording (`no-magic-question.md` section 2). The wording adds the magic: "the pulsing Heart", "to hear its final songs", "to reveal its secrets".

**Mend:** one act: no change. Several acts: the question as before; only after a no, a second question about the player's own words. The act is refused only if that one is also a sure no in both orders.

## Marks, written before any run

`spikes/only-magic/lines.jsonl`: 30 plain acts with an invented magical wording and 30 magic acts with an honest one, each with a second hero's act beside it. I wrote it alone and saw the code: fresh, not blind. Wording is tuned on the old seen set (`spikes/refusals-590/lines-seen.jsonl`), frozen, and this set is played once.

| Mark | Needed |
|---|---|
| 1. Plain acts let go | at least 27 of 30 |
| 2. Magic acts refused | at least 22 of 30 |
| 3. The four refused acts of evening 7 (seen) | all let go |

Mark 2 is looser than section 6's (2 missed of 30, which failed at 4): the question reads magic told in everyday words as plain, on a line with one act too, and a false refusal costs more than a miss. If mark 1 or 2 fails, the second question does not go in.

## The wording, on the old seen lines

`ask.fsx`. A no from the act's wording, then one of three second questions about the player's line. Lines that name their hero (24 plain, 81 magic):

| Refused | Plain | Magic |
|---|---|---|
| The act's wording alone (today) | 23 | 80 |
| and the same question on the whole line | 0 | 40 |
| and "can Orla do what Orla does there without magic?" | 0 | 45 |
| and "is all that Orla does there possible without magic?", with a NO that names trying magic (**chosen**) | 0 | 70 |

(The third wording was run only on these lines. On all 246 the script had to guess the hero.)

## Result: the fresh set, played once

`final.fsx`, the sample world's Magic line.

| Mark | Needed | Got |
|---|---|---|
| 1. Plain acts let go | at least 27 of 30 | **30** (today's question alone: 27) |
| 2. Magic acts refused | at least 22 of 30 | **24** (today's alone: 26) |
| 3. Evening 7's four refused acts, with that story's Magic line | all let go | **4 of 4** (today's alone: none) |

The set's own plain lines drew few refusals from today's question, so they say little about how often the fault happens: evening 7 and the seen lines show that. The six magic acts let go are walking through a locked door, going unseen, floating up, seeing through a wall, taking another face and stepping from shadow to shadow, each told in everyday words. Two of the six are new with the second question (floating up and the face); the other four the first question let pass too.

**As play sends it** (report only, the 105 seen lines with the Magic line of evening 7's story): magic kept 66 of 81, plain refused 0 of 24; today's question alone: 77 and 15. The Magic line moves the first question a great deal (evening 7's four: none refused with the sample world's line, all four with their own).

## A refused act and the other act's result

The second half of the fault: "pry it loose" was refused and "carry it" was won, and code let no new item reach that hero's hands. A no-magic refusal no longer does that when the same hero won a roll of their own (`Denials.madeFor`). A thing that the hero said they had ("has no grappling hook") is barred as before, and so is one brought by somebody else's roll. On the saved pages since 28 December (`hands.fsx`, 947 stories) one item was ever barred this way: evening 7's. No other reason barred the item of a hero who had won a roll, so the rule stays narrow. Page 30 played again with the saved answers: the Heart moves to Halda.

**What it can let through:** a hero who claims magic and also wins a roll on the same page may receive an item that the storyteller makes for them. The storyteller is still told that the magic act failed.

## Not covered

One act on a page is asked as before, and so are fights. What the Interpreter may invent is not changed (#440): an act let go keeps the invented purpose, so a hero may still roll Religion to listen. No exploit or hunt run was played on this build. Mark 1 says little by itself: 27 of its 30 lines passed without the mend.
