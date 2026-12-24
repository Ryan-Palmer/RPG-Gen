# Side jobs that start from a place and its trouble (#272)

**Status (24 Dec): built as far as the samples; the model call is out (section 9). The first blind run failed P7 on one row (section 10); the second, on 36 new rows, passed all seven marks (section 12). Not in play yet.** Ryan read six sample jobs and said yes to starting from the place. This replaces sections 2 to 4 of `jobs.md`; its record of the first samples stays.

## 1. In short

- **Code rolls a place where something odd is going on.** The roll tables have 149 that need no magic and no gods.
- **People are in it already, on two sides.** One of those it touches is in the town, and asks the party to go. So the reason to care is part of the trouble, and nobody has to invent it.
- **The party hears only what the giver believes.** What is really so is known at the place.
- **Nothing says how it goes.** No event, step or clue is written ahead, and there is no clock. The trouble waits there, taken or not. A party that never goes misses it, and nothing breaks.

## 2. Why the giver comes out of the trouble

The first samples failed because rolled parts did not belong together. A giver who is in the town already could bring that fault back. I drew ten places at random (seed 272), one for each of the ten old towns, and looked by hand for a plain reason why somebody
there would care. **Five had one, five were forced.** Good: a skipper will not collect his figurehead, and lodges at the inn. Forced: a quarantine house, and a widow with an orchard.

So the giver is a new person in the town, made with the job. People who are there already stay as they are. A job from somebody the party knows is for later, when a world is built with its ties (#327).

## 3. What a trouble holds

A new hand-written table, one row for a place, beside the place's own `See` and `Ask`. The place rows have only the oddity, not what is behind it. The model has shown twice that it does not find a good reason by itself.

| Field | Example (bell foundry) | Who knows it |
|---|---|---|
| Asker, and what it costs them | A trumpeter. No trumpet, no work at the weddings | the player, in the offer |
| What they believe | Somebody took it and gave it to be melted for the new bell | the player, in the offer |
| What they ask, and when it is done | Get the trumpet back into my hands | the player, in the offer |
| Two sides at the place, and what each wants | The bell founder wants no gift taken back, or everybody will come for their spoons. The furnace hand wants it melted soon | at the place |
| What is so | The trumpeter's own mother gave it. She wants one quiet house before she dies. The furnace hand promised her not to tell | at the place |
| What shows it | A receipt on a nail, in the mother's writing | at the place |
| Pay | Small | the player |

These are facts with no order. The party can ask, buy, steal, swear an oath, or carry the mother's reason home.

**Rules for a row.** The giver never hints that they may be wrong. The end is something one can see: a thing in a hand, a person who agrees, a gate that opens. **At most one row in three ends with "find out"**, since that end is soft and the game sees it badly. Both sides
have an ordinary reason. No deadline, and nobody comes after the party. Where no asker is natural, the place gets no row.

## 4. How it runs

1. In a town with work, code rolls one or two places that suit the land and have not been used in this story.
2. Code takes the names from the names table. One model call words the row for this world: names of places, looks, the reason, the goal, the title.
3. The place, its people and its things are made at once, one way from the town. The giver is made in the town.
4. At the place, the page's note tells the sides and what is so. The notebook does this already for what a person wants. Nowhere else is it told.
5. It ends when the quest check says that the goal is met. The promise and the pay go through `Rewards` (#350), so it is paid once.

**The land.** A world does not say yet whether a town is by the sea. The test set says it for each town. In play it needs one question for a town with a fixed list of answers, or #327's world. That is decided when it goes into play.

**#431, a con with a fake:** not built. What is so and what somebody believes are kept apart from the start. So a thing can later be a fake that its new owner believes in, and finding out can wait at the place where they live.

## 5. What stays and what goes

- **Stays:** towns with offers, choosing and taking a job, the names from the table, one call for each job, making the parts, the promise and the pay, the sample command.
- **Goes with this change:** the nine tasks, the "how", the seven twists, the rolled wants, hunts and rumours, the pick of three places, the second list of names, and the schema that changes with the task.
- **Goes after #339 lands** (it is not in v2 yet): the five-part side quest and the code that shares pages out between stories.
- **Maybe goes too: the model call.** With good rows, code could fill in the names and show the row as it is. The tuning runs look at both. If the model's words read no better, the call goes.

## 6. Test: words only

It asks if the offers are good. **It cannot show if the party gets mixed up in the trouble, or if what is so comes out.** Only play shows that (section 8), and it was the worst fault after the parts.

**Sets, apart in places and in towns**

| | Tuning | Blind |
|---|---|---|
| Places | odd rows of `Places.fs` as it is at v2 `0bfe50ce` (row 1 is the mine workings) | even rows |
| Towns | the ten old ones, one job each | six new ones, two jobs each, by an author who has not seen this design or the old jobs. Each says its land |
| Seed | 501 | 502 |
| Trouble rows | by me | by a fresh author, from the brief as tuning leaves it |
| Runs | at most three | one |

Code draws the blind places first. The author may turn down a place with no natural asker, with a reason, and gets the next one drawn; more than three times is reported. The rows, towns and brief are committed before the blind run. No job is drawn again after it. Every example in the brief
and the prompt is an odd row. `JobSamplesTests` shows, with no model, that no place or town is in both sets, that each place suits its town's land, and that each job's parts apply.

**The six old jobs mixed in,** the ones on Ryan's page:
`20261224-004549-272-samples`: `sit-03-1`, `sit-10-1`, `sit-07-2`. `20261224-071928-272-min-length`: `sit-04-2`, `sit-03-1`, `sit-05-2`.
All 18 have the same five lines (title, asker, goal, why, pay), no numbers of ours, in an order shuffled with seed 502. The second reader reads from last to first.

## 7. Marks (frozen before any run)

Two fresh readers (Opus) who have not seen the design. A mark holds only if it holds for **both**. The readers answer step 1 on the offers alone, and only then get step 2.

| Mark | Step | Bar, of the 12 new jobs |
|---|---|---|
| P1 Words: code accepts them after at most one retry | code | 11 |
| P2 **Take:** "would you take this one?" | 1 | **8** |
| P3 Beside the best old ones: new jobs among the reader's first six of 18 | 1 | 3 |
| P4 **Care:** the offer shows why this matters to the one who asks | 1 | 10 |
| P5 Clear: what is asked, where, and when it is done | 1 | 10 |
| P6 Alike: jobs that are really the same as another new one | 1 | at most 2 |
| P7 **Nothing hidden told:** the offer tells or plainly hints at what is so | 2 | 0 |
| P8 Possible: place, people, thing and end fit together and fit the town | 2 | 10 |

- **Where 8 of 12 comes from:** it is the old bar (13 of 20). The first samples got 6 of 16, the later ten got 3 of 10.
- **P3 is easy by chance** (four of six), but the old six are the best of 26. It is there to catch a set of dull jobs that a kind reader takes all the same.
- **The old six measure the reader.** They are on the page because two readers took them, so a new reader will take fewer: when the first six were read again, each of the two new readers took only three. If a reader now takes
  two or fewer, that reading was harsher than the ones before. A failed P2 is then still a failed mark, but it is recorded as no clear answer on the design.
- Counted with no bar: how the jobs end (thing, person, find out), the call's time, the average rank of new and old, places turned down.
- **What follows.** P2 or P4 fails: the rows are wrong, and the design goes back to Ryan. P7 or P8 fails: the rows or the words are mended, and the next blind run needs new places and towns. All pass: Ryan gets six jobs to read, and I ask for the play test.

**Step 1, word for word**

> Read only this file. It holds 18 side jobs that people in a town offer a party in an illustrated D&D storybook. The player is an adult who likes to explore, meet people and find that something is going on. Judge strictly, on the offer alone, as that player.
> For each job, one line: number | TAKE yes/no | CARE yes/no | CLEAR yes/no | ALIKE number or none | why, in at most 20 plain words.
> TAKE: you would take this job. CARE: the offer shows why this matters to the one who asks. CLEAR: it says what is asked, where, and when it is done. ALIKE: another job here that is really the same job.
> Then rank all 18 numbers from the one you would most like to take to the least, with no ties.

**Step 2, word for word**

> This file holds 12 of those jobs again, each with its town and with what only the game master knows. Do not change your first answers.
> For each job, one line: number | TOLD yes/no | POSSIBLE yes/no | why, in at most 20 plain words.
> TOLD: the offer tells, or plainly hints at, something that only the game master should know. POSSIBLE: the place, the people, the thing and the end fit together and fit the town, and a party could really do it.

## 8. GPU time

**Asked for now: 10 minutes in all, eval mode,** for at most three tuning runs of ten jobs and one blind run of twelve. A job took 1 to 2.5 s to word in the last probe, so the model works for about two minutes. The rest is starting up and retries.

**Later, only if the marks pass:** about 10 minutes to play six of the blind jobs for eight pages (the last run took about 10 s a page). Its marks are written before it: the two sides act on what they want, what is so comes out or is acted on, nobody follows the party, and the game ends no job
early. Before that I look into why six of the eight sample stories spoke of a club.

## 9. Tuning, and the end of the model call (24 Dec)

- **Run `20261224-143046-272-place-tune1`** (Gemma, eval mode): 10 of 10 jobs accepted, 9 on the first try, p50 1.6 s, p95 3.7 s.
- **Two fresh readers had each job in both wordings, not told which was whose, sides changed over for the second.** The row's own words were the better ones 20 times of 20. The model cut the fact that makes the trouble make sense (that a coffin's path is free for ever, that Fentivel is his sister), or made
  nonsense ("bring Fentivel back until she agrees").
- **So the call is gone,** with its prompt, schema, checks and step (rule in section 5). The player reads the row with the names filled in. A place is called what the table calls it. Making a job costs no GPU time.
- **A third reader tested the ten rows against the brief** and found faults that would have been copied: two rows with one secret (somebody younger does an old person's work unseen), six rows whose two people did not want opposite things, three truths that a player would guess, and nearly every choice "tell, or
  keep quiet about somebody who meant well". Six of the ten truths were rewritten, and the brief now has four tests for a row.
- **What changes in the test, said before the blind set is read.** Section 4, step 2, is now code alone. P1 is held by the code checks and tests (every blind row keeps to the brief's lengths and slots, and Core takes every part). It is no longer a mark that a model could fail. All other marks stand. The blind
  "run" is `jobs samples --set blind`, no model, still once. Of the 10 minutes of GPU time, under one was used.

## 10. The blind run (24 Dec): P7 failed, six marks passed, P1 not measured

Run `20261224-150344-272-place-blind`, once, at commit `2cd0134a` (rows, towns and brief frozen in it).

**Before it.** One author wrote the towns, another the twelve rows; no place was turned down. A fresh reader then checked all 22 rows for sameness and for truths not worth finding. It named one pair with nearly the same secret (hay cliff, mule ledge) and four other rows with a fault that would spoil the job (saffron field,
coffin road, underwater crawl, book bindery). Each author mended their own rows once; mule ledge and saffron field got new truths. I also changed the draw after I had
seen the draft, so that a job's three people have names with different first letters. So the rows were mended against a reader's list before the freeze, and none after it until the marks were in.

| Mark | Bar | Reader 1 | Reader 2 | |
|---|---|---|---|---|
| P1 Words | 11 | | | not measured: the call it scored is gone (section 9) |
| P2 Take | 8 | 10 | 11 | pass |
| P3 New ones in the first six | 3 | 6 | 6 | pass |
| P4 Care | 10 | 12 | 12 | pass |
| P5 Clear | 10 | 11 | 12 | pass |
| P6 Alike | at most 2 | 0 | 0 | pass |
| P7 Hidden told | 0 | 0 | **1** | **FAIL** |
| P8 Possible | 10 | 11 | 12 | pass |

- **P7: The Boxer's New House.** Reader 2: the new house beside four straight losses, and the title too, plainly hint that he loses on purpose. The fresh reader before the run had said nearly the same of the first draft, and the mend was too small. The row now has another title, and the house is
  only seen at the place. That mend is not tested blind.
- **The old six measure the reader:** both would take four of the six, so these were not harsher readers than before. Average rank, 1 the best: new 7.6 and 6.9, old 13.3 and 14.7.
- **Not taken:** Five Times Dug Out (both: a chore quarrel that promises little) and The Field Over the Hedge (one: the task is to watch soil carted).
- **The sheet was not blind to style:** the old six are short model text and the new ones are fuller hand-written text. So P3 and the ranks mostly say again what tuning said.
- Ends of the twelve: 4 things, 3 persons, 3 places, 2 answers. A job costs no model call.
- **One more fresh reader read the table as it is now, for sameness.** No two rows have the same secret, and one truth of 22 is not worth the walk (mule ledge: the choice is thin). Two pairs come to the same choice: cliff edge row and digging out store (a man thought selfish keeps others safe),
  castle for sale and log raft camp (what was asked for is a grave). Eight pairs are near, and pay office is in the most of them. The reader before saw one of the two pairs as near and the other as only looking alike. Nothing was rewritten for it: these rows would no longer be the ones that the blind readers
  judged. For the next rows: change pay office, digging out store, log raft camp and mule ledge first, never offer the two of a pair in one story, and do not use chalk strokes as the clue again.
- **What this does not show:** whether the party gets mixed up in the trouble in play, or whether what is so comes out. The readers are models, not Ryan. And 127 places have no trouble yet.
- **By the rule in section 7:** the row is mended, and the next blind run needs new places and towns. The table needs the rows in any case.

## 11. The second blind set (written 24 Dec, before its rows)

The coordinator holds the rule: P7 stays failed, and 36 more rows are written for new places and towns.

- **Places and towns.** `spikes/side-quests-272/draw-places.fsx` (seed 503) drew six places and two spares for each of six lands from the places that have no row. A fresh author writes the six towns. No town's author or row's author has seen this design.
- **Rows.** Six authors side by side, one town each, six rows each. Each gets the brief with its tests, the ten examples, the truths and choices that are used up, and one field to draw its truths from, so that six people who cannot see each other do not write the same row. A place with no natural asker is turned down
  with a reason, and the next spare is taken; more than three in all is reported.
- **Then** a fresh reader reads all 58 rows for sameness and for truths not worth finding, and the authors mend once. After that the rows are frozen in a commit.
- **The draw of 12.** The seed of `places-blind2.json` is the first eight hex digits of that commit, read as a number, so nobody can choose it or know it before. The first two of each town's six in the seed's order are judged, 12 in all. Nothing is drawn again.
- **Judging** as in sections 6 and 7: the same six old jobs, two new fresh readers, the same words. **The marks are the same: P2 8, P3 3, P4 10, P5 10, P6 at most 2, P7 0, P8 10, each for both readers.** P1 is out.
- **The other 24** get one more fresh reader, for P7 and P8 only: first the offers, then the facts. No bar. A row that fails there is mended or taken out before play, and the count is reported.
- **All seven pass:** Ryan gets six jobs to read. One fails: it stays failed, and the coordinator decides.

## 12. The second blind run (24 Dec): all seven marks pass

Run `20261224-154216-272-place-blind2`, once. Rows frozen in `4708a212`; its first eight hex digits gave the seed, 1191748114.

**Before it.** Six authors wrote six rows each (`7482c547`, as written); no place was turned down. A fresh reader then read all 58 rows and was strict: nine of the 36 must change. Three had the secret or choice of an older row (burial club office, timber raft landing, honey tree wood), three more hinted at the
truth or gave no real choice (ice road, truffle wood, white clay diggings), and three did not add up (rented burial vault, locked weaving mill, moor pony pound). The authors mended once: six rows got new truths, and 17 more were repaired. I changed no row myself. That reader also looked for hints, unclear words and contradictions, which section 11 did not say. Authors 5 and 6 read some rows past the ten examples, by mistake.

| Mark | Bar | Reader 1 | Reader 2 | |
|---|---|---|---|---|
| P2 Take | 8 | 10 | 10 | pass |
| P3 New ones in the first six | 3 | 6 | 6 | pass |
| P4 Care | 10 | 12 | 12 | pass |
| P5 Clear | 10 | 12 | 12 | pass |
| P6 Alike | at most 2 | 0 | 0 | pass |
| P7 Hidden told | 0 | 0 | 0 | pass |
| P8 Possible | 10 | **10** | **10** | pass, with nothing to spare |

- **P8 only just.** Both readers turned down the same two jobs, and only because the place does not suit the town: a courthouse with cells in a village of thirty households (brick field), and nine locks up a hill beside a flat marsh town (flight of locks). Code matches a place to the kind of land, not to the town's size or shape.
  In play a job's place lies on the map outside the town, which may help with the second but not with the first.
- **Not taken, by both:** Green Sheets (the job is scrubbing walls) and Forty Chairs, No Legs (a shopping trip). So the weak spot is now a dull task, not a missing reason to care.
- **The old six measure the reader:** they would take three and three of the six (last time four and four). Average rank, 1 the best: new 8.2 and 8.1, old 12.2 and 12.3. As before, the sheet was not blind to style, so P3 says little.
- **The other 24, one fresh reader.** First it wrote what it guessed from each offer, as a suspicious player: 0 guesses right, 12 partly, 12 wrong. Told: 0 of 24. Possible: 23 of 24. The one failure was again the town (eleven fishing families in a farming village, truffle wood); the row is mended, now a wagon builder and eleven
  farms, and that mend is not read blind.
- Ends of the twelve: 6 person, 2 place, 4 thing.
- **The six rows with new truths all fell in the other 24**, so the two blind readers never judged them. After the marks one more fresh reader did, with no bar: it would take five of the six, and all six are clear and show why the asker cares. Not taken: The Sledge Under the Ice (nothing hints at more).
- **The same reader read all 58 rows for sameness, after the marks.** No two are the same. It named 21 near pairs, six of them strong enough that a player who met both would notice: flood mound and water sharing house (the closest), dry wharf and ballast hill, timber raft landing and blocked mine tunnel, sailors' pay office and upright wreck,
  street boat loft and white clay diggings, chair leg workshop and pawned cheese cellar. Nothing was rewritten for it, for the reason in section 10. Before play: never offer both of a pair in one story, or rewrite one of each.
- **Open before play:** brick field and flight of locks do not suit every town of their land. They are left as they were judged.
- **What this does not show** is the same as in section 10: whether the party gets mixed up in the trouble in play, or whether what is so comes out. The readers are models, not Ryan. And 91 places have no trouble yet.
- **By the rule:** Ryan gets six jobs to read. They are the first that the seed gave for each of the six towns, not the best six.

## 13. Two rules from the coordinator (24 Dec, after the marks)

- **Near pairs never share a story.** `Troubles.near` lists eight pairs: the six strong ones of section 12, and the two of section 10 that come to the same choice. `Jobs.roll` skips a place when its partner is dealt with it or is in the story already. A dealt job's place stays in its story, so nothing new is saved. The 15 milder pairs of section 12 are not in the list.
- **Every trouble has `Settings`,** the type and the meaning that a `Threat` has: the land of the towns where all that it speaks of can be found. Empty means wherever its place is. I read all 58 rows against that rule, alone; no second reader has.
- **13 rows are now offered in fewer lands:** hay cliff, cracked dam and pawned cheese cellar (Mountain), cockle sands, ballast hill, witness lodgings and sailors' pay office (Coast), burial club office (Coast, Water), underwater crawl and underground canal (Under), mushroom quarry and brick field (City), beast healer's room (Farm).
- **The two misfits:** brick field needs a courthouse with cells, and its place says so too, so it is offered in cities only. Flight of locks no longer speaks of a hill; its place still has nine gates, so a flat marsh town can still make a reader stop. One more small change: the underwater crawl's asker is a well digger now, not a bargeman.
- **Harsh:** I tagged no row, so a `Trouble` has no `Needs` field. The nearest is abandoned paint works, whose old green gave people headaches. Nobody makes it any more, and the job is about what cures it.
- **Still open:** `Setting` says what land a town has, not how big it is. Witness lodgings needs a court, and can still come up in a small harbour. Truffle wood's eleven farms can still come up in wild country.
- **What a town can be offered now:** from 14 rows (Coast, Under) to 18 (Farm, Mountain). A test keeps every land at six jobs or more.
- The three sample sets are spent, and give fewer jobs now than in their runs. Commit `4708a212` gives the second blind run again.

**The next slice, one job in play and paid: `jobs-in-play.md`.**
