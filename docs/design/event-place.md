# Events that have places, and a way laid to them (#469)

27 December. Plans only: no story is played and nothing is built into play. Marks frozen before any model call.

## Why

11 of 24 act-1 events in the six rehearsal stories have no place: 10 list no cast place in `needs`, 1 lists a place that
was never made (`spikes/event-leads-469/placeless.txt`). 1,085 of 1,935 clues sit at their own event's place.

**The risk, known.** Fields added to the planner's request have broken plans twice (#469: 17 of 20 that hang together
fell to 10, `first-mystery.md`), and planning over given places did once (#327: 36 of 48). This step adds a field to
that request. So the harm mark below decides as much as the fit mark does.

## The arms

- **T, today:** the plan as `v2` writes it.
- **F, a field:** the spine writes up to five places first, each with an id (`P1` to `P5`; `START` is the start), and each
  turning point chooses one id. Act 1's call may write two more (`N1`, `N2`), and each of its events chooses one. All
  required, all enums, so the list grows before the event takes from it. Code turns the id into the cast place. After
  the routes, each event of act 1 but the first must have a clue at an **earlier** place (the start, or the place of an
  event listed before it; the turning point is last) whose words name the event's place. Code checks, asks the routes
  once more, and counts what still misses.
- **Q, asked after:** T's plans unchanged, then one closed question for each event of act 1 and each turning point:
  "Where does this happen?", the plan's places and the start, or none of them. It cannot harm a plan. It cannot add a
  place the plan never wrote.

## Worlds

- **Wording:** `spikes/act-journey/play-worlds.json`, as many as needed.
- **The run:** the first 8 of the 15 reserve worlds of `spikes/act-journey/shut/draw.tsv` (n62, n28, n67, n16, n17, n35,
  n07, n66), which no model has seen. One draw each for T and F.

## Marks

| | Mark | Bar |
|---|---|---|
| P1 | **Fit.** 30 events and their places for each of T, F and Q, drawn by hash, in one mixed sheet; two blind readers with the brief of #486 unchanged ("where does the event happen"). Both say `PLACE`, or `START` when the place given is the start | F or Q: at least 24 of 30 (the words reading got 17) |
| P2 | **Harm.** Each reader, each plan of T and F, mixed and unmarked: does it hang together? | F at most 1 plan below T, each reader |
| P3 | **A place.** Events of act 1 and turning points with a place | reported |
| P4 | **The way there.** Later events of act 1 with a clue at an earlier place that names it | F at least 9 in 10, after the second ask |

8 worlds are few: P2 can only show a large harm. A pass of P1 and P2 goes to the coordinator; nothing is played.

## Part 2 and one event at a time

Today the earlier clue would **not** be offered. The notebook holds the aim's secret alone, and clues come from the
notebook. In 455 saved stories the party stood at an earlier place while a later event waited for 778 of 805 such events,
and that event was the aim then for 116 (`spikes/event-leads-469/earlier.fsx`). So part 2 needs one change in play, built
only after the plans pass: **a clue laid at an earlier place is on offer whenever the party is there and its event waits,
aim or not, and that one find tells the lead** (earned and told, so no page tells it twice). The aim does not move.

## Cost

Up to 15 GPU minutes. If F is built, both cassettes must be recorded again.

## Result (27 December): the field fails, the question after passes

**An event with no place mostly happens where the party already stands.** Today's plans of the 8 unused worlds placed 29 of
48 events. Asked afterwards about the 19 others, the model put 14 at the start, 2 elsewhere and 3 nowhere, and both
readers agreed on 12 of the 13 they were shown.

| | T, today | F, a field | Q, asked after |
|---|---|---|---|
| Events with a place (of 48) | 29 | 48 | 45 |
| of them at the start | 14 | 15 | 30 |
| **P1 fit**, both readers (bar 24 of 30) | 27 of 29 | **20 of 30: fail** | **29 of 30: pass** |
| the same, places away from the start | 13 of 15 | 12 of 22 | 10 of 11 |
| P2, hangs together, each reader | 3 of 8 | 2 of 8 | the plan is T's |
| P4, later events with a clue at an earlier place that names it | 0 of 3 | 11 of 11 | not asked |

- **F fails because the place is chosen after the event is written** (the schema writes `Place` last). In 7 of the 10 misses
  both readers put the event at the start: its words said so already. A second wording with the place first is not tried.
- **P2 measured nothing.** Today's plans got 3 of 8 where the records have 43 to 48 of 48: the brief was new and the sheet
  showed no fronts. F lost n16 and n67 and gained n28.
- **P4 is inside F only and by words.** Of its 11 clues, 8 point on from where they lie, and 3 are sights of the far place
  given to an earlier one.
- **The brief** of #486 was adapted: no opening page, and it took the turning points of acts 2 and 3.
- **Today's own places** were moved by Q three times. The readers had not found two of them there (`OPEN`, `START`), but
  today's fit is high, so **ask only where the plan has no place**.

**Saved stories (reported, not blind, read by me).** The 11 placeless events of the six rehearsal stories, asked with the
world's places on the list (`run/saved.txt`): 9 fit, about 6 of them away from the start (Fish Market, Customs House, the
Side-Vent). One is wrong (a print near the Shuttered Chapel put at the Steps) and one names a place that was not listed.
So in our tales, whose events name places of the world, the question does add places to go to. In a typed world with one
place it does not.

**What this says for the way on.** Placing events is cheap and safe (one closed question each, about 0.2 s). It does not
by itself make an act travel: in the 8 gate worlds Q put 5 later events of act 1 away from the start, today's plans 3. Part 2
could act on those alone.

**Open:** Q with the world's places is untested blind. 7.5 GPU minutes of 15 were used. Runs, sheets, briefs and counts:
`spikes/event-place-469/`.

## Places first (coordinator, 27 December). Marks frozen before any run

**Arm J.** The spine as `v2` asks it. Act 1's own call writes the places of the act first, in walking order after the
start, then each event at its place. **Code deals:** event 1 at the start, events 2 and 3 at the next places. Code, not
the model, because asked where events happen the model puts two in three at the start. The place is given before the
event is written, which is what F lacked. No land of ours is used. The turning point stays in the spine's words: a place
it names is the last of the way; with none, the call is told that the last place is where it happens, and the closed
question of Q is asked afterwards. Code checks that the places differ, and asks once more.

**Not the same try again:** #469's third form added a field to the planner's request, and here that request is unchanged.
Step B failed at picking one of our lands for a finished plan, and here nothing is picked: the act's call writes its own
places, which was never run.

**Worlds:** wording on play worlds; the run once on the 7 reserve worlds not yet used (n24, n47, n14, n73, n46, n10,
n69), J and T.

| | Mark | Bar |
|---|---|---|
| J1 | **Fit.** Act 1's events of J (28) and 2 later turning points drawn by hash, mixed with T's placed events of the same worlds; two readers, the brief of round 1 | at least 24 of 30 |
| J2 | **Travel.** Act 1's events after the first that both readers put at their place, away from the start | at least 6 (today 3 in 8 plans) |
| J3 | **One story.** Two readers, each plan of J and T of the 7 worlds, mixed: is it one story with a thread? | J's YES at least T's less 1, each reader |
| J4 | Seconds for act 1's call and for the whole draft | reported |

**J3's brief is tried first**, as the last one measured nothing: on today's plans of the 8 play worlds and on the same
plans with act 1's events taken from another world. It counts only if each reader says YES to at least 6 of the 8 true
plans and NO to at least 6 of the 8 mixed ones. It may be worded once more; if it still does not, J3 is reported as not
measured, and the mark does not pass by default.

**GPU:** the 7.5 minutes left and 10 more.

## Result of places first (27 December): all marks pass, but the act's end is not at the end of the way

7 unread worlds, J and today (T) side by side, clue call left out in both. Files: `spikes/event-place-469/run2/`; counted by
`journey-score.fsx`.

| | Mark | J | Today, same worlds | Bar |
|---|---|---|---|---|
| J1 | event and place fit, both readers | 26 of 30 | 26 of 33 | 24 of 30 |
| J2 | act 1 events that fit and both readers call away from the start | 8 | 2 | at least 6 |
| J3 | one story, each reader | 6 and 6 of 7 | 7 and 6 of 7 | J at least today's less 1 |
| J4 | seconds for act 1's call, median | 4.4 | 4.6 | reported |

- **J1 by kind:** dealt events (the three of act 1) 19 of 21; act 1's turning points 7 of 7 (placed by the question
  asked afterwards); two later turning points, both placed by the spine, 0 of 2.
- **J2** counted by place names alone would be 15 and 6, but names count "The Counting Vault" as away from "Inside the
  Counting Vault". The readers' own AWAY answers are the figure. No event at the start can count, and code puts events 2 and
  3 elsewhere.
- **J3** passes at its edge, and both readers failed the same J plan (n10) for the harm looked for: loose events with no thread.
  The brief was tried first (8 of 8 true plans, 0 of 8 spoiled, both readers); the spoiled ones are easy to see.
- The turning point's question adds about 2 s.

**What the marks do not show:**

- **The act's end does not lie at the end of the way.** The spine named no place for act 1's turning point in any of the 7,
  so the call was told it happens at the last place, and it was asked for afterwards. The answer was the last place in 1 of
  7 and **the start in 4.** The spine's sentence is fixed before the places exist. So the party walks out and comes back.
- **A new fault: the third event retells the turning point** in 4 of the 7 J plans (n47, n73, n10, n69; my reading, not
  blind), and in none of today's 7. The call is told that the last place is where the turning point happens, and writes it
  there as an event too. It would spoil "the event given once".
- **3 later turning points still have no place** after asking (of 21 J turning points).
- **The walks are short:** rooms of a train, a vault or a cloister; a table and its floor. It is movement, not a journey.

**GPU:** this round about 11 minutes of 17.5 allowed; with round 1, 18.5 minutes.

## How the places would become real (before any build)

Read from the code, not tried:

- `CreateLocation` makes a place and, with `ConnectTo`, an exit each way (`Decide.decideCreateLocation`). `ConnectTo` is "here"
  or the id of a place in the world, and a list of ops is applied one after another. So code can make the way as a chain:
  each place connected to the id the one before was given. A place of the same name beside it is reused.
- Code would do this when the act's events are written, and bind the cast entries by name (`StoryArc.bind`). Today a cast
  place is made by `CastMade.creation`, joined to "here", when a clue is sited or a page names it.
- The other places made early are a sample world's `Setup.Nearby` (#484), on the map from page 1 and joined to the start.
- After the page the road step measures each new way (`RoadStep.measureNew`, `WayMeasured`).

**To check before a build:** places made this way would be on the map at once, though the heroes have not heard of them.

## Round 3: the ending has its own last place (coordinator, 27 December). Marks frozen before any run

**Arm K.** As J, with one change of shape. The call gets act 1's turning point as text already written. It writes two
places on the way, then `EndPlace`, where that event happens (a field of its own, so the schema holds it), then the three
events: at the start and the two places on the way. None is asked for at the end place. Code gives the turning point the
end place. Where the spine named a place, that is the end place and only the two before it are written.

**Distances are left for the next round.** The last time distance was forced into stories that have none (a train, a
table) it was the main cause of the failure (`act-journey.md` section 7), so it needs its own round and mark.

**Worlds:** 7 new ones by an author who has seen neither the wording nor this page. K and today (T) on each.

| | Mark | Bar |
|---|---|---|
| K1 | Fit, J1's sheet and brief: act 1's events of K and 2 later turning points, mixed with T's placed events | at least 24 of 30 |
| K2 | Act 1 events that fit and both readers call AWAY | at least 6 |
| K3 | One story, the same brief as J3 | K at least today's less 1, each reader |
| K4 | Seconds for act 1's call | reported |
| K5 | **The ending told early:** does one of act 1's three events already tell the ending event? | each of two readers: 0 of 7 K plans |
| K6 | **The ending at the end of the way:** code gives it, so what counts is that both readers say it fits that place | at least 6 of 7 |

**K5's brief is tried first** on round 2's 14 plans (I found 4 of J's 7 told early and none of today's). It counts only if each
reader finds at least 3 of those 4 and at most 1 of today's 7.

**The trial passed (no GPU):** both readers found 5 of J's 7 told early (my 4 and n46) and 1 of today's 7 (n47). So round
2's "4, and none of today's" below was my own count; the readers' is 5 and 1.

**GPU:** the 6.5 minutes left and 8 more.

## Result of round 3 (27 December): arm K fails four of its marks

7 new worlds, K and today side by side, clue call left out in both. Files: `spikes/event-place-469/run3/`; counted by
`journey-score.fsx` (its J is this arm K). The author's classes were mapped to the six the sample heroes have.

| | Mark | K | Today, same worlds | Bar | |
|---|---|---|---|---|---|
| K1 | fit, both readers | 22 of 30 | 20 of 27 | 24 of 30 | fails |
| K2 | fit and both say AWAY, act 1 | 9 | 3 | at least 6 | passes |
| K3 | one story, each reader | 5 and 4 of 7 | 6 and 6 of 7 | at least today's less 1 | fails |
| K4 | seconds for act 1's call, median | 3.0 | 2.3 | reported | |
| K5 | ending told early, each reader | 2 of 7 | 1 of 7 | 0 of 7 | fails |
| K6 | the ending fits its last place, both | 5 of 7 | | at least 6 | fails |

- **The dealt events did worst:** 16 of 21 fit (today 12 of 12; round 2's J 19 of 21). The model is not held to the places:
  in k7 each event is written for the place after its own, and in k5 one happens at a rail junction that is on no list.
  Code gives an event its place by its number, so nothing checks it.
- **What the schema held:** only the end place was a field. Which event lies at which place was a sentence, and the faults
  are in that part (k7's events are moved by one; k6's third event names the end place). The shape held by the schema
  throughout is still untried.
- **What moved:** the ending fits its last place in 5 of 7 (in round 2 the question asked afterwards gave the last place in
  1 of 7). Told early is 2 of 7 against J's 5. Different worlds, so direction only. Today's plans are 1 of 7 on both sets,
  so they miss the 0 bar too.
- **K6 by the readers:** k1 and k3 fit and are AWAY, k5 and k7 are PART, k2 UNCLEAR. The misses are k4 (the readers say
  START: the spine's sentence says "from the stump") and k6 (OPEN). The spine's sentence causes those, not the act's call.
- **K3** fails on one reader by one plan; k2 was NO in both arms.
- **K1 against J's 26:** not comparable. Today's own fit was 27 of 29, 26 of 33 and 20 of 27 on the three world sets.
- **The map again:** an unnamed place's way is hidden too, so no journey to the next place is offered until a page names it.
- **Told early:** k4 and k7, the same two for both readers. In k7 the third event is the ending, word for word.
- **Not a paired test of the change:** J and K ran on different worlds, so these numbers cannot say whether the new shape or
  the new worlds made it worse. J on these 7 worlds would (about 3 GPU minutes; not run).
- **What might hold it, not tried:** each place and its event written as one object, so the schema keeps them together.

No build page: the round did not pass. **GPU:** about 5.5 of 14.5 minutes.

## The map: which of today's rules shroud a place (read, not tried)

Ryan, 23 December (`player-paced.md`): "The party sees where it has been and the places adjoining where it is, and more as
it explores."

- `PlayersView.seenOn`: a place that the arc made and no page has named is `Unknown`, with its ways. It is on no map and in
  no page writer's prompt. This holds for what is bound on page 0 and for what the plot step makes later (`page.Arced`).
- `Chart`: a known place shows as Visited, InSight (a known way leads to it from a place the party has been) or HeardOf (a
  page named it; its name on the cloud).
- **So places made the arc's way stay shrouded.** Made as players' places (a sample world's `Nearby`), they show at once.
- **Missing:** a place next to where the party has been that no page has named is not seen at all. Ryan's words have it
  seen. For way places, code would have to show the adjoining one by name.

## Round 4: one object for each stop (coordinator, 27 December). Marks frozen before any run

The last round on this wording of the plan. **Arm L.** The call writes `EndPlace` first (where the spine's sentence
already happens, if it says so, else the last place of the way), then `Stop1`, `Stop2`, `Stop3`, each one object: the
place, how it is reached from the stop before, then its event. `Stop1` is the start by the schema. There is no list of
events apart from the places. The turning point is given as text and takes the end place, which may now be the start.

**Worlds:** 7 new ones by a new author, L and today on the same 7. **Marks: round 3's, unmoved** (K1 to K6, read as L1 to
L6): fit at least 24 of 30; away at least 6; one story at least today's less 1 for each reader; seconds reported; told
early 0 of 7 for each reader (today's own count is reported beside it); the ending fits its place at least 6 of 7.

**GPU:** 8.5 minutes.

## Result of round 4 (27 December): fails on fit and on the ending's place; the wording work stops here

7 new worlds, L and today on the same 7. Files: `spikes/event-place-469/run4/`; the seven plans with the readers' words:
`run4/seven-plans.md`.

| | Mark | L | Today, same worlds | Bar | |
|---|---|---|---|---|---|
| L1 | fit, both readers | 19 of 30 | 24 of 28 | 24 of 30 | fails |
| L2 | fit and both say AWAY, act 1 | 10 | 10 | at least 6 | passes, **no more than today** |
| L3 | one story, each reader | 5 and 6 of 7 | 5 and 5 of 7 | at least today's less 1 | passes |
| L4 | seconds for act 1's call, median | 4.3 | 2.7 | reported | |
| L5 | ending told early, each reader | 0 of 7 | 0 of 7 | 0 of 7 | passes |
| L6 | the ending fits its place, both | 5 of 7 | | at least 6 | fails |

- **Fit:** dealt events 14 of 21 (today 14 of 16). Of the 7 missed, 6 have a reader saying the plan does not say where, and
  1 names another place (round 2's J: 1 and 1; round 3's K: 2 and 3). So the object held each event to its place better than
  a sentence did, and the event's words then often leave the place out. That code would know the place in play is my
  reading, not measured. The mark stands as frozen.
- **How a stop is reached** from the one before was written (the schema has `Reached`) and not kept: nothing saved it.
- **A fault a build must handle:** where the plan's cast already held a stop's name as a thing, no place was made of it (m1,
  two stops). Without those two events fit is 17 of 28 and away 8; no verdict changes. GPU left: about 3 minutes.
- **Travel is no gain on these worlds:** today's plans also have 10. The three rounds read 8 against 2, 9 against 3, 10
  against 10: today's number depends on the worlds far more than we saw.
- **The ending** is at the start in 3 of 7 (m5, m6, m7), as allowed where the spine's sentence says so. Misses: m1 (the
  plan does not put it on the salt flats) and m4.
- **Changed after tuning:** on three spent worlds two plans copied the ending into an event, so one sentence was added
  ("none of them is the ending or shows what it shows"). The shape did not hold that by itself.
- **The sheet:** two events had no place because the plan's cast held a stop's name as a thing. The sheet takes the stop's
  place; fixed before any reader.

**GPU:** about 5.5 of 8.5 minutes.

## The three shapes side by side (each on its own 7 worlds, against today's plans on the same)

| | J: places first (round 2) | K: end place of its own (3) | L: one object a stop (4) |
|---|---|---|---|
| fit | 26/30 (today 26/33) | 22/30 (20/27) | 19/30 (24/28) |
| act 1 events away that fit | 8 (2) | 9 (3) | 10 (10) |
| one story, two readers | 6, 6 (7, 6) | 5, 4 (6, 6) | 5, 6 (5, 5) |
| ending told early | 5 (1) | 2 (1) | 0 (0) |
| dealt events missed: another place named, place not told | 1, 1 | 3, 2 | 1, 6 |
| the ending fits and is away from the start | 0 of 7 | 2 of 7 | 2 of 7 |

## The coordinator's reading of the seven plans (27 December, for the page; no mark moves)

The rounds on the plan's wording end here: four of them, and today's plan travelled as far as ours on the last worlds
(10 and 10; 27 against 15 over all). Most missed fits are "does not say where" for a place that the object itself held,
so that mark asked about words where play would have had the id. And the events are still pictures ("a canteen lies",
"a dog is encased") that give nobody a reason to go on. No place field mends that second thing. It is what the clue at
an earlier place is for: `way-to-event.md`.
