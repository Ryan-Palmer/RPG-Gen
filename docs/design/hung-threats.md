# A danger that hangs and never comes (#383)

28 December. A count and one proposal. **Both parts were built and tested the same morning, and neither lands** (sections 10 to 12). Sections 1 to 9 are as written before that.

**The largest kind is a sign with nothing behind it, and I have no code-only proposal for it.** On 137 of the 187 hung pages nobody is in the log, and on 99 of those nothing in the plan can bring the thing now. Code cannot see a sign that lives only in words.

**The proposal is for what code can reach: 26 to 43 of the 187 pages.** A creature of the plan is made when its sign is found, and a foe of the plan may be a danger when no event waits for them. Another idea, that a won look brings the waiting event, fails on marks that blind readers had already given.

## 1. What was counted

The 187 pages of the second rehearsal (`rehearsal-test.md`, reading 4) that at least two readers named as a stand-off. They are 13 threads in 10 stories.

**What is mine, and not blind:** where a thread begins and ends, its name in the log, and the words that name it (`threads.tsv`). The rest is read from the log by code. The build was `e2a874ad1`, before #573.

## 2. What the log and the plan hold

| | Pages | Threads |
|---|---|---|
| **In the log, Hostile** | **50** | |
| at the party's place, but the place counts as safe | 14 | the Toll-Keepers |
| at the party's place, a foe of the plan, so never a danger | 12 | the Shadowy Figure |
| at another place | 19 | the Toll-Keepers 4, surf 7, sludge 3, the Shadowy Figure 5 |
| the danger rule has it, or it is too strong, or it was just made | 5 | |
| **In the log, not Hostile** | **0** | |
| **Not in the log; an event about it waits in this act** | **38** | |
| the event may come where the party stands | 9 | surf 5, market 4 |
| it waits at another place | 13 | surf 9, market 1, thumping 3 |
| it is the turning point, not yet in reach | 16 | chapel 10, cave shape 6 |
| **Not in the log; nothing in the plan can bring it now** | **99** | |
| its event belongs to a later act | 53 | ceiling 20, thumping 33 |
| its event belongs to an act that has ended | 10 | the Silver Hook |
| its event was told, and nobody was made | 5 | the black dog |
| only a clue of the notebook | 12 | the lanterns |
| nothing at all | 19 | jetty 10, alcove 9 |

**The 53 lean on my names.** I took the ceiling for the plan's Rune-Eater and the thumping for its Tide-Wraith. The thumping began as a clue to the ferryman's event, and that was told on page 2, so the clue was spent. Later the plan wrote the thumping into acts 2 and 3, after the pages had told it for a long time. So these 53 do not show that ending acts sooner would cure them.

## 3. How the 137 pages began (my reading)

| First words | Pages |
|---|---|
| A clue of the notebook | 67 |
| The Resolver's own beat, nearly always after a won look | 55 |
| An event of the plan, told | 5 |
| The Narrator, with nothing of it in the beat (the sound in the Silver Hook) | 10 |
| The opening, a complication | 0 |

The 50 pages in the log: the Toll-Keepers (18) came from the plan, the Shadowy Figure (20) from the Resolver's beat with an order that made it, and 12 are the last pages of threads in this table.

## 4. Why it goes on

What names the sign in the Resolver's request, on the 137 pages:

| | Pages |
|---|---|
| story so far | 120 |
| the last page | 91 |
| facts and lore | 88 |
| scene question | 62 |
| a clue or an earned truth | 17 |
| **only the story so far and the last page** | **31** |
| only those, and lines that the Resolver wrote itself (facts, lore, places, things) | 60 |

- **No line of the note is needed.** On 31 pages only the history named the sign, and it went on.
- **No line of the note is enough.** On later pages of the same stories, the scene question, the facts and the lore name the sign as often as before (46% and 39%, 59% and 58%), and those pages are in no hung thread. This control is weak: 56 of its 71 pages are one story, counted up to three times.
- **So the history is the likely carrier, but this is not proved.** To let a sign go by taking its line out of the prompts would leave those 31 pages as they are, and probably more.

## 5. Tried on paper and dropped: a won look brings the event that waits here

It looked strong. In 120 long stories since 26 December, the party won a look on 256 pages where an event could have come and did not. Of those 138 events, 90 never came.

But #288 had two blind readers judge 129 pages that held an event back (`act-holds.md`). Split by a won look on that page:

| | Pages | Right to hold | Could have been told | Told already | No sense now | Readers differ |
|---|---|---|---|---|---|---|
| a look was won | 33 | **17** | **7** | 3 | 4 | 2 |
| no look was won | 96 | 47 | 16 | 4 | 16 | 13 |
| a look was won, and a sign of that event was found | 15 | **10** | **1** | 1 | 2 | 1 |

A won look is no sign that there is room for an event. **Do not build this.** It agrees with #288: change no holding rule yet.

## 6. The proposal: a foe of the plan is a real foe

Two holes in code, each checked in the log.

**Part 1. A creature of the plan is made when its sign is found.** Today the plan's creature is only a name until the Resolver happens to make it. Even an event that was told can leave nobody: 4 of 11 told events with a creature, and 3 of the 4 were in this rehearsal's stories. The black dog sat in the market for five pages, and nobody could meet it.

- When: a clue that leads to its event is found, or its event is told.
- Where: at the place of that event. It stays there. It has no clock and never follows the party.
- How: `CastMade` makes it, as it makes the plan's people at the opening. Today it makes everybody "here" and with no stat block, so it must take the event's place. The questions of #406 choose the block, within the party's budget: the block decides whether part 2 can hold.
- If somebody of that name is in the log already, they are taken and nobody new is made (`StoryArc.namesake`).
- It is not Hostile until a page turns it so.
- **Creatures only.** An event may name a person who is not there ("a payment to The Silversmith").
- **Living things only.** By my reading 8 of the 22 creatures below are a hum, a glow or a tide. The kind question of #406 has the answer "none"; with that answer nobody is made. This adds a few closed calls after the page, and only when a sign is found.

**Part 2. A foe of the plan may be a danger when no event waits for them.** `Dangers` skips all of the plan's people because "their part is written". On 36 of the 44 pages where such a foe stood Hostile before the party, no event waited for them: nothing was written. The Shadowy Figure stood there so for 12 pages with no danger in play. Its danger began before it joined the plan; then the rule let it "hold back", which changes nothing in the log. With part 2 the rules of #286 and #570 hold: it warns, it strikes, or it gives way and goes.

**How the two fit.** Whoever part 1 makes is of the plan, and often its event still waits. Until that event is told, part 2 does not hold for it: the party can go to it, look at it, speak to it or strike it, but it starts nothing itself. Its event is its own way to act. Once the event is told and no other waits for it, part 2 holds. So for the thing in the surf the first gain is only that it can be met; K1 measures whether that is enough.

### Reach, on paper

| | With the party beside it | Its whole threads | In 120 long stories |
|---|---|---|---|
| Part 1 | 14 (surf 5, market 4, dog 5) | 31 (surf 21, market 5, dog 5) | 22 creatures in 19 stories; 16 were never made in play; 14 of the 22 live |
| Part 2 | 12 (the Shadowy Figure) | 12 | 36 pages, 8 foes |
| **Both** | **26 (14%)** | **43 (23%)** | |

**Reach is not cure.** 50 of the 187 pages have a foe in the log and hang all the same. The thumping counts as 0: part 1 would make the Tide-Wraith too, but at the landing, and the thumping is in the cave.

## 7. Marks, frozen before any run

A new story meets the rule too seldom: part 1 acts in 19 of 120. So play on from saved pages, as `run dangers` does: the 14 living creatures and the 8 foes, 8 pages each, head and new. Four creatures and four foes come from the stories read here (`play-28b-*`). They are played but do not count, which leaves **14 points**. Copies of one saved story are taken out first; if fewer than 12 points are left, these numbers are set again before any run.

| | Mark |
|---|---|
| K0 | A check, not a proof, because I wrote the rule from this list. Two blind readers say which of the 22 creatures live. The kind question alone then makes none that do not, and at least 6 of 7 that do. If it fails, part 1 stops |
| K1 | The thing is met or gone within 8 pages. By code: an act or a blow is aimed at it in the log, or it is dead, fled or moved off: at least 9 of 14, and at least 4 more than head |
| K2 | Pages that both of two blind readers mark as a hanging danger: at most half of head's |
| K3 | A foe or creature that both readers call "from nowhere": at most 1 more than head |
| K4 | Heroes dead: no more than head. Heroes down: at most 2 more |
| K5 | Events lost because their person or creature died or left: at most 1 more than head |
| K6 | Failed turns: 0 |
| K7 | One being twice in the log: 0. The second design for #383 failed here |

**Cost:** about 350 pages, so roughly 40 minutes of GPU by the pace of the last rehearsal. No schema changes. The cassettes may need a new recording if a creature is made in them.

**Risks.** Fourteen points show only a large effect. A person with no event now may be needed by an act that is not written yet. A creature that the party kills early takes its event with it (#486 then finds another turning point). A named creature is in the Narrator's list before its great moment, so its name may slip out early.

## 8. What it does not mend

- **Most of it.** 99 pages have nothing in the plan behind them, and part 1 reaches only the dog's 5. Code cannot see a sign that lives only in words. Two designs asked the model, and both failed (`heard-threats.md`, `waiting-dangers.md`). I have no third one that I trust.
- **The larger step, later:** the plan step says of each clue who or what is behind it, as a closed choice. 67 pages began with a clue. But new fields have broken the planner's work twice (`event-place.md`), so it needs its own test.
- **Safe places, 14 pages.** A Hostile foe in the Fish Market is never a danger, because the market counts as safe. That is a choice about the game, so it is left for a decision.

## 9. For other sessions

- **#288:** 90 of 138 events above never came, yet readers mostly agree with holding them on those pages. So a looser rule is not the cure.
- **#573** landed after this build was played. It may bring some of the 19 "at another place" pages back. Not counted.
- **The next rehearsal:** the stories `play-28b-*` have now been read for a design. They cannot be its proof.

Scripts, all without a model: `spikes/hung-threats-383/` (`sort.fsx` and `chain.fsx` section 2 and 4, `look.fsx` and `marks.fsx` section 5, `told.fsx` and `real.fsx` section 6).

## 10. Built (28 December): what is fixed before any run

The coordinator said yes to both parts, as commits that can land apart, with three cares: the creature's name does not reach the Narrator before a page has met it; it does nothing off the page; none is made where the party has slept or in a safe place.

- **Part 1:** `Core/Signs.fs` and `Engine/Steps/SignStep.fs`. The place must be judged not safe, with no open job and never slept in. Its name stays hidden from the Narrator by the rule that hides all that the plan makes (`PlayersView`).
- **Part 2:** `Dangers.isAwaited`. A side quest's people stay as they were.

**K0, wider than section 7:** all 62 creatures of the plans in the stories since 20 December that had a sign found, not only my 22 (`creatures.tsv`). Two blind readers agree on 59: 43 are beings, 16 are not. **The mark: none of the 16 is made, and at least 37 of the 43 are.** The other 3 do not count.

**K0, run once (28 December, 07:01, `k0.tsv`): missed by one, so part 1 stops.**

| | Needed | Got |
|---|---|---|
| beings made | 37 of 43 | **40** (missed: Dredge-Rat, Drowned Rat, The Mud-Lurker, each "a scavenger" and no more) |
| others made | 0 of 16 | **1**: The Silent Sentinel, "a cracked, unmoving stone statue" |

The sounds, lights and tides all stayed out. The one wrong answer is a thing in the shape of a being. The question asks what something is, not whether it moves. A new wording needs a new list: this one is spent. Part 1 waits on `claude/signs-383`, built and not gated; it has no tests of its own yet.

## 11. Part 2 alone: its points and marks, set again before its run

Section 7 counted the points of both parts together. Part 1 has stopped, so part 2 gets its own.

**The points** (`select.fsx`, `evals/scenarios/plan-foes`): the first page of a saved story after which this build asks "does this foe threaten the party?" about a foe that was of the plan before that page. The build before never asks it. 59 stories since 10 December have such a page, with 24 different foes and openings; 18 are drawn by a fixed seed. The stories read for the design are out. Both builds play 8 pages on from each page, one seed, cooperative player: 288 pages.

**Two things changed before any page was played** (07:05 to 07:12, by code, no model):

- The first draw was unsound: in 15 of 18 points the foe joined the plan in that very page's plot step, which playing on takes again. `preflight.fsx` found it, and now shows 18 sound points.
- **Who owns the front of an act that has not ended holds back too.** Their death stops that front, and the game already keeps them out of the party for the same reason. 7 of 31 points had such a foe; they are out. One who only knows a clue does not hold back: an event has several clues.

**What the points are not:** they are chosen where the rule can act, so the run says whether the rule is good where it acts, and not how often that is.

| | Mark | Section 7 had |
|---|---|---|
| P1 | Pages that both blind readers mark as hanging: at most half of head's | K2, the same |
| P2 | By code, pages on which the foe stands there an enemy with no fight: at most two thirds of head's | instead of K1, which was for creatures nobody could meet |
| P3 | A foe both readers call "from nowhere": at most 1 more than head | K3, the same |
| P4 | Heroes dead: no more than head. Falls: at most 3 more | K4 had 2 more for 14 points |
| P5 | Events lost: at most 1 more than head | K5, the same |
| P6 | Failed turns: 0 | K6, the same |
| P7 | The same being twice in the log: 0 | K7, the same |

If head has fewer than 12 pages that both readers mark as hanging, P1 cannot be judged. Then nothing lands on this run.

Readers: `reader.md`; two for each story, who do not know the arms. Counted by `score.fsx`.

**Time:** the clock runs while either build plays. If 40 minutes are not enough, both stop, and only the points that both builds have finished count.

**No head against head:** the noise is not measured. As a free second reading, `score.fsx` also counts P2 on the next pages of the saved stories themselves.

## 12. Part 2's run: four of seven marks fail, so it does not land

28 December, 07:13 to 07:46, about 34 minutes of GPU. Runs `20261228-071258-383-foes-head` and `20261228-071307-383-foes-new`: 18 points, 144 pages each. The readers gave the same answer on 279 of 288 pages. Both are one model, so that says little about people.

| | Head | New | Mark | |
|---|---|---|---|---|
| P1 hanging pages, by both readers | 46 | 33 | at most 23 | **fails** |
| P2 pages with the foe there, an enemy, no fight | 54 | 39 | at most 36 | **fails** |
| P3 "from nowhere", by both | 0 | 2 | at most 1 | **fails** |
| P4 heroes dead; falls | 0; 8 | 0; 2 | 0; at most 11 | passes |
| P5 events lost | 0 | 0 | at most 1 | passes |
| P6 failed turns | 0 | 0 | 0 | passes |
| P7 one being twice | 0 | 1 story | 0 | **fails** |

**The fall in hanging pages is not shown to be the rule's work.** Split by whether the rule ever began a danger of the foe:

| | Stories | Hanging, head | Hanging, new | P2, head | P2, new |
|---|---|---|---|---|---|
| A danger of the foe began | 12 | 26 | 22 | 27 | 19 |
| None began | 6 | 20 | 11 | 27 | 20 |

Where the rule did nothing, hanging fell more. So chance between two runs moves these numbers at least as much as the rule does, and this test had no head against head to measure it. The fewer falls may be chance too.

**Two reasons, and they are different** (`asked.fsx`, the odds that the run kept):

1. **Where the danger begins, the pages hang nearly as before.** In 9 of the 12 stories it began on the start page itself, before the first page that counts. Hanging still fell only from 26 to 22. So more dangers alone would not pass P1.
2. **In the other 6 the danger never begins, and the answer is mostly a plain no.** The rule asked about the foe on 46 pages; 16 passed "does the page show it threatening them?", and 12 of these passed "is it an enemy?" too. On 27 of the other 30 pages YES had 0.14 at most in both orders. On 23 of the 30 the page does not have the foe's name (by its words; the page may call it something else). The Shadowy Figure got nine plain noes, and it is the case this part was made for.

**So the log and the page part here:** the log has an enemy who stands beside the party, and the page tells of somebody or something else. A rule that waits for the page to show the threat cannot act on that. Why pages leave such a foe out is not known.

**P3 and P7, by my reading, are not the rule's foes, but the marks were not moved.** The two "from nowhere" are other beings: glass shapes from the canal, in a story where no danger of the foe began, and a walking corpse, on the page after the Boatman's danger had ended. For the second I cannot rule out that the end of the danger made room for it. In the story with three Drowned Men no danger of theirs ever began; the Resolver made them.

**The saved stories' own next pages** (promised in section 11) tell little: many end soon, so there are 61 pages, with the foe standing there on 29.

**Where the code is.** `claude/plan-foes-383` has part 2 with its tests, `claude/signs-383` has part 1 without tests. `k0.fsx` runs only on the second. `select.fsx` and `preflight.fsx` give these results only on the first. The 18 points and K0's list are spent. The readers' answers and the key are in `spikes/hung-threats-383/readings/`.

**Later, 28 December:** "does not have the foe's name" on 23 pages was a test by name. Read one by one, 9 of the 23 simply leave the foe out (`left-out.md`).
