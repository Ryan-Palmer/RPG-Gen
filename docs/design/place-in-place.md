# A place made inside a place (#560)

27 December. A count and one design, with its marks. **Part 1 is built (section 4); part 2 waits for #552.** No model was used. Labels are by one reader, the author.

**In short:** about one new place in four is a part of the place that the party is already in. Code stops the plain ones by their names. The rest can be read from the field that #552 is building now, so no new question is needed.

## 1. The fault

The storyteller's answer makes the inside or the edge of a known place as a new place, and the party goes in. For the log they have left the known one, so what waits there does not come.

**The worst page: `campaign-file-3`, page 6.** The party stands at a hall and goes through its doors. The answer makes "(the hall) Interior", and they stay 13 pages. Two events and a person of the plan wait at the hall outside. The hall's own description already tells of the benches inside. (This page tells nothing of the campaign's plot: Ryan means to play it.)

## 2. How often

**All saved runs since 24 December:** 13,253 different turn pages. On 284 the party enters a place that the page made (`count.fsx`; labels in `labels.tsv`).

| The new place is | Places | Pages in them | With an event of the plan waiting outside |
|---|---|---|---|
| **the inside** of the known one | 7 | 59 | 4 |
| **a spot or an edge** of it (a stall in the market, a nook on the beach) | 41 | 163 | 27 |
| **a stage of a stair or a way** (the landing halfway down the Deep Stair) | 30 | 214 | 20 |
| the known one by its own name; older builds, mended by #368 | 9 | 85 | 5 |
| **rightly its own** (a cave, a chapel up the steps, a guard room, a parlour, another quay) | 197 | 966 | 71 |

- **48 of 284 are plainly a part** of the place that the party stood in. The 30 stages are less sure: a reader could call a landing a place of its own.
- **The count is a floor.** Another 84 places were made on one page and entered on a later one. I did not label those.

**What was lost: events.** Only since #469 does an event wait at its place and come nowhere else. 17 saved stories (580 pages) show that build at work. At 6 parts, in 6 stories, 8 events waited outside. None came while the party was inside, 1 came later, 7 never came.

**That is not all this fault's doing.** In the same stories, with the party at the right place, only 43 of 91 waiting events came, and one came on 43 of 213 such pages (`control.fsx`). At 4 of the 6 parts the party stayed for 1 to 4 pages, where nothing might have come anyway. The two clear cases are the hall (13 pages, 2 events) and a landing at the Fish Market (16 pages, 1 event). Why a waiting event does not come to a party that is there is a larger loss than this one, and is not this ticket (#288 looks at it).

| Also lost | Seen |
|---|---|
| **Clues** laid at the outer place | at 36 of the 78 parts at least one waits that cannot be found inside |
| **People** | somebody stands at the outer place at 31 of the 78, and is not with the party for the rules |
| **Jobs** | none in these runs. `JobVisit.stay` (#334) already keeps a party at a job's place on its first page there; later pages are open |
| **The map** | one more spot for each |

**A second form:** the known place is next door. The party climbs into the chapel, and the answer makes "Shuttered Chapel Interior" beside the Shuttered Chapel that is on the map (`380-head-s1`; also a Ferryman's Hut).

## 3. The two ways

| | A link: "inside of" | No new place |
|---|---|---|
| What it needs | A new field on a place, and each rule that asks "is it here?" must know it. Core and Engine compare something with the party's place on 69 lines | The order to make the place is dropped, and the party stays (or goes next door) |
| What works at once | only what is taught the link | events, clues, jobs, people, things, the map |
| What it loses | nothing | the inner place's look. The picture is drawn from the outer one's |
| If the judgement is wrong | small: the cave keeps its own page, and meets the beach's event | larger: the party is in the cave, and the log has them on the beach |

**My pick: no new place.** It is one change in one spot, and #368 does it already for a place made again by its own name. Its weak side is a wrong judgement, so the harm mark below is strict. If that mark fails, the link is the way to look at next for part 2.

**The picture** is the known cost: a page inside a hall may be drawn with the hall's outside look. The words of the page still go to it. M5 counts this.

## 4. The design

**Part 1, code, by names. Built, 27 December** (`Slug.isInsideOf`, `Slug.isEdgeOf`, `placeNamed`). A new place whose name is a known place's name and one word for its inside (interior, inside) is that place, if the known one is here or next door. With a word for its edge (edge, entrance, doorway) it is that place only where the party stands in it. It is in `Decide.fs`, which #552 does not change.

- On 4,958 places that pages made since 8 December it spoke on 33 in its first form. I found none wrong and one in doubt (the inside of a "Customs House Side Door"; `names.fsx`). It catches 6 of the 7 insides above, and few of the spots.
- **"Within" and "threshold" are left out:** no saved name has them. I read the pages behind each edge, entrance and doorway. The 4 where the party stood there are right. The 2 next door were never entered, so they show nothing, and at the edge of a wood you are not yet in it: those are made as before.
- **A place that the plan has by such a name is still made**, until it is made once. Without that, the plan's place would never be there, nor its events.
- **The count again, through `Decide` itself, with the party and the joint as on the page:** 32 of 4,970, 22 of them entered.
- **An order that then changes nothing** (the party is in the place already) is accepted, not refused: no repair is called.
- **Things:** a new thing that the answer puts, by id, in the place they left goes with the party, as for a really new place (#519).
- **Nothing in an answer can point at the place that is not made:** its schema offers only the ids of places that are there, and "here".
- I took out a looser form after reading those 33, so they are not a test of it. The looser form was wrong: "Cave Interior" for the Cave Mouth, "Chapel Interior" for the Chapel Alcove.
- A cellar, a parlour or an upstairs room is never touched: their words are not on the list.

**Part 2, from #552's field, when that has landed.** #552 (at work, not committed) has the storyteller's answer say where the page ends: where they are now, one of the places near by, on the way, or elsewhere ("a place that is not in this list, or a new one"). It comes before the orders. When the answer says one place and an order makes another, #552 only notes it (`Apart`) and the order stands.

- **The rule:** the answer says "where they are now", and an order makes a new place and enters it. Then the place is not made, and the party stays.
- **The words:** the value for here would say that its inside, its edge and every spot in it are here too, and that a cellar, a cave or a room behind a door of its own is a new place.
- It costs no call and no time, and no second judge: the storyteller says it itself.
- The field is not asked in a fight, on a round page, or where no known place is near. There part 2 does nothing.

**Why this is not the same try again.** #552's first try, #435 and #384 each asked a separate closed question about a page already written, and missed their harm marks. This asks nothing. It acts only where one answer contradicts itself.

## 5. Marks, before any answer

**Part 1:** its tests, and a full read of what it speaks on in the next 200 story pages. No harm mark, since I have read the 33.

**Part 2.** Wording on the 284 above. The gate is 150 pages drawn by hash from the 2,166 entered before 24 December, which I have not read; at most 2 of one pair of names, and no pair of the first set. The storyteller answers each page again. Only pages whose new answer makes a place count. Two blind readers, one after the other, say PART, OWN or UNSURE of that place. Where they differ it is UNSURE, which is told and not marked.

| | Mark | Needed |
|---|---|---|
| M1 | **Harm.** OWN places not made | at most 2 in 100 |
| M2 | **Help.** PART places not made | at least 50 in 100, on at least 25 PART places, or it is not measured |
| M3 | **#552's own marks** with the new words for "here" | all still pass |
| M4 | **It comes.** Played on from 4 saved pages where an event waited and the party went into a part, 3 pages, 2 seeds | an event in at least 2 of 8. With the party there, 18 of 42 waits of 2 to 3 pages were met, so about 3 are expected. Also told: on how many of the 8 a rule spoke at all |
| M5 | **The page and the log agree.** On M4's pages a reader finds the party put out of the inside, or the outside told or drawn as the inside | no more than on today's build |

- M4 is small. It can show that the event comes, not how often.
- If M1 or M2 fails there is no second gate, and part 1 stands without part 2.
- **Recordings:** part 1 changes no prompt or schema, so both should replay. Part 2 changes the words of #552's field, so it is best recorded together with it.

## 6. With #552

- **Part 1 is apart from it:** another file, and another fault (#552 is about a page that tells a walk and writes no move).
- **Part 2 waits for it.** It would change the same words and `PartyMove.ended`. If #552's marks fail, part 2 has nothing to read, and stops there.
- **Its wording is frozen for its own marks** (`EndsAt`, `docs/design/walk-stays.md` section 9 on its branch), so the new words for "here" come after its gate, as a change of their own.
- **First step of part 2, no GPU:** #552's gate saves the field and the orders of 180 pages (`evals/runs/20261227-552-ends/`, not run yet). Count there how often "where they are now" comes with a new place that is entered, and read those. If it is rare, part 2 is not worth a gate.
- #515's branch changes `Arc.fs` and `World.fs`. Neither part here does.

## 7. Not in this design

- **An inside made before its place is.** The plan has a Fish Market that no page has made, and a page makes "Fish Market Alley" or "Cave Interior". Seen in many stories (`twins.fsx`), but most of these are alleys next to it. A rule for it would have to bind the plan's place, which is another change.
- **Going deeper.** From a cave's mouth to its inner chamber is a place of its own here.

## 8. Repeat it

`dotnet build src/RPGGen.Eval`, then in `spikes/inner-place-560/`: `count.fsx 20261224 <out>`, `lost.fsx rows`, `control.fsx`, `names.fsx`, `twins.fsx`.
