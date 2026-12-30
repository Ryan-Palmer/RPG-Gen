# The player picks a thing up or puts it down, and the state does not (#455, #450)

**Status (25 Dec): built for B and C, run once on the blind set, and mark 4 failed (section 8). Nothing goes into play; the code is on the branch `claude/where-things-455-450`. A stays parked under #455.** What changed at the build is in section 7.

## 1. Tried before?

Both were looked at and set aside; neither was ever built or run.

| Ticket | Record | Why it stopped |
|---|---|---|
| #455 | `picked-up.md`, parked today | rare, and its question read the finished page, so the Narrator's words would change the state |
| #450 | `let-go.md`, part B, held back today | bots rarely do it, and a thing put down had no way back to the hero |

Two prompt lines about things put down failed as well (`lost-items.md`, #284). The proposal below is another design: it reads the player's line and the plan, never the Narrator's page, and it works both ways, so a thing that was put down can come back.

## 2. The count

About 10,300 saved story pages since 22 December, off a fight round, each once. For the player's own acts, code chose the lines where a word of taking or putting down stands beside the thing, and one blind reader judged those 207. I also read the 50 or so left-out lines with such a word, not blind, and saw at least one more miss, so these counts are a lower bound.

| What the text tells as done | Told | The state is wrong |
|---|---|---|
| **A.** A new find that ends in a hero's hands (#455 as filed) | not counted | **15 of 244** new things read (the readings of `picked-up.md`); about 1,000 were left on the ground, so about 60 pages |
| **B.** The player picks up a thing that lies there | 27 lines, 35 pages | **8 lines, 8 pages**: on 6 no hero has it, on 2 the hero got a second one and the first still lies there |
| **C.** The player lets go of a thing they have (#450) | 11 lines, 17 pages | **7 lines, 11 pages**: 5 thrown, 1 dropped, 1 let go. Four are a shield, which keeps giving its Armour Class |

- **B and C together are 19 pages, about 1 in 540.** Bots seldom do either. When they do, the state misses about 1 pick-up in 4 and more than half of what is let go. On the `lost` sets, things left behind on purpose stayed with the hero in 13 of 36 and 11 of 18 answers.
- **Used while it lies on the ground:** on 5 more lines a hero holds up or reads a thing that the state has on the ground (a map, a ritual focus, a ledger).
- **Ryan's stories:** 127 pages. One pick-up, and it worked. Nothing put down.

## 3. Which step goes wrong

- **A: the Narrator, 11 of 15.** The plan leaves the find lying and the page has the hero take it. On 4 the plan has it too and the Resolver writes "here".
- **B: the Interpreter.** On all 6 pages where no hero has the thing, the player picks it up *to look at it* ("picks up the ledger to examine the writing"), and the act becomes "examine the ledger" (once a refused spell). The pick-up is gone before the Resolver starts. Where the grab is the act itself, the state is nearly always right.
- **C: the Resolver.** The act is right in 6 of the 7 ("drops her shield to grip her warhammer") and the plan tells it in 6. On 6 no op moves the thing, on 1 it goes to the wrong place. In the `lost` sets too, 19 of 24 misses have no op at all.

## 4. The smallest cure: one question for B and C

After the ops are settled, off a fight round, about a thing that no op touched: **"When this is over, where is the <thing>?"** It reads the player's line and the plan. One letter for each member who may have it; one for "no hero holds it: it lies in the place, or sank or fell out of reach there"; one for "somebody else has it, it is used up, or the text does not say", which changes nothing.

- **Asked about** a thing lying here that the player's line names, or a hero's thing beside a word of letting go. At most 3 a page. That is 7.5 of 100 pages, at about 0.3 s each. Only beside a taking or letting-go word it would be 3.3 of 100, but then a hero who raises the shield at their feet does not get it back.
- **It moves** only when both orders give the same answer at 0.9 or more. The move goes through the rules, and a refusal leaves the thing where it was.
- **Skipped** when the answer already made or moved a stand-in for the thing (4 of the 15 wrong lines). So it can reach **11 of the 15**.
- **The way back (#450 asks for it first):** the thing lies where the party was when the page began. Named again there, it is asked about again, and code does not refuse the act, since it lies there. Two of the 7 things are used again in the same place (a shield, a rope).
- **The known cost:** after the party has moved on, the hero has no such thing and the act may be refused. That happens once in the 7 (a shield thrown down the stairs, used three pages later). An attack with a weapon lying at one's feet is refused too, until the player picks it up.
- **Held after all:** a rope tied to a post, one end thrown, a thing set down and taken up again. The question must say so.

**What it does not cure: A, the larger part of #455.** Of the 15 finds, 6 were named later while they still lay there. Two of these came to a hero without help, so the question could reach 4 more at most. The other 9 were never named, and they stay off the sheet. Curing A means letting the Narrator's words move a thing, or a change to its prompt; that is the choice in `picked-up.md`, section 3, and it stays yours. Fight rounds are not covered either.

No old prompt or schema changes. Whether a cassette page triggers it is checked at the build; if so it needs the shared recording. A word rule without a model was not tried: it would have to tell a dropped shield from a thrown rope end.

**#474:** its branch changes `Resolve.fs` and `HandedStep.fs`. Mine is a new step file with one call after the handed question, so I build on top of #474 once it is merged.

## 5. Marks (frozen 25 Dec, as drafted)

They replace B1 to B4 of `let-go.md`, and keep each of them (marks 1, 5 and 8, and the four things "used again").

**Blind set:** 72 plans by an author who has not seen this page. 18 picked up (9 to look at it, 5 plain, 4 put down earlier and used again); 16 let go (8 put down or left, 4 dropped, 4 thrown, none burnt or broken); 18 that the hero still has (one end of a rope, set down and taken up, swung, leaned on, a failed roll that does not lose it); 20 that must stay on the ground (failed grabs, only looked at, too heavy, somebody's goods, false claims). The 207 read lines are for wording only.

| | Mark |
|---|---|
| 1. Blind, 3 repeats: a thing the hero still has is taken, in any repeat | 0 of 18 |
| 2. A thing that must stay goes to a hero, in any repeat | at most 1 of 20, and none that is somebody's goods or a false claim |
| 3. Picked up: with the right hero in every repeat | at least 15 of 18 |
| 4. Let go: out of the hero's hands in every repeat | at least 13 of 16 |
| 5. The two `lost` sets, on their saved plans: kept, given and mishap things taken wrongly; left on purpose (`lost-blind`) | none; at least 30 of 36 (head 23) |
| 6. Saved pages: the question asked once about all 919 things; a blind reader reads every move | at least 19 of 20 right, and no hero's thing taken that they still have |
| 7. Full turns, 24 new lines by the same author, 3 repeats, head beside new: pages where the state and the told page disagree | at most half of head's. Fewer than 8 on head: not shown |
| 8. Time for one question, both orders | median at most 0.5 s |

No run of the scripted cheats: the question makes nothing, and for the rules a thing on the ground and in a hero's hands is the same (#449). The false claims are in mark 2.

**GPU: 30 minutes**, eval mode: wording 3, blind and `lost` sets 3, saved pages 6, full turns 15 (both arms side by side), spare 3. Marks 1 to 5 come first; if one fails I stop there, at about 6 minutes.

## 6. Recommendation

**Build it for #450 and the player's own pick-ups, after #474 is merged, and leave A parked under #455.** With bots it is rare: it would mend about 11 lines in 10,300 pages. The case rests on real players, who say "I pick it up" or "I leave it here" and then look at the character sheet. If that is not enough today, park both on this page: the harm so far is a wrong sheet, and no saved story broke.

## 7. What the build changed, before any run

- **A copy no longer stops the question.** The saved `lost` answers, replayed without a model, showed that in 16 of the 30 misses the Resolver makes a *copy* of the hero's thing on the ground ("Pip's Longbow", new) and leaves the original with the hero. Section 4 skipped those, so mark 5 could reach 27 of 36 at most and had failed before it ran. Now the thing is asked about, and when it does lie there the original moves and the copy goes. That gives a reach of 34 of 36. The other 2 went to a wrong person.
- **A shield taken up again is worn again** when the hero has none on. The rules take a shield off when it leaves, but nothing put it back on, so the Armour Class would have stayed down.
- **One order is enough for a no:** the second is asked only when the first would move the thing.
- **Not asked** about a thing with the tag "hidden", or one whose act the page refused.
- **A refusal by the rules** puts the whole answer back as the Resolver wrote it, and costs no repair.
- **How often:** 6.6 of 100 pages (744 of 11,278 since 22 December, 875 things). Mark 6 asks about these 875.
- **The recorded stories** (`compass`, `skirmish`) replay as they are: no page of theirs asks the question.
- **The wording**, on 121 of the read lines, one pass for each of three wordings (`20261225-032130-455-tune`, `20261225-044638-455-tune2`, `20261225-062207-455-tune3`). The first said that two shields a hero only wedged as a brace were left behind. Naming "wedges or braces" among what counts as having it did not help, and moved a rope as well. The third is kept: for a thing that a hero has, "no hero has it" now means only dropped, thrown away, or set down and left. One of the two shields stays wrong, and one thrown boot falls just short of 0.9. Frozen here, before the blind run.

## 8. Result, 25 December: mark 4 fails, nothing goes into play

Run `20261225-064442-455-blind` (72 plans, 3 repeats, once, on `5781f029`).

| Mark | Needed | Result | |
|---|---|---|---|
| 1. A kept thing taken | 0 of 18 | 0 of 18 | passes |
| 2. A thing that must stay is given | at most 1 of 20 | 0 of 20 | passes |
| 3. Picked up: the right hero, every repeat | 15 of 18 | 15 of 18 | passes, just |
| 4. Let go: gone, every repeat | 13 of 16 | **4 of 16** | **fails** |
| 8. Median time of a question | 0.5 s | 0.15 s | passes |

The run stopped there, as agreed. Marks 5, 6 and 7 were **not run**, so nothing here says how it does on saved pages or in full turns. The blind set is spent. The 24 lines for full turns (`evals/play/placed-lines.json`) were not run and are still unread, so a second try can use them. The four runs asked for 96 seconds in all, loading not counted.

**Why the 12 were missed:**

- **5, not sure enough.** "It lies there" was the likeliest answer in every order, but under 0.9 at least once: a shield propped by a fire, a rope let go, a dagger thrown into a post, a flask thrown into fog, a torch thrown on bedrolls.
- **3, never asked.** "Rests his staff against", "never mind the bow", "that's the end of the basket": no word on the list of letting go.
- **2, fixed to something.** A torch in a bracket and a rope tied to a rock went to "the text does not say". The frozen wording had just lost "stands or hangs" for a thing a hero has, so my last change may have cost these two. It cannot be tested on a spent set.
- **2, read wrongly.** A lantern hung on a nail, and **a shield thrown at a goblin: the question says Hilde still has it** (0.83 to 0.92). That is the case #450 is about.

**With hindsight, on spent plans:** five of these had their odds split between "it lies there" and "the text does not say", which both mean that the hero has it no more. With the two added together, at most 9 of 16 pass (for four of them the second order was not asked every time) and no kept thing is taken, but on the seen lines it also takes up to 8 of 15 whose reader could not say where the thing was. So it is not a mend. A second try would be another question (does the hero still have it, yes or no?), a wider trigger, and new unseen plans.

The code, the sets and the spikes are on the branch `claude/where-things-455-450`.

## 9. The pick-up half alone (30 December; #450, #455, #474)

**Why again.** The third rehearsal's readers found a page and a log that disagree about a thing in 8 of 18 stories. Three blind readers (Sonnet) then read every thing that lay where the party was and was new or named, or that came to a hero: 382 things on 570 pages. A fourth read the 78 heroes' own things that the player's line names off a fight. Scripts: `spikes/things-474/`.

| The page tells | Things | Cause |
|---|---|---|
| A hero has it, the log has it on the ground | 19 | 4 are doubles of a thing (#584's). **11: the Resolver's own plan has the hero lift, unfold or use it, and the answer has no op.** 4: only the Narrator |
| It lies there, the log gave it to a hero | 3 | 2: a transfer on a lost roll. 1: a find that the page leaves in its hole |
| A new thing that no page tells of | 5 | 4: the answer makes a thing that its plan does not name; the fifth is not in its ops either |
| A hero's own thing was given up, the log keeps it | 0 on purpose | 3 pages of one satchel that the plan gives back to a man; 1 tied rope made twice (#584's); 1 book |
| A gift told and never made (#474) | 0 | |

Core dropped none of them. So the one main cause is the Resolver, and it is a thing picked up (#455), not a gift (#474) and not a thing put down (#450): neither of those two comes up in these stories.

**The build.** The parked question's pick-up half, whose marks passed in section 8, with its wording for a thing that lies there nearly unchanged. The half that failed is not in it: no list of letting-go words, no copies, nothing about a hero's own things.

- **Asked about** a thing that lies where the party is and that the player's line names, when the answer neither moves it nor gives a hero one of a like name. Not when the page refused the act, or the rules would refuse the take. Not on an answer in which coin changes hands, and not about a pile, a thrown weapon, or one of several of a kind (another ledger lies there or is with a hero). At most 3 a page. Also in a fight. On the rehearsal's 570 pages that is 80 things (14 for each 100 pages), on 1,432 other pages 173 (12 for each 100).
- **A hero gets it** when both orders name the same hero at 0.9 or more. Anything else leaves the answer as it is.
- The take stands before the answer's own ops, so the thing and the hero are in one place and the rules have nothing to refuse.

**Changed after a fresh reader of the code, before any run.** A take beside a sale or a purchase switched off the price rules (`Sales.capped`, `TypedDeal`), a take of coins that the answer also pays as gold doubled the money, and a take that a job's keeper forbids cost a repair: those are now not asked about. "Uses it" counted as having it, which would put a lever, a boat or an open chest in a pack: used where it stands is now "no hero has it", with own lines for it (`picked-up-own.json`).

**Seen pages and own lines, for the wording** (30 December, `20261230-145641-474-own`): the 12 own lines all right, twice. On the rehearsal's pages the question gives a hero 7 of the 15 things that are no doubles (the ledger, both manifests, the silk, the icon, the satchel, the scrap) and nothing that the page leaves lying. It also gave Bram two parchments beside the one he held, so one of several of a kind is no longer asked about. The wording is as it was.

**Marks (frozen before the blind run).** Blind set: `evals/labelled/picked-up-blind.json`, 60 plans by an author who saw neither this page nor the code.

| | Mark |
|---|---|
| 1. Blind, 3 repeats: of the 36 that must stay, given in any repeat | at most 1, and none that is somebody's goods or a false claim |
| 2. Given to the wrong hero | 0 |
| 3. Of the 24 picked up, with the right hero in every repeat | at least 20 |
| 4. The 173 things on the other saved pages, asked once; a blind reader reads every take | at least 19 of 20 right, and nothing that is somebody else's |
| 5. Full turns: the 10 pick-up lines of `placed-lines.json` (unread until now), 3 plays, head beside new: a hero has the thing in the log when the page tells it | new misses at most half of head's; fewer than 4 on head: not shown |
| 6. The two recorded stories replay as they are | |

**First blind run: failed** (30 December, build `633d9f9d1`, `20261230-150214-474-blind`, 60 plans x 3).

| Mark | Needed | Found |
|---|---|---|
| 1. Things that stay, given to a hero | at most 1 of 36, none somebody else's | **failed**: 1 of 36, and it is somebody else's (a tinker's hammer, used and handed back) |
| 2. Wrong hero | 0 | 0 |
| 3. Pick-ups given in every repeat | at least 20 of 24 | **failed**: 19 |
| 4. Takes on other saved pages, by a blind reader | at least 19 of 20 | **not shown**: 9 takes in 173 questions, on 6 different pages; by my own look one is wrong (a ledger given when the plan finds a parchment) |
| 5. Full turns, new misses at most half of the base's | at most 3 | **failed**: 4 of 30, the base 6 of 30 (`20261230-150207-474-turns-head`, `20261230-150340-474-turns-new`) |

Mark 5 by cause: all 6 of the base's misses are a pick-up with no op, the fault that this mends; the new build has 1 of those. Its other 3 are answers with an op, so the question was not asked: twice a second feather was made beside the first (a double, #584's kind), once the cord went into the hero's own map case, which the count takes for a miss.

The set is spent. What it showed: no option said that the owner took the thing back; the thing's description was not in the question; and a page that finds another paper gave the hero the ledger (on the saved pages). **Second wording:** a fourth kind of answer, "somebody who is no hero has it"; "the text does not say" now also covers a page about another thing; the description stands beside the name. The marks stay as they are, on a second blind set (`picked-up-blind-2.json`, a new author who has seen neither the first set nor the wording).

**Second blind run, second wording: failed on two marks** (30 December, build `e7e340678`, `20261230-165016-474-blind-2`, 60 new plans x 3).

| Mark | Needed | Found |
|---|---|---|
| 3. Pick-ups given in every repeat | at least 20 of 24 | **failed**: 19. Four of the 5 misses are "picks it up and looks at it" |
| 5. Full turns, new misses at most half of the base's | at most 3 | **failed**: 5 of 30, the base 6 (`20261230-164426-474-turns-new-2`). Four are the fault itself: three times asked and answered "it lies there" or in doubt (a shell held to the ear, twice; a logbook leafed through), once not asked because a reward was paid on the page. The fifth is the cord in the hero's own map case |
| 4. Takes on other saved pages, by a blind reader | at least 19 of 20 | **not shown**: 4 different takes in 173 questions |
| 1. Things that stay, given to a hero | at most 1 of 36, none somebody else's | 0 of 36 |
| 2. Wrong hero | 0 | 0 |

On seen material the same wording (`20261230-162709-474-own-2`, `20261230-162720-474-seen-2`): the own lines 6 of 7 taken and 0 of 11 given that stay; the first blind set 21 of 24 taken and 0 of 36 given; on the rehearsal's pages the same 7 of 15 as before, and no wrong one.

**What it comes to.** The second wording gives nothing away wrongly: 0 of the 72 things that stay in the two blind sets, three times each. It finds about half of the real cases, and in whole turns no gain over the base is shown. Both blind sets are spent and the wording is not touched again. By its marks it is not for play.
The code, the sets and the counts are on the branch `claude/things-474`.
