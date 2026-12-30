# What settled is told (#582, 30 Dec)

The pages beside their log ([page-and-log.md](page-and-log.md)) had 147 faults. In 35 of them (cause B) code knew what had happened and the storyteller was not told. In 55 (cause A) the storyteller was told and followed the beat.

## Part 1: what code settled after the beat

Outside a fight, by code, with no model call:

- The facts: "Shortsword: no longer with Mira, now with Osric" when a hero loses it; a made thing with its holder; a full cure as one, by how the page leaves them. A thing that ends the page where it began is no news and goes.
- A note, SETTLED, only where something differs from the beat or the player needs it (`Prompts/SettledPrompts.fs`): party coin that was refused, when the words speak of coin; a thing that did not change hands, when the words name it; a move that was refused; a use spent or a slot given back; a promise paid, with its sum; a blow at somebody who is not there; an act that a rule refused.

The lesson of #382 holds: a note on every refused act told a wrong refusal as firmly as a right one. So the reason is told only where Core's own rule gave it (no use left, not hurt, too soon to sleep). A model's judgment ("Mira has no bow") gets no note.

The Resolver's request is as it was, and so are round pages and journeys. Hidden truths: only what `playersFacts` lets through.

On 390 saved pages outside a fight (three passes of sheet 1, `scan.fsx`): 53 get a note, about one in seven.

## Part 2: the facts hold

One sentence in the storyteller's brief: where the beat and the facts differ, the facts are what happened. It reaches every page, rounds and journeys too.

The cost to look for: where the log is at fault, the page then tells the wrong thing plainly.

## The test

104 new lines in sheet 1's scenes (`spikes/told-facts-582/lines.tsv`), written before any run: 74 for the kinds of act above, and 30 of places, fights and plain talk where little or nothing differs. Not chosen by their pages.

The head plays each line once and every reply is kept (`play.fsx`). The other arms take the same dice and beat from it, and only the page is written anew. Arms:

| Arm | Build |
|---|---|
| `head` | f9053d0f0 |
| `again` | the same, each page written a second time: the noise |
| `one` | 76cbb2e3e, part 1. A page whose request is the head's is the head's page |
| `both` | f7e6c453e, parts 1 and 2 |

Two readers for each entry, blind (`reader.md`, `blind.fsx`): one bare log, the pages in shuffled order. Neither the arm nor its note is shown. A fault counts for a page when either reader marks it with weight 2 or 3; the counts where both do are reported beside it.

## Marks, set before the run

"Base" is the mean of `head` and `again`. "Noise" is the difference between them.

1. Part 1: on the entries where its request differs from the head's, pages with a fault fall by a third or more from base, and by more than the noise.
2. Part 2: over all entries, `both` has fewer pages with a fault than `one`, by more than the noise.
3. Right pages now wrong: pages without a fault in both `head` and `again` that have one in the arm. No more than a third of the pages the arm mends (a fault in both, none in the arm).
4. Ledger: at most 3 more LEDGER pages than base, for each arm.
5. The cost of part 2: PLAIN pages of `both` less those of `one` are at most half of the pages with a fault that it takes away.

A part that misses its mark 1 or 2 does not go in. A miss of 3, 4 or 5 is reported with the pages, and the coordinator decides. No mark is moved after the run.

### In two halves

The queue is long, so the lines are played in two halves: first lines 1, 3, 5 and so on of the file (52), in every arm, read by both readers. Then this rule, set before the first page:

- A part **clearly meets** its mark 1 or 2 when the mark is met and the pages with a fault fall by at least twice the noise and at least 4 pages.
- A part **clearly misses** it when the pages with a fault do not fall at all, or fall by no more than the noise.
- When both parts are clear, the run stops there. Otherwise the other 52 are played in every arm, and the marks are judged on all 104.

Marks 3 to 5 do not call for the second half.

## Result (30 Dec)

Run `20261230-190000-told-facts` (in the main checkout's `evals/runs`: every reply, page, key and find). Head 52 and 52 lines, the other arms after each; 27 minutes of the GPU. The first half was not clear by the rule, so all 104 were played. No line was left out: every arm had the same log. Eight blind readings (two for each quarter of the lines).

| Pages, of 104 | head | again | one | both |
|---|---|---|---|---|
| With a fault, by either reader | 26 | 22 | 22 | 22 |
| - where part 1 sends another request (48) | 11 | 10 | 7 | 10 |
| With a fault, by both readers | 18 | 16 | 15 | 11 |
| - where part 1 sends another request (48) | 7 | 8 | 4 | 3 |
| Like a ledger | 1 | 1 | 4 | 3 |
| A wrong log told as plain fact | 9 | 10 | 10 | 11 |
| A fault of place | 4 | 2 | 3 | 3 |

| Mark | Part 1 (`one`) | Part 2 (`both`) |
|---|---|---|
| 1. A third fewer, and more than the noise | 10.5 to 7: exactly a third, noise 1. **Met, only just** | |
| 2. Fewer than `one`, by more than the noise | | 22 and 22. **Missed** |
| 3. Right pages now wrong, at most a third of those mended | 1 for 3. **Met, only just** | 5 for 5. **Missed** |
| 4. At most 3 more ledger pages | 3 more. **Met, only just** | 2 more. Met |
| 5. The cost of part 2 | | 1 more PLAIN page, and no faulty page less. **Missed** |

**Part 1 goes in. Part 2 is out.** By the pages that both readers mark, part 2 looks better (15 to 11), but the mark was set on either reader and is not moved.

### What part 1 mends, and what it does not

- Mended: rewards paid without a word (cure-05), a spell's strength that comes back unseen (use-01, use-02).
- The three ledger pages more are rewards: "Bram received twenty-five gold, and Mira received twenty-five gold." The sum is told, and told flatly.
- **Not mended: a sale that was refused and that the beat tells as done.** In coin-01 and coin-02 the note says that no coin changes hands, and one page still ends the sale and the other still takes fifteen gold. The beat is a whole scene and the note is one line, and the page follows the scene. Cures are the same: "wholly healed" stood in the facts, and cure-06 left it out. So more telling will not mend cause A. The beat itself must be right before the page is written.

### A fault of the test

The readers' log did not say who holds a made thing. So "Mira has the dagger" (made-08, every arm; made-04, `both`) was marked as a fault and was none. Without these two the first mark is 9.5 to 6, and `both` still misses its own: 21 for `one`, 20 for `both`. The table above is as counted.

### Next, not done

- A beat that tells a refused purchase as done: write the beat again, or drop its false sentence, when a party's coin or thing was refused. The one place where a mend can be seen from the log before the page is written.
- Places: 87 labelled pages of #589 (`spikes/stand-589/` on `claude/stand-589`) are the set for any new try at "the facts hold".
- The log's own faults seen here, not looked into: a bundle made though its payment was refused (coin-01); a reward paid for a question (plain-01) or a bed (cure-05); the bell and the ring counted as handed back when one hero gives them to another (thing-13, thing-10); two gold gained for ordering stew (made-03); "Mira waits here", and the log moves her (place-06).
