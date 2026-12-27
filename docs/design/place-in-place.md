# A place made inside a place (#560)

27 December. A count and one design, with its marks. **Nothing is built and no model was used.** Labels are by one reader, the author.

## 1. The fault

The storyteller's answer makes the inside or the edge of a known place as a new place, and the party goes in. For the log they have left the known one, so what waits there does not come.

**The worst page, `campaign-file-3`, page 6.** The party stands at Four Hundred Hall and goes through its doors. The answer makes "Four Hundred Hall Interior", and they stay 13 pages. Two events wait at the hall. So does Ivo Tamblyn: he stands alone at a hall that has "tiers of benches" in its own description, and the answer made a new person inside instead.

## 2. How often

**All saved runs since 24 December:** 13,253 different turn pages. On 284 the party enters a place that the page made (`count.fsx`; labels in `labels.tsv`).

| The new place is | Places | Pages in them | With an event of the plan waiting outside |
|---|---|---|---|
| **the inside** of the known one | 8 | 61 | 4 |
| **a spot or an edge** of it (a stall in the market, a nook on the beach) | 41 | 163 | 27 |
| **a stage of a stair or a way** (the landing halfway down the Deep Stair) | 30 | 214 | 20 |
| the known one by its own name; none since 24 December | 9 | 85 | 5 |
| **rightly its own** (a cave, a chapel up the steps, a guard room, another quay) | 196 | 964 | 71 |

So 79 of 284 are a part of the place that the party stood in.

**What was really lost.** Only since #469 does an event wait at its place and come nowhere else. 17 saved stories (580 pages) show that build at work:

- 12 places were entered as they were made, 9 of them an inside or a spot.
- At 6 of those 9 an event waited outside: **8 events. None came inside, 1 came later, 7 never came.** They are in 6 stories of 17.
- "Never" does not prove the cause: at 2 of the 6 places the party stayed for one page only, and at 2 for four. The two clear cases are the hall (13 pages, 2 events) and a landing at the Fish Market (16 pages, 1 event).

| Also lost | Seen |
|---|---|
| **Clues** laid at the outer place | at 36 of the 79 parts at least one waits that cannot be found inside |
| **People** | somebody stands at the outer place at 32 of the 79, and is not with the party for the rules |
| **Jobs** | none in these runs. `JobVisit.stay` (#334) already keeps a party at a job's place on its first page there; later pages are open |
| **The map** | one more spot for each |

**A second form:** the known place is next door. The party climbs into the chapel, and the answer makes "Shuttered Chapel Interior" beside the Shuttered Chapel that is on the map (`380-head-s1`; also a Ferryman's Hut).

## 3. The two ways

| | A link: "inside of" | No new place |
|---|---|---|
| What it needs | A new field on a place. Each rule that asks "is it here?" must know it: events, clues, jobs, people, things. The party's place is read on 214 lines in 76 files | The page's own order to make the place is dropped, and the party stays (or goes next door) |
| What works at once | only what is taught the link | events, clues, jobs, people, things, the map |
| What it loses | nothing | the inner place's look and description. The picture and the storyteller read the outer one's |
| If the judgement is wrong | small: the cave keeps its own page, and meets the beach's event | larger: the party is in the cave, and the log has them on the beach |

**My pick: no new place.** It is one change in one spot, and #368 does it already for a place made again by its own name. The loss of the look is mended by adding the inner description to the outer one ("Inside: ..."). The larger harm of a mistake is why part 2 below asks only where something waits, and has a strict mark.

## 4. The design

**Part 1, code, by names.** A new place whose name is a known place's name and one word for a part of it (interior, inside, entrance, doorway, threshold, edge) is that place, if the known one is here or next door. It goes beside `placeNamed` in `Decide.fs`.

- On 4,958 places that pages made since 8 December it speaks on 33, and I found none wrong, one in doubt (the inside of a "Customs House Side Door"; `names.fsx`). It catches 6 of the 8 insides above.
- A looser rule, with only some of the words, is wrong: "Cave Interior" for the Cave Mouth, "Chapel Interior" for the Chapel Alcove.
- A cellar, a parlour or an upstairs room is never touched: their words are not on the list.

**Part 2, one closed question, for what has a name of its own.** Asked when the party enters a new place joined to here, part 1 did not speak, and an event, an open job or a clue not yet found waits here.

- PART or OWN, in both orders: is the new place a part of this one (inside it, at its edge, or a few steps within it), or a place of its own? It is given both names, both descriptions and the way between them.
- Only a sure PART in both orders drops the new place. Anything else is as today.
- It would be asked on about 1 page in 100: 151 of the 284.

Part 2 is for the spots and the stages. **It is dropped if its marks fail, and part 1 stands without it.**

## 5. Marks, before any answer

**The set for part 2.** Wording and limit on the 284 above. The gate is 150 places drawn by hash from the 2,166 entered before 24 December, which I have not read; at most 2 of one pair of names, and no pair that is in the first set. Two blind readers, one after the other: PART, OWN or UNSURE. Where they differ it is UNSURE, which is told and not marked.

| | Mark | Needed |
|---|---|---|
| M1 | **Harm by names.** Part 1 speaks on a place that both readers call OWN, on the 33 | 0 |
| M2 | **Harm by the question.** OWN places called PART | at most 2 in 100 |
| M3 | **Help by the question.** PART places called PART | at least 60 in 100, and at least 25 PART places in the gate, or it is not measured |
| M4 | **It comes.** Played on from saved pages where an event waited and the party went into a part, 3 pages, 2 seeds: the event is told | reported for each page; more than on today's build |
| M5 | **The page and the log agree.** On M4's pages a reader finds the party sent out of the inside, or an outside told as the inside | no more than on today's build |
| M6 | Time of the question, p95 | 0.5 s |

- **M4 is small.** The saved pages that fit are the hall, the landing, the Stone Seats and the Jammed Cart. It can show that the event comes, not how often.
- If M2 or M3 fails there is no second gate.
- **GPU:** about 3 minutes for the question, and about 10 for M4.
- **Recordings:** no prompt or schema changes, so both should replay. To be checked.

## 6. With #552

#552 is about a page that tells a walk and writes no move. This is about a page that makes a place and enters it. The two never speak on the same answer. #552's question failed its gate, and its code is off its branch (`f87d279b0`), so there is no field to wait for.

Its record advises a new step: the storyteller fills in where the page ends (here, on the way, or a place near by). If that is built, the inside of a place must count as "here" in its words, and part 1 should run before it is read.

## 7. Not in this design

- **An inside made before its place is.** The plan has a Fish Market that no page has made, and a page makes "Fish Market Alley" or "Cave Interior". Seen in many stories (`twins.fsx`), but most of these are alleys next to it. A rule for it would have to bind the plan's place, which is another change.
- **Going deeper.** From a cave's mouth to its inner chamber is a place of its own here.

## 8. Repeat it

`dotnet build src/RPGGen.Eval`, then in `spikes/inner-place-560/`: `count.fsx 20261224 <out>`, `lost.fsx rows`, `names.fsx`, `twins.fsx`.
