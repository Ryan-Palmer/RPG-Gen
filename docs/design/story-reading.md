# What most weakens the stories (#358)

65 saved eval stories (21 to 23 Dec), each read by two Opus readers who did not see each other's notes. The sheet and the counting rule were committed before any reading ([story-reading-sheet.md](story-reading-sheet.md), daa3b86d). No GPU was used and nothing is built. All quotes are from player-bot stories.

**In short.** Readers would seldom read on: 1.3 out of 5 for long stories, 2.1 for short ones. Their usual complaint: a rhythmic thud grows louder for pages and never arrives, nobody ever says a line, and a failed roll gives only weather.

## The ranking

The mark is how often a fault comes times how much it spoils (0 to 4), over both readers.

| # | Fault | Mark (90%) | Long / short | Stories with it | Kappa | Ticket |
|---|---|---|---|---|---|---|
| 1 | The same images again and again | 2.72 (2.66–2.79) | 3.06 / 2.38 | 98% | 0.00 | #381 |
| 2 | The story goes nowhere | 2.70 (2.51–2.89) | 3.72 / 1.68 | 70% | 0.78 | #383, #389 |
| 3 | A page contradicts an earlier one | 2.08 (1.96–2.22) | 2.36 / 1.81 | 92% | 0.70 | #384 (and #368) |
| 4 | An act leads to nothing | 2.07 (1.84–2.27) | 2.81 / 1.33 | 71% | 0.63 | #382 |
| 5 | Something important is dropped | 2.02 (1.77–2.24) | 2.28 / 1.76 | 75% | 0.39 | #386 |
| 6 | The page goes against the dice | 1.30 (1.06–1.53) | 1.86 / 0.73 | 48% | 0.63 | #385 |
| 7 | A mystery is never fed | 1.13 (0.87–1.41) | 1.44 / 0.82 | 42% | 0.62 | #380 |
| 8 | Nobody speaks | 1.10 (0.85–1.36) | 1.06 / 1.14 | 48% | 0.72 | #379 |
| 9 | Pages end the same way | 0.99 (0.75–1.23) | 1.58 / 0.40 | 29% | 0.56 | #387 |
| 10 | Overwritten | 0.90 (0.72–1.08) | 1.50 / 0.31 | 32% | 0.54 | #388 |

All 24 codes are in `spikes/story-reading/count.md`. Next come "unfair" (0.81, but of the common faults only "goes nowhere" spoils more: 2.8 against 3.2) and "every page has the same shape" (0.77).

**How far to trust it**

- The two readers put the codes in almost the same order (rank correlation 0.98). Neighbours whose ranges overlap are not in a sure order.
- **Fault 1: by the rule set before reading, "readers do not agree".** Nearly every story has it, so kappa cannot tell agreement from chance. The word counts below support it without the readers.
- On faults 9 and 10 the readers agree about which stories, but no better than chance about which pages.
- All readers are the same model, so they can share a taste. Ryan has not read these. The stories were played by bots, and the 47 short ones follow scripts. No story here shows how a slow, exploring player would find it.
- One story (`khbhh`) is 41 pages of two dead heroes, from a build that has since been fixed. Without it the same ten faults stay on top; 7 and 8 change places.

## Causes

For each fault one agent traced 12 marked pages back through the log to the first step that went wrong. I checked about 20 of the 120 by hand and agreed with them. Twelve pages give a direction, not a rate. The counts come from code, over all 1,174 pages (`spikes/story-reading/evidence.md`).

**1. Same images** (Narrator 6, beat 5, note 1). "Heavy" is on 93% of pages, "rhythmic" on 69%, salt or brine on 51%. The plan already holds "rhythmic" on 76% of turns, and the beat on 37%. The worn-phrase note sees only runs of words. One page repeats the last page's first sentence whole: "The mist clung to the marble like a damp shroud, smelling of salt and old rot." (`nkrkf` 4, 5)

**2. Goes nowhere** (rules 3, ops 3, Interpreter 2, player's line 2, plan 1, beat 1). A sound or shadow is only words, never a person or thing in the state. It cannot arrive, and a blow at it finds "nobody here". "A shadow shifted near the edge of the side alcove" (`gnpcz` 7). Also, in 7 stories the whole party fell in a fight and lay there for 2 to 10 pages: no prompt asks for the aftermath page that was decided.

**3. Contradiction** (Narrator 5, beat 4, ops 2, plan 1). The page moves the party and the state does not. The party goes past a gate, then "the shadows beyond the gate seemed to lean inward" (`gnpcz` 11). A hearth is "cold and dark", then has an "orange glow" (`ftcwr` 8, 10).

**4. Dead end** (beat 8, plan 3, player's line 1). Every check fails on 48% of pages that have one, and on 26% of those nothing lasting changes. A refusal's reason does not reach the reader: "He strained until his knuckles whitened, yet no light bloomed" (`cjxfb` 20) means that Pip has no such spell. In four turns Hilde was refused for Pip's spell and lost her own act (#390).

**5. Dropped** (ops 6, not told 3, beat 2, plan 1). The opening's event goes only to the opening's Narrator. "A frantic fisherman scrambled along the narrow shore path" (`qddfx` 0) and is never known again.

**6. Against the dice** (beat 9, Interpreter 1, rules 1, plan 1). A hero who could not act was given an act on 101 of 1,091 turn pages (57 without `khbhh`), and the page often plays it: "Bram reaches out, his numb fingers grazing" the sword (`cdcdp` 21). Round pages in a fight already guard against this.

**7. Mystery never fed** (plan 3, notes 3, beat 3, ops 3). The first secret is a copy of the arc's lead in 65 of 65 stories. In 53 it is only a sign, with no cause behind it. 20 stories never got a second secret. "A rhythmic, metallic clinking" starts on `bztsp` 22 and is still "a silver heartbeat in the dark" on 43.

**8. Nobody speaks** (beat 7, Narrator 2, plan 2, Interpreter 1). 14 of 1,174 pages hold a spoken line, and none of the 1,091 beats does. The Narrator may not add events, so it writes "He muttered a low response" (`smdpp` 1).

**9. Same endings** (plan 5, Narrator 3, beat 3, notes 1). 56% of last sentences are about dark, waiting or something nearing. The prompt asks for "a moment that invites the next deed", and the plan offers one more sign.

**10. Overwritten** (Narrator 8, beat 4). Pages are about 145 words whether the beat has 53 words or 76. The rest is weather: the dark "had become a predator, gnashing at the masonry" (`cjxfb` 20).

## What I would change, in this order

One at a time, head against new, with marks set before each run.

| | Change | Measured by |
|---|---|---|
| 1 | **Plain bugs first.** Tell page 1 what happened in the opening (#386); a hero who is down does not act, on any page (#385); write the aftermath page (#389); refuse only the caster (#390) | Offline replay and tests, then blind readers on codes 5 and 6 |
| 2 | **People answer in words.** The Resolver must fill in the reply of the person spoken to; code checks it is on the page (#379) | Talk pages with a spoken line (now 9 of 112); the secrets, exploit and guard sets; page length |
| 3 | **A secret has a cause** (#380), as part of #327 and #336 | Blind reader: does the secret say what is really there? (now 12 of 65 at best) |
| 4 | **What is near is real**: in the state, gone, or never there. No clock and no forced arrival (#383) | Pages that an unseen threat lasts without a name |
| 5 | **Name the worn words** to the Narrator, then to the beat and the plan (#381) | Share of pages with each word; no new favourite; blind readers |
| 6 | **A failure says why** and shows what is in plain sight (#382) | Blind reader: why did it fail? Clues given on failed rolls must stay at 0 |
| 7 | **Ask about a missed move** when the beat has gone somewhere (#384) | Labelled beats: moves found, false moves |
| 8 | **Choose the ending and the length in code** (#387, #388) | Share of dark endings; length against what happened; blind readers |

The main test for the whole list is this same sheet on new stories, with new readers, mixed with old stories so that they cannot tell which is which.

**Kept out on purpose.** Fail forward stays deleted, and no failed roll hands over a clue: change 6 only says what anyone could see. Agency (#232) is parked and came 19th here. Each person as an agent (#253) is parked: change 2 is one field in a call that is already made. Nothing here adds a clock; #336 and #339 carry the player-paced design. The options panel (#298) is not touched.

## Files

In `spikes/story-reading/`: `notes.jsonl` (130 readings), `causes.jsonl`, `key.json` (which run each story code is), `count.md`, `evidence.md`, and the scripts that made them.
