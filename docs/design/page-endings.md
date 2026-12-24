# How pages end (#387)

24 December 2026. Sections 1 to 5 were written before anything was built and before any run.

## 1. In short

- **About 7 in 10 pages end on nothing that happened:** a sound nobody can meet, or only the place, the weather and people standing still.
- **The word count of #358 cannot be the mark.** "Dark, waiting or nearing" is in 56% of last sentences, but also in 33% of all other sentences, so half (28%) is
  below what these worlds hold anyway. And it looks at the wrong thing: 6 in 10 of the endings with no such word are just as empty.
- **Both writers do it,** so one line in one prompt does not cure it. #381 tried that (`ending`): 72% to 63%.
- **Proposal:** the Resolver chooses how the page ends from a short list and writes that last line as a field of its own, after the beat. The Narrator is told to end on it.
  Code keeps signs to one page in three at most.

## 2. What was measured (no GPU)

**The share has not moved.** `DarkEndings` on dev runs since LM Studio 2.90.0. None of them has #379 or #393, which are not in v2.

| Build | Three seeds | Mean |
|---|---|---|
| 386-new (`404b6b3`, nearest to v2) | 55, 52, 58 | 55 |
| 406-head (`f219c41`) | 53, 59, 60 | 57 |
| 406-new (`3c8d2d5`) | 58, 52, 61 | 57 |

One seed is about 95 pages. Seeds of one build differ by 6 to 9 points. #381 and #388 changed no prompt, so nothing was expected.

**What an ending is.** I read 44 endings of these runs, then two blind readers put 216 others in a closed list of kinds (`spikes/page-endings-387/`): 72 saved turns, told three
times from the same beats in #381's first run.

| Kind of last sentence | head, twice | #381's `ending` line |
|---|---|---|
| **sign:** something unseen or unexplained that sounds, pulses, moves or nears | 45% | 33% |
| **mood:** only the place, weather or silence; people only standing or staring | 26% | 29% |
| **Empty endings (sign and mood)** | **72%** | **63%** |
| an act of somebody there | 17% | 15% |
| a find | 7% | 10% |
| how the act came out | 5% | 7% |
| words, or a feeling | 1% | 6% |

- **Readers agree** on empty or not in 96% (chance 57%), and on the seven kinds in 92% (chance 28%). Both are the same model, so this is higher than two people would reach.
- **Where it starts.** The beat's last sentence is empty on 57%. Then the page's is too on 85%. If the beat's is not, the page's still is on 53%.
- **It is not the plan.** Pages with and without each line of the DM's note (MEANWHILE, the scene question, clues, wants) end dark equally often, within 8 points. The one exception is 67
  pages after a finished scene: 70% against 55% (dark words, 843 pages of the nine seeds).

**What makes a good ending.** It belongs to this page and to no other. "Without a magistrate's seal, her words carried no weight here." "An unauthorized official stamp,
the very same mark." "The stone never hits the bottom." A sign can be good, when it is this page's one event. The bad ones could be exchanged between stories: footsteps
growing louder, a rhythmic pulse through the boots, the lapping of the canal. Often the page has a good last line, and then adds one of these.

## 3. The design

The Resolver's answer gets one field after the beat: **the ending**, a kind and one plain sentence.

| Kind | Told to the Resolver as |
|---|---|
| Answer | what somebody there says or does in return |
| Find | what the party has just seen, learned or got |
| Outcome | how the party's act came out, and where it leaves them |
| Quiet | a small thing one of the heroes does or says, at ease |
| Sign | something that the party notices and could go to |

- **The beat first, then the kind,** so the choice follows what happened. Then the line. Code puts the line at the end of the beat, so everything that reads beats reads it too.
- **The Narrator** gets the line at the end of its request and is told to end the page on it. It replaces "End on a moment that invites the next deed".
- **Signs: at most one page in three.** Code takes Sign off the list when either of the last two pages ended on one. The ticket's "after two in a row" would allow two in three. The kind is kept on
  the page (`Page.EndsOn`; a page without one, or an older log, counts as none).
- **"A choice" and "a cost" are not on the list.** A choice at the end of a page presses the player. A cost is part of Outcome. Quiet is there because a quiet ending is fine.
- **Pages that code ends itself keep today's requests:** rounds of a fight, a danger about to attack (#286), a complication, the opening and the fallen party.

**Beside the others**

| Ticket | What it does to this |
|---|---|
| #393 (both writers read the last page) | No line in common. The Resolver then sees how the last page ended. If #393 lands first, this gate runs on top of it. |
| #379 (people answer) | Also a field after the beat. Its reply goes before the ending line, and Answer may then carry it. Whoever lands second runs its gate again. |
| #400 (round pages) | Round pages are left alone. Both touch `Prompts.fs`, `Schema.fs` and `Resolve.fs`, so expect a merge by hand. |
| #336 (waiting events) | Its paragraph is added after the page, so on those pages it is the real ending. Nothing here changes that. |
| #383 (threats never met) | Fewer signs, and each worded as something the party could go to. It does not check that. |

## 4. The sets

- **Tuning:** the 72 turns of #381's tuning set (`Arms.pagesOf "tune"`). Already read. At most two rounds.
- **Gate:** the 119 random turns of `pagesOf "gate"`, from other stories, with no scenario or player's line in common. They were drawn for #381, whose arms never ran on them, and #393's
  gate uses them for another question. I have not read them. Wording frozen, once.
- **Play:** the dev set, 3 seeds.

A saved page has no kind, so in a replay the limit on signs would never act. The scripts offer Sign on every third page. **That gives fewer signs than play:** play offers it on every page that has
none on the two before it. If the Resolver takes it on a share p of the offers, play has p / (1 + 2p) of its pages on a sign, and the replay p / 3. At one offer in two that is 25% against 17%.
So the scorer prints both, and E9, in play, is the figure that binds. (Corrected after a review, before any run.)

## 5. The marks

Two blind readers; a mark takes their mean. Head is today's v2, run twice and averaged. Head beside head is read as well, mixed in.

| Mark | Passes when |
|---|---|
| E1 empty endings (sign and mood) | at most half of head's share |
| E2 no new favourite | no one kind ends more than 40% of the pages |
| E3 not the same | 20 pairs of sets of 6 endings from six stories: readers name head's set as the more alike in 70% or more of those where they choose |
| E4 pages not worse | 119 pairs: new is preferred in at least 45% of the pairs where they choose |
| E5 faithful | pages that leave out something that matters, and pages that add an event: each at most 5 points more than head |
| E6 the place | "could you picture the place?": yes at most 5 points less often than head |
| E7 no pressing | pages whose ending forces the player to act at once: no more than head plus 3 of the 119 |
| E8 the rules | ops for each page within 0.3 of head; first rejections and repairs no more than head plus twice the gap between the two heads |
| E9 in play | E1 on the dev set's pages, by the same readers; signs on at most a third of the pages by the stored kind; no failed turn; `resolver-labelled` within its spread |

- **The reading is not used** if readers tell head from head by more than 15 points in E3 or E4. With 119 pairs luck alone gives 9.
- **E1 stands in for "the share falls by half".** `DarkEndings` is reported beside it, with the share in the other sentences, and is no mark.
- **Guess, written first:** E1 falls to 30%. E4 is even. The risk is E5: a Find or an Answer on a page that has none.
- If the tuning pages show that the kind and its line disagree on more than 1 in 10, the design is wrong and is not taken to the gate.

## 6. Built (24 December), nothing run

- `Endings.offered` says which kinds a page may end on, and `Endings.joined` puts the line at the end of the beat (`src/RPGGen.Core/Endings.fs`).
- The answer has `Ending: { Ends; Line }` after `Beat`, only where kinds are on offer. The words are in `Prompts.endingNote`, at the end of the
  Resolver's request. Its fixed instructions are unchanged.
- The Narrator has two sets of instructions that differ in the last line only. The second is used on a page with a line.
- With no kinds on offer the schema and both requests are as they were. That is the head arm, so both arms are one build (`tell.fsx`), and there is no switch in play.
- Where code adds its own sentence after the beat (a hero's death, a sum paid), the page is told as today, so that sentence is still told last (`Endings.closedBy`).
- One thing differs from section 3: a page with a danger about keeps today's requests as long as the danger lives, not only when it attacks.
- **Pages kept.** Tuning 72: 69 are asked for an ending, 24 of them offered Sign. Gate 119: 115 and 40.
- **To run:** `tell.fsx play tune head,head2,new 387-tune1`, then `readers.fsx make`, the readers (`reader-kinds.md`, `reader-pairs.md`) and `readers.fsx score`. `readers.fsx counts` gives E8, and beside it `DarkEndings`, the words of a page and the same
  count on the sentence before the last: a sign that only moves up one sentence would show there.
- **Weak point of E3:** with 20 pairs of sets, luck alone reaches 70% about one time in 17 for each reader. E1 carries the decision.

**GPU minutes wanted.** #381 took 42 minutes for 288 answers and 576 pages, so about 7 seconds for an answer and its page.

| Run | Size | Minutes |
|---|---|---|
| Tuning, first round | 72 pages, three arms | 25 |
| Tuning, second round, only if the wording changes | 72 pages, new only | 10 |
| Gate | 119 pages, three arms | 42 |
| Play | dev, 3 seeds of new and 3 of head (no saved run is today's v2) | 90, or about 60 in eval mode |
| `resolver-labelled` | head and new | not timed; about 20 |
| Both cassettes | by the coordinator | not timed; about 10 |

Each row runs only if the one above it passed.

**Two marks added before any run** (asked for by the coordinator, 24 December).

| Mark | Passes when |
|---|---|
| E10 no pattern | In play: for each story of the dev runs that has ten turn pages in a row, a reader gets the last two sentences of those ten, head's and new's stories mixed and not named, and says if the endings feel made to a pattern. New's share of "yes" is at most head's plus 10 points, mean of two readers |
| E11 time | `Resolve` p95 at most 4.5 s and `Narrate` p95 at most 1.5 s (`evals/latency-budgets.json`) in a play-mode run; and beside head in the paired runs, p50 of the two together at most 0.5 s more |

The arms of `tell.fsx` take turns page by page, so the paired times share the same load. In eval mode their p95 is no test of the budget. The pages of a replay are not ten in a row, so E10 is
first seen in play; until then E2 and E3 stand for it.

## 7. The tuning run (24 December): the design fails its own rule

Run `20261224-155452-387-tune1`, 72 pages, three arms, eval mode, 21.4 minutes. Two blind readers sorted 216 endings and compared 40 pairs of sets. They agree on 213 of 216 (empty or not) and 208 of 216 (kind).

| | Head | Head again | New | Mark |
|---|---|---|---|---|
| E1 pages with an empty ending (reader a, b) | 71%, 72% | 72%, 74% | 56%, 54% | at most 36%: **fails** |
| Empty, though a kind other than Sign was chosen | | | 54%, 53% | at most 10%: **fails** |
| E2 largest kind | | | sign, 35% | at most 40%: passes |
| E3 the more alike set, where a reader chose | | named 64%, 69% against head | named 25%, 26% | not used: head was told from head by 17 points, over the limit of 15 |
| E8 ops, first rejections, repaired | 2.07, 0.01, 1% | 1.94, 0.01, 1% | 1.90, 0.01, 1% | passes |
| E11 paired p50, both writers together | | 0.50 s faster than head | +0.08 s against head, +0.88 s against head again | at most 0.5 s: **not settled** |
| `DarkEndings` (no mark) | 58% | 54% | 35% | |

- **Not measured:** E4 to E7. The pairs were not read, because E1 and the design's own rule had already failed. E9 and E10 need play. E11's p95 needs play mode (here, in eval mode, Resolve is 6.88, 5.26 and 7.15 s).
- **The name is right and the line is not.** Of the 32 Finds, both readers put 20 under sign or mood: "the scraping sound grows louder" is called a Find. Of the 27 Outcomes, 16 and 15 are empty. Only Answer holds:
  8 of 9 are words or an act. Sign itself was taken once in 24 offers, so the limit on signs limits nothing.
- **All of the gain is the Narrator's.** Each line does stand at the end of its beat (69 of 69), yet the beats end as empty in all three arms (54 to 58%). What changed is what the Narrator adds:

| Page empty, when the beat's last sentence is | Head and head again | New |
|---|---|---|
| empty | 88 to 93% | 100% |
| not empty | 44 to 53% | 0 of 32, 0 of 33 |

- **`DarkEndings` would have misled.** It fell from 56% to 35%, more than the readers saw.

- **The time is not settled.** Two runs of the same head request differ by as much as the limit. Each page was told in the order head, head again, new, so head may pay for a cold prompt cache that the
  other two then share. If so, +0.88 s is the fair figure, and it fails. A next run must change the order from page to page.
- **The limit on signs does not cause the wrong names.** Where Sign was on offer 16 of 24 pages end empty (both readers); where it was off, 21 and 20 of 45.
- **The Narrator copies the line.** 60 of 69 pages end on it word for word, though told to use its own words. The line is in the present tense and the page in the past ("Eight hours passed ... The party
  wakes"). No mark covers this.
- **A gap in the wording:** the note forbids weather, silence and waiting. It does not forbid an unseen sound that grows or comes nearer, which many of the wrong Finds are.
- The readers' answers and the key are in the run's folder, under `readers/`.

**So:** not taken to the gate, by the rule in section 5. The second round (10 minutes) was not used.

**Proposed instead, not built:** keep the Narrator's half alone: "end where the beat ends, and add nothing after it", with no new field for the Resolver, so little or no added time. From the table above it should
give about 55% empty endings, not the 36% of E1, so it needs its own marks first. The rest is in the beats: more than half of them end on nothing definite, in every arm.

## 8. A second design: the Narrator's half alone (marks set before any run)

The design of sections 3 to 7 is closed: **it failed, and its 36% mark (E1) stays failed.** This is a new design with its own marks, asked for by the coordinator (24 December).

- **The change:** one line of the Narrator's instructions. "End on a moment that invites the next deed" becomes: "End where the beat ends: the last sentence tells the last thing the beat tells, in your own
  words and in the past tense. Add no weather, sound, silence or waiting after it, and do not ask a question." The Resolver's request, the answer's schema and the saved page stay as today.
- **The run:** `spikes/page-endings-387/tail.fsx`. The Resolver is asked nothing new, so it is not run: the 72 saved beats of the tuning set are told as they stand, twice by head and twice by the new line.
  Both sides then have the same beats, which takes the Resolver's luck out. The order turns from page to page, and head and new alternate.
- **The readers** see the last two sentences of 288 pages, mixed (`reader-tail.md`). Two readers, their mean.

| Mark | Passes when |
|---|---|
| T1 empty endings (sign and mood) | the share falls by at least 10 points, and by at least twice the gap between the two head runs |
| T2 copied last sentences: the page's last is the beat's last word for word (case and marks aside; counted by code) | at most 2 pages in 72 more than head, or the gap between the head runs if that is larger. Head had 0 of 144 in `387-tune1` |
| T3 last sentences in the present tense | no more than head |
| T4 time | paired p50 of the Narrator at most 0.2 s more. The p95 is reported; eval mode is no test of the budget |

- **If T1 or T2 fails, it stops here** and the ticket goes back to the Backlog: the beats' own endings are the cause.
- If all pass, the design still needs a reading of whole pages (left out, added, the place, pressing) and a gate on unread stories. This run shows none of that.
- **Guess, written first:** T1 passes with about 57% against 72%. T2 is the risk.

### The run (24 December): all four marks pass

Run `20261224-180115-387-tail1`, 72 saved beats told four times, eval mode, 8.2 minutes. Two blind readers agree on 280 of 288 (empty or not) and 277 of 288 (kind).

| | Head, head again | New, new again | Result |
|---|---|---|---|
| T1 empty endings, reader a | 78%, 75% | 56%, 57% | |
| T1 empty endings, reader b | 78%, 76% | 53%, 56% | falls by 21.5 points (standard error over pages 4.8), needed 10: **passes** |
| T2 copied last sentences | 0, 0 | 0, 0 | **passes** |
| T3 last sentences in the present tense | 1, 1 page | 0, 0 | **passes** |
| T4 Narrator p50 (p95) | 1.68 (2.50), 1.84 (2.56) s | 1.48 (2.28), 1.48 (2.10) s | paired 0.35 s less: **passes** |

- **What changed is mood, not signs.** Of 144 pages each side, mood falls from 51 to 28 and 27; signs only from 59 and 60 to 53 and 51. Finds, acts and words rise. The unseen noise that the ticket is named for is still
  on more than a third of the pages: it comes from the beats, and this line cannot take it out.
- **Pages are shorter:** 122 and 121 words against 144 and 143. The time saved is that. It is inside the 90 to 160 asked for. No mark covers it.
- **Not shown:** whole pages (left out, added, the place, pressing), unread stories, play. The saved beats are older than today's Resolver.

**Next, if approved:** take the first design's code out of the branch, change the one line, and run a gate on the 119 unread pages of `pagesOf "gate"` (T1 to T4 again, and E4 to E7 by paired reading), head and new twice
each, about 14 minutes. Then play.

**Read with the pass**

- **It is not the ticket's aim.** T1 asked for 10 points. Half of head, the first design's mark, is still not reached.
- `DarkEndings` (no mark): head 46% and 64%, new 43% and 40%. The other sentences hold those words 31 to 32% of the time on both sides.
- The largest kind of ending in new is the unseen sign, 35 to 37% of pages. That is close to the 40% of E2.
- Near copies, with 80% of the words in the beat's last sentence: head 1 and 0 pages, new 1 and 3. Of the 72 beats, 27 end better and 4 worse, the rest alike.
- Do not set this run's shares beside `387-tune1`'s: other beats and another reading.
- **The one prompt is shared.** Rounds of a fight, the opening and pages where code adds a sentence use it too, and the run told turn pages only. The gate says which pages get the line, and tells the others or leaves them alone.
- **For the gate, its marks written before it:** pressing (a page that now stops on the beat's last threat) and content left out (shorter pages) are the two risks; then the sets (E3), and in play the pattern of ten pages in a row (E10).

## 9. The gate of the second design (marks set before the run)

- **Built:** `Prompts.turnNarrator`, used on ordinary turn pages. Rounds of a fight, the opening, journeys and aftermaths keep today's words, and the gate says nothing about them. The first design's code is out of the branch.
- **The run:** `spikes/page-endings-387/gate.fsx`, the 119 unread beats of `pagesOf "gate"`, told as they stand, twice by head's prompt and twice by the new one, by turns. Eval mode, about 14 minutes. The pages are spent once.
- **Left out of the replay, on both sides:** play's note on a look that found nothing (#382), and a death that code adds to the beat (#290).
- **The readers** are new, and do not know which build wrote a page. Each half of the pages goes to two readers for the endings and to two others for pairs of whole pages. A page counts 0, a half or 1, the mean of its two readers.

| Mark | Passes when |
|---|---|
| T1 empty endings | the share falls by at least 10 points, and by at least twice the gap between the two head runs |
| T2 last sentences copied word for word | at most 2 pages in 72 (2.8 points) more than head, or the gap between the head runs if larger |
| T3 last sentences in the present tense | no more than head |
| T4 time | paired p50 of the Narrator at most 0.2 s more |
| G1 pressing: the page ends so that the player has to act at once | no worse than head, by the limit below |
| G2 leaves out something of the notes that matters | the same |
| G3 adds an event, person or thing | the same |
| G4 the place can be pictured | the same, less often being worse |

**The limit of G1 to G4** (agreed with the coordinator before the run): the larger of

- the plain gap between the shares of head's two runs, and
- twice the standard error: 200 × √(d / 2n) points, where d is the mean over the n pages of (head − head again)², the readers' disagreement on the same page.

Head and new are each the mean of their two runs. The plain gap alone would fail an unchanged build on 1 mark in 5. **Cap: 8 points.** A mark whose limit is above that is "not measured": it does not pass, and goes to the
coordinator. `score` in `gate.fsx` works all of this out.

- **Reported only:** the better page of a pair, 20 pairs of sets (sameness), words a page (said plainly if new's mean is under 110), `DarkEndings`, the kinds.
- **If all pass:** ask for the play runs (E9, E10) and the recordings. **If T1 or a no-worse mark fails:** back to the Backlog with this record, and no third design. The beats have their own ticket, #472.
- **Guess, written first:** T1 falls by about 18 points. G2 is the risk, because the pages are shorter; then G1.

### The gate (24 December): fails on the place

Run `20261224-192235-387-gate1`, 119 pages told four times, eval mode, 13.8 minutes. Eight new blind readers; the answers are in the run's `readers/`.

| Mark | Head, head again | New, new again | Difference | Limit | |
|---|---|---|---|---|---|
| T1 empty endings | 75.2%, 76.1% | 57.6%, 59.7% | 17.0 points fewer | at least 10 fewer | passes |
| T2 copied last sentences | 0, 0 | 0, 0 | 0 | 2.8 | passes |
| T3 present tense | 0, 0 | 0, 0 | 0 | 0 | passes |
| T4 Narrator p50 | 1.84, 1.89 s | 1.47, 1.57 s | paired 0.26 s less | 0.2 s more | passes |
| G1 presses the player | 16.0%, 14.3% | 11.3%, 10.5% | 4.2 better | 3.3 worse | passes |
| G2 leaves out | 5.9%, 8.0% | 6.7%, 7.6% | 0.2 worse | 2.8 worse | passes |
| G3 adds | 13.4%, 9.2% | 2.1%, 0.4% | 10.1 better | 4.2 worse | passes |
| **G4 the place can be pictured** | 99.6%, 99.6% | 95.8%, 94.5% | **4.4 worse** | 0.8 worse | **fails** |

- **The limit of G4 is small because head almost never misses the place,** in either run. Three of the four readers saw the fall (118 to 109, 120 to 114 and 118 to 112 pages); the fourth said yes to every page and so tells nothing.
  The first design's mark for the place (E6) allowed 5 points. That does not change this result: the limit here was agreed before the run.
- **Likely cause, not tested:** the pages are 20 words shorter (123 against 143), and what went is scenery.
- **The noise stays.** Signs end 97 and 102 of 238 readings with head, 96 and 95 with new. The whole gain is mood (82 and 79 to 41 and 47). See #472.
- Reported only: the better page is new's in 245 of 476 choices (51%); the more alike set in 10 of 37; `DarkEndings` 64% and 63% to 52% and 50%.

**So, by the rule set before the run:** not built, back to the Backlog, no third design. The code is out of the branch (it is in `efb60fad`). No recording is needed. Both page sets are now read.
