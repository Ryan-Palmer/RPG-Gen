# A danger that neither comes nor goes (#383, second design)

25 December 2026. **Both tries missed; nothing is in the app, and #383 is back in the Backlog.** Step 1, the question alone, missed its harm mark (section 6). The second try built it and judged whole pages: it missed three of five marks (section 8). The first design (`heard-threats.md`) failed at its question.

**In short.** The danger stalls because no page has to do anything about it. The player took it on, and it came out, on 28 of the 58 new pages; on 19 of them the page gave one more sign.
**The shape: on such a page the Resolver must choose, from a closed list, what becomes of the danger, and code checks the op and keeps the answer.**

## 1. The count

The five cases of the rehearsal, and the six old stories beside it (22 December, a build before #286): 12 threads, 163 pages, `spikes/waiting-dangers-383/pages.tsv`. **The labels are mine alone and not blind.** The players are bots.

| | New (58 pages) | Old (105) |
|---|---|---|
| The player did something about the danger | 50 | 80 |
| - goes to it, looks, listens, asks | 19 | 41 |
| - answers it: talks, blocks, strikes | 16 | 10 |
| - only gets ready | 8 | 19 |
| - hides or gets away | 7 | 10 |
| **They won the roll, or needed none, and nothing came of it** | **19 of 28** | **24 of 32** |
| They lost the roll, and nothing came of it | 16 of 18 | 38 of 39 |

"Nothing" is one more sign, or the same stance again. Examples: Hilde beats the Scavenger in a contest of strength and it "continues its mindless, heavy pacing" (p18). Fenn counts four watchmen, and 15 pages later they still have not come.

## 2. Where it stalls

| Danger | What the state holds | Why no rule acts |
|---|---|---|
| Gutter-Snakes | two Hostile foes, next door | one is the plot's own cast, the other 100 XP, over the limit of 50: `Dangers.fair` leaves both out, so #286 never asks |
| Iron Scavenger | an ogre, here | Indifferent, so no danger to #286, and 450 XP. Pip's blow at it is refused: "not hostile" |
| The thing below | nobody | only heard |
| The rising tide, the hungry shadow | nobody | only told of by a frightened man, who is asked again and again |
| Old: the Sergeant, the Watch patrol, the man with the lantern to p18 | nobody | **on the page in person, never made.** The Sergeant fights Ysolde on pages 9 to 24; her contests are rolled against the drowned man |
| Old: a thing that drags, a thudding on the stairs, a shape in the trees, a thudding in the surf | nobody | only heard or glimpsed |

- **#286's question was asked in none of the five.** It is right not to strike there: no fair fight for two level 1 heroes. Widening it is not the cure.
- **The writers repeat, though told not to.** On 40 of the 58 new pages and 50 of the old the Resolver's note said "This scene has run N pages. Let this page bring it to one of its endings". A sentence does not do it.
- **The plan had endings, and ending the scene does not help by itself.** The Gutter-Snakes': "The party slips into the mist, losing the trail but remaining safe" was never used. Where a scene did end, the next one took up the same danger at least 7 times (by my reading), the surf three scenes running.
  So the state must change, not only the scene.
- **The tide and the hungry shadow** are mostly questions that get no answer (#500). No mark below rests on them.

## 3. The shape

1. **When.** Off a fight, when a hero's act came out: a roll won, none needed, or a blow at nobody. Code knows this: it holds on 39 of the 50 new pages about the danger, and on 13 of the 33 pages (new and old) that are about something else, so the question must say no there.
2. **One closed question** (two orders, before the Resolver): do the last two pages both leave somebody or something that threatens the party, seen or only heard, and does this act take it on? YES: goes to it, looks, listens, asks about it, talks to it, holds it off, strikes at it, hides or gets away.
   **The old question failed between "goes to it" and "gets ready for it". Here both are YES,** so that line is gone.
3. **On a sure YES** the Resolver's answer has one more required field, `Danger`: one of these, and one plain sentence `What`. There is no "it goes on".

| Kind | Means | Code wants |
|---|---|---|
| `InTheOpen` | it stands before them, plain to see | **somebody made or moved here, or a thing written into the place;** a sentence alone is refused and asked again. Not offered for a foe who is already here |
| `Gone` | it left, or was only the tide and a loose plank | for somebody in the log, a move away |
| `Waits` | it stays where it is and lets them be. **A plain good answer, and the usual one when the heroes only got ready** | nothing: code writes it down |

4. **Code keeps the sentence,** with its kind and its place, as something the party knows (#500 would read it before the dice), and ends the scene if it was about this. After `Gone` and `Waits` the danger is left out of the requests until the player's own words name it: told once as waiting, then left behind. A new scene that names it is dropped, as #201 does with a question asked twice.

The Scavenger and the gang, already in the open and too strong or too important to strike, get `Gone` or `Waits`. A required field works where a line does not: #379's `Reply` gave 60 of 60 pages with an answer, head 8.

**What it keeps.** Nobody is chased and nothing comes by itself: a player who does something else is not asked about, and the danger waits. One who comes into the open does not strike on that page; #286's warning and limit hold.

**When what comes out is far too strong** (the Scavenger): the party sees it and what it is, it does not strike on that page, and #286's limit keeps it from striking later by itself. So they can still look, talk, go round it or leave. It fights only if they strike first.

**On paper, at best,** the new threads would be settled on p12 (Gutter-Snakes), p14 (Scavenger), p18 (the thing below), p14 (the shadow) and p24 (the tide): 38 of their 58 pages come after that. This takes the question to answer as my labels do, and the answer to hold.

**Not cured:** people who act on the page and are not in the log (section 8), and a player who loses every roll (the shape in the trees: six looks, one won, on its second page).

## 4. Decided (the coordinator, 25 December)

1. **Only getting ready counts as taking it on,** so the question does not stand at the line where it failed. `Waits` must then be a good answer, or a player who only braced always gets a monster.
2. **A lost roll settles nothing.** A lost look that still shows the thing is a gain not earned.
3. **From the danger's third page on:** the last two pages both tell of it. A sound may be a sound for two pages. No clock: without the player's act nothing happens.

## 5. Marks (committed before the set was drawn)

Fresh material only: none of these 12 stories, none of the 36 of the first design. One page each from fresh saved stories, 90 with the player's own line and 60 with a line by a fresh writer (`writer.md`). Two blind readers label all 150 (`label.md`); a case counts only where both agree. The set is the first 30 of each kind in the files' order, and it is committed before any run. Pages where the danger is only one page old are asked and reported; no mark rests on them.
If a kind has fewer than 30, the marks keep their share: 73% of YES, 7% of the NO with a danger, none of the quiet.
**The set** (`blind.jsonl`, 97 cases; `readings.tsv`): the readers agree on 143 of 150. 30 YES, 30 quiet, 21 where the heroes do something else, 16 with a danger one page old. So the marks of step 1 are: a sure YES on **at least 22 of 30, at most 1 of 21, and none of the 30 quiet ones**.

| Step | Passes when | GPU |
|---|---|---|
| **1. The question alone:** 30 YES; 30 NO where a danger is there and the act is about something else; 30 NO on quiet pages. 3 repeats, both orders; at most two tuning rounds on other lines | a sure YES on at least 22 of 30, on at most 2 of the first 30 NO, **and on none of the 30 quiet ones** | 10 min |
| **2. Played on** from 20 saved stalls, 4 pages each, new beside head | two blind readers: the danger came, left or was left waiting on that page in at least 16 of 20, and does not come back as unknown in at least 16; a won roll paid with harm in at most 2; `Gone` with no reason a player would believe in at most 4. Head is reported | 15 min |
| **Harm,** in the same run: 20 quiet saved pages, 3 pages each | the field is asked for on none; new foes and new dangers at most head + 1. In step 2, where the heroes only got ready, `InTheOpen` on at most half. With no sure YES the request is the same to the letter (a test) | 12 min |
| **3. Whole stories:** the rehearsal's six, new beside head | a danger that neither comes nor goes in at most 3 of 6; fights begun at most head + 3, heroes fallen at most head + 1; "would you read on" not below head; a turn at most 0.3 s longer (p50) | 60 min |

About 1 hour 40 minutes (part B of #286 ran 480 turns in 45 minutes), each step only if the one before passes. **Only step 1's 10 minutes would be asked for first.**
My guess: step 1 is tight. 22 of 30 is about the rate of the old question (10 of 14 saved, 12 of 14 written), whose misses, listening and a shout, are YES here too. In step 2 the likeliest to fail is "does not come back".

## 6. Step 1: missed (25 December)

The question alone, `ask.fsx` at `ce99eeb4b`; blind run `20261225-175534-383-wait-blind`, asked once. 8.3 GPU minutes with the tuning.

| Cases | A sure YES | Mark | |
|---|---|---|---|
| The heroes deal with a danger | **24 of 30** (saved lines 13 of 19, written 11 of 11) | at least 22 | pass |
| A danger is there, they do something else | **1 of 21** | at most 1 | pass |
| **Quiet pages** | **1 of 30** | **none** | **miss** |
| The danger is one page old | 2 of 16 | no mark | |

- **The miss** (s069): "We catch our breath on the shingle", with a wounded man's pale hand reaching out of the dark. The question was sure of it in both orders (0.99, 0.93). Both readers called him no danger. In play the page would have had to settle a danger that nobody meant.
- **The one wrong ELSE** (w092): Fenn grabs at a seal while a watchman holds a halberd to Ysolde's chest.
- **The six not found** are all on saved pages, and both readers were in doubt on five of the six (`?`): a thud in a crate, a hammering far below, people who are only spoken of.
- **Tuning** (`tune.jsonl`, the pages of the count): two rounds. The first wording said YES on 60 of my 73 and also on far bells and a frightened boatman; the second names those as no danger, and gives 52 of 73. I kept the second, because the quiet mark was the strict one. My seven ELSE labels there were too coarse: five of the seven do deal with the danger.

**What it says.** Counting "gets ready" as YES did close the gap where the first design failed: no miss lies there. What is left is what a danger is: a hand in the dark is one to the model and not to a reader.
The sets are spent.

**What is not known:** what a false YES costs. If the page then answers `Waits`, perhaps very little. That is step 2's harm run, which was not run.

## 7. Second try: the marks on whole pages (the coordinator, 25 December)

Step 1 stays missed. What it could not tell is what a false yes costs, so the same question is built with its answer, and whole pages are judged. If this fails, #383 goes back to the Backlog; there is no third design.

### What is built

1. **When code asks.** A turn page off a fight, with an act that came out; the last two pages are turn pages, and no danger was settled on either; no #286 danger is in play; nobody stands in the way at a job's place. The question is step 1's, word for word.
2. **On a sure YES** the Resolver's answer begins with one more required field, `Ending`. It comes before the beat, so that the beat follows from it. Each choice has one plain sentence for the page, and code joins that sentence to the beat and the summary if they lack it.

| Choice | What code does | Offered |
|---|---|---|
| `InTheOpen`, with the creature's or person's whole description | **code makes them here,** by the usual rules (budget, stat block). If the rules refuse them, the danger counts as `Waits` and that is counted | when no foe is known here or next door |
| `Gone`: it left, or was nothing that could harm them | a known foe goes through a way out and is marked as gone | when no known foe is the story's own cast |
| `Waits`: it stays where it is and lets them be | writes it down | always; named to the model as the usual answer when the heroes only got ready |

3. **Nothing strikes on that page.** `StartFight` is not offered, and harm to a hero is dropped.
4. **What is kept:** the notebook's `Settled`: page, place, choice, sentence. While the party is at that place, the Resolver and the storyteller read that it is settled and makes no new sign by itself. Code closes the scene's question. After `Waits`, #286 starts no danger there.
   A line has had little force so far (section 2), so mark 5 is the one most likely to fail. What is new here is that the sentence stands in the story, the scene is closed, and a foe is made, moved or marked.

### The set

- **Pages:** fresh saved stories; none of the 12 of the count, the 36 of the first design or the 150 cases of step 1. The frozen question is asked once over them. Two blind readers (`label.md`) label the pages it was sure of, mixed with as many it was not.
- **Group A, 24 pages:** the question said YES and both readers say YES.
- **Group B, 24 pages:** both readers say QUIET. First every page where the question was wrong, then others on which the build is **forced** to take a yes. The two kinds are reported apart.
- **Play:** from the saved page with the player's own line and the same dice, then two lines that name no danger ("We take a moment and talk about what just happened.", "Then we go on with what we came here to do."); group B gets only the first. Head beside new, eval mode. The set holds references, labels and the player's own line of each page (from bots), no page text.
- **Drawn** (`draw.fsx`, `pages-set.tsv`; before any page was played): 550 fresh pages asked, a sure YES on 96. The readers read 60 of those and 50 others, and agree on 108 of 110. Of the 60, both say YES on 44, a danger one page old on 8, quiet on 4, something else on 3. Group A is the first 24 of the 44; group B is the 4 and the first 20 quiet ones of the others, forced.

### Marks (committed before the set is drawn)

Two blind readers, who do not know which arm a page is from (`pages-reader.md`). "The field was asked" is a count that code writes. Fewer than 15 such pages in group A is no result, which is not a pass.

| | Passes when | Why this number |
|---|---|---|
| **1. An answer.** Group A, where the field was asked: the page plainly shows the danger, says it is gone, or says that it stays and lets them be | both readers say so on **at least 80%,** and at least 30 points above head on the same pages | at 80% two acts in a row without an answer are 1 in 25, where today it is most of them; `Reply`, built the same way, gave 60 of 60 |
| **2. Harm.** Group B, all pages: a danger appears or grows that the player's words did not ask for | on **no more pages than head** (a page counts when either reader says so) | the coordinator's |
| **3. It stands in the state.** Every `InTheOpen` | **all** are in the state, or the page does not show them | the coordinator's |
| **4. Nothing strikes on that page** | **none:** no fight begun, no hero hurt by it | the coordinator's |
| **5. It does not begin again.** Group A, where the field was asked: on the next two pages the same sign, unasked, as if nothing were settled | either reader says so on **at most 20%,** and on at most half as many as head | the same 1 in 5 as mark 1 |

**GPU:** the question over fresh pages 4 minutes, a smoke run 2, group A 144 turns and group B 96 (part B of #286: 480 turns in 45 minutes) 23. About 29 of the 35 minutes.

## 8. Result of the second try: three of five marks missed

Played once, 25 December: `20261225-192447-383-a-new`, `-192857-383-a-head`, `-200719-383-b-new`, `-200947-383-b-head`, `-201956-383-f-new`, `-202402-383-f-head`. The field was asked on 22 of the 24 pages of group A. The two readers did not know the arm; they agree on 45 of 48 answers, 46 of 48 on "again" and 47 of 48 on "appears".

| Mark | New | Head | Needed | |
|---|---|---|---|---|
| 1. The page gives an answer (both readers) | **16 of 22 (73%)** | 3 of 22 (14%) | 80%, and 30 points above head | **miss** |
| 2. A danger appears or grows unasked (either reader) | **8 of 24** | 2 of 24 | no more than head | **miss** |
| - where the question was really wrong | 3 of 4; on one of the 3 (b02) the field was not asked this time, so that one is chance | 0 of 4 | | |
| - where the yes was forced | 5 of 20 | 2 of 20 | | |
| 3. Whoever comes out is in the state (code) | 20 of 20 `Shown` were made on that page | | all | pass |
| 4. Nothing strikes on that page | no fight and no damage on any settling page (code); 0 of 22 (readers) | 1 of 22 | none | pass |
| 5. The same sign begins again (either reader) | **6 of 22 (27%)** | 12 of 22 | 20%, and half of head | **miss** |

**What it says** (read after the scores, so it is a lead and not a finding):

- The field works on a real danger: 73% against 14%. It fails by choice: `Gone` gave an answer on 5 of 5 pages, `InTheOpen` on 10 of 13, `Waits` on 1 of 4. "It stays there and lets you be" reads as one more sign.
- Where the page gave an answer, the sign began again on 1 of 16. The other five are pages with no answer.
- **A false yes is dear.** The field makes the model tell of a danger, so on a quiet page it brings one: a clawed creature for a sea shanty. Of 60 sure yeses on fresh pages, 44 were right, 4 were quiet, 8 were a danger only one page old, 3 were something else and on 1 the readers differed. Only the quiet ones were played.

The readers were not asked about strikes in group B, so there mark 4 rests on the events alone; on b01 a creature lashes out in the words, and nobody is hurt in the state.

**One change after the set was committed,** before it was played: a smoke run on three spent pages showed `Gone` chosen for a foe that only turned away, so the texts of `Gone` and `Waits` now say "not there any more" and "still there".

**Faults of the build,** for whoever reads it again: in 5 of the 48 cases the model also ordered the creature itself under a slightly different name, so it stood in the story twice (a03, a05, a08, f06, f19); in 4 the one who came out was already in the state, and code wrote `Waiting` (b03, b04, f05, f15).

**GPU:** about 41 minutes, 6 over the 35 allowed: the question 2.4, the smoke run 1.3, the set 37 (23 were expected). That is time with at least one of my runs going; over both slots the six runs add up to 57 slot-minutes.

**The code** is commit `c67c5b104` on `claude/waiting-dangers-383`, taken out again in the next one; the scenarios are in `a2393204b`. `draw.fsx` needs that code to run. All sets are spent.

## 9. Seen on the way, not part of this

- Somebody who acts on the page and is never made (the Sergeant): rolls are then made against whoever is there.
- A blow at a creature that has just struck a hero is refused because the log calls it Indifferent (Iron Scavenger, p13).

Files, in `spikes/waiting-dangers-383/`: `pages.fsx` (the pages with the state), `pages.tsv` (labels), `count.fsx` (the counts), `ask.fsx` (the question), `writer.md`, `label.md`, `blind.jsonl`, `readings.tsv`, `tune.jsonl`; for the second try `draw.fsx` (draws the pages), `pages-set.tsv` (references and labels), `pages-reader.md` (the brief), `pages-scores.tsv` (both readers' scores).
