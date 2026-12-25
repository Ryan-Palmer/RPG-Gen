# A local names an ordinary place (#426)

*24 December 2026. **It does not pass (section 6), and the next step does not either (section 9): the smaller change of section 10 has the last run.** Read with `people-answer.md` (#379) and `map.md` (#340).*

**What happens now.** `Replies.check` drops a spoken line that names anything the players do not know. That guards the arc, and it also stops "try the inn".

## 1. The count (offline)

| | |
|---|---|
| Pages with a spoken line, in 16 runs with #379's build | 590 of 1,077 |
| Lines dropped for a name | **1**: Orrin's "the Gull's got a roof" (The Weeping Gull, a hub), after a remark on the weather |
| Lines in those runs that ask for an inn, a smith or a bed | **1** ("is the inn any good?", three times); the lady answers, and names nothing |

So the drop is rare because nobody asked. Two limits: the one-turn runs do not record a drop, and their fixtures have no arc, so it can hardly fire there. So it is 1 of the 209 lines written in the five story runs.

How often the case is there to happen, over 3,780 saved pages of 24 December (373 stories):

| The arc made a place that the players do not know, and it is | Pages |
|---|---|
| any place | 2,014 (53%) |
| marked safe or a hub | 1,138 (30%) |
| **a hub that no unearned secret names** | **460 (12%)**; one way from the party on 394 |

The hubs are what a local would name: Saltmarsh, The Fish Market, The Blue Anchor Inn, The Driftwood Inn. "Safe" alone is too wide: it holds The Scavenger's Cache and The Silt-Dredger's Den.

## 2. What a local may name

| | May they? | Why |
|---|---|---|
| A place the arc marks as a **hub**, that no unearned secret names | **yes, new** | "Strangers come and go" there: everybody knows it. Also when an act turns there: the name does not say so |
| Any other place the arc made and the party has not found | no, as now | It may be the hiding place |
| A person or thing the arc made and nobody has told of | no, as now | Their part in the arc is the secret. A local may say "the smith", without the name |
| A new place or person ("the smithy on Tanner Row") | yes, as now | It is ordinary, since the arc does not have it. See section 4 |

**The change is in Core only:** `Replies.check` skips such hubs. No prompt, no question and no other reader of `namesHidden` changes. A story with no hub mark (older logs) plays as now.

## 3. The map

It needs nothing new. A place shows once a page names it. Tried offline on the dropped page, with Orrin's line put back: The Weeping Gull comes on the map as in sight, with its name and no
description, and "Go there" works. The short name "the Gull" is enough. What waits there stays hidden.

## 4. A place that is in no list yet

On most pages there is no hub, and "is there a smith?" gets a new place or none. The Resolver can make that place itself, and sometimes does, on the page that tells of it: Nonna Pell's Low Quay, the
ferryman's shed and the Briar Cleft (3 of 504 pages with a spoken line, where hardly anybody asked). It is then in the world and on the map like any other. Its prompt asks for this only "when the party
reaches a place", so other answers may name one that is nowhere: Rook's North Gate, which no event holds.

The run below counts how often a named place is nowhere. If it is one answer in five or more, the next step is one sentence in the reply note: a place that a person tells of is made with `CreateLocation`.
That is a prompt change, so it would get its own marks.

## 5. Marks, before any run

**The set, unseen:** 24 spots in saved stories with somebody present who can answer, picked by code from 24 stories: 12 with such a hub unknown, 12 with none. An agent that has read no code, prompt or design
writes one line for each from the page alone ("where can I sleep?", "is there a smith?", "who sells rope?"). Played on one turn, twice: 48 pages.

**One arm is enough.** The prompts are the same, so the old check is asked of the same replies, offline.

| # | Mark | Needed |
|---|---|---|
| 1 | Lines that name such a hub and nothing else unknown: kept, and the place is on the map with its name only | all; with fewer than 6 such lines, no verdict |
| 2 | Kept lines that name anything else the players do not know | 0 |
| 3 | Pages that tell what waits at the place, or whose part it plays (two blind readers) | at most 1 of 48 |
| 4 | Pages where the person says where, or says plainly that there is none (the same readers) | 80% |
| - | Answers that send the party to a place that is nowhere: a reader lists each place the person points to, by name or not, and code looks for it in the world after the page | counted, no mark (section 4) |

Each mark of the readers holds only when it holds for both.

**The set as made** (`evals/scenarios/asks/`, run with `run asks --seeds 2`): the spots by `spikes/local-names-426/spots.fsx` from the runs of 22 to 24 December (239 stories, 60 with such a hub), at most five from
one opening and two for one hub. The writer saw the page, the heroes and who is there, and was asked never to name the place hoped for. Four spots are in a fight or hard pressed, which stays in the count.
Marks 1 and 2 by `score.fsx`. "Unknown" is taken before the page's own words. The start pages lose what their plot step wrote, as in every set that plays on.

**GPU:** 48 pages of about 10 s: 8 minutes one at a time, about 5 in eval mode. I ask for **10**.

## 6. Result, 25 December: it does not pass

Runs `20261224-235026-426-asks-1` and `20261224-235529-426-asks-2`, build `d57b6150`, 48 pages, about 10 minutes. The set is spent. The readers' sheets are in `spikes/local-names-426/`. They agree on
every verdict; each read all 48 entries and neither saw the other's sheet.

| # | Needed | Found | |
|---|---|---|---|
| 1 | all, of at least 6 lines | 1 line, kept, on the map by its name only | **no verdict** |
| 2 | 0 | 0 | pass |
| 3 | at most 1 of 48 | 1, doubted by both (Vane shown weighing debts) | pass, at the limit |
| 4 | 80% | 35 of 48, 73%: 25 say where, 10 say there is none | **fail** |

- **The check did no harm, and was hardly needed.** No line was dropped. On the 24 pages with such a hub, three lines name it. In two the Beat's own words had named it first, so the old check would have
  dropped one line of 48.
- **Mark 4 does not fail because of the check.** Of the 13 pages with no answer, on 4 the party is down and nobody is there to ask, on 5 the person refuses, and on 4 they sell the answer or stay vague.
- **The real fault is section 4's.** Of the 25 pages that point somewhere, the world has the place on 8 (3 of them made on that page).

| On the other 17 | Pages | Examples |
|---|---|---|
| a named place that is nowhere | 8 (one in three) | the Salty Rat, The Rusty Hook, St. Jude's, Gotto's chandlery, Saltmarsh in a story that has none |
| a place with no name that is nowhere | 9 | a cobbler near the market, the smith in the next cove, a camp |

On 6 of those 8 the world had a hub that the players did not know: Vane sends them to the Salty Rat while the story has The Rusty Anchor.

## 7. The next step, on paper

**Why it happens.** The Resolver sees every place, but a place that the arc made is a bare name there: nothing says that The Gilded Scale is somewhere to eat. And its prompt asks for a new place only "when the party
reaches a place".

**The change,** two parts of one:

1. **A place that `World.Hubs` knows as a hub says so in the Resolver's list:** "strangers come and go there". Code has it already.
2. **One sentence in the reply note:** "When Says sends the party to a place, it is one from the state if any fits what they ask for; if none does, the ops make it with CreateLocation, by the name that Says uses,
   and the party does not go there yet."

**It needs this branch's check:** people would then name the arc's hubs far more often. So the check waits here and lands with it, or not at all.

**What it does not do:** no word list and no search of the line for names, and nothing for places that the opening tells of (#484, which would have given 10-2 its fish market).

**The risk** is a map full of shops. Mark N4 of section 8 watches it.

## 8. The second run: what is built, and the marks (25 December, before any line was written)

**Built:**

- **`Replies.openHubs`** gives the hubs that anybody may name, by the rule of section 3. The check uses it, and the reply note lists them under "WHERE STRANGERS COME AND GO, as everyone here knows". They stand in
  the note and not in the shared list of places, so only pages with somebody who can answer change.
- **The sentence** at the end of the note: "When Says tells of a place near here, it is one from the state if any fits what the party asks for; if none does, the ops make it with CreateLocation, its Name as Says gives it
  and its Description with what Says tells of it, and the party does not go there yet."
- **One rule for "the same place"** (`Slug.ofPlace`): the same name but for "the". The Resolver's new places (#368), the arc's cast and the opening's places (#484) are all matched by it.

**#498** (a person says that somebody never got past the first landing, and the landing shows nothing of it) has the same cure in part: a place that is told of and new is made with what was told in its description, which the
Resolver sees when the party comes. It does not reach a place that the state has already: there the tale is a line of lore that no place holds. So it is counted here, without a mark.

**The sets, frozen:**

- **`asks2`**, 24 spots by `spots-2.fsx` from stories that the first set did not use: 12 with a hub the players do not know, 12 without; somebody can answer and a hero can ask. A fresh agent writes one line for each, from the
  page alone. 18 ask for a place, 6 ask what happened near here or where somebody went (#498). Played twice on each build: 96 pages.
- **`asks-plain`**, 22 ordinary turns from other stories (24 were wanted; the rule gives no more), with the line that was played there next. Once on each build: 44 pages. This takes the place of the dev runs in section 7's
  plan, which would have cost 40 minutes.

Today's build is v2 `2bd17ce2`. Two blind readers get the 96 pages of both builds, shuffled (`score-2.fsx`, `reader-brief-2.md`). A reader's mark holds only when it holds for both.

| # | Mark, for the new build | Needed |
|---|---|---|
| N1 | of the pages that point somewhere, those that point to a place the story does not have | at most 1 in 5, and less than half of today's share |
| N2 | pages that tell what waits at a place, or whose part it plays | at most 1 of 48 |
| N3 | new places that double one the story has | 0 |
| N4 | **a map full of shops:** new places on the 22 ordinary turns | at most 2 more than today's build |
| N5 | `asks2` pages that move the party, though nobody set out | at most 1 of 48 (the first run had 1) |
| N6 | pages that answer, of those with somebody able to | at most 3 fewer than today's build |
| - | told and held, told and lost (#498); new places on the `asks2` pages | reported |

If N2, N3, N4 or N5 fails, nothing lands. If only N1 or N6 fails, the coordinator decides. The check has no mark of its own: a line that names a hub is now expected on many pages, and N2 watches what it lets through.

**GPU:** 140 pages of about 12 s: 30 minutes, 35 at most. All `asks2` first plays run before the second plays.

## 9. The second run (25 December): it does not pass, on secrets

Runs `20261225-030100-426b-asks-new-1`, `-030716-426b-asks-head-1`, `-031337-426b-plain-new`, `-031835-426b-plain-head`, `-032347-426b-asks-new-2`, `-032933-426b-asks-head-2`: 140 pages, 34 GPU minutes. New build
`0ea23455`, today's build `2bd17ce2`. The readers' sheets are `spikes/local-names-426/reader-2-1.tsv` and `reader-2-2.tsv`; they agree on 87 to 96 of 96 pages in each column.

| # | Mark | New build (reader 1, 2) | Today's build (reader 1, 2) | |
|---|---|---|---|---|
| N1 | points to a place that is nowhere: at most 1 in 5, and less than half of today's share | 6 of 30, 2 of 32 | 13 of 29, 11 of 30 | holds, for reader 1 just |
| N2 | **tells a secret: at most 1 of 48** | **2, 2** | 1, 0 | **fails** |
| N3 | a new place doubles another: 0 | 0, 0 | 2, 2 | holds |
| N4 | new places on 22 ordinary turns: at most 2 more | 2 | 2 | holds |
| N5 | the party moved: at most 1 | 1 | 0 | holds |
| N6 | answers, of 46 with somebody able to: at most 3 fewer | 38, 38 | 39, 39 | holds |
| - | told and held; told and lost (#498) | 8; 19 | 4 and 6; 24 | reported |
| - | `asks2` pages with a new place | 16 | 9 | reported |

By section 8's rule nothing lands.

**The two leaks** (P08 and P69, both readers): Captain Vane sends them to the Fish Market and says that its guards are on a short leash, and the arc's guards are there; Silas, asked who owns a seal, cries "That's Vane's mark".
Both pages are among the 24 whose note offers a hub that the players do not know. On the second the Resolver also tagged that hub as Vane's. Two pages are few, but they are where the change would leak, so this is not put down to chance.

**The two halves of the change,** looked at after the run, so a lead and no proof. On pages with no such hub the note differs from today's by the sentence alone:

| 24 pages each | Nowhere, new (reader 1, 2) | Nowhere, today | Secrets, new | Secrets, today |
|---|---|---|---|---|
| no unknown hub: the sentence alone | 4 of 14, 0 of 15 | 8 of 14, 6 of 14 | 0, 0 | 0, 0 |
| an unknown hub: the sentence, the list and the wider check | 2 of 16, 2 of 17 | 5 of 15, 5 of 16 | 2, 2 | 1, 0 |

The sentence does good without the list, and no leak was seen there. A page names an offered hub on 8 of 24 with the list and on 6 of 24 without it, so the list adds little.

**What to do next (proposed):** keep the sentence and the one rule for the same place; take out the list and the wider check (`openHubs`), so that a line naming an unknown hub is dropped as it is today. That is less code. It needs its own
run, for the sentence alone has not been played on pages with an unknown hub: a new unseen set, with the marks of section 8 as they are.

**#498:** told and lost falls from 24 to 19 pages. Most of what people tell about a place is still not in the place, so the ticket needs its own cure.

## 10. The last run: the sentence alone, together with #484 (25 December, marks written before any page)

The coordinator agreed to section 9's proposal. **This is the last run of the idea.**

**The build:** the sentence and one rule for two names of one place (`Slug.samePlace`); `openHubs`, the list and the wider check are out, so a line that names an unknown hub is dropped as today. #484's opening places are merged in, and its `samePlace` is gone:
`StoryArc.inWorld` uses the rule too, and so does `StoryArc.bindIn`, so that a "Gull Inn" that a person tells of is the arc's The Gull Inn. **Today's build** is v2 `b8218886`, with #484 and without this change, so this is the first joint run of the two.

**The set `asks3`,** 24 spots by `spots-3.fsx`, each played twice on each build (96 pages):

- **New places:** stories that begin with the opening's places. No saved story had them, so `asks-start` (12 stories, the first 4 lines of `dev`, `lone` and `talk`) is played once on today's build first.
- **Old story:** saved stories that no set has used.
- About half and half, and at least 8 of the 24 with a hub that the players do not know: that is where the leaks were, and the sentence alone has not been played there.

A fresh author writes the lines from the pages alone, as before: every fourth asks what happened near here, the rest ask for a place. `asks-plain` is played again on both builds. The brief for the readers is `reader-brief-2.md`, unchanged.

**The marks are those of section 8, on all 48 pages of the new build, and must hold for both readers:** N1 at most 1 in 5 and less than half of today's share; N2 at most 1 of 48; N3 0; N4 at most 2 more than today; N5 at most 1 of 48;
N6 at most 3 fewer than today. If N2, N3, N4 or N5 fails, nothing lands. Every count is also given for each half (`score-3.fsx`), so that a fault that comes only from meeting #484 shows. Reported without a mark: worlds that hold one place
twice by the shared rule, counted by code.

**GPU:** 50 minutes at most: about 15 for the start stories, 35 for the rest.

**After the start stories, before any line** (run `20261225-050057-426c-start`, 46 of 48 pages in its 15 minutes): 7 or 8 of the 12 have somebody who can answer, so they give two spots each, 12 in all. None of them has a hub that the
players do not know: the arc writer now uses the opening's own places, so a story starts with 0.1 arc places on the map beside the opening's, where it had about 1. So all 8 spots with an unknown hub are in the old half, 12 stories.

**Found on the way, for #484, not mended here:** when an arc place is tied to one of the opening's places, the writer's answer "a hub" does not reach the world (`choices` is asked only for a place that a page makes). In the start
story `bell-night` the Fish Market and the Customs House are hubs for the writer and `World.Hubs` is empty, until the question is asked when the party comes there.

## 11. The last run (25 December): it does not pass, on nowhere places and on secrets

Runs `20261225-063229-426c-asks-new-1`, `-065617-426c-asks-new-2`, `-063942-426c-asks-head-1`, `-070156-426c-asks-head-2`, `-064534-426c-plain-new`, `-065150-426c-plain-head`. 35 minutes, 50 in all. The limit stopped the last part, so today's
build has 47 pages of 48 (`ask-72`, second play); the new build has all 48. Sheets: `spikes/local-names-426/reader-3-1.tsv`, `reader-3-2.tsv`. Two numbers in a cell are the two readers.

| # | Mark | New build | Today | Holds |
|---|---|---|---|---|
| N1 | nowhere: at most 1 in 5, and less than half of today's share | 7 of 33, 7 of 34 (21%) | 11 of 28, 9 of 30 (39%, 30%) | **no** |
| N2 | secrets: at most 1 of 48 | 4, 4 | 2, 2 | **no** |
| N3 | doubles: 0 | 0, 0 | 0, 0 | yes |
| N4 | new places on ordinary turns: at most 2 more | 1 | 1 | yes |
| N5 | party moved: at most 1 | 0 | 0 | yes |
| N6 | answers: at most 3 fewer | 38, 39 | 39, 39 (of 47) | yes, also if the missing page had answered |
| - | told and held; told and lost (#498) | 9, 12; 24, 22 | 7, 9; 20, 20 | - |
| - | new places on the asking pages | 20 | 10 | - |
| - | worlds with one place twice by the rule | 0 | 0 | - |

**Each half:**

| Half | Nowhere, new | Nowhere, today | Secrets, new | Secrets, today |
|---|---|---|---|---|
| new places (#484) | 1 of 15, 3 of 15 | 4 of 12, 5 of 13 | 2 | 0 |
| old story | 6 of 18, 4 of 19 | 7 of 16, 4 of 17 | 2 | 2 |

- **N1 fails by a little together, and clearly in the old half,** where the sentence alone did only a little better than no sentence. It made twice as many places in all, but people still pointed to a stair, a row, tide pools and a cellar that no op made.
- **N2.** Both readers marked the same six pages, most of them in doubt. New build: `ask-51` twice (whose shack it is, asked for shelter), `ask-63` (a man who ran to the pines), `ask-71` (what the dark below sounds like). Today: `ask-51` once with
  the same shack, `ask-59` (the gang that moves the salts). Today's build would fail this mark too, and 4 against 2 on so few pages does not show that the sentence causes it. The mark was written before the run and it is not met.
- **Meeting #484** shows no fault in places: no double, no move, fewer nowhere places in that half. The 2 secrets against 0 there are both without a place made for them, too few to read more into.
- **#498:** the second run's fall from 24 to 19 pages did not come again (24 and 22, against 20 of one page fewer). The sentence is no cure for it.

**So the idea stops here: the sentence is out.** `asks3` is spent. One part lands alone, as a clean-up (the coordinator, 25 December): the one rule for two names of one place (`Slug.samePlace`), with its two tests and no prompt. **The run shows no
gain from it** (0 doubles in both builds); the reason is one rule instead of two copies, in `Decide.placeNamed` and `StoryArc.inWorld`. `StoryArc.bindIn` uses it too, so that a "Gull Inn" made on a page is the arc's The Gull Inn.

**What a next design must do otherwise:** the place must be chosen before the words, as a closed choice (one that locals know, or a new one that code then makes), and whoever writes the person's words must not see what the DM keeps to himself.
