# Every event of an act gets a place (#551, 27 December)

Scripts, labels and runs: `spikes/act-places-551/`. The page is in the order it was written; this part is the end state.

## In short

- **Built, in every act:** an event with no place in the plan waits where its own words put it. Two readers agree on 30 of 30.
- **It helps act 1 too.** Act 1's question lists only the start and the plan's places. 5 of its 25 different events on 27 December
  name a place of the world that was not on the list (the Fish Market, three times), and all 5 were put at the start.
- **Not in play yet, on `claude/act-places-551`:** for acts 2 and 3, if the words name no place, a closed question from where the party
  stands. **Parked:** in four long stories it was needed once in 16 events, too few to judge it. It passed its gate only just at the bar: 14 of 17 (bar 14) and 8 of 10 (bar 8). "Always where the party stands" failed: 25 of 40, bar 36.
- **The push stays.** Some events keep no place, side jobs use it, and an event that the plan's reviser adds later (`AddBeat`) gets
  neither the rule nor the question. It is rare: 1 push in 48 stories.
- **Built too:** the places of an act's events are made as the act starts, in every act.
- **What changes in play:** a newly placed event is not pushed any more; it happens only where it waits. A wrong place, or a
  "here" that the party has left, can hold an act up. Not seen in play yet: no story was run on this build.

## The count (stories since #469 landed, `count.fsx`)

| Act | Events in the world | Without a place |
|---|---|---|
| 1 | 176 of 176 | 0 |
| 2 | 36 of 52 | 16 |
| 3 | 24 of 24 | 0 |

- **Why:** all 16 have no place in the plan. None was refused and none was lost. They are 7 different events of 4 plans.
- **Beside #339's 18 of 216:** its script on today's runs gives 17 with no place and 2 not yet made, of 268 in 48 stories.
- **Few cases:** all saved runs hold only 36 different events of acts 2 and 3, 8 of them written by hand. 8 have no place.
- **A place in the plan can be made late:** `unmadePlaces` works for act 1 only. 5 events of acts 2 and 3 began with an unmade
  place: 2 were made after 5 pages, 3 never in 13 to 17 pages, in stories older than #469.
- **Two other rules are dropped.** Where a needed person or thing stands agrees with the plan in 191 of 342; the place of
  another event with the same need in 71 of 125.

## What to build, and what to run (as proposed on 27 December)

1. **Code, no GPU:** the rule by words in every act, before the question, over the plan's and the world's places; a place of the
   world gets an entry in the cast. `unmadePlaces` for the act that is on. The two cassettes hold one asked event each, and
   neither names a place, so the rule changes neither. It touches `Arc.fs`: ask the session on #288 first.
2. **GPU, about 2 minutes:** the question on the 40 cards for wording (two tries at most), then once on the blind 32.
   72 events, two orders, about 0.2 s each. The script is not written yet; it follows `spikes/event-place-469/asked.fsx`.
3. **If Q1 or Q2 fails:** build 1 alone. Those events stay as today, with the push.
4. **For the coordinator:** an event whose place we do not have (the Lower Sluice, the Black Market) could stay without one, or
   code could make the place it names, as act 1 makes its plan's places. Not tried.

**Limit of the labels:** 66 of the 72 cards are turning points, with the party at the place of the story's last page. In play the act
is written earlier. The two readers are one model.

## Mark for the rule in code, set before any reader saw it

The rule (`words.fsx`, `byWords`): an event with no place in the plan waits at the first place of the plan **or the world**
that its own words put it in, at or near. 30 events by hash, of the placeless ones it speaks on in runs before 27 December
(the rule was written from events that had a place), mixed with 12 whose place is changed for another of the same world.
Two blind readers, the brief `reader.md`.

- **C1:** both say `PLACE` for at least 27 of the 30.
- **C2:** both say `PLACE` for at most 2 of the 12 changed ones; else the reading measures nothing.

**Not #486's test:** there, words alone gave the place for 17 of 30 events. Here the rule speaks only when the words put the event at a
known place, and is silent on the rest. C2 is easy by design: the changed place is never in the event's words.

**C1 passes, 30 of 30; C2 passes, 0 of 12** (both readers, no card where they differ; one model twice). This is how often the rule is
right when it speaks, on events of act 1 mostly. How seldom it speaks on acts 2 and 3 is above.

## Mark for "where the party stands", set before any reader saw it

An event that the rule leaves is put, by code, where the party stands as its act begins. 40 such events: the 6 of acts 2 and
3 that play has left, and 34 turning points of acts 2 and 3 by hash, from stories of 20 pages or more, with no place in the plan and none by the
rule; the party's place is that of the story's last page. Two blind readers, the brief `reader-here.md`, say where each happens.

- **H1:** both say `HERE` or `OPEN` for at least 36 of the 40: then no model is needed.
- Missed: the closed question of act 1 is asked instead, and must beat this.

**H1 fails: 25 of 40** (reader A 25, reader B 29). For 6 cards both name another listed place, for 5 both say that no listed place fits
(the Lower Sluice, a tavern, the quarry's edge), and 4 split. Of the 6 events of play, 4 fit.

## Marks for a question, set before any run and before the blind labels were seen

Act 1's closed question, with three changes: it says where the party stands now, not the start; it lists the world's places
as well as the plan's; and when NONE wins, the event keeps no place. Asked only when the rule by words says nothing.
The 40 cards above are for wording. The gate is the 32 turning points that no reader had seen (`here.fsx`, `blind.txt`), labelled by two
readers with the same brief, run once. Right means: `HERE` the party's place, `THERE` that place, `NOT` NONE.

- **Q1:** of the cards that both readers label alike and not `OPEN`, at least 4 of 5 are right, and more than "always the
  party's place" gets.
- **Q2:** of the cards that both call `OPEN`, at least 3 of 4 get a place, any place.

**The blind labels** (`blind.tsv`, read after the marks were committed): both `HERE` 11, `THERE` 1, `NOT` 5, `OPEN` 10; split 5.
So Q1 asks for 14 of 17, where "always the party's place" gets 11, and Q2 for 8 of 10.

**The list, fixed before any run:** the party's place, the places next to it (the neighbouring land), the plan's places, then the
rest of the world's. Act 1 has six answer words, and 19 of the 72 cards have more places than that. So the answers are the
digits 1 to 9, which `AnswerWords.fs` already holds, and NONE. A tenth place is left out (3 cards or fewer).

**Reported, not marks:** where the `OPEN` cards land, here or elsewhere; and Q1 by kind. The gate has one `THERE` card, so Q1 tests
mostly `HERE` against NONE. The 6 `THERE` cards of the wording set are the only other look at a place elsewhere.

The labels in `here.tsv` and `blind.tsv` were copied from the readers' replies.

## Built (28 December): the rule by words, in every act

- `StoryArc.placedByWords`, called in `ArcStep.detailWith` before act 1's question. The question is asked only for an event that
  the words leave, and its list is as before. A place that only the world has gets a cast entry, bound at once.
- `unmadePlaces` makes the places of the act that is on, not of act 1 alone.
- The app's rule and the one the readers judged agree on all 5,832 events of the saved plans (`same.fsx`).
- Both cassettes replay as they are. No story was played with it yet.

## The question: wording (28 December, `ask.fsx`, runs in `run/`)

| Wording set, 40 cards | 1: act 1's words | 2: "one digit, or NONE", and "here" when the event does not say |
|---|---|---|
| Q1, right of 17 (always here: 6) | 13 | 13, the same four wrong |
| Q2, `OPEN` given a place, of 16 | 15, here 6 | 16, here 10 |
| Cards with odds below 0.4 | 15 | 1 |

**Wording 2 goes to the gate**, chosen before the blind run: with wording 1 many odds are low, most likely as the reply begins with another word, so the
odds are lost (not looked at). On this set neither reaches 4 of 5 (14 of 17).

## The gate (28 December, one run, `run/blind-2.tsv`): both marks pass, exactly at the bar

| | Mark | Right | Bar |
|---|---|---|---|
| Q1 | agreed cards, not `OPEN` | **14 of 17** (always here: 11) | 14 |
| | `HERE`, `THERE`, `NOT` | 11 of 11, 1 of 1, 2 of 5 | reported |
| Q2 | `OPEN` given a place | **8 of 10**, here 4 | 8 |

- **Weak side:** an event whose place we do not have (a tavern, a hallway) is often put at a listed place: 3 of 5 here, 1 of 5 in
  the wording set. Both sets together: 27 of 34, just under 4 of 5.
- **How thin:** of the 6 cards where "always here" is wrong, the question gets 3. Wording 2 leans to "here", and it was written when
  the counts of the blind labels were known (11 `HERE` of 17), though not the texts of the cards.
- **Built on `claude/act-places-551`:** `ArcStep.placedNow` for acts 2 and 3. The app's words and its list of places are those that were run, on all 72 cards
  (`words-same.fsx`, `here.fsx`).
  An act has 4 events and few need it: about 0.4 s for each.
- **The push stays** for the events that keep no place (NONE), and for side jobs.
- **Not seen in play:** no story was run on this build. `count.fsx` on the next long runs shows how many events keep no place.

## Four long stories: marks set before they were played (28 December)

The question passed only just, and wording 2 leans to "here", so it lands only after stories (coordinator). Set
`evals/scenarios/act2-551`, one seed: four saved stories played on for 24 turns, each from the page after which act 2 was written. That
page's plot step is taken again by the build under test, so act 2 is written anew, with the question. Whole stories from page 0 would
reach act 2 in about one of four. Build: v2 with the rule by words and what lands of #288, plus the question. At most 40 GPU minutes.

- **S1, no place:** of the events of acts 2 and 3 as they are written, at most 1 in 8 has no place in the world by the end (16 of
  52 in act 2 before).
- **S2, a wrong place:** every event that the question placed is read by two blind readers, with the page that tells it if one does,
  mixed with events placed by the plan. At most 1 that a page tells is at a place that both find wrong, and at most 1 in 5 of all that
  the question placed.
- **Enough to tell:** at least 4 events placed by the question. With fewer S2 is not measured, and the question stays parked.
- **Reported, no bar:** acts that end, events told, events that wait at the end and where, pushes, failed turns.
- **If a mark fails or time runs out (11:00):** the question stays on its branch; the rule by words is not touched by this.

## The four stories (28 December, `20261228-025644-551-act2`): too few asked, so the question is parked

Build `56843125b` (v2 `e9b67d693`, the rule by words, the question); 96 turns, about 16 GPU minutes, no failed turn. Counted by `stories.fsx`.

| | Mark | Result |
|---|---|---|
| S1 | events of act 2 with no place: at most 1 in 8 | **0 of 16: passes** |
| Enough to tell | at least 4 placed by the question | **1: not enough** |
| S2 | events at a wrong place | not measured; no reader was asked |

- **The plan or the event's own words placed 15 of 16.** The one asked about (a ledger "inside the ferryman's hut") was put at the Old Ferry
  Landing, where the party stood. In another of the four stories the plan's own words put that hut at the landing.
- **Without the question** S1 would have had 1 of 16, inside its bar. So the rule by words may be enough; 16 events cannot show it.
- **Few events are told:** 3 of 16 in 96 turns, and no act 2 ended (reported, no bar). No event was pushed. In `compass-a` the party stood at the
  Old Ferry Landing for all 24 turns and the event that waits there was not told; in `bell-a` it was at the Customs House for 9 and
  none of the four that wait there was. Having a place is not what holds act 2 up. Why was not looked at: that is #288's.
- **To take it up again:** when `count.fsx` shows many events of acts 2 and 3 with no place on builds with the rule by words.
