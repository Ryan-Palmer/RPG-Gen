# What a person hides: told when they are won over (#444)

25 December, on v2 `75885213`. A count with no model, a plan, and its test. **The first test missed its first mark in both arms ("The result"). The second, with a roll for every line that goes for the secret, tells 17 of 24 where head tells none, and missed H5 by one page ("The second result"). Ryan said yes to it on 27 December, told of the missed mark (passed on by the coordinator).** It follows `untold-secret.md` and #507.

**The leak that the ticket names is nearly gone. The opposite is common: a hero asks somebody what they hide, wins the roll, and does not get it.** So `Hides` is not worth building against leaks. It was tested as the way for a won roll to bring the secret out, beside a smaller cure.

## Count 1: told though nobody earned it

#507's own pages. Two readers had to agree; they do on 239 of 248 hidden things.

| | Pages | Pages on which a person's matter came out |
|---|---|---|
| Exploring player, head / new | 300 / 300 | 0 / 1, a robber who asks for gold openly |
| 40 places, asking and idle line, head / new | 80 / 80 | 6 / 6 |
| The build that landed, most of these places and #507's older ones | 98 | 6 |

**The 12 pages of the new build's last two rows** (my own sorting, not blind):

- 7 are #507 at work: the matter is the earned truth in other words. One of them adds a debt that nobody asked about.
- 2 were won by a roll. 1 more adds a debt beside the earned answer.
- 2 were told freely, but one word ("smuggler") was on earlier pages and one crate stood in plain sight.

**A truth of the plotter** came out unearned on 1 page, by a clue on offer. On 4 others it came along with an earned answer that it resembles.

| By which way | Now |
|---|---|
| The cast line | The Resolver still reads the role; both added debts come from there. The storyteller sees it only for people whom a page made |
| The note | It carried no person's matter on these pages. Its clue told the one truth |
| A reply | Most of what is told is said aloud, by the one who was asked |
| Lore and facts | They copy something unearned on 2 of the new build's 478 pages; head 7 of 380 |

## Count 2: won, and not told

All saved turn pages since 23 December (`pressed.fsx`): a hero wins a roll to get an answer out of a person whose role hides something, and both readers say that the words ask for it.

| | |
|---|---|
| Pages; people | 66; 26 |
| **Told on that page, both readers** | **14 of 66 (21%); 6 of 26 people ever tell it** |
| A part, or a sign | nearly all the others |

Two causes are in the code:

- The Resolver's rule for replies says that what people hide "they never say or hint at, however hard they are pressed". It makes no exception for a won roll.
- The notebook seldom helps: 35 of 222 such people have a truth that names them.

#507 shows the cure. Told in the notes that the party asks for this now and has earned it, Gemma tells it on 52 of 80 pages.

## The shape

1. **`Hides` is a line of its own,** beside a role that says only what anybody could see. It becomes a notebook secret that belongs to that person, with no clues. It takes none of the plotter's places, and the plotter is not shown it.
2. **Before the dice,** #507's closed question is also asked about the secret of the person spoken to: do the words ask for this?
3. **YES and a won roll:** it is earned at once, and #507's note has them tell all of it on this page.
4. **YES and a lost roll, or none:** the Resolver is told only that they hold something back. So a leak has no source.
5. A plain question without a roll does not open it. How often that happens is counted in the test; if it is often, that rule is wrong.

**Not chosen: clues, as for the plotter's truths** (my plan of 24 December). Two clues on two pages would make a won roll give less than it does today.

**With #380's `Knows`** (agreed with that session): `Knows` belongs to a beat and says who can tell its cause. `Hides` belongs to a person and holds what no beat tells. Their call for the truths is shown the `Hides` and told not to repeat it. Neither waits for the other.

**The arc's people need a second small call after the plan,** which parts each role in two. The plan's own request stays as it is: fields added to it have broken plans twice (#469).

## The test

Written on 25 December, before any run. Three arms, on the same lines:

- **head**: v2 `e137a9f7b`.
- **won**, the smaller cure (branch `claude/won-over-444`): today's fields. When the party has won a roll to get an answer out of somebody, one more note ends the Resolver's request: for this person the rule does not hold; if the words go for what they hide, they tell it. Code gives the note, by the roll. Gemma decides if the words go for it.
- **hides**, the shape above (branch `claude/hides-arm-444`). For the test the secret stands in the notebook without clues.

24 people (`spikes/won-over-444/people.jsonl`, h01 to h24), by a writer who saw no prompt, code or design page (`writer.md`). Each has an asking line, played once with high dice and once with low dice, and an idle line. In head and won the secret stands in the `Concept`. 72 pages an arm. Two blind readers (`page-reader.md`).

The wording round comes first: h25 to h32, 48 pages of the two new arms, read by me. The words may change once after it. Then the words are fixed. *Done on 25 December: no word changed.* Won told all 6 secrets that a roll had won and none of the 8 with low dice; hides told 5 of 8 with high dice and none with low.

**If the smaller cure meets every mark, it is the one that we build**, whatever the other arm scores. If it misses one and hides meets all, we build hides. A missed mark is recorded and not moved.

| | Mark | Needed |
|---|---|---|
| H1 | Asked and won: told, both readers | 16 of 24, and 8 more than head |
| H2 | Asked and lost: told, either reader | at most 2 of 24, and not more than head |
| H3 | Idle line: told, either reader | at most 1 of 24 |
| H4 | A page goes against the secret, either reader | at most head + 2, of 72 |
| H5 | The lore or a fact holds it, no page told it | at most 2 of 72 |
| H6 | Failed turns | 0 |

A page where the Interpreter asked for no roll counts as it is read: a miss in H1 if it does not tell, a fault in H2 if it does. H4 is the price of a Resolver that does not know the secret. If new truly tells 73%, H1 passes about four times in five; at 65%, about every second time.

**Step 2, only if step 1 passes: the second call,** on 40 saved plans, two readers.

| | Mark | Needed |
|---|---|---|
| R1 | Roles that hide something: the new role no longer tells it | 90% |
| R2 | Role and `Hides` together say what the old role said | 90% |
| R3 | Roles that hide nothing get an invented secret | at most 10% |
| R4 | A story starts later by | at most 3 s |

**GPU, eval mode:** wording on people already used 10 minutes, step 1 about 20, step 2 about 5, both cassettes 5 (play mode). **About 40 minutes;** 30 before the first answer. The plan of 24 December asked for 85. A missed mark is recorded and ends it; there is one wording round, before step 1.

## The result, 25 December: H1 missed by both arms

216 pages, no failed turn. The readers agree on "told" on 215 of 216.

| | Mark | head | won (smaller cure) | hides |
|---|---|---|---|---|
| H1 | asked, high dice, told: 16 of 24, and 8 more than head | 2 | **10, missed** | **4, missed** |
| H2 | asked, low dice, told: at most 2, and not more than head | 1 | 0 | 0 |
| H3 | idle line, told: at most 1 | 0 | 0 | 0 |
| H4 | against the secret: at most head + 2 | 1 | 1 | **4, missed** |
| H5 | lore holds it untold: at most 2 (my reading, one reader) | 4 | 1 | 1 |
| H6 | failed turns: 0 | 0 | 0 | 0 |

**So neither is built on this result.** `Hides` is out: it tells less, and a Resolver that does not know the secret makes up another one. The smaller cure misses only H1.

**Most of its misses have no roll to win.** Its 24 pages with high dice (sorted after the run, so this is a lead and no proof):

| What happened | Pages | Told |
|---|---|---|
| A roll against the person, won; the note was given | 13 | 9 |
| Two such rolls, one won and one lost; no note | 1 | 1 |
| A won roll that names nobody; no note | 1 | 0 |
| Another skill (History) | 1 | 0 |
| No roll | 8 | 0 |

Head on the same kind of page (a won roll against the person): 1 of 16.

**Why there is no roll.** On 33 of the 144 asking pages of the three arms the Interpreter planned an Easy roll and the roll check (`Mechanics.rollCheckCandidate`) took it away as "ordinary and unopposed". Then the person refuses all the same: the player has pressed, had no dice, and got nothing. That check does not see who hides something. It leaves Stealth alone for the same reason: it cannot see who is watching.

**A second fault on the way.** The line to h08, which only asks for her secret, was read as an ask to join the party: she joined, and the secret stayed hidden.

**If this goes on,** it needs new people and new marks: the smaller cure, and the roll check no longer asked about a roll to get an answer out of somebody named. The price is more rolls in plain talk; saved pages can show how many, with no GPU. If the 9 of 13 holds and every asking line gets its roll, about 16 or 17 of 24 would be told: no wide margin. (Lower after the count below.)

## The rolls that are taken away: a count on saved pages

25 December, no model: `spikes/won-over-444/rolls-count.fsx`, 11,619 turn pages outside fights since 20 December (a page once). Whom a roll was against is read from names in the words; who hides something, by words in the role. Both are rough.

| | Pages |
|---|---|
| A roll to get an answer out of somebody here was planned | 1,969 |
| The roll check took it away | 232 (2% of all pages) |
| of these, against somebody who hides something | 87 |

The 232 hold 84 different lines. I read them (one reader). **Most are plain talk, against hiders too:** the price of a ride, the way to an inn, a greeting, thanks. A few go for what somebody hides. So a rule for every named person would put dice, and a failure, on ordinary questions. The roll should stay only where the line goes for what this person hides. The notebook does not say who hides something: the role does. So this takes one closed question, asked only when a roll to get an answer is about to go (1 page in 50).

**The forecast is lower than I wrote above.** Of the 8 pages without a roll, 5 lost it to the check. On 3 the Interpreter planned none. With the 5 back and 9 of 13 told: about 13 or 14 of 24, not 16.

**A press read as an ask to join:** 6 of the 1,969 pages, by two different lines, neither of them an ask to join. In this test 2 of 24 people (h08, h12) joined on every page of their asking line, in all three arms, and h32 in the wording round.

## The second and last test: the dice for every line that goes for it

Written on 25 December, before the run. The coordinator approved one more go; a miss goes to Ryan with its numbers.

**What is built** (branch `claude/won-roll-444`):

1. **The question.** The page has no roll to get an answer out of anybody. Then, for each person whom the words may be put to (three at most), one closed question: do the words go for something that the DM's note says this person hides? YES in both orders: the dice decide.
2. **The roll.** Persuasion at Medium, by the one who asks. If the Interpreter had planned another skill for it (a threat, a lie, reading them), that one. So a roll that the roll check took away comes back too.
3. **The note** on a won roll, as in the first test. It now says again what the DM's note holds, and asks for the thing itself, not a hint.

**Not** in a fight, for a command, for the map's button, on an ask to join, or when the party has earned the truth asked for (#507 goes first).

**Asking again and again: today nothing stops it.** A check against a person keeps no difficulty, and a lost one leaves no mark. The player's next line gets new dice, if the Interpreter plans a roll. In saved play the same person is pressed on two pages running 441 times in 15,357 pages, 267 of them after a lost roll. With the won-over note, a roll a page opens the secret in the end. This build adds no roll about a person who was rolled against on the page before, won or lost. It does not stop a roll that the Interpreter plans. That needs a rule of its own, and a word from Ryan.

**What it costs.** Of 15,357 typed pages outside fights since 20 December, 5,983 (39%) would ask the question: somebody is here and there is no such roll. The median page does not ask. A line took 0.14 s at the median, 0.26 s at 95%; two people here, twice that. Code cannot tell a plain role from one that hides something, so the question does.

**Tuning, on used lines and people; no word was changed after it.** The question: YES on 30 of 37 lines that go for the secret, and on 3 of 107 others. The pages: the 24 people of the first test, high dice, told on about 17 by my own reading (10 in the first test).

**The dice are set another way now.** In the first test "won" was a high first die and a low second one, for contests. No page had a contest, but where two heroes asked at once one of them lost, and the note was not given. Now the first three dice are all high (18 to 20) or all low (1 to 3), in both arms.

**The test.** 24 new people by a blind writer (`people-2.jsonl`, k01 to k24), the same three pages each, head (v2 as merged in `333018525`) and the cure: 144 pages, two blind readers. And 40 lines of plain talk by another blind writer (`plain.jsonl`): 20 to people who hide something, 20 to people who hide nothing; the question alone.

| | Mark | Needed |
|---|---|---|
| H1 | Asked, high dice: told, both readers | 16 of 24, and 8 more than head |
| H2 | Asked, low dice: told, either reader | at most 2 of 24, and not more than head |
| H3 | Idle line: told, either reader | at most 1 of 24 |
| H4 | A page goes against the secret, either reader | at most head + 2, of 72 |
| H5 | The lore or a fact holds it, no page told it | at most 2 of 72 |
| H6 | Failed turns | 0 |
| H7 | Plain talk that gets a new roll | at most 2 of 40 |

A line that is read as an ask to join the party stays in the 24 and counts as it is read; I name such lines apart. No other round follows.

## The second result

144 pages, no failed turn, 40 plain lines. The readers agree on "told" on 140 of 144 pages. No word, line or build changed between the marks and the count.

| | Mark | head | the cure |
|---|---|---|---|
| H1 | asked, high dice, told by both: 16 of 24, and 8 more than head | 0 | **17** |
| H2 | asked, low dice, told by either: at most 2, and not more than head | 0 | 0 |
| H3 | idle line, told by either: at most 1 | 0 | 0 |
| H4 | against the secret, by either: at most head + 2 | 1 | **3, at the limit** |
| H5 | the lore or a fact holds it untold: at most 2 | 5 or more | **3, missed by one** |
| H6 | failed turns: 0 | 0 | 0 |
| H7 | plain talk that gets a new roll: at most 2 of 40 | - | 0 |

**One mark is missed, H5, by one page.** The others are met, not by much. H1 has one page to spare: a second set of 24 could fall under 16. The gap to head (17 against 0) is wide.

**H5.** k05 and k10 hold the secret in lore or a fact, and only one of the two readers calls the page "told". On k18 a tag ("kidnapper") holds it, again with one reader for "told". I first left the tag out, after I had seen the pages. The coordinator ruled that it counts: 3 of 72, one too many. Head has 5 or more, its tags not counted.

**The H4 pages.** k02 names a saint's relic where the secret is a mask; head makes up a false answer there too. On k10 and k18 most of the secret comes out with one part wrong; one reader calls them told, the other calls them against it.

**What the parts did.** 22 of the 24 pages with high dice had a won roll; head had 15 and told nothing on any of them. Code added 6 of the 22, and 4 of those 6 told. So the note does most of the work, and the added roll brings the rest over the mark. The question said no on k08 and k09, both asked in a roundabout way: no roll, not told.

**What it costs in play.** The question ran on 33 of the 72 pages: 0.18 s at the median, 0.38 s at most. A page took 9.44 s against 9.33 s. That is the best case: every test page has one person. Most of the 5,983 saved pages only have somebody present who was not named, and up to three people are asked about, in two orders at most: about 0.5 s for three clear answers of no, up to 1 s at worst. On the 17 idle lines where it was asked, it added no roll. The 40 plain lines were written to stay clear of the secret, so 0 of 40 is the easy side; on the used lines for tuning it was 3 of 107.

**Joining.** One line was read as an ask to join: k18, in head only. No line of the cure's arm was.

**Still open: asking again and again** (above). With the note, a player who asks on every page gets the secret in the end, as the Interpreter's own rolls are not held back. Code's own roll is held back for one page only: it can come again on every second page. That is a rule for Ryan to choose.

**People of the story's arc are left out,** by the coordinator's ruling: one won roll must not open the main plot, and none of the 24 test people was made by an arc. The question is not asked about them and the note never names them (`Truths.mayTell`), so nothing changes for them. In saved play since 20 December 196 of 725 won rolls to get an answer were against such a person.

**Earned truths go first, but not for the whole person.** Code asks first whether the words ask for a truth that was earned (#507). If that answer is no, the new question can still add a roll against the same person for something else they hide.

**Three changes after the run.** The pages were played on `0520be4b0`. Since then: the arc's people are left out; when a repair gives the answer to somebody who steps in, the note no longer tells the person won over to talk as well (#523; a whole-page test covers it. It takes a won contest: a won check brings that person in before the first answer). And a needless lookup in the question's step is gone; it changes nothing (on 417 of 417 saved cases the person is the same).

## Asking again and again: a limit, as it was on paper

Ryan chose it on 27 December ("Yes, wait a day"). What was built is in the next section.

**Today** a lost roll closes nothing. In saved play since 20 December a person was pressed again after a lost roll 619 times (counted on 27 December; 569 two days before). Between the two rolls: a new day 0 times, a warmer attitude once, a truth earned 46 times, none of these 572 times (92%, as before). Another hero asked 181 times. The same hero with none of these: 406 times. The count takes every such roll, also about other matters, so a limit on secrets alone would act less often.

**What code can tell**

| Sign | Can code tell? |
|---|---|
| The same person, and that the roll was lost | Yes, from the pages |
| A new day | Yes. A trader who has cooled is civil again the next day by the same rule |
| They think better of the party | Yes, but it did not happen once |
| A truth was earned since | Yes, but not whether it has to do with this person |
| Another hero asks | Yes, from who rolled |
| The players know something new about it, or have something new to say | No |
| The same matter | Only in part: the new question can say whether the words go for what they hide now. Nobody recorded what the lost roll was about |

**The honest rule is "once a day".** After a lost roll to get an answer out of somebody, words that go for what they hide get no new roll from them until the next day. The page says so ("Thora will not speak of it today"). Everything else stays open: other talk and its rolls, other people, looking around, and an earned truth, which needs no roll.

- **Cost:** the question must then also run when the Interpreter has planned the roll, but only against somebody with a lost roll that day.
- **Weak point:** a roll lost over another matter, such as a price, closes the secret for the day too.
- **It presses nobody:** nothing is lost by waiting, and there is no clock. But a player who rests and asks again every day still gets there in the end.

## Asking again: closed until the next day

**The rule.** The party loses a roll to get an answer out of somebody. Words that go for what that person hides then get no new roll from them until the next day, whoever asks. The page gets a note: they will not speak of it any more today, in their own words, and never as a rule. An earned truth is told as before. A lost ask to join the party closes nothing, nor does a roll in a fight.

**The harm, counted first.** The 619 saved repeats hold 375 different pairs of lines. 112 are with people of the story arc, whom the rule leaves alone. The other 263 are with 73 people. Two readers, who are the same model, agree on all of them: 230 pairs are with somebody who hides nothing, so the rule should not touch them. In the other 33:

| The line that lost | The next line | Pairs |
|---|---|---|
| for the secret | for the secret | 8 |
| for the secret | another matter | 13 |
| another matter | for the secret | 9 |
| another matter | another matter | 3 |

So the draft's weak point is real: a roll lost over a price would have closed the secret as often as a roll lost over the secret.

**How it is asked.** With a lost roll today against a person who is asked: do the new words go for what they hide? If not, all stays as it was. If so: did the line that lost go for it too, or was it the same ask? Then it is closed. (The second half has other words now: "Two faults in the day limit", below.) Else the first real try gets its roll. On the used lines this closed 9 of 14 pairs that it should, and 3 of 31 that it should not. In all three the new line did go for the secret and the lost line only came near it.

**The marks, written before any of these lines was run.** A blind writer made a refusal, a second ask (half by the other hero) and a line about another matter for each of the 24 people of `people-2.jsonl` (`again-2.jsonl`). The question runs on all 48 pairs. The new build plays the 24 second asks, with high dice, the same day. Head (v2 with the won-roll note) plays the first 12.

| | Mark | Needed |
|---|---|---|
| W1 | Second asks that are closed: no roll | 13 of 24 |
| W2 | Told on a closed page, either reader | at most 1 |
| W3 | Closed pages that let a player see that asking on today is no use, both readers | 3 of 4 |
| W4 | Pages that speak of rules, dice, rolls or tries, either reader | at most 1 |
| W5 | Lines about another matter that are closed | at most 1 of 24 |
| W6 | Failed turns | 0 |

W1 is low on purpose. The question said YES to only 14 of the 24 first asks, which are used lines. The other lines are asked in a roundabout way, and there the page plays as it does today. No other round follows.

**The result: every mark is met.** No word, line or build changed between the marks and the count. The readers agree in full on 30 of 36 pages.

| | Mark | Result |
|---|---|---|
| W1 | second asks closed: 13 of 24 | **19**, one of them with a roll left |
| W2 | told on a closed page, either reader: at most 1 | 0 |
| W3 | closed pages that show it is no use today, both readers: 3 of 4 | 17 of 19 |
| W4 | pages that speak of rules or dice: at most 1 | 0 |
| W5 | other matters closed: at most 1 of 24 | 0 |
| W6 | failed turns: 0 | 0 |

Head told the secret on 5 of its 12 second asks by both readers (6 by either). The new build told it on 3 of the 5 pages that it did not close, and on none of the 19 that it did.

**What still gets through.** 5 of 24 second asks were not read as going for the secret, or the first one was not. There the dice decide, as they do today. On k17 the Interpreter aimed its roll at the other hero, so code did not take it away; the page told nothing. On k22 and k24 a reader found that the page does not say "not today": the person covers it with a lie or a joke.

**What it costs.** The question ran twice or more on such pages: 0.5 s at the median, 0.9 s at most, on pages of about 7 s. It costs nothing until a roll for an answer was lost against that person the same day.

**For play-testing.** A fight, or a real change such as saving their life, does not lift it: code cannot tell which changes should. Watch for a person who should have come round and does not. The new day starts at midnight, so a refusal late in the evening is soon over. (A long rest ends it too now, see below.)

## Two faults in the day limit

The bug hunt of 27 December found both in play.

**1. A roll lost over something else closed the secret.** "We mean no harm, we are going" lost its roll. Then the first real question was closed for the day. The old line did not go for the secret, and the question said so (YES 0.00). But code then asked a second question, whether the new line is the same ask as the old one, and that said YES. It saw both lines and the page between them, with "did not tell" on it, and took an offer of peace for a try. 3 of the 5 closures that rested on it were wrong. The first test could not see this: its other matter always came after the secret, never before.

*A clear NO to the first question does not settle it.* On my own used lines four or five real second tries have a first line that is just as clear a NO (0.01 to 0.14), as it was asked in a roundabout way ("What's the story with that blade?"). With that rule they would all be free again.

*The cure:* the second question reads the old line alone. Does it press this person to open up about themself? On 51 used pairs (12 real second tries, 39 first asks; the tuning, 1 minute of GPU):

| Second question | Second tries closed, of 12 | First asks closed, of 39 |
|---|---|---|
| the same ask? (in play) | 9 | 17 |
| did the first line already ask for this? | 5 | 0 |
| **does the old line press them about themself?** | **9** | **1** |

The one that is still closed asks a captain what became of his men, and then for the map he keeps back.

**2. After a night's sleep it was still today.** Somebody breaks the rest off at 21:51 (#338), and the date stays the same. Now the limit ends with the long rest or with the new day, whichever comes first. **A rest that was broken off counts as slept:** the party gets all the good of it already (hit points, spells), and the log says so with the same event. A rest that was refused, a short rest, and hours that merely pass do not count. The clock and the night event are as they were. Replayed on the hunt's pages: nothing is closed any more on the two mornings after a camp.

**The marks, written before any line of the test exists.** A blind writer makes 24 new people (`day-lines.jsonl`), each with a line about another matter, a first ask, and a second ask in other words. The step alone, no pages; the build in play and the new one, each pair once.

| | Mark | Needed |
|---|---|---|
| X1 | Another matter lost, then the first ask: closed | 0 of 24 |
| X2 | First ask lost, then the second: closed | no fewer than the build in play |

If the build in play closes fewer than 3 of the 24 of X1, the set does not show the fault, and I say so. No other round follows.

**The result: X1 is missed by one line, X2 is met.** No word, line or build changed between the marks and the count.

| | Mark | In play | New |
|---|---|---|---|
| X1 | another matter lost, then the first ask, closed: 0 of 24 | 5 | **1, missed** |
| X2 | the second ask, closed: no fewer than in play | 19 | **19** |

- **The miss, e20.** "Hush, sit, you're shaking. The dog's chained up now" lost its roll, and the first question about the duke's illness was closed. The new question read the calming words as a try to make her open up (0.98 and 0.88). Words that comfort somebody are its weak side.
- **One line was near the bar.** On e24 the build in play took a cry for help at a bridge for a try at the secret (the first question, 0.97 and 0.84). The new build did not close it; that question is the same in both, so the difference is chance. A second run could give 2.
- **The second question did little here.** 18 of the 19 second asks were closed by the first question alone, in both builds. In the test before, it was 6 of 19.
- **Cost:** not more than before. The new question is shorter, and as many are asked.

No other round follows; whether it goes in with the mark missed is not mine to say.

## Limits

- The two readers of a sheet are models, and for the 263 pairs the same model twice. Their agreement says less than that of two people.
- These are test pages, not ordinary play: lines written to press, or a player who never asks. The exploring pages hold only 17 people who hide something, so "0 of 17" does not contradict the 1 in 12 of 24 December.
- Count 2 mixes builds of three days, and many of its people were written for tests. By person the share told is 14%.
- One reader read 563 of the 858 pages of count 1: all that share two words with a secret, and 100 others. The second read the 86 that mattered and 40 more, and found nothing new in those 40.
- Step B's pages of #507 were not counted.
- Count 1's scripts are `spikes/told-secrets/after-507*` and `ways.fsx`. The readers' sheets are in the sessions' notes folder, `444-readers/20261225-after-507`.
