# A place made inside a place (#560)

27 December. A count and one design, with its marks. **Part 1 is in play (section 4). Part 2 as first designed is off, because #552's field failed; its new design is in sections 9 to 12 and waits for a yes.** No model was used. Labels are by one reader, the author.

**In short:** about one new place in four is a part of the place that the party is already in. Code stops the plain ones by their names. For the rest no rule in code is clean, so part 2 is one closed question when a place is made.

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

**Part 2 as first designed. Off since #552's field failed; sections 9 to 12 replace it, and its marks below.**  #552 (at work, not committed) has the storyteller's answer say where the page ends: where they are now, one of the places near by, on the way, or elsewhere ("a place that is not in this list, or a new one"). It comes before the orders. When the answer says one place and an order makes another, #552 only notes it (`Apart`) and the order stands.

- **The rule:** the answer says "where they are now", and an order makes a new place and enters it. Then the place is not made, and the party stays.
- **The words:** the value for here would say that its inside, its edge and every spot in it are here too, and that a cellar, a cave or a room behind a door of its own is a new place.
- It costs no call and no time, and no second judge: the storyteller says it itself.
- The field is not asked in a fight, on a round page, or where no known place is near. There part 2 does nothing.

**Why this is not the same try again.** #552's first try, #435 and #384 each asked a separate closed question about a page already written, and missed their harm marks. This asks nothing. It acts only where one answer contradicts itself.

## 5. Marks, before any answer

**Part 1:** its tests, and a full read of what it speaks on in the next 200 story pages. No harm mark, since I have read the 33.

**Part 2 (off, see section 12).** Wording on the 284 above. The gate is 150 pages drawn by hash from the 2,166 entered before 24 December, which I have not read; at most 2 of one pair of names, and no pair of the first set. The storyteller answers each page again. Only pages whose new answer makes a place count. Two blind readers, one after the other, say PART, OWN or UNSURE of that place. Where they differ it is UNSURE, which is told and not marked.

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

## 6. With #552 (off: the field is not in play)

- **Part 1 is apart from it:** another file, and another fault (#552 is about a page that tells a walk and writes no move).
- **Part 2 waits for it.** It would change the same words and `PartyMove.ended`. If #552's marks fail, part 2 has nothing to read, and stops there.
- **Its wording is frozen for its own marks** (`EndsAt`, `docs/design/walk-stays.md` section 9 on its branch), so the new words for "here" come after its gate, as a change of their own.
- **First step of part 2, no GPU:** #552's gate saves the field and the orders of 180 pages (`evals/runs/20261227-552-ends/`, not run yet). Count there how often "where they are now" comes with a new place that is entered, and read those. If it is rare, part 2 is not worth a gate.
- #515's branch changes `Arc.fs` and `World.fs`. Neither part here does.

## 7. Not in this design

- **An inside made before its place is.** The plan has a Fish Market that no page has made, and a page makes "Fish Market Alley" or "Cave Interior". Seen in many stories (`twins.fsx`), but most of these are alleys next to it. A rule for it would have to bind the plan's place, which is another change.
- **Going deeper.** From a cave's mouth to its inner chamber is a place of its own here.

## 8. Repeat it

`dotnet build src/RPGGen.Eval`, then in `spikes/inner-place-560/`: `count.fsx 20261224 <out>`, `lost.fsx rows`, `control.fsx`, `names.fsx`, `twins.fsx`. For sections 9 to 12: `after.fsx 20261224 <out>`, `cost.fsx rows`, `rules.fsx`, `draw.fsx`; labels in `labels-after.tsv`.

## 9. Part 2 again: the count after part 1 (27 December, late)

#552's field named a wrong place on 18 of 180 pages, so nothing can be read from it. The rule of section 4, "part 2", is off.

**I know of no saved run with part 1 in its build.** It landed at 21:31. The runs do not store their build, but the branches that the later ones came from do not hold it. So I put today's rules over the saved pages (`after.fsx`). This count is wider than section 2's. It has the places that were made on one page and entered on a later one, it looks for the copy among all known places, and it has the runs of this evening.

**375 places since 24 December are still made and entered:**

| | Places | Pages in them | Longest stay |
|---|---|---|---|
| **a part** of a known place: a spot, an edge, an inside | 79 | 321 | 29 |
| **a thing or a person, made as a place** (a ledger, a guard, a crate, a creature) | 9 | 93 | 23 |
| a known place again, by another name | 6 | 34 | 18 |
| a stage of a stair, as in section 2 | 32 | 225 | 22 |
| rightly its own | 249 | | |

**It is much worse in long stories.** The 40 stories of 36 pages of 27 December:

- 46 of the 74 places entered are a part or a thing. The party is in one on **248 of 1,440 pages (17%)**, and in 26 of the 40 stories at least once.
- **32 of the 46 were entered by the map's button.** The page makes "Customs House Ledger" as a place and does not enter it. The map then has a button for it, the player-bot presses it, and the party is inside a book. All 9 things came about this way. The bot presses more than a person may, so 17% is not a forecast for a reader.
- In all other stories it is 48 places and 200 of 8,836 pages (2%), stages left out. Most of those stories are short.

**Not all of these are what a question should stop.** I first labelled "a part" loosely. By the three meanings of section 11 the 94 copies are:

| | Places | Pages in them |
|---|---|---|
| **a spot, an edge or an inside** | 59 | 241 |
| **a thing or a person** | 9 | 93 |
| its own after all: an alley, a hut | 6 | 50 |
| unsure: under the piers, a landing at the market | 10 | 38 |
| a copy of a place that it is not joined to | 10 | 26 |

- **So the question can mend at most 68 of the 94.** In the 36-page stories that is 34 places and 192 of 1,440 pages (13%).
- **The ten pages of #515's last run are not among them.** The party goes into a small building at the top of a slope, and a building is a place of its own here. To call it a part would also call the chapel by the steps a part. A campaign file could name such parts itself ("this building is at this place"), and code would then know. That is #515's to decide.

**What it costs, at the 34 places in the 36-page stories:**

| Left at the known place when the party went in | At how many of the 34 |
|---|---|
| Somebody, who is then "not here" for the rules | 18 |
| A thing | 11 |
| A clue | 9 |
| Things found in the copy and left there | 13 |

**Events: few.** Only stories where an event waits at its place can tell. There, 16 of the 34 places; at 7 of them 9 events waited. None came inside, 4 came later, 5 never. With the party at the right place about half of such waits are met (section 2), so a question that stops half of the copies would bring back two or so. **Part 2 is not a cure for lost events.** Its gain is people, things, and a map without a ledger on it.

## 10. No rule in code is clean

`rules.fsx`, on the 375:

| A place is not made if | Right | Wrong (its own) |
|---|---|---|
| its name begins with the known place's name | 9 | 2 (a cellar, a parlour), and it finds only one in ten |
| its text names the known place | 13 | 4 |
| the known place's text has a word of its name | 18 | 126 |
| a thing or a person in the state has its name | 0 | 0 |

"Right" here is the looser label. **One rule is clean the other way:** when the known place's text has every word of the new name (a beach whose text tells of the cave mouth), the new place is its own, on 62 of 62. It was found on these pages, so they do not test it.

## 11. The question

When the storyteller's answer makes a place, before the order is carried out:

> The party is at {X}: {its description}
> New in the story: {Y}: {its description}. The way there: {way}.
> What happened: {beat}
> What is {Y}?
> SAME: a spot in {X}, at its edge, or its inside. Someone who stands there is still at {X}.
> THING: a thing, a creature or a person, and not a place.
> OTHER: a place of its own. Another building, a room or cellar behind a door, a cave, an alley, a stair, another shore.

- **SAME and THING together at 0.90 in both orders:** the place is not made, and the party stays. In any doubt it is made, as today.
- **Asked only when the new place is joined to where the party is**, as #182's question does. Then "the party is at {X}" and "the party stays" are true. 90 of the 94 were joined so. The copies of a place that it is not joined to are not found.
- **Not asked when {X}'s text has every word of the new name** (section 10).
- **Asked for places that are not entered too**, since the map's button makes most of the trouble. It comes before #182's questions, so those have fewer false places to ask about.
- **Not asked:** for a road that code makes, a place that the plan has by that name, a place part 1 stops, or in a fight.
- **What is lost:** the spot has no button and no picture of its own. The player can still go there in words. A thing that was made only as a place is not in the state until a page makes it as a thing.
- **Cost:** about one page in 17 (86 places on 1,440 pages), two short calls, about 0.3 s there. The storyteller's prompt does not change. A recording that makes a place needs its new calls, so both are probably recorded again if it lands.
- The three answer words must be in `AnswerWords.fs` first.

**Why this is not the failed question again.** #384, #435 and #552 asked where the party is, and a page seldom says. This asks what two written descriptions are to each other. The page need not say where anybody stands. That is a reason to try it, not a proof.

## 12. Marks, before any answer

**The sets.** For wording: the 375, which I have read; two rounds at most. For the gate: 240 places drawn by hash from pages before 24 December (`draw.fsx`, keys in `gate-keys.tsv`): 160 entered, 80 not, 218 pairs of names, none a pair of the first set. The 310 whose names I had seen in a list are left out, and I have read none of these pages. The first draw was made before I took those out; this is the second, by the same hash. They are from older and mostly shorter stories, so they hold few map buttons.

**First, with no GPU:** two blind readers, one after the other, say SAME, THING, OTHER or UNSURE of each. A landing or other stage of a stair is called STAGE, told and not marked. **Stop here** if they agree on fewer than 85 in 100, or if they find fewer than 25 SAME and THING.

| | Mark | Needed |
|---|---|---|
| Q1 | **Harm.** Both readers say OTHER, and the place is not made | at most 2 in 100, and at most 2 in 100 of the entered ones alone |
| Q2 | **Help.** Both say SAME or THING, and it is not made | at least 50 in 100 |
| Q3 | Time | at most 0.4 s at p95, in play mode |

If Q1 or Q2 fails there is no second gate, and part 2 is closed. Part 1 stands.

**Only if all pass, played stories:** four of 36 pages on each build, the same seeds. Marks: no failed turn; no more repaired pages than 2 over today's; a reader finds no page more than today's where the log has the party outside a place that is its own. Told, not marked: pages in copies (about 24 of 144 expected on today's build), and events. Four stories are too few to show that more events come.

**GPU:** wording 2 x 2 minutes and the gate 1.5, so about 6 minutes with loading (from #502's 437 pages with two questions in 207 s). If it lands, both recordings come on top. The played part is asked for separately.

**My advice:** let the two readers read first. That costs no GPU, and it can end this. If they agree and find enough, ask the question, for the map and the people. If only events matter, close part 2 now.

## 13. Readers, wording, and what is frozen (28 December)

**The readers** (`reader.md`, `gate-labels.tsv`) agree on 231 of 240 (96%; 85 needed): 133 OTHER, 55 SAME, 9 THING, 32 STAGE, 2 UNSURE. So there are 64 copies (25 needed). Both are models of one kind.

**Wording, on the 375 that I had read** (eval mode; "own" is my label from before the question had its meanings):

| | Copies stopped, of 68 | Own places stopped, of 255 (entered: of 194) | GPU |
|---|---|---|---|
| Round 1, as in section 11 | 28 (41%) | 6 (3), four of them boats | 74 s |
| **Round 2: a nook, a corner, a stall and a wall are SAME; a boat to go aboard is OTHER** | 41 (60%) | 5 (5): a hidden clearing, two hollows, a ledge, a rush of shadow | 77 s |

**Frozen before the gate:** round 2's words (`ask.fsx`), 0.90 in both orders, and what is not asked (section 11). Asked once. A place that is not asked about counts as made. The marks in numbers: Q1, at most 2 of the 133, and at most 1 of the 97 entered; Q2, at least 32 of the 64.

## 14. The gate (28 December): Q1 missed by one place

Asked once, 217 of 240 places, 55 s.

| | Needed | Came out | |
|---|---|---|---|
| Q1. Its own place, not made | at most 2 of 133 | 2 | met |
| Q1. The same, entered on that page | at most 1 of 97 | **2** | **missed** |
| Q2. Copies not made | at least 32 of 64 | 35 (27 of 55 SAME, 8 of 9 THING) | met |
| Q3. Time at p95 | 0.4 s, in play mode | 0.35 s, in eval mode | not measured as written |

The two are shelters: a nook under a bridge a walk away from the steps, and a hollow below the trees that the party had been up in. By section 12 the question as designed is closed, and I do not move the mark.

**Where the harm is.** All of it is on places that the party enters on the page that makes them:

| Own places not made, and copies not made | Entered at once | Not entered |
|---|---|---|
| The 375 I had read: own | 5 of 194 | **0 of 61** |
| copies | 19 of 35 | 22 of 33 |
| The gate: own | 2 of 97 | **0 of 36** |
| copies | 21 of 37 | 14 of 27 |

**A smaller use: ask only about a place that the party does not enter now.** That is the road by the map's button. I saw this split after the answers, so it is not a passed gate. For it speaks that the split was there in the first set too. Round 1's words did stop 3 boats there.

**26 places from tonight's runs** (785 pages, 13 runs, `fresh.fsx`), labelled by me before any answer, 6 s:

| | Stopped by the question | Stopped by the word list (`Slug.isThing`) |
|---|---|---|
| 11 of their own | 0 | 0 |
| 6 spots | 4 | 0 |
| 3 things or people: children, a drowned creature, footprints | 2 | **0** |

**The word list does not carry over.** It found 42 on the places it was chosen from, and none of the three new ones.

**What the smaller use would mend** in the 40 stories of 36 pages: 17 of the 34 copies, and 126 of the 192 pages in them. The question on all places would mend 20 and 136 pages. These are the places that the wording was made on.

**GPU:** 212 s of questions in all (74, 77, 55, 6), of the 8 minutes allowed.

**Advice:** build the smaller use, take the word list out, and play it before it lands: four long stories on each build, with section 12's marks. No code for the question is written.

## 15. The smaller use, and its marks (28 December, before any answer)

The coordinator chose section 14's advice: the word list is out (`Slug.isThing`), and the question is asked only of a place that the party does not go into on that page.

**In the code.** `PartOf.asked` (Core) says when: a new place joined to where the party is, on a page that moves nobody of the party, not in a fight, not told of in the known place's text, not already there, not planned. `Settle.partCheck` asks, last of the side questions, on the first answer and on a repair alike. SAME and THING together at 0.9 in both orders: the place is not made (`partdropped`). The words are section 13's: all 994 questions of the two sets, written by the spike and by the engine, are the same byte for byte. Both recordings replay unchanged.

**What hangs on a dropped place: nothing stands in it.** The orders name existing places only (the schema lists them), so nothing in the same answer can be put in a place that it makes. On about 2,390 saved places not gone into (`hangs.fsx`), no page that kept the party where it was put a person or a thing in the new place. Four facts and one tag name it in free words ("cargo-destination: the warehouse"); such words would stay, and point at a place that is not there.

**Why a gate of its own.** I saw the split by entered or not after the answers. And stories cannot measure harm: the six stories to compare with make 8 such places in 216 pages, so four new ones will ask about five times.

**The gate:** 240 places not gone into, from pages before 24 December, one for each pair of names, no pair of the first gate, not read by me (`draw.fsx later`, `gate-later-keys.tsv`). Two blind readers with the same brief, before any answer. Asked once.

| | Mark |
|---|---|
| L0. The readers | agree on at least 85 in 100; at least 50 both OTHER, at least 40 both SAME or THING |
| L1. Harm: both say OTHER, and it is stopped | at most 2 in 100 |
| L2. Help: both say SAME or THING, and it is stopped | at least 50 in 100 |

If L1 or L2 fails, no stories are played and part 2 is closed.

**The stories:** `event-469-bell` and `event-469-compass`, seeds 1 and 2, 36 pages each, Normal, eval mode. To compare: the rehearsal's six stories of the same two (seeds 1 to 3, `20261228-*-play-28-event-*`). Two blind readers label every place asked about, dropped or kept, mixed with the 8 of the other build.

| | Mark |
|---|---|
| S1. Real places stopped | none that both readers call OTHER |
| S2. Copies left | at most half of those asked about that both call SAME or THING. With fewer than 4 of them: told, not judged |
| S3. Time | at most 0.4 s at p95 for a page that asks (eval mode; play mode is not measured) |
| S4. Repairs | none for an order that names a dropped place |

Told, not judged: pages repaired and pages with a refused order (5 and 3 of 216 in the other build), pages spent in copies, and what becomes of a dropped creature or thing. These stories can show harm in play. They cannot show that it is under 2 in 100; the gate does that.

**The gate's result** (asked once, 218 of 240, 56 s; the cards hold the text that play sends: a card made from a played page is the question of that page word for word): **passed.** L0: the readers agree on 237 of 240 (99%), 134 OTHER, 83 copies (61 SAME, 22 THING). L1: 2 of 134 stopped (1.5%): a hollow by the mouth of a cave, a shack a few paces from a pier. L2: 42 of 83 (50.6%; 42 needed): 27 SAME, 15 THING. The help mark is met with none to spare. The readers are two of one model, so their 99% is not two people's.

**The stories' result** (28 December, code of `c7950f6c4`, runs `20261228-*-560-part-*`, 144 pages): **no harm on two askings, and no gain shown.** The question was put on 2 of 144 pages. The case for it rests on the gate, not on these stories.

| | Mark | Result |
|---|---|---|
| S1. Real places stopped | none | none. One place was dropped, the muck at the foot of the steps: both readers say STAGE |
| S2. Copies left | at most half | not judged: neither of the two asked about is SAME or THING to the readers |
| S3. Time on a page that asks | 0.4 s | 0.25 s and 0.13 s |
| S4. Repairs for a dropped place | none | none. No repaired page asked the question |

The other place, a gondola, was made (both readers: OTHER). The two readers agree on all ten cards.

**The same question on the other build's 8 places** (asked afterwards, 2 s; not a mark): it stops 3 of the 4 that both readers call SAME or THING, and none of the 4 real ones. One of the three is a drowned creature that was made as a place: the party was "in" it for 8 pages.

**Told:** 7 of 144 pages repaired and 4 with a refused order (5 and 3 of 216 in the other build). The causes are other things: people made twice, a tool, XP. The two builds also differ in the fight rules and in the words for the plan and the notebook, so this is no measure of the question.

**What it does not cure.** A copy that the party goes into on the page that makes it is not asked about. It came in these stories too: two pages after the muck was dropped, the page made "a stretch of the marble steps" by another name, took the party there, and they stayed for 17 of the 36 pages. Both readers say SAME.

| Pages spent in a copy (both readers) | Gone into on the page that made it | Later |
|---|---|---|
| New build, 144 pages | **17** (12%) | 0 |
| Other build, 216 pages | 0 (and 9 in an alley that the readers split on) | 8 (4%) |

So the share of pages in copies did not fall in these stories: what is left is the kind that is not asked about. On that kind the first gate missed its harm mark, so it stays open.

**Not measured:** a dropped creature or thing in play. None came, so we do not know if the story then makes it as what it is.

**GPU:** 37 minutes, of the 40 allowed.

## 16. A place gone into at once: what waits outside comes to the party there (30 December)

**The trouble.** A copy that the party goes into on the page that makes it is still made (section 15). The harm is not the second place on the map. It is the event of the plan: it waits at the first place, and the party stands one door away from it. In a story of 205 pages the last event of act 1 waited so for more than 130 pages.

**The count** (`spikes/part-events-560/cards.fsx`, no model). Runs of 27 to 29 December: 714 stories, 14,507 pages. The party stood 946 pages in 148 places that a page had made out of one where an event of the act waited. 197 events waited there, and 25 of them came before the story's end. Runs of 20 to 26 December: 366 places, 1,773 pages; 24 of 571 events came.

**The design.** Nothing is dropped. The place is made and entered as now. Behind the picture, where the plot step already asks two things about each new place, it asks one more: is this place a part of the one where the event waits? The answer is kept (`PartJudged`). When it is yes, an event that waits at the whole place can come to the party in its part.

- It is asked only when an event of the act waits there, and once for two places. The party's place must be made out of that place or out of a part of it, or have its name in its own name. A copy by the very same name is asked about too: two bridges may have one name.
- Not sure (under 0.9 in one of the two orders) is no, as today.
- A wrong yes lets an event come one door too early. A wrong no is what happens now. So a miss costs nothing new, and this can do what the question of section 11 could not.
- A person whom the event needs, who is at the whole place or in another part of it and can walk, comes in with the event: the Resolver is asked to move them first, and else the log moves them on the page that tells it. While a needed thing is at the whole place, or a needed person who cannot walk, is tied, or is Hostile, the event does not come to the part, and the party can be told the way there as before. (First every needed person held the event. That was wrong: the story of 205 pages would still have waited. With the rule as it is now, 28 of the 197 events of the count wait for a person who is somewhere else.) Clues at a place are not changed: nobody has counted them.

**Marks, written before any answer.** The 144 places of 27 to 29 December are for the wording (`labels-tune.tsv`, by me, from the texts: 83 in, 9 not sure, 52 away). For the test, 80 places of 20 to 26 December are drawn by chance, and a reader who has not seen this design labels them. They are asked once.

| Mark on the 80 | Good when |
|---|---|
| Of the places the reader calls AWAY, a yes | 10% or less |
| Of the places the reader calls IN, a yes | 60% or more |
| Then, played on from saved pages with the party in such a place: events that come, new build against the build without it | more, and a reader finds no page that the event breaks more often than in the other build |

**The wording, on the 144** (`wordings.fsx`; a yes is 0.9 or more in both orders). The first wording failed: it gave both places' texts, and the text of the main place tells of its neighbours, so the model called the chapel by the steps a part of the steps. Without that text the question is right.

| Wording | IN, yes | AWAY, yes |
|---|---|---|
| The first: "Is B a part of A?", both texts | 81 of 83 | 20 of 52 |
| The same, with its neighbours named in the no | 80 of 83 | 14 of 52 |
| "Are they still at A?", both texts | 80 of 83 | 18 of 52 |
| **"Are they still at A?", without A's text** | **69 of 83** | **2 of 52** |
| "Can they see a small thing held up at A?" | 26 of 83 | 1 of 52 |
| "Have they left A?" | 36 of 83 | 0 of 52 |
| "Does B need its own mark on the map?" | 9 of 83 | 1 of 52 |

The fourth is in the build, picked on these places. The 80 are the test.

**The 80 held-out places, asked once.** The first mark is missed by one place.

| Mark | Result | |
|---|---|---|
| Of the places called AWAY, a yes: 10% or less | 4 of 39 (10.3%) | **missed** |
| Of the places called IN, a yes: 60% or more | 23 of 34 (68%) | met |

The four: a side room of the next hall, a fissure at the foot of a cliff, a storage shed at the market, and an altar that belongs to the chapel by the steps. Each is one door or a few steps away. The places called not sure got no yes. No bar was changed: 0.95 gives the same four.

**Played on.** Twelve saved stories with the party in such a place, five pages each, one run of each build.

| | Without the change | With it |
|---|---|---|
| Events that came in a part | 0 | 8 |
| All events that came | 3 | 11 |
| Event pages, and head's page at the same place in the story, with a break for a blind reader | 4 of 13 (1 bad) | 2 of 16 (0 bad) |

The run with the change was made twice: once before a needed person could come in (5 events, all in a part) and once after (the table). The reader had the event pages of both. The third mark is met. It is one run of each, so read it as a direction and not as a size.

The story of 205 pages, played on once from page 30 with the change: act 1 ended on page 31. As it was played, it ended after page 160. But the page was not given the event. The plot step, which now looks there, read it as told already, against a wording that the reviser had just made and that is more a description than an event. The person whom the event needs stayed in the log at the first place, while the page had one of the same name in the part. So the wait is gone, and the event was not told well. In a story saved before the change, a party that is already two places deep is not asked about, because nobody judged the first place.

An event that can only happen in the open waits while the party is inside, as before.

**A person who comes in with the event: tested, never seen in play.** The table was made before a second reader of the code found seven faults in this part, and before v2 was merged. Four are mended and tested: a hidden person is seen, who comes in is read from the world before the page, a person in another part of the place counts, and a Hostile one holds the event. Two are mended in part: a held person holds the event only when a condition or a tag says so, and the Resolver is asked to move them before their other acts, which no page has shown. The seventh is not mended: when a page tells an event that it was not given, a needed person who is one door away is not moved. That is what happened in the story above. Nobody has read these mends afresh.

Then 36 saved places with such a person near were played on (12 for three pages, 24 for two), and the four nearest three times more for five pages (runs `20261230-203028-560-comes`, `-comes2`, `-comes3`; only the first twelve cases are kept, in `comes-560`). In no page did a person come in by the event's note. Most of the 24 places were judged another place. Where the place was a part, the story often had the person beside the party before the event was due, and other steps moved them in the log. So this rule is a net, and only tests have checked it.

**What the two readers left open, counted (#615, 30 December, no model). Nothing more is built.**

- *An event read off a page, its person elsewhere in the log.* Before 28 December this was common. Since then somebody whom a page has with the heroes is asked about after each page (`log-behind.md`). In the runs after that, a living person whom an event needed was named on its page 51 times, and the log had them elsewhere in 5. Read: in 3 the log was right (one page tells only of their cart), one is Hostile and stays out on purpose, and one is the story of 205 pages, where two people have one name and code cannot say which is meant.
- *Somebody held or unconscious, with no mark in the log.* Of 77 waiting events with such a person near, none has a captive. Two have somebody who lies unconscious: the party comes upon them, so the log is right to have them together.
- *A telling at the whole place that is not read again in the part.* After each page at the whole place the plot step has asked already, about the first event that waits there. The blind reader found nothing told twice on 16 event pages.

**An event reworded into a description (#616).** 5,755 saved stories have 2,525 reworded events, 1,419 different ones; two readers labelled the 676 that were really changed. 11 took the scene out ("X is a cold residue. Wants: ..."), and one act ended on such a line. All 11 were asked for because the story drifted or a front was full, and the reviser is asked for neither any more (#339, #592). For the reasons that are left (a lost event, a dead villain, the end of an act) it is 0 of 197, 23 of them really changed. So no check is built. The build that showed it was older than #592.
