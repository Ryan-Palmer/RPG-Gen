# Exploring slowly leads to nothing (#511)

25 December 2026. Sections 1 to 4 were written before anything was built. **Dropped (section 9).** The test of 40 single looks passes (section 5), but over twelve pairs of whole stories "would play on" is just below head, and the rule written before the second set says that this drops the branch. Built on `claude/slow-exploring-511`, not landed. All figures, their base and their limits: `spikes/slow-511/findings.md`.

## 1. Where it is lost

3,432 saved pages since 23 December on which the player searches, looks, follows a way or comes to a new place. Two blind readers read 225 different lines and both call 123 exploring; two others read what was there and what came of the finds. **Of 100 exploring lines:**

| | Every roll failed | A roll won, or none needed | Together |
|---|---|---|---|
| Nothing was there, and the page gives nothing definite | 15 | 5 | **20** |
| It was there: the roll hid it, or the page is vague | 8 | 6 | **14** |
| Found, and nothing new comes of it in 4 or 5 pages | | | **19** (12 to 26) |
| – the player went back to it | | | 5 |
| – the player never went back | | | 14 |
| Comes to something | | | about 39 |
| The readers differ | | | 8 |

- **The largest cause is the failed roll: 24 of the 34 lines with an empty page.** Whether something was there hardly matters: a won look makes its own answer (18 of 36 had nothing written down).
- **New: looks fail half the time.** 2,565 were rolled, 51% won. More than half are set at DC 15, which our heroes (+2 or +3) win 40% of the time. On 34% of the pages with a look, nobody won.
- **"Nothing ever came of it" is mostly the player walking on:** 13 of the 18 such finds were never gone back to. Where the player did go back, 23 of 28 led to something new. Ryan's rule is that what one walks past may be missed, so I count only the 5 as a fault. If you see it otherwise, tell me.
- New places are not where it goes wrong: 11 of 17 give something definite.

## 2. Taken already, so not proposed

- **Words for a failed or won look** (#500): the note, the plain answer and the winner's sentence all failed. **Things rolled beforehand** (#501): stopped for good, also with a person there. **Storing finds** (#499): nine in ten are stored.
- **Places, lost clue holders, earned truths** (#484, #486, #507) have their own designs. #507 was read at `ffceb53a`; I could not find `68c5009d`.
- **I drew up a second cure and dropped it:** a secret of its own for a find that no clue belongs to. It could start on only 5 of the 18 dead finds, and mostly on finds the player had left behind.

## 3. The cure: what sharp eyes see

**A rule we left out.** The SRD gives everybody a Passive Perception: 10 and their bonus, 5 less at Disadvantage (`rules-cuts.md` lists it as a cut). **When a look outside a fight fails, code compares its DC with the passive score of every hero there who can act. If one reaches it, that hero notices it,**
and the writers read it as a success of theirs. No prompt text and no call is added.

- **What it gives:** about half of the lost pages are won (394 of 721; 164 of 378 different lines). Of 100 exploring lines, those lost to the dice go from 24 to about 15. DC 10 is then always met, and DC 15 by a hero with +5.
- **What it does not give:** the other 15 stay empty. And a won look at an empty place makes up a find, two in three of which belong to no clue, so row 3 may grow a little.

**Ryan has to decide this,** because it gives back much of what he withheld:

1. **Clues.** "A failed look gives no clue" (#382) stays word for word, but fewer looks fail. On 274 of the 394 pages (70%) a clue was on offer. A won look finds the clue on offer about half the time, so roughly 145 more finds beside today's 560.
2. **House rules.** The SRD means the score for what one notices *without* looking, and only for Perception. We would use it as the least a look gives, for Investigation too, and by anybody there. The strict form (Perception, the one who rolled) turns 154 pages in place of 394.
3. **Gentle** already lowers each DC by 5. There hardly any look would fail. Nearly all counted runs have no level, which rolls as Normal does.

## 4. The test, with marks set now

40 saved lost looks that the rule turns, not read by anybody yet, one for each line; head and new with the same dice; two new blind readers, both must agree.

| Mark | Needed |
|---|---|
| Gives something definite | 30 of 40, and 15 more than head |
| The page gives the find to the wrong hero | at most 2 |
| Goes against an earlier page | at most 1 more than head |
| Looks that the rule does not turn | the same request as head, letter for letter |
| Reported: clues found; finds with no clue | |

- **10 GPU minutes** (80 pages at 7 s, as measured in #500). A cassette is recorded again only if one of its looks is turned.
- **It will probably pass:** won looks give something definite on 31 of 35 pages, lost ones on 7 of 33. The test is there to catch harm. If a mark fails, it ends there.
- **What Ryan would feel** needs whole stories: six slow ones, head against new, about 35 minutes more. Only a large change would show. I would ask for it after a pass.

**After that, with no GPU:** are the looks at DC 15 really hard? Readers can say. If many are ordinary searches, code could set the DC of a look, and that is the next lever for the 15 lines that stay empty.

## 5. The test: all marks met, two of them just

**For Ryan, as asked after the first set (section 9 has what to tell him now):**

> Today half of all looks fail, and then the page finds nothing; I would like a hero who is good enough at looking to notice the thing anyway, without luck.
> For example, Bram searches the wet sand and rolls badly, but Mira, who has sharp eyes, sees the boot print beside him: the page says that Mira found it, and Bram's bad roll still shows.
> The price is that an easy look almost never fails; in six whole stories half as many looks came to nothing and clues came no faster, but the readers found more contradictions and liked the stories no better: do you want it, or shall I play six more first?

(The third sentence was written again after the whole stories; before, it said that clues would come about a third faster.)

40 looks that had failed, taken again with the same dice (`94a6680d`, head `2d261c11`, 10 GPU minutes; pages in `evals/runs/20261225-511-slow-test`). Two new blind readers, counted where both agree.

| Mark | Needed | Head | New |
|---|---|---|---|
| Gives something definite | 30 of 40, and 15 more than head | 3 | **31** |
| The find goes to the wrong hero | at most 2 | | **2** |
| Goes against an earlier page | at most 1 more than head | 3 | 1 |
| Looks that the rule does not turn | the same request | | 2,582 of 2,582 the same |
| Reported: a clue given | | 0 | 17 |
| Reported: a definite find with no clue | | 3 | 16 |

- **The price is higher than section 3 says.** Where a clue was on offer, the page gave it on 17 of 26 looks (65%; I had guessed half). Over the saved pages that is about 180 more finds beside today's 560.
- **When another hero notices, it is less sure:** 7 of the 40, 6 definite, and on one the page gave it to the hero who had looked. The other wrong page let a hero do what his own failed roll had denied him.
- **The strict form**, from the same rolls:

| | Of the 40 | Definite | Of all 721 lost pages |
|---|---|---|---|
| Wide (both skills, any hero there) | 40 | 31 | 394 |
| Perception only, any hero there | 18 | 12 | 204 |
| Perception only, by the roller (section 3) | 15 | 9 | 154 |

- **A shared look can hardly fail any more.** A helper gives Advantage, which adds 5 to the roller's score, so DC 15 is met by anybody with a bonus of 0 or more.
- **It also reaches acts that are no look,** where the Interpreter chose Perception for them (a hero calls to a drowning man, or challenges the woods).
- **What the page says:** the hero who notices has the success, by name, and the writers read no failure. The dice under the page and the DM screen show the failed die as it fell, then who noticed.

**Are the looks at DC 15 really hard? They are not ordinary, but mostly medium, which is what DC 15 means.** Two other blind readers, who did not know the DC, call 1 of 26 ordinary; 19 have something that hinders (fog, dark, haste), 4 are hard, and they differ on 2. At DC 10 they call 10 of 25 ordinary. So a new DC is not the better cure. The base is thin: 26 lines in place of the 50 I wanted, several of them no look at all. Mostly it is weather and gloom that hinder, and they are on nearly every page.

**Traps, ambushes and hidden foes: nothing changes that the player did not ask for.**

- **Looking for them** is a look like any other, so it is covered: 31 different saved lines look for a trap, a follower or someone lying in wait. A trap at DC 10 is then never missed by a hero who looks for it.
- **A trap nobody looks for:** no trap exists in the state before it goes off. The Resolver picks the harm after the dice, so there is no DC to compare a score with.
- **An ambush:** the party is never surprised in play. The surprise is built (#101), but no model is offered it, and a danger always warns first (#286).
- **A foe that the party was warned of** (#286): a look that is won by a roll holds back its attack on that page. In the test of the 40 looks a noticed look did not; since then it does (`679bb20d`), and it is an answer to the foe when it was aimed at the foe, both as for a won roll.
- **A foe who hides or sneaks** is a contest, which the rule does not touch. By the SRD the passive score belongs there. To do it, foes would have to roll to hide, which is a ticket of its own.

**If Ryan says yes:** the `compass` cassette recorded again (one of its looks is turned, so 8 tests fail until then); a review; the line in `rules-cuts.md`. XP for a foe overcome without a fight and the plot metric count a noticed look as won since `679bb20d` and `1c007aad`. If he says no, the branch is dropped.

## 6. Whole stories: the plan and the marks, written before any was played

Ryan has not answered yet. The stories are played now, so that the choice can be made with the result in hand.

- **Stories:** six new ones of 12 turns, two for each world, all exploring slowly (`evals/scenarios/slow-511`), with lines nobody has used. One seed (511), `--difficulty normal`, eval mode. Head is v2 as it stands in the branch's last merge.
- **Reading:** #358's sheet, section 3, word for word. Two blind readers a story, six in all. The two stories of one script are never in one batch. A story shows its dice, as the player sees them, so a reader can see that somebody notices without a roll; no reader is told that there are two builds.
- **Marks,** the mean over the six scripts and both readers:

| Mark | Needed |
|---|---|
| An act leads to nothing (`dead-end`) | at least 0.5 lower than head |
| Would play on | not lower than head |
| Too easy (`too-easy`) | at most 0.5 higher than head |
| Contradiction; something important is dropped (`forgotten`) | each at most 0.5 higher than head |

- **The price, reported and not a mark:** clues and truths for each ten pages; the leads of the act that are earned; stories where the act runs out of leads (`pace.fsx`).
- **What six pairs can show:** only a large change. In #481 a mark moved by 0.5 to 1 from story to story by chance. A failed mark is reported as failed; a passed one does not prove much alone.
- **Today's pace, from saved stories:** 2.8 to 3.3 clues for each ten pages in #481's exploring stories, 2.6 in the 24-turn ones. No act ran out of leads: 1 to 3 of 4 were earned after 24 pages, and in one soak story 3 of 4 after 60. One lead of a story gives a clue at a time and then rests a page, so clues cannot come faster than one in two pages for each lead, with two leads open at most.

## 7. The result: two of the five marks fail

Head `20261225-092909-511-stories-head` (v2 at `19f79b0a`) against new `20261225-092648-511-stories-new`: 72 played pages each, no failed turn. Notes and scores: `spikes/slow-511/readers/whole` (`stories.fsx` makes the story files again; they are not committed).

| Mark (mean of six scripts, two readers) | Head | New | Difference (90%) | |
|---|---|---|---|---|
| An act leads to nothing | 2.08 | 1.25 | -0.83 (-1.42 to -0.17) | met |
| Would play on | 2.83 | 2.58 | -0.25 (-0.58 to 0.17) | **failed**, within chance |
| Too easy | 0.33 | 0.00 | -0.33 (-0.75 to 0.00) | met |
| Contradiction | 1.25 | 2.17 | +0.92 (0.17 to 1.75) | **failed** |
| Something important is dropped | 1.50 | 2.00 | +0.50 (0.00 to 1.08) | met, exactly at the limit |

Not a mark, but also worse: the player's line is passed over (`ignored`), 0.92 to 1.50.

**The price:**

| | Head | New |
|---|---|---|
| Pages with a look where nothing was won | 17 of 49 | 9 of 52 |
| Clues for each ten pages | 2.9 (21) | 2.6 (19) |
| Truths for each ten pages | 1.11 (8) | 1.11 (8) |
| Leads of the act earned, of 4 | 1 in all six | 1 in five, 2 in one |
| Stories where the act runs out of leads | 0 of 6 | 0 of 6 |

- **Clues did not come faster here,** against what section 5 led me to expect. A story of 12 pages is too short to show an act running out. At one lead in 10 to 12 pages, four leads last 40 pages or more in both builds; that is a sum, not a measurement.
- **Do the contradictions come from the rule? I looked after the result, so this is a hint and changes no mark.** The three scripts that got worse are `bell-quay`, `compass-ledge` and `greyhollow-valley`. The worst is a man with a cudgel who becomes the victim (`bell-quay` page 10); the next is a cave whose large breathing thing is gone when the heroes go in (`compass-ledge` pages 8 to 10). By the count (`stories-score.fsx`), 3 of the 28 page marks for contradiction are on a page where somebody noticed something, and 6 on the page after one; 17 of the 72 pages have such a look. So the page of a noticed look is not itself the wrong one. **But the rule can feed the fault later:** the thing in the cave came into the story on page 5, by a noticed look. Head has the same line and the same rolled 1 on that page, finds nothing there, and has no such thing to lose. More is found, so there is more that the next pages can drop or get wrong. For `forgotten`, 7 of 22 marks are on a noticed page.
- **The dice line itself confuses nothing that I can see:** both `against-dice` marks and all 11 for `ignored` are on pages without a noticed look.
- **How sure:** contradiction is worse beyond chance by the interval. Would play on failed its mark too, but its interval includes no change.
- **Head was perhaps lucky:** #481's twelve exploring stories had about 2.1 for contradiction and 2.25 for play on. The new build lies near those and head below them on contradiction, but other readers read them.

**What it says:** the rule does what it is for, and the fault it aims at falls. It is not shown that the stories get better. I recommend not to land it on this; that is Ryan's decision.

**Next, if wanted:** six more pairs, the same scripts with another seed (about 35 GPU minutes), the same marks, counted over all twelve pairs, and no third set after that. If contradiction or play on fails again, drop the branch.

## 8. The second set, written down before it is played

- **Stories:** the same six scripts, seed 512, the same two builds, `--difficulty normal`, eval mode. New blind readers, two a story, the same brief and the same way of drawing batches.
- **Marks:** those of section 6, unchanged, on the mean over all twelve pairs. Section 7's two marks failed and stay failed for the first set.
- **The end:** if contradiction is more than 0.5 above head, or would play on is below head, over the twelve pairs, the branch is dropped. Any other mark that fails is told to Ryan with the question. There is no third set.
- **Beside it, no mark:** every contradiction that both readers of a story name, in both builds, and whether a thing that was found, or a look noticed after all, is part of it.

## 9. Twelve pairs: would play on fails again, so the branch is dropped

Second set: head `20261225-111252-511-stories2-head`, new `20261225-105656-511-stories2-new`; seed 512, 72 played pages each, no failed turn. Notes and scores: `spikes/slow-511/readers/whole-2` (`score.md` this set, `score-twelve.md` both).

| Mark (mean of two readers) | Second set: head, new | Twelve pairs: head, new | Difference (90%) | |
|---|---|---|---|---|
| An act leads to nothing | 2.08, 1.33 | 2.08, 1.29 | -0.79 (-1.21 to -0.33) | met |
| Would play on | 2.33, 2.42 | 2.58, 2.50 | -0.08 (-0.33 to 0.17) | **failed** |
| Too easy | 0.17, 0.00 | 0.25, 0.00 | -0.25 (-0.50 to -0.04) | met |
| Contradiction | 2.25, 1.50 | 1.75, 1.83 | +0.08 (-0.54 to 0.71) | met |
| Something important is dropped | 2.58, 1.33 | 2.04, 1.67 | -0.38 (-1.04 to 0.25) | met |

- **The mark fails by the least it could mean:** two points in 24 readings. The set cannot tell this from no change. But the mark was "not lower" and the end was written down before the run, so it holds.
- **The rise in contradictions was chance.** It was +0.92 in the first set and -0.75 in the second. Both intervals left out zero, so six pairs are too few for this mark, and its interval says too little.
- **What the rule wins may only change its name.** Empty acts fall by 0.79, but `goes-nowhere` (a scene goes on and nothing changes) rises by 1.00 (0.42 to 1.58): +0.25 in the first set, +1.75 in the second. It had no mark, and it is one of 21 codes looked at afterwards, so it is a hint. The readers' notes name one cause in both builds: a sound or a threat that comes nearer on every page and never arrives.
- **Pace over the twelve:** looks where nothing was won, 37 of 102 to 20 of 105. Clues for each ten pages 2.6 and 2.7, truths 0.9 and 1.1. The act ran out of leads in no story.

**For Ryan:**

> I tried a hero who notices a thing without luck when they are good enough at looking, and played twelve stories with it and twelve without.
> For example, Bram searches the sand and rolls badly, but Mira sees the boot print beside him; far fewer looks came to nothing.
> But the readers did not want to play on more than before, so I leave it out.

### The contradictions that both readers name

I read each one on its page and in the state (`contradictions.fsx`). How they are split into single points is my reading.

| Story | What goes wrong | A found thing? |
|---|---|---|
| **Head, 511** | | |
| bell-chapel p7 | The ring that Ysolde holds lies on the steps again | yes: who holds it was not stored |
| bell-chapel p8 | The seal has another mark than the first | yes: the summary had the right one |
| compass-shore-walk p9 | The dry rope is soaked | yes: the summary said dry |
| greyhollow-gate p11 | Niches with no marks have numerals | no: a failed look, then a won one |
| **New, 511** | | |
| bell-chapel p6 | The pouch lies in a dry hollow and in a puddle | yes: within one page |
| bell-quay p10 | The man with the cudgel becomes the victim | no: a person |
| compass-shore-walk p8 | Round the bend, then back at the jetty | no: a place |
| greyhollow-gate p8 | Fresh tracks, then dust that nobody has touched | yes: tracks are stored nowhere, but the last page was shown |
| greyhollow-valley | The sound is in the shields, then deep below | yes: stored three times, each time elsewhere |
| greyhollow-valley | Deep in the earth while they stand at the gate | no: a place |
| **Head, 512** | | |
| bell-chapel p8 | The thief is gone, then bursts out of the same door | no: a person |
| bell-chapel p5 | Moonlight in the morning (both mark the page, one says why) | no |
| bell-quay p9 | Behind the chapel, then at the steps | no: a place |
| compass-ledge p7 to p10 | In the cave, below it, on the ledge | no: a place |
| compass-ledge p8 | The smell of blood and tallow is gone | yes: it was stored and shown; a failed look took it back |
| compass-shore-walk p7 | A man weeps; round the bend it is a woman | no: a person |
| greyhollow-gate p4 | The journal seen on the ledge is not there | yes: a failed look took it back; it was also stored in the place they had left |
| greyhollow-valley p10 | The drumming stopped and goes on | yes: the state still said that it drums |
| **New, 512** | | |
| bell-chapel p5 | The crate goes to a gondola, its trail into the chapel | yes, the trail; the crate is no item |
| bell-chapel p11 | Alone, though the guard stands there | no: a person |
| bell-quay p12 | One smuggler is counted as two | no: a person |
| greyhollow-gate p9 | The alcove of the gate is on the landing below | no: a place |
| greyhollow-gate p10 | A scraping goes on in silence | no |
| greyhollow-valley p6 | The humming runes are dead | no: a failed look |
| greyhollow-valley p12 | The creature is on the stairs' top, then a sound below | no: a person |

- **Count:** head 12, of which 6 have a found thing in them; new 13, of which 4. **A look noticed after all is part of none.** One reader alone names two such: the cave's creature (section 7) and a scrap of paper under a guard's boot that turns up by a pillar (`bell-chapel` 512, page 9).
- **So finds that are forgotten are not what the rule makes worse.** There is no rise over the twelve to explain, and head has as many of them.

### Which record is missing

**None explains these.** Of the 10 with a found thing, the right words were in front of the writers in at least 5 (seal, rope, tracks, smell, journal). In 2 of the 10 (journal, smell) a failed look took the find back, which is #499. Four gaps are real, but small here:

1. **A find on a page where the heroes come to a new place is stored somewhere else.** It happened to five things on four of the 288 pages (`finds.fsx`). Each page shows the thing where the heroes now stand; the state has two of them in the place they left (pouch, journal) and three on the stairs (brazier, meal, chest). The journal is in a shared contradiction, but the last page still showed it to the writers, so the wrong place goes with the fault and is not shown to cause it. Why the Resolver names another place I did not look at.
2. **Who holds a find that the page says was picked up** (the ring; near #449).
3. **A sound that has stopped, or tracks and trails:** the first stays in the state for good, the others are never stored.
4. **What a thing looks like** (`Item.Description`) is stored and never shown again: about 100 characters a page. It explains none of these alone.

**The more common cause is no find at all:** where the heroes stand inside a place, and who a person is, 11 of the 25. #499 (a failed look takes back what was found) covers the journal, the smell and the runes.
