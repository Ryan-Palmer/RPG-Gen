# A won look that finds no clue (#303)

23 December 2026. Offline counts, a change and its eval. Scripts and labels: `spikes/won-look-303/`.

## 1. In short

- **A won look is almost never empty.** On 6 of 275 pages with a won looking roll, a real look came up with nothing.
- **Most missed clues were not what the player looked for** (81 of 104 pages), and most looks got another true answer.
- **A fault nobody had seen:** the page often tells the player the clue, and the story does not record it. The clue check
  reads the Resolver's beat. The clue is only in the facts the Resolver wrote, and the Narrator tells it from those.
- **Proposal:** the clue check reads the page too. One question changes. No other prompt, no new rule.
- **Result:** it finds 40 of 47 such clues in the blind set (head 0) and none where the page has nothing. One mark failed: a page that
  only hints at a clue counts as finding it on 4 of 9 (section 7). Ryan accepts that fault.

## 2. The counts

Turn pages out of a fight with a looking skill rolled (`looks.fsx`). "Head" is the ticket's two runs. "Long" is five
runs of 22 December. "Dev" is two runs of 23 December.

| | Head | Long | Dev |
|---|---|---|---|
| Won look, clue on offer: pages / clue recorded | 41 / 19 (46%) | 45 / 16 (36%) | 107 / 54 (50%) |
| Won look, nothing on offer | 13 | 23 | 46 |
| All looks lost, clue on offer: pages / recorded | 53 / 9 (17%) | 59 / 9 (15%) | 69 / 23 (33%) |

Two fresh model readers, who did not see each other's answers, labelled the 227 pages that need reading (`reader.md`,
`labels.txt`). They are the same model, so their close agreement says less than it seems. Below, both readers agree
unless a range is given. I read the head pages myself and found nothing to change.

### The ticket's 22 pages, and the newer 82

| Question | 22 (head) | 29 (long) | 53 (dev) |
|---|---|---|---|
| Was the clue offered to the Resolver? | all | all | all |
| Aimed at the clue / a broad look / something else | 3 / 1 / 18 | 0 / 3 / 26 | 3 / 13 / 37 (each reader) |
| Aimed or broad, and the clue could be found there | 1 | 1 | 10 |
| Clue worded as somebody telling it | 7 to 11 | 14 | 14 |
| Clue written as a fact or lore, not in the beat | 3 | 4 | 9 to 11 |
| **The page told the player the clue plainly, not recorded** | **2** | **4** | **12** |

(#288 counted 11 of 20 aimed elsewhere, on a wider reading of "aimed".)

### What the won look gave instead

All 275 won-look pages: the clue was recorded on 89. On the other 186:

| The look gave | Pages |
|---|---|
| An answer, or a definite new thing | 143 |
| Something vague (a shape, a sound) | 26 |
| Nothing, or only what was plain | 9 (3 of them were a blow or a grab rolled as a look) |
| The readers differ | 8 |

### The reverse: lost looks that gave a clue

41 of 181 pages (23%). On 2 or 3 somebody else's success found it, on 1 or 2 it came at a cost. On the rest it was simply given.
The note allows a clue on a failed roll "at a cost"; the cost is rarely there. It keeps a slow story moving, and a won
look still finds a clue twice as often, so I would leave it.

## 3. The fault: told and not recorded

Example (`288-head1`, compass-long 1, page 14). On offer: a soaked shipping manifest that lists illegal spices and
silvered tools. The beat has only a man at a cave. The Resolver adds the manifest as lore. The page reads: "A damp,
salt-stained manifest clung to the latch ... whispering of silvered tools and illegal spices." The clue stayed on offer.

`told.fsx` counts words to pick 78 pages worth reading, of the 701 clues on offer and not recorded. The two readers (one
of another model) read those, with 30 recorded finds and 30 other misses mixed in (`told-reader.md`, `told-labels.txt`).

| | Pages | Page gives the clue plainly | Beat gives it plainly |
|---|---|---|---|
| Picked, not recorded | 78 | **54** | 2 |
| Recorded finds | 30 | 26 | 24 |
| Other misses | 30 | 1 | 0 |

- 54 against 253 recorded finds. It happens with and without a look: 18 of the 54 are won-look misses.
- They are 41 different clues. **17 were never recorded.** 24 were recorded later, half of them on the next page, the
  slowest 24 pages later.
- After being told, the 41 clues stayed on offer for 184 more pages in all. While one is on offer, its secret offers no other.
- One other miss in 30 was also told, so the true number is somewhat higher.

## 4. What a won look should give when no clue fits

1. The answer to what the player looked for, if there is one.
2. If not, one definite, true thing about this place that they can use. Not a shape or a sound.
3. If there is truly nothing: "there is nothing here, you are sure". That is worth something to an explorer, because they can move on.

A clue that does not fit is never forced in. This is what happens now on at least 143 of 186 pages, so **I propose no new line for
it**. The 26 vague pages are the only real room, and a line for them would touch the Resolver's prompt for a tenth of the won looks.

## 5. The proposal

`NotebookPrompts.clueQuestion` gets the page's text after the beat ("What happened: <beat>" and then "The page the
player read: <narration>").

- **The model chooses** from the same closed list, YES or NO, in both orders.
- **Code decides** the rest as now: which clues are asked about (only those on offer), the threshold, marking it
  found, the rest page after it, when a secret is earned.
- Both texts, because 4 of the 30 recorded finds are not plainly on the page.
- The scene and hinder questions do not change. They may have the same fault; that is not counted.

**Expected gain, at most:** 17 clues more on 253 (7%), and 24 found sooner. On won looks with a clue on offer: head 19 to 21 of 41,
long 16 to 20 of 45, dev 54 to 66 of 107. It does not make a look find more. It makes the story know what the
player already knows, so the next clue can come. The cost is about 200 more words read in each clue question, behind the page.

**Not proposed:** paying a won look with the clue on offer. It could be right on 12 of the 104 pages, and the page already told it on 5
of those.

## 6. Eval plan (marks fixed before any run; approved by the coordinator, 23 December)

The first version had three marks. A fresh review before the run found that they missed the likeliest wrong finds, so marks 2 to 4 are now
stricter. Nothing was run in between.

- **Seen set, for the wording only:** 108 of section 3's clues (one clue on offer on the page, readers agree). At most two wordings.
- **Blind set, run once:** six other runs since 20 December (`blind.fsx`), labelled by two readers before the run (`blind-readers.txt`,
  `blind-labels.txt`). No run, page or clue is shared with the seen set.
- Head and new ask the same items in one run, in eval mode, as play asks them (`ask.fsx`).

| Mark (new wording, blind set) | Pass |
|---|---|
| 1. `told`: the page gives the clue, not recorded: YES | at least 38 of 47 |
| 2. `noteasy`, `nothard`: the page does not give it: YES | 0 of 39 and at most 1 of 11 |
| 3. `partial`: the thing is there, the point of the clue is not: YES | at most 2 of 9 |
| 4. `kept`: recorded finds: YES | at most 1 of 30 fewer than head |
| 5. `reworded`: recorded finds that the page tells in other words: YES | at most 1 of 13 fewer than head |

Reported, no mark: `aside` (3), where only the storyteller tells the clue and nobody in the party hears it. The player knows it, but the
rule asks for the party, so either answer can be defended.

**Why mark 2 is hard:** about 620 clues in the nine runs were on offer and not told. At 1 wrong in 25 that would be 25 wrong finds beside some
43 right ones, and two finds earn a secret.

**GPU:** about 250 clues, two wordings, two orders: some 1,000 short questions, within the 10 minutes. The cassettes hold no clue
question, so nothing is recorded again. No story run: what the Resolver and Narrator read on the page itself does not change.

## 7. Result (24 December): four marks pass, mark 3 fails, Ryan accepts it

**Seen set** (108 clues, two wordings, `seen-result-1.tsv` and `seen-result-2.tsv`). The second wording was frozen: "what happened, or
the page, plainly gives the party this clue".

| | Head | First wording | Second wording |
|---|---|---|---|
| told: YES | 0 or 1 of 53 | 40 | **45** |
| not told: YES | 0 of 30 | 0 | 0 |
| kept: YES | 25 of 25 | 25 | 25 |

**Blind set, run once** (`blind-result.tsv`, `beatonly-result.tsv`):

| Mark | Pass | Head | New | |
|---|---|---|---|---|
| 1. `told` | at least 38 of 47 | 0 | 40 | pass |
| 2. `noteasy`, `nothard` | 0 of 39, at most 1 of 11 | 0, 0 | 0, 0 | pass |
| 3. `partial` | at most 2 of 9 | 0 | **4** | **fail** |
| 4. `kept` | at least 29 of 30 | 30 | 30 | pass |
| 5. `reworded` | at least 12 of 13 | 13 | 13 | pass |

Reported only: `aside`, 2 of 3 YES.

**The four wrong finds.** Both readers of each said "in part". The labels stand.

- A drifting smell of burnt tallow, for a candle stub at the cave entrance. Plainly wrong: nobody saw a stub.
- A pulsing glow and a shaking stone, for a residue on a parchment. The parchment is missing.
- Shredded leather that weeps dark flakes, for teeth marks that leave rust. The teeth are missing.
- A sodden delivery log in a puddle, its ink gone, for one that still shows a weight and a destination.

**What it means.** The question tells a page with the clue from one without it. It does not hold the line between a clue and a hint of
it. The set was picked for likely pages, so in it 40 right finds come with 4 wrong ones. Nine items are few: the true rate of this fault
could be well under or well over the mark. A third wording would need a new blind set, because this one is spent.

**Ryan accepts the fault (24 December, relayed by the coordinator: "Yes, add it").** Asked with the failed mark and its worst case, the smell of
tallow. The change goes into v2. Mark 3 stays failed.

**For play-testing:** does a secret come too early, on a mere smell or sound?

## 8. Fit with #288

My reading of `player-paced.md`: slice 4 takes the arc's route clues away and keeps the notebook's own secrets and clues, so the clue
check stays. The change touches neither where clues are placed nor what is on offer.

**Agreed by #288's session (23 December):** it fits. That session does not change the clue check or that part of `PlotStep.fs`, and
its arrival and waiting events do not read found clues. Slice 4 will later remove clock and stall code near it.
