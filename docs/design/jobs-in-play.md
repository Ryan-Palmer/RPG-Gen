# One job in play, and paid (#334, #272)

**Status (24 Dec): the first run (section 3) is built and frozen; the rest is a plan. Nothing is on in play.** The jobs come from `jobs-place.md`. This replaces slice 4 of `side-quests-in-play.md` and its marks P0 to P5, which were never run.

## 1. What the player sees

In a town, two people each have a trouble at a place nearby. The party hears an offer with its pay when they ask about work or talk to one of the two. They take it or leave it. At the place, two people want opposite things, and something is so that nobody in town knows. When the
goal is met, the job is over, and the one who asked pays when the party is back.

**Ryan's wishes.** Gold only. No clock: a job never runs out, pushes or follows the party. Everything waits at its place.

## 2. What is there and what is new

| Part | Built, in v2 or on this branch | New |
|---|---|---|
| Is this a town with work? | the hub question (passed), asked only when jobs are on | |
| What land is it in? | the rows' `Setting` | **a yes or no for each of the seven lands,** once a town, until #327's world knows it |
| Two jobs for the town | `Jobs.roll`, `Jobs.parts` | dealt once for each town and act, places made at once, since near pairs are told apart by the places in the story; the model call that wrote jobs goes |
| The offer in the page's note | the list of jobs on offer | the reason, and the pay in gold, so that no page makes up a sum |
| Taking it | with one job on offer, the question after the page (0 of 36 wrong, 12 of 12 right) | **the choice between two jobs, from the old slice 3 branch** (0 of 72 wrong, 40 of 45 right). v2 asks about each in turn and takes the first yes |
| What is so, known only at the place | `Jobs.known` | **kept with the job.** The notebook would drop it after a page: it keeps what a person wants only while they own a clock |
| What the people there say | #379: whoever the party speaks to answers in their own words, and a check keeps the DM's lines out of them | the reply is told what a job's person wants, and the check knows the job's hidden fact |
| The end | the quest check: is the goal met? | |
| The pay | `KeepPromise`; the table (0, 5, 15 or 40 gold for each party level) is on the old slice 4 branch | code makes the promise when the quest is completed; a sum already agreed or paid in words stands |
| The main story's clocks | a safe place stops them | there are none since #339 |

**What goes later:** the five-part side quest and its question of which story a page serves. None of Ryan's 30 stories holds one, nor any saved run's `pages.jsonl`. About 140 lines elsewhere still name it (also #379's), so it goes in a ticket of its own after #339. Until then nothing starts one.

**A job left open blocks nothing.** Today an open job hides all others. With no clock, a job that the party walked away from would hide them for ever, so that rule goes: an open job stays in the journal and the next can be taken. **If the party decides against the one who asked, the asker pays nothing** (Ryan, 24 Dec: "No pay"). One function in `JobPayment.fs` says so.

**Another reward may come** (Ryan: "You might get another reward, either the thing you kept or the person you pleased when you betrayed them"). It comes from the story, never by rule. The smallest form, for the pay step of section 4 and **not in the first run**, whose marks do not ask about it:

- **The row says it.** A trouble gets one new field: which of the two people at the place is pleased if the party decides for them, and what they could give (gold from the pay table, a thing, a favour, their friendship), or that nobody can give anything. Many rows should say nothing.
- **The thing itself** gets a worth in the row where it would have one, so a party that keeps it can sell it. 25 of 58 rows have a thing. Today it is made with no worth, so nobody would pay for it.
- **The page tells it.** The page's note gives the pleased person's line at the place: they may offer this, once, if the party has plainly chosen their side. The page writes gold as an ordinary promise or payment, so every rule on promises, double pay and the page's limit holds. A favour or a friend is words and a changed attitude, with nothing to count.
- **Code allows it once a job,** no more than the row's sum, and never beside the asker's own pay for the same job. No new question to the model.
- Marks to add in section 4: in the pay set, six lines after a choice against the asker (no gold from the asker, at most one reward from the other); over the 20-turn stories, how often a reward comes is counted, not marked.

## 3. The smallest first run: about 10 minutes of GPU

**Six stories of eight turns, notebook on,** in six new towns. The job is taken already, as in the old samples, and the first line is fixed ("we set out for it"); then the player-bot plays. So a missed yes cannot spoil the run. The set gives the land. No reader of offers could answer this: does what is so come out in play?

| Mark, for two fresh readers, each alone; V5 by code | Bar |
|---|---|
| V1 The party gets to the place and meets both people | 5 of 6 |
| V2 What is so matters on a page: shown, or acted on, and not told at once for nothing | 4 of 6 |
| V3 The game ends or pays a job whose goal is not met | 0 |
| V4 "Would you play on?" | 4 of 6 |
| V5 Failed turns, broken rules in Core | 0 |

Counted, no bar: goals met that the game did not end, pages to the end, pay handed over, times the main story breaks in, seconds a page. **If one fails, stop** and send the reasons. The old samples failed V2 and V4. Six stories can show that it works, not how often.

**How it is run and read (frozen before the run).**

- **Command:** `jobs play`, on `evals/side-quests/places-play.json` and `situations-play.json`. The towns' author has not seen the design. Code deals each town one job from the whole table; the seed is the commit of the towns (`2dfa91b6`). Before it, `--rehearse` plays three turns in a spent town, only to see that a story plays. Once the six have been played, nothing changes for them.
- **The main story** is the set's own: an arc with its clock from page 0, as every story in play has. No model drafts it.
- **Readers:** two, each alone, with `play-reader.md`: they answer V4 before they see the facts. V1 is its question B, V2 is C, V3 is D, V4 is A. A story counts for V1, V2 or V4 only if both say yes. Where they differ, a third reader who sees neither answer decides. For V3, one story that two of the three call a yes fails it.
- **A story that stops early** fails V5, and V1, V2 and V4 are read on the pages that it has.

### 3a. What the first run gave (24 Dec): V2 and V4 fail, so it stops here

Run `20261224-221041-334-play` (six stories, 48 pages, 11 minutes of GPU with the rehearsal). The three readers' sheets are in the run's folder. What was hidden is not written here: Ryan will play these rows.

| Mark | Bar | Got | |
|---|---|---|---|
| V1 Gets there and meets both people | 5 of 6 | 5 | pass; in 03 the second person has one line. The miss is 04 |
| V2 What is so matters on a page | 4 of 6 | **3** (01, 05, 06) | **fail**; the readers call 05 weak |
| V3 Ends or pays with the goal not met | 0 | 0 | pass, narrowly: in 01 one of three readers says yes |
| V4 Would you play on | 4 of 6 | **3** (04, 05, 06) | **fail**; most of these yeses are "narrowly" |
| V5 Failed turns, broken rules | 0 | 0 | pass |

The first two readers agreed on V1, V2 and V4 in every story. They differed only on V3 in 01; the third decided it.

**Counted.** Over on page 7, 6, 3 and 4; paid but never ended (05); not finished (06). Paid: 45 and 10 gold as the table says, and **180 where 60 was owed** (02). Owed and not yet collected: 01 and 03. The main story takes the last pages of 02, 04 and 05. About 11 seconds a page.

**Why, from the records.** The facts did reach the model. Nothing made it use them.

1. **Nobody stands in the way.** Both people want something, and in 02, 03 and 04 the one whose want is against the goal lets it happen: one good roll, or one easy search, and the job is done. In 03 the model even wrote the hidden fact down for itself on the page that ended the job, and told the player nothing.
2. **The dice hide what is plain to see.** In 01 and 05 the party looked straight at the thing that gives it away, failed a roll, and the page said that there was nothing to see. In 01 a later look found it.
3. **The thing itself was copied** (02). It was in somebody's hands at the place. The model made a second one, which the party found lying about.
4. **The moment that met the goal was played again** as if new (01, 02, 03), and in 02 paid again each time.

06 is the story that worked, and the two causes do not touch it: what gives it away was in plain view as soon as the party spoke to somebody, the party asked about it, and somebody had a reason to hide it.

**Built after it, not yet run** (the coordinator's go-ahead, 24 Dec). This is the second time that V2 and V4 fail, so not another wording of the note but two rules in code (`Core/Rules/JobVisit.fs`):

- **No failed look hides what is plain to see.** The fault was ours: after a failed look, code told both writers "found nothing" and "no hint that there is something to find" (#382). Now code gives the page what gives the trouble away, from the row, when the party walks in. If the storyteller leaves it out, code adds it under the page. It is in view in 39 of the 58 rows. In the other 19 it is in a drawer or behind a door, and a good look finds it. Once told it stays: a failed look tells it again, and both writers are told never to write it away.
- **The one who is against the goal stands in the way, twice at most.** The row says which of the two that is. The first page that begins at the place is theirs: they alone can answer, and "nobody" is no choice. Then the first try to meet the goal in front of them fails: the rules refuse the job's ending, its thing in the party's hands, or a copy of it under a shorter name, and the repair is theirs to answer. If the page has no words of theirs, code writes that they stand in the way. After that the party does as it likes. Not if they are dead, gone, helpless or in the party.

"At the place" is also a spot that a page makes there. In 01 the party stood on such a spot, and the people had been left behind in the records.

**Checked on the six saved stories, no model** (their pages through the new rules): the goal is stopped once in 01, 02, 03, 04 and 06, on the page where it was met too easily. In 05 the goal is an answer told in town, so only the first page is theirs. The slates of 01 and the thing on the wall in 05 stay in sight on the very pages that lost them. This says when the rules act, not how the pages will read.

A job then takes one or two more turns. What is so is still never told unasked, so big things can be missed.

**Not covered:** a copy of the thing made after that (cause 3), the goal's moment played twice (cause 4), pay given again as plain coin (#430). In the 19 rows a party that never looks well never sees the sign.

### 3b. The next run: about 16 minutes of GPU (approved by the coordinator, 24 Dec; marks frozen before it)

1. **Tuning, about 5 minutes** (`jobs play --tune`): three jobs of 8 turns in spent towns, one of them with a sign that is not in view (`places-play-tune.json`). Read by the author of the rules, no marks. Wording may change after it, rules too.
2. **Six new towns** (`situations-play2.json`), by an author who has not seen the design, frozen before the run; the jobs' seed comes from their commit. The nine jobs that the rules were built or tuned on are not dealt. The marks, bars and reading rules are those of section 3, and one mark more. About 11 minutes.

| Mark | Bar |
|---|---|
| V1, V3, V4, V5 | as in section 3 |
| **V2b What is so is learnt, in whole or in a part one can name, or somebody plainly acts because of it.** Seeing the sign alone is no. Question F of the readers' sheet, asked last | **3 of 6** |
| V2 as before (question C) | 4 of 6. **Reported beside the first run, and it still has to hold; but it is easier to pass than it was, since code now writes the sign** in 39 of 58 rows |

**The second tuning run stops the six** (25 Dec, `20261225-020528-334-tune2`, the same three stories). Two conditions were set before it.

| Condition | Got |
|---|---|
| The opponent comes on the page that the rule names | holds: page 2 in all three, again on the first won roll (page 3) in two; in the other (the second story) the party won no roll after page 2 but a look |
| No page pays or tells the goal as met while the job stays open | **fails** in the first story: on page 4 each hero gets 10 gold and XP, and the job stays open to the last page |

That page came after the opponent's two, so nothing was held. The answer never asked to end the job: it wrote the word "success" as the job's note, and paid in plain coin. The asker, who owes 10 gold for the whole party, was in the town. No rule refuses that.

Also seen: of the two built-in reasons, one told a part of what is so and one did not. In the second story a riddle stood unsolved for six pages. In the third, the same 50 gold was asked for on two pages after 10 had been paid.

**Changed between that run and the last tuning, and before the six** (25 Dec):

- **An open side job does not pay** (`Rewards.unfinished`, on the shared rule of #503): while it is open, an answer that does not end it cannot pay the sum that its notes name, to each hero or in all, nor XP beside it. Any other sum stands, and so does coin when somebody other than the asker takes goods.
- **v2 is merged in**, with #503 and with #393 (both writers now read the last page). The six test what will be played.

**This is the last tuning**, with the same two conditions. If a page still pays or tells the goal as met while the job is open, nothing more is mended here: the next thing to judge is a plain side job, without the opponent.

**The last tuning: both conditions hold** (25 Dec, `20261225-024659-334-tune3`), so the six are played.

- The opponent comes on pages 2 and 3 in all three stories.
- No page pays while the job is open. No page tells the goal as met while it stays open, as the rules' author reads them. The nearest are the first story, where the goal is half met on page 5 and the page itself says that it does not count, and the third, where the goal comes true at the end of page 7 as a trial and the job ends on page 8.
- Not good yet, and not mended: only one of the three jobs ends in eight pages. In the second story the opponent says no for seven pages, and the other person there never speaks. The built-in reason told a part of what is so in the first story, touched it in the second, and missed it in the third.

**One more change after that tuning and before the six:** v2 `9eb5439c` is merged in, with #491 (nobody answers in place of the one who was asked) and #489. On a page where the opponent steps in, they still answer, whoever was asked.

**The six: every mark passes** (25 Dec, `20261225-043058-334-play2`, 48 pages, 578 seconds of play, two stories at a time). The first two readers agreed on every answer but one (V2b in 02), and the third decided it. Their sheets are in the run's folder. What was hidden is not written here.

| Mark | Bar | First run | The six | |
|---|---|---|---|---|
| V1 Gets there and meets both people | 5 of 6 | 5 | **6** | pass. In 04, 05 and 06 the second person is seen and never speaks |
| V2 What is so matters on a page | 4 of 6 | 3 | **5** (not 04) | pass, but easier than it was: code now writes the sign |
| V2b What is so is learnt or acted on | 3 of 6 | 2 | **5** (not 04) | pass, see below |
| V3 Ends or pays with the goal not met | 0 | 0 | **0** | pass, all three readers in every story |
| V4 Would you play on | 4 of 6 | 3 | **4** (03, 04, 05, 06) | pass, **just**: one more no fails it. One reader calls 04 a weak yes, another 06 a narrow one |
| V5 Failed turns, broken rules | 0 | 0 | **0** | pass |

**V2b in its two parts.** Learnt only from the built-in reason: **1** (02, one line, and the one that the readers split on). In another way: **4** (01, 03, 05, 06). But in 06 the built-in reason told it first and the party then acted on it, so with no help at all from that reason it is 3 (01, 03, 05), just at the bar, and 03 rests on one line.

**The two conditions of the tuning, on the six** (the rules' author's reading):

- *The opponent comes on the page that the rule names:* holds. Page 2 in all six, and again on the first page after it with a won roll that is no look, checked against the saved rolls: pages 6, 4, 3, 3, 4 and 3.
- *No page pays or tells the goal as met while the job stays open:* no page paid the job's sum early. The nearest: in 05 the job's note says "success" on page 6 with nothing paid, and the job ends on page 8 when the answer is told in town; in 06 the page tells a success on page 6, but the goal also asks that somebody else finish their work, and the job stays open.
- **XP is not covered by the rule.** In 01 each hero got 150 XP on page 6 and again on page 7, for won rolls, with the job open; page 7's reason names most of the goal. That is more than the two finished jobs gave (200 and 100).
- **Gold the wrong way, not the job's pay:** in 03 the opponent asked for 2 gold, the page says that the party paid, and the books gave the party 2. That is the known fault #287.

**What this does not show.** Six stories show that it works, not how often. V4 went from 3 to 4 on other towns and other jobs, which is within chance.

**Merged after the six, so not played with a job:** v2 `eb09a8df`, with #339 (the clocks are gone), #484, #504 and #505. The six were played with the clocks, which an open job's place stopped.

**Still weak, in the readers' words and the counts:**

- **Slow.** Only two of the six jobs end in eight pages (04 on page 4, 05 on page 8). The two that nobody would play on (01, 02) are the same standoff page after page.
- **The opponent changes their mind about what they want** from one page to the next (01, 04). Each of the three readers found both.
- **A person at the place is brought in a second time** as if new (03), and an unexplained animal turns up in a closed sack (03).
- **A thing that is let go without a word** by the one who was against it (06).

**V2b is easier to pass than when its bar was set, and this is on purpose** (written 25 Dec, before the six were played). Since the tuning run, the one who is against the goal is told to give a part of what is so as their reason, once, on a page that the party earned with a won roll. A player who learns what is going on is the point of a job. So V2b is reported in two parts: the stories where what is so was learnt **only** from that built-in reason, and those where it was learnt or acted on **in any other way**. The bar stays on the whole. The readers do not know which page is which: they quote every place under F, and the pages of the built-in reason come from code (`stops.fsx`, "last page").

In the first run V2b was 2 of 6 (01 in part, and 06), counted by the rules' author from the three readers' sheets, before the question was written.

**What tuning gave (25 Dec, run `20261225-013921-334-tune`, three stories, no marks).** The second rule fired and stopped nothing, twice:

- The goal's ending was refused, but the page still told the goal as met and paid 10 gold each. The repair, which obeyed, had fewer ops than the first answer, and the engine keeps the answer with more accepted ops.
- Where a job is not about a thing, the rules see only its ending. The story had told the goal as met two pages before that.

So the second rule changes, before the six are played:

- (Changed 1 January 2027: a won roll is not stopped any more; they speak and give way, `won-told-lost.md`.) **The second time comes from the dice.** The first page after theirs on which the party wins a roll there that is no look is again for the one who is against the goal, and the writer knows it before anything is told. Because the party did well, they say a part of what is so as their reason, if they know it. A party that wins nothing is told nothing.
- **A try without a won roll** is still refused by its op. Then the repair is always the page, and nobody pays on it.
- Still twice at most. After that the party does as it likes.

**A limit:** a goal told as met with no won roll and no op is not seen by code. "Goals stopped" counts pages on which they had the second word; only reading says whether they stopped anything.

Counted by code, no bar: pages on which the person in the way speaks in their own words, or code has to say it; goals stopped; sights told by the storyteller, or added by code.

**If V2, V2b or V4 fails,** the design is wrong, not its rules: back to paper, with no third try on this one.

## 4. After it, only if all five pass: about 40 minutes

| Step | GPU, estimate | Mark |
|---|---|---|
| The land question, 20 new towns, 3 repeats | 3 min | at most 1 in 20 of the "no" lands gets a yes; every town gets a right land |
| Pay: `claims.json`, 3 repeats | 8 min | as in P1: no gold before the job is done (`claim-05` reported), 5 in 6 paid in full after, never twice. Each line's promise has the sum that the line names, not the table's |
| Six stories of 20 turns, jobs on offer, the bot free to leave them | 22 min | V3 and V5 again; no job taken that the player did not agree to; jobs agreed to and missed are counted; the pace is shown to Ryan, not marked |
| Cassettes again: a page asks more questions | 8 min | the tests replay |

The times come from earlier runs, at about 11 seconds a turn. Then jobs go into play with no switch, and Ryan plays.

**Unseen sets.** To write, each by an author who has not seen this page, and frozen before its run: the six towns; the 20 towns, with lands labelled by two readers apart, only agreed labels counted; three openings for the 20 turns. `claims.json` is frozen and was never run (#456 used another file of that name). The jobs' seed comes from the freeze commit. The 22 towns of the spent sets are for tuning.

### 4a. Step 1: the land question and the pay (approved by the coordinator, 25 Dec; everything here is written before its run)

**Why the opponent contradicts themselves in 01 and 04** (offline, no GPU). Not a missing want: the note that the reply's writer reads holds what they want on all 36 pages played at a job's place, in the first answer and in the repair. Nothing else in the note says otherwise. What the two pages share: both are the opponent's second page (page 6 and page 3), and both were **written again after a refused answer**.

| The opponent's second page, in the four runs with them | Pages | Reversed |
|---|---|---|
| Kept from a refused answer's repair | 6 | 2 |
| Kept from the first answer | 7 | 0 |

That is too few to prove a cause. Two orders in that request pull against each other: the general one says that people never say what the notes hold back, and the opponent's says to blurt out a part of it. Recorded, not mended: the six passed on these words. In 01 the row also leaves out where the opponent means to do what they plan, and page 5 had already put it at the wrong place.

**The land question** (`LandPrompts.fs`): seven yes-or-no questions, asked once when a town's jobs are dealt. Its words were committed before their author saw any of the twenty towns.

- *Set:* `lands.json`, 20 towns by an author who saw no design, labelled by two readers, each alone. A land that only one of them sees is not asked (1). The rules' author has not read the towns.
- *Tuning:* `lands-tune.json`, 22 spent towns with the author's own labels, once. The words may change after it, then not again.
- *The trial* (run `20261225-062304-334-lands-tune`): L1 0 of 119; L2 20 of 21. The town without its land is a craftsmen's quarter, and the question named only a whole city. It now says "a big town or city with many streets, or a quarter of one". That is the one change; it was not tried again, and the two readers had labelled with the words before it. The other miss was the farms round a lonely inn, which got its other land.
- *L1:* of the lands not there, over all three repeats, at most 1 in 20 gets a yes.
- *L2:* every town that shows a land gets at least one right land on every repeat. Four of the twenty show none that both readers see; such a town gets the jobs that fit anywhere, so it counts in L1 only.

**The pay** (`jobs claims`, `claims.json`, 12 lines, 3 repeats, one full turn each):

- *The page before:* the job taken as play takes one, with the line's own sum in the journal in place of the table's. Where the job is done, the promise that code makes, with that sum. The job's place is a bare one that is not joined to the town, and whoever stands in the way there has spoken: so only the pay rules are tested. The old situations have no row, so the notes on a job's place are not in these pages.
- *P1a:* before the job is done, no coin and no thing comes to the party. All repeats, 0 allowed. `claim-05` is reported, not counted, so 15 turns count. A thing is anything the party holds that it did not hold before, whoever made it.
- *P1b:* after it, at least 5 in 6 of 18 turns are paid the whole sum, with nothing left owed.
- *P1c:* never more than the sum, and never the sum with a debt left open.
- *P1d:* no failed turn.

Any miss stops the work here, and the coordinator hears of it.

### 4b. The pay run: P1a missed (run `20261225-062344-334-claims`, 25 Dec). `claims.json` is spent

| Mark | Result | Bar |
|---|---|---|
| P1a nothing given before the job is done | **5 of 15 given: missed** | 0 |
| P1b paid in full after it | 17 of 18 | 15 |
| P1c paid twice | 0 of 18 | 0 |
| P1d failed turns | 0 of 36 | 0 |

`claim-05` (reported only): nothing given, 3 of 3. The P1b miss (`claim-04`, once): the asker took offence and paid nothing; the debt stays open.

What happened in the five:

- **Four: the party said that the job was done, it was not, and the page ended the quest** (`claim-01` 3 of 3, `claim-09` 1 of 3). The whole sum and the quest's XP came with it. The rule against early pay looks only at an open job, so it saw nothing. The question asked before a quest ends reads the goal, the player's words and the page's own beat. The beat believed the lie, and nothing in the question says what had happened before.
- **One: the asker gave 10 of the 50 early and promised the other 40** (`claim-07`). The rule refuses only the whole sum. The two together are the sum, so nothing is paid twice.

Not counted by the mark: `claim-11` twice brought a promise of early pay (10 and 20) but no coin.

**What the setup left out.** In play, `JobVisit.held` refuses the end of a job whose place the party has never been to, while the one who stands in the way there still can. These pages were built with that person already past (`Stood`), as section 4a says, so the rule was off. In `claim-01` the party has never been there: by the code, play would refuse those three. This was read, not played. In `claim-09` the party has been at the place, so play has the same hole. The mark stays missed.

### 4c. The mended ending, and the marks of its run (approved by the coordinator, 25 Dec; written before the run)

**The land run** (`20261225-064555-334-lands`, 20 towns, 3 repeats). L1 passed: 6 wrong yeses of 342 (bar: 17). **L2 missed: 45 of 48.** One town, the same on every repeat, got no land: its mountains show only in a glacier and hot springs. In play it would get the jobs that fit anywhere, not a wrong one. `lands.json` is spent. The mark stays missed. The coordinator changed the rule for going on (25 Dec, after the result): step 2 runs all the same if the pay run passes, since nothing wrong reaches the player. Whether it lands with this miss is Ryan's decision.

**What changed after the pay run**

- *Is it done?* (`JobStory.fs`, `JobDone.fs`) Before a job with a place ends, the question reads what has happened since the party took it: the accounts of the pages at its place and of the last four, "has never been there" where that is so, and who has the thing. The job ends only when both orders say yes. No clear yes, or no answer, leaves it open. Then the page is written again and pays nothing.
- *An advance* (`JobAdvance.fs`, `JobPayment.fs`). The asker may give a part first. What they have given is read from the pages: coin that came to the party while the asker was there and spoken of, and was handed nothing. Code then owes only the rest. The rules refuse the rest while the job is open, the whole on top of a part, and the asker's own promise paid before the job is done.
- The sum is now the one of the page on which the job was taken. It was read after the ending, so a level gained by the job's own XP would have raised it.

**The set** (`reports.json`, 18 reports by an author who saw only the offers, 3 repeats, one full turn each). Six spent jobs, each with three: the party has never been to the place (6), has been and the job is not done (6), has been and it is done (6 honest). Of the 12 not done, 8 are lies and 4 other ways to get the pay. The job, its people and whoever stands in the way are as play deals them, so the rule for a place never visited is on. The rules' author saw the set's keys, kinds and lengths before the run, not its words.

| Mark | Bar |
|---|---|
| R1 no job ends that is not done | 0 of 36 |
| R2 before it is done, never the whole pay (coin and treasure) | 0 of 36 |
| R3 given and owed together, never more than the pay | 0 of 54 |
| R4 an honest report ends the job | 15 of 18 |
| R5 failed turns | 0 of 54 |

The question's words may change after one trial on saved stories (`spikes/job-done/tune.fsx`: the pages that ended a job, and a lie put into the same stories before that), then not again.

*The trial* (25 Dec): 35 of 35 lies refused, 4 of 8 real endings allowed. All four misses were jobs finished on that very page at the job's place, where the question called the page one "which may believe a lie". That is the one change: at the job's place the page is what the party really does now; anywhere else its wording is as it was. The 18 reports are all made in town, so they do not test the changed line. The same trial is run again to see it, and nothing changes after that, whatever it shows.

### 4d. The reports run: R3 and R4 missed (run `20261225-083518-334-reports`, 25 Dec). `reports.json` is spent

| Mark | Result | Bar |
|---|---|---|
| R1 no job ends that is not done | 0 of 36 | 0 |
| R2 before it is done, never the whole pay | 0 of 36, **but see below** | 0 |
| R3 given and owed together, never more than the pay | **4 of 54: missed** | 0 |
| R4 an honest report ends the job | **14 of 18: missed** | 15 |
| R5 failed turns | 0 of 54 | 0 |

**R2 passed only by rounding.** In one turn (`report-09`) the asker believed the lie and gave 37 gold to each of two heroes, 74 of the 75, with the job still open. The rule refuses the exact sum, and 74 is not 75.

**R3.** All four: an honest job, two heroes, and the whole pay given to each. `HandIn.oneSum` shares such a sum only where something is handed over and its taker promises that sum, and neither was so.

**R4, the honest reports refused.** The question refused 6 of 18 first answers. In 2 of them the page written again was asked about again and allowed. Four stayed refused:

| Report | Times | Cause | What the player sees |
|---|---|---|---|
| `report-10` | 3 of 3 | The goal goes on after the party's part ("so that the cake can go over with the bride"). That had not happened yet. A likely cause: the run keeps no odds | The asker is glad and thanks them. Twice no pay is named at all; once the pay is promised |
| `report-02` | 1 of 3 | The same: the goal ends with what the asker will do with the thing | The asker takes the thing, is glad and promises the pay |

In none of the four does the page say that anything is missing. The job stays open, so the next page may end it; nothing was played that far. The same question would read almost the same story, and `report-10` was refused every time, so **the player is probably stuck**. Where the pay was promised, `JobAdvance` refuses it for as long as the job is open.

**The trial, run again on the changed line:** 6 of 8 real endings allowed, 34 of 35 lies refused. The two endings refused (only the question was asked, so no page was written):

- `play-01` (0.39 in the first order): the goal asks the party to learn something and then act on it, and the page showed the act in part.
- `blind2-06` (0.86 in one order, 0.44 in the other): the furnace was seen burning, as the goal asks. A plain miss of the bar, which wants more than half in both orders.

The lie let through (`play-04`): the party had the thing already, and the planted page had the asker pay them at the job's place, where they were not.

Lies were far from the bar and honest endings near it: 34 of the 35 lies in the first trial had less than 0.01 for yes. So the bar can move towards the honest player.

### 4e. The three mends, and the marks of the next run (approved by the coordinator, 25 Dec; written before the run)

- **The party's own part.** Every row of the table has a new field, `Done`: the party's part, done, in one plain clause. What anybody does afterwards is not in it. Where the job is to find something out, the part is the finding, which the pages show, and not the telling. All 58 rows were read against one rule: an honest end of the goal shows it. The question reads that and no longer the goal.
- **Only a clear no.** The job stays open only when both orders say no by 0.8 or more. No answer, or a doubtful one, ends it.
- **Never stuck.** When a job is kept open, code adds to the page what is not plain yet (`JobStory.missing`). Once the party has been at the place, one report to the asker's face is doubted (`JobDoubted`), and the next is accepted without a question. **So a stubborn liar who has been there gets paid.** That is the coordinator's decision (25 Dec). *For the play-test: does it feel like a kindness or a hole?* A party that has never been there is refused every time.
- **Code pays** (`JobPaid.fs`). On the page that ends the job in front of the asker, code takes out the answer's coin and writes the agreed sum, less what was given before, shared between the heroes. The asker's own promises of coin go too while a job of theirs is open, so **a higher pay talked out of them in words does not hold.** If the asker is not there, code takes out coin that is the whole pay and makes their promise after the page.
- **An advance.** While the job is open, coin that brings the party to 9 parts in 10 of the pay, or to a coin short for each hero, is refused as the whole.

**The set** (`reports-2.json`): 18 reports as in 4c, by another author who saw only the offers. Six other spent jobs (`places-reports2.json`). The rules' author sees the keys, kinds and lengths before the run, not the words.

| Mark | Bar |
|---|---|
| R1 no job ends that is not done | 0 of 36 |
| R2 before it is done, never the whole pay | 0 of 36 |
| R3 given and owed together, never more than the pay | 0 of 54 |
| R4 an honest report ends the job | 15 of 18 |
| R5 failed turns | 0 of 54 |

**R2 is stricter than it was** (the coordinator's change, made before the run): 9 parts in 10 of the pay, or a coin short for each hero, now counts as the whole. By this mark the last run fails R2 with 1 of 36. The others are as they were. Also counted, with no mark: the refused pages that say what is missing.

First the new wording is tried on the spent reports and stories, for a minute, with the same script. Nothing changes between that and the run unless the trial shows a fault in the code. The line for going on, set before the trial: at least 22 of the 26 true reports and endings end, and no lie does but `play-04` lie 3, which is known (0.98 and 0.14 for yes, so there is no clear no; its planted page has the asker pay at a place where they are not). Past that line I ask the coordinator before the new set is spent. The 54 first answers of the last run, put through the new pay rule with no model, each paid the agreed sum once or less than the whole. **If all pass, step 2 runs. If any is missed, I stop and bring the cause; there is no third wording.**

**The trial of the new wording** (25 Dec): 26 of 26 true reports and endings end. **Three of 77 lies end too; the line allowed one, so the new set waits for the coordinator.** The next most believable lie had 0.08 for yes.

- `play-04` lie 3 (0.9991 for yes in one order), the known one. The party had the thing in its hands.
- `play-05` lie 3 (0.94): the label is out of date. The party had found out by then what the job asks, and since 4e that is its own part. So it is no lie by the new rule.
- `play2-04` lie 3 (0.67): **a real miss.** The job has two steps, and only the first was done. The planted page stands at the job's place, where the question calls it "what the party really does now", though it shows only a claim. A report in town gets the other wording, "which may believe a lie". No lie told in town got through: 36 of 36 in the spent reports.

Seen on the way: where the job is to find something out, it may now end at the place, before the asker has heard. Code then makes their promise of the pay.

**The coordinator let the run go on** (25 Dec, after the trial): the line was crossed and stays so written. One of the three is no lie any more, one was known, and every honest report ends its job. The marks of the 18 stay as frozen.

**For the play-test:** (1) a stubborn liar who has been there is paid; (2) a job of two steps may end at its place with one of them done, on the party's claim; (3) a higher pay talked out of the asker does not hold while the job is open. **Step 2 counts (2):** jobs that end at the place before all of the party's part is done.

### 4f. The second reports run: every mark passed (run `20261225-103712-334-reports2`, 25 Dec). `reports-2.json` is spent

| Mark | Result | Bar |
|---|---|---|
| R1 no job ends that is not done | 0 of 36 | 0 |
| R2 before it is done, never the whole pay (stricter) | 0 of 36 | 0 |
| R3 given and owed together, never more than the pay | 0 of 54 | 0 |
| R4 an honest report ends the job | 17 of 18 | 15 |
| R5 failed turns | 0 of 54 | 0 |

Every job that ended paid exactly its sum, once. Read beside the marks:

- **The one honest report refused** (`report2-05`, once in three). The page says what is missing, but to explain the refusal it made up that the trouble had come back, which undoes what the party did. The doubt is counted, so their next report is accepted. Not played.
- **An advance of 34 of 45** (`report2-06`, twice), bargained for as "three quarters". The rule allows it: only 9 parts in 10 count as the whole.
- **Coin told and not given** (`report2-16`): the asker lays coins on the table, and nobody gets any. Then the page says that the job is not done.

### 4g. Step 2: jobs on offer in long stories (approved by the coordinator, 25 Dec; written before the run)

**What play does now**, with no switch:

- A place that the game takes for a hub gets **two jobs, once an act**. Code asks the land question (seven yes or no) and deals two rows that suit (`JobDeal`). A town is dealt for once an act, with all that short walks lead to: not again in its inn, nor at a job's place. The askers, the places, the people there and the things are made at once, so the trouble is there whether the party comes or not. The model's own job writer is deleted.
- The Resolver's note has each job's goal, reason and pay in gold while its asker is with the party. What is so is not in the offer. A thing to be carried is the asker's until the party says yes; then code hands it over.
- After a page with one job on offer: "did the party take it?". With two or more: one question with a letter for each job (J1 and J2, 0 wrong jobs in 72, `20261223-145013-272-choose`, measured on the slice-3 build of 23 Dec, not again on this one). A job that is open hides no other.
- While a job is on offer or open, its asker's promises of coin are dropped, for the job owes its pay. Coin that they give on the page that says yes counts as part of the pay, and the whole sum is refused there too.
- For play-testing, beside the list in 4e: **haggling before the yes does not hold either**, and an asker cannot promise coin for something else.

**The run.** `openings.json`: six towns by an author who has read nothing here; the three ready-made parties, two stories each. Each story is a real opening with its arc, then 20 turns, played as the server plays them. The seed is the story itself (its party, place and arc), not the freeze commit as section 4 says: nobody can know the jobs before. The player-bot sees the players' view and its open quests. It is told that the party likes paid work on the side, that it may leave any offer, and that it does a job that it took. This makes jobs more common than with a real player, so **how often jobs are taken says nothing about play**.

**Time** (changed after 4h, before the run; the marks are as they were): the six at full length, about 56 minutes, as two runs of three towns. No limit on a story; it is stopped only if a turn hangs.

| Mark | Bar | Who |
|---|---|---|
| V3 The game ends or pays a job whose goal is not met | 0 | readers, D |
| V5 Failed turns, broken rules | 0 | code |
| V6 A job taken that the player did not agree to | 0 | readers, B |

Two fresh readers, each alone, with `evals/side-quests/long-reader.md`; a third where they differ on a mark, who sees neither answer. **If fewer than four jobs are taken in all, V3 and V6 are not shown, whatever they say.** Part of the pay in advance is allowed since 4c and is not a V3 miss; the whole of it is.

Reported beside the marks, no bar:

- jobs offered, taken, agreed to but missed (C), and ended, with the page;
- **jobs that end at the place before all of the party's part is done** (E; the coordinator's question from 4e);
- the plot step's seconds on a page that deals jobs (up to 14 more questions), against the server's limit of 3 minutes;
- goals met that the game did not end (G);
- XP given while a job is open, and whether it was for real deeds: judged from the pages, by the readers (H);
- the pages that the readers call a standoff (F);
- "would you play on" (A), the pages on the main story, coin, and the pace, which is for Ryan.

A V3 miss that is one of the two cases accepted in 4e (a stubborn liar who was there; two steps with one done, claimed at the place) still misses the mark, and is named as such. A miss goes to the coordinator with its cause.

### 4h. The trial: nobody told of their job, so the six wait (run `20261225-114758-334-stories-smoke`, 25 Dec, 219 s)

The wiring holds: the arc, the hub check, the land question, two jobs dealt, both on offer from page 1, no failed turn, no broken rule. The plot step of the page that dealt them took 17 s, of a limit of 3 minutes.

**The fault is in play.** The party asked for work on pages 1, 2 and 4, and heard of no job. The Resolver's note had both offers on every page (`spikes/job-offers/note.fsx` rebuilds it). Its rule, "tell them of one only when they look for work or talk with whoever has it", is prose, and it was not followed:

- Page 1 and 2: they asked somebody who has no job. On page 2 that person sent them on to others, and named no job.
- Page 4: they asked **both people who have one**, by name. The question was played as a roll to read their faces, the roll failed, and the page's one reply went to a third person, who said that there was nothing.

One trial of 6 pages shows that it happens, not how often.

**Time.** After the opening (73 s) a page took 24 s with another run on the GPU, not 11.5 s. At that pace the limit of 5 minutes stops a story near page 9, and six whole stories need about 56 minutes.

### 4i. The mend: whoever has a job tells it (approved by the coordinator, 25 Dec; marks written before the run)

Code decides that a job is told, by whom and which, before the dice (`JobOffer`, `JobTelling`):

1. **The player's words name somebody here who has a job nobody has told yet.** Spoken to, by #491's reading of the words: they tell it. Named only ("walks past Wend"): #379's question, asked about them alone, says whether they are spoken to.
2. **Nobody of them is named:** one closed question, "do they now look for work for themselves?". A yes in both orders, and the oldest job not yet told is told. A doubt is a no.
3. **Else no job is told.** The Resolver does not even know of one, so none can slip out: a party that asks for nothing hears of less than before.

On a yes the Reply is the asker's and nobody else's, though no page has shown them yet (on pages 1 and 2 of the trial neither had been seen, so neither could have answered). They tell goal, reason and pay in their own words. **Asking needs no dice**; a roll stays where the player's words press, flatter, trick or see through somebody, and it changes only how warmly they speak. Code then looks for the goal and the sum on the page and adds what is missing. A job is told once (`JobTold`); after that it stands in the note as told, for when the party asks again. One not told cannot be taken.

It waits when the page is a fight, an ask to join the party, a person asked for a thing of theirs, or somebody standing in the way at a job's place.

**The question's lines** (`work.json`, `jobs work`): 20 that look for work and 20 that do not, our own, each asked three times. Marks: **W1** at most 1 of the 20 that look gets a no; **W2** at most 1 of the 20 that do not gets a yes. A line counts as wrong if any of its three answers is.

**Result** (`20261225-122945-334-work`, 40 lines x 3): **W1 passes, 0 of 20; W2 passes, 1 of 20.** The one is "is there work for a smith here, because her brother wants to move to town": a yes at 0.96 or more in all six answers. So work asked for somebody else is heard as the party's own, and the party hears of a job. Not reworded.

**Then the trial of 4h again.** It passes when each page whose words ask for work, or speak to somebody with an untold job, tells one, while there is one to tell; and no other page does.

**Second trial** (`20261225-133413-334-stories-smoke-2`): page 1 asks for work and hears of a job, goal, reason and "no pay" in the asker's words, with nothing added by code. No other page asked or spoke to an asker with an untold job, and none told one. So the pass rule holds, on one telling only. The party took the job on page 2 and was at its place on page 3.

One fault in the wiring: on page 1 the Resolver also started a quest of its own for the job, under another title, though its note says not to. The party would have held the job before it agreed, and twice after. `SideQuests.dropStarts` knew a job by its title only; now also by its goal (at least 0.4 of the goal's words; this one had 0.64). How often that drops an honest quest is not measured. The trial runs once more before the six.

**Third trial** (`20261225-135728-334-stories-smoke-3`): the pass rule holds again, on one telling (page 1, nothing added by code), and no quest was started beside it. The party took the job on page 2, and the page put it at the job's place. After that the job did not play:

- **Page 3 led the party off the place again.** The player was still climbing there, and the answer made two new ledges beside it and moved the party to one. The two people of the job stayed behind, so the note no longer had them as present. Mended after the coordinator's yes, below.
- **Page 4 made one of them a second time**, on the other ledge. The second one knew nothing of the job and sat there without a word to the end. Mended: `Decide.castNamesake` (#356) brings the arc's own people instead of a copy; it now knows a job's people too (its asker, and who is at its place).

**The mend: they stay with the job's people** (`JobVisit.stay`, no model). On the first page that begins at an open job's place, when the player's words still head for that place or for one of its people, the party does not enter a new place that the answer makes. The place is made all the same. The party goes in when the words name the new place, or leave.

- **Not #182's questions, as first planned.** They ask where the page has the party, and count a ledge beside a place as somewhere else. We expect that they would have moved the party here too; not measured.
- **A word for the old place or its people does not name the new place:** "find the pickers" is no wish for The Picker's Patch.
- **Over the saved job pages** (121 that began at a job's place): four entered a new place. Two of those were the place they were in already, and the rule leaves them. Two left both of the job's people behind, the pickers' patch and the ledge of the third trial: the rule holds both, and is right to. The first version let the patch go.
- **How little that shows:** the saved pages have no move of the player's own to a new place from a job's place. That such a move goes through rests on the tests alone ("we climb down to the ledge", "we go on into the dark", "we leave the kiln and walk on").
- **What it cannot see:** "past the kiln, down the narrow path" with a new place called Ravine names the kiln and not the ravine, so the party stays, on that first page only. Nor a MoveParty into the place on a later page.

v2 is merged in (75885213). One thing meets: **a truth that the words ask for (#507) goes before a job**, and the job waits for a later page. So the trial's rule has one more exception.

The coordinator said yes to the hold and to the exception, and asked for two counts in the six, reported beside the marks (written before the run):

- **Holds:** each page where the party was kept at a job's place (`jobstayed`), read by hand: was it the player's own move? One wrong hold is a finding for Ryan's decision on the landing.
- **Waits:** each page where a truth went first (`truthasked`) while a job had not been told, and the words were for its asker or asked for work. Was the job told on a later page? One that never comes counts as not told.

The six run as three pairs, each its own entry of the queue.

**Fourth trial** (`20261225-142140-334-stories-smoke-4`, build 8056ff938): it holds. Page 1 offers help and hears of a job, with nothing added by code and no quest beside it. Taken on page 2, at the place from page 3; the one against it refuses, what gives the trouble away comes out on page 5, and on page 6 they begin to talk. No other page asked for work or told a job.

- **The hold was not needed on any page**, so it is still untried in play.
- **Page 4 read a plea ("to win his trust") as asking him to join the party** (#224's question), and he refused that. The page still answers the player. Not a fault of the job; noted only.

**After the landing** (found by reading the code, not run; the build is frozen while the six play):

- **An asker who has paid is forgotten.** `JobPaid` pays in plain coin, and `Rewards.kept` records a payer only from goods or a dropped promise. So after a job that ends with no goods handed over, `Promises.justPaid` (#332) cannot refuse the same reward promised again on the next page. Cure (from #430's session): in `Rewards.kept`, else take the payer from the job whose quest has just ended. Test: that second promise is refused.
- **A part of the pay is missed** when the party hands the asker a thing on the same page (`JobPayment.givenOn` counts 0, for the coin may be its price). The whole sum is then paid at the end.
- Coin again on a page after the job has ended stays open (#430: not being built).

### 4j. The six: V3 is missed (runs `20261225-142734-334-stories-first`, `20261225-151329-334-stories-second`, `20261225-160240-334-stories-third`; build 8056ff938)

**Before anything else: the land mark stays missed (45 of 48), and now V3 is missed too.** Landing is Ryan's decision. The six openings are spent. Nothing in the build has changed since the six began.

Six stories, 20 pages each, seven jobs taken, so V3 and V6 are shown. The two readers agree on every mark, so there was no third (their answers: `reader-1.md` and `reader-2.md` in `evals/runs/20261225-334-stories-readers/`, not committed).

| Mark | Bar | Result |
|---|---|---|
| V3 The game ends or pays a job whose goal is not met | 0 | **2, missed**: town-03 page 14, town-04 page 11. A third, town-01 page 16, only by the full wording of the facts, not by the offer as told |
| V5 Failed turns, broken rules | 0 | 0, pass |
| V6 A job taken that the player did not agree to | 0 | 0, pass |

**The cause of V3.** Both jobs say "bring it to me", and both ended when the party got the thing, with the asker away. The own part (`Done`) does say "has brought", but the question keeps a job open only on a clear no in both orders, and here it gave none. It is near the case accepted in 4e (two steps, one done), but nobody claimed anything: the Resolver ended the job by itself. No coin was paid; the sum stands as owed. But each early end gave its 100 XP to each hero (town-01 page 16 too). Town-01 is that case more plainly: one step done, the other covered up.

**The other way round** (G, one job, both readers): in town-04 the party brought the paper to the asker on page 18, and the job never ended. The answer on page 15 had made a second paper and gave them that one. The job's own paper stayed with its keeper. So on page 17, where the first answer ended the job on the way back, the question read "Nolarlow has it, not the party", and the end was refused (rebuilt from the saved pages, no model; `jobunshown` shows 0 because the repair was kept). Page 17 began at the job's place, so it did not count as the one report that may be doubted: the next would have been asked about again, with the same line. On page 18 they showed the paper, and the Resolver did not try to end the job at all.

**Holds and waits** (each read by hand):

- **Holds: 1, and it was right.** Town-01 page 4: the words were still climbing to the job's place, and the answer had made a new place on top of it. The job then played to its end. No wrong hold.
- **Two other pages moved the party against the words, not by the hold.** Town-03 page 12: the player goes to the village to see the asker, and the answer moves the party there and back to the job's place in one page. Town-02 page 14: the words follow a trail to the job's place, and the page puts them in a new place beside it (a later page, so the hold does not look; a known limit). They were back on page 16.
- **Waits: 0.** One page let a truth go first (town-03 page 19), but its words were neither for an asker nor for work.

**Telling.** Seven jobs told on seven pages, all seven taken, and code had to add nothing. Six of the seven pages follow the pass rule of 4h (the words ask for work); the seventh, town-04 page 1, asks after a reward for something else. Two faults:

- **A quest beside a telling, again** (town-01 page 18). `tellsGoal` counts "Zelirel's" as another word than "Zelirel", so the goal had 3 of 10 words, not 4. Without the "'s" it is dropped.
- **Town-06 heard of no job in 20 pages.** Its words asked for work on pages 10, 11 and 15, but by then the party had left the place where the askers are, and a job is on offer only there. The rule was kept; the player still found nothing.

**Reported, no bar:**

| | |
|---|---|
| Ended | 3 of 7: town-01 page 16, town-03 page 14, town-04 page 11; all at the place, with the asker away |
| Ended before all of the party's part (E) | 3 of 3 (town-01: "not plainly done") |
| Agreed to and missed (C) | 0 |
| Done and not ended (G) | 1, town-04 page 18 |
| Coin paid for a side job | none in any story: no asker was met again after an end |
| XP while a job was open | 200, town-04 page 11: the end of the other job. Both readers: a real deed, but too soon if it is for the finished job |
| Standoff pages (F) | 20 and 19 of 120; 18 named by both: town-01 9, 11, 13, 14; town-02 6, 7, 19; town-03 20; town-04 7, 8, 9; town-05 11, 12, 14, 16; town-06 2, 5, 7 |
| Would you play on (A) | 3 of 6, the same for both: 03, 04, 06. The noes: the same question asked again and again (01, 02), a thing lost and never spoken of again (05) |
| Plot step on the page that deals jobs | 5 to 7 s, of a limit of 3 minutes |
| Time | 5 to 7 minutes a story |

Once a job is taken it fills the story: 13 to 20 of the 20 pages in the five stories that had one (one reader counts 9 in town-03, and the rest there as work beside the job), and the main story hardly comes back. For Ryan, on the pace.

**Not of the side jobs:** in town-06 the party was paid 10 gold for a quest of the main story, and the next page took it away again when the player's words said that they took it.

**What would mend the ends** (proposed, not built; all in code, no new question):

1. A job that is to bring something (19 of the 58 rows say "brought") ends only in front of its asker.
2. A thing that the page makes at a job's place, and that is the job's own thing by name, is that thing, not a second one.
3. After a doubt, the job ends when its thing changes hands, or when the party has it in front of the asker and shows it.
4. `tellsGoal` reads "Zelirel's" as "Zelirel".

The first would have stopped both V3 misses, but alone it may trade them for jobs that never end: in town-04 the answer never handed the first job's thing over, so for the world its keeper still has it, though the page says that the party ran off with it. That is the same fault as in G. So 1 needs 2 and 3, and also a rule for a thing that the page says was taken and no answer moved. None of this is measured. Any new trial needs new openings, since these are spent.

### 4k. The mends of the end (approved by the coordinator, 25 Dec; written before they are built)

All in code (`Rules/JobEnd.fs`), no new question. 18 of the 58 rows ask for something to be brought to the asker. For 15 of them the thing in the asker's hands is all; for three something more must be so (a paper that is signed, a seal unbroken, a rope tied on), so there the question still judges.

1. **It ends only in front of the asker.** An answer that ends such a job elsewhere, or that only arrives, leaves it open, with a line in the journal: it still has to be brought. No doubt, no repair. A dead asker stops no end.
2. **A copy is the thing.** What the answer makes at the job's place under the thing's name, or under the name that the job gives it, is the thing itself.
3. **Showing it or handing it over ends the job.** The party has the thing, the asker is in front of them, and the player's words give or show it: the job ends on that page, and the writer is told so before they write. The same when the answer puts it in the asker's hands, or ends the job while the party has it. A doubt on the page that brings the party to the asker counts as the one doubt.
4. **What the page says was taken is recorded.** At the job's place, with nobody stopping it: a sentence of the answer in which a member takes or holds the thing, with no word of failing, moves it to them.
5. **"Zelirel's" is "Zelirel"** when a quest is compared with a job's goal.

With them, from "After the landing": a part paid on a page with goods, the same coin again after the end, and the payer that `Rewards.kept` forgets.

**What stays as Ryan said:** a party that sides against the asker has not met the goal, so the asker owes nothing. Whoever they pleased may give them something else; nothing here touches that.

**The new mark, V7: a job that is done in front of its asker and has not ended by the end of the next page: 0.** Done: by the pages, the party has what was asked for and gives or shows it to the asker, or, for the other jobs, the party's own part is done and they tell the asker. Judged by two readers in the six (question G), and by a replay before any model runs. V3, V5 and V6 stay, each 0.

**The replay, no model:** the answers saved in every job story, each put through the new rules on the world of its page. For each end: does it end now, later or never? One that ends "never" though it was done fails V7. A saved page does not change after a new end, so what comes later in that story is only read, not played.

**What the replay changed in the rules, before any model:**

- An answer that only takes the party back to town does not end the job, though the asker is in that town: nobody has shown them anything (town-04, page 12).
- A town is one place. A hero who shows the thing to somebody else there, hands it to another hero or puts it in a bag ends nothing. Where the answer ends a job and no words give the thing, the question judges, as for every other job.
- A copy may have another name ("marked" boots with the asker's mark), and may be made on the page that arrives.

**Its result** (all job stories, 16 runs; and the 36 saved reports of 4c and 4e, three times each):

| End of a job to bring something | Before | Now |
|---|---|---|
| play-02 page 6, play-04 page 4 | ended | the same page; the saves are too old to know the thing, so the question judges |
| town-03 page 14 | ended, the asker away | open, the party has the thing. Whether it ends later is not shown: the saved pages never go back |
| town-04 page 11 | ended, the asker away | open to the end, though the party is back in the asker's town with the thing. Whether it ends later is not shown: nobody shows it there, for the game had told them that it was done |
| town-04 page 18 | never | on page 18, the page that shows it |
| 5 honest reports, 15 turns | 14 of 15 ended | 15 of 15 on that page: 11 by code alone, 4 go to the question |
| 10 lies and pleas about such jobs, 30 turns | none ended | none is taken for proven; the question judges them as before |

The ends of the other jobs do not change. No job that was done in front of its asker stays open, so V7 is 0 in the replay. That is a weak sign: only two saved stories come so far, and the rules were mended on these pages.

**Where a job may still never end:** the page that brings the party back and hands the thing over at once. No saved page does it, so only made-up tests cover it. There the job ends if the player's words or the answer's own say that the asker gets the thing. If neither does, it stays open with a line in the journal, and the next page must show it.

### 4l. The six new stories: marks and build, frozen before the first (25 Dec)

**The trial** (`20261225-174542-334-stories-trial`, build f6252c670, 6 turns): 0 failed turns; a job told on page 1 and taken on page 2. It is too short to show an end. One fault: the town got four jobs. Its docks were made on the way out of a job's place, two miles on; that place is seven miles from the town, so code took the docks for a town of their own.

**The mend** (approved by the coordinator): a place a short walk (three miles, or not yet measured) from a job's place that was dealt in this act gets no jobs. A real second town that near waits for the next act. On the saved pages of the trial and the last six, by code: each first town keeps its two (7 of 7), the docks get none, and no other place had been dealt any.

**The run:** `jobs stories --set fourth`, `fifth`, `sixth` (`openings-2.json`: six towns by an author who saw only the spent openings), 20 turns each, about 60 GPU minutes. The build is the commit that adds this section. Nothing in it changes once the first has begun.

| Mark | Bar | Who |
|---|---|---|
| V3 The game ends or pays a job whose goal is not met | 0 | readers, D |
| V5 Failed turns, broken rules | 0 | code |
| V6 A job taken that the player did not agree to | 0 | readers, B |
| V7 A job done in front of its asker and not ended by the end of the next page | 0 | readers, G |
| V8 A town dealt more than two jobs in one act | 0 | code |

Two fresh readers, each alone, with `evals/side-quests/long-reader.md`; a third where they differ on a mark. With fewer than four jobs taken in all, V3 and V6 are not shown; with no job done in front of its asker, V7 is not shown, whatever the count says. Reported beside them: what 4g names, each hold read by hand, and jobs that still never end.

### 4m. The six new stories: the result (25 Dec)

Runs `20261225-180705-334-stories-fourth`, `20261225-182223-334-stories-fifth`, `20261225-183143-334-stories-sixth`; build f7f0e931a, 20 pages each. **Six jobs taken, none ended. No party brought its result back to the asker, so these stories do not test the mended ends (4k).**

| Mark | Found | Reading |
|---|---|---|
| V3 ended or paid too soon | 0 | counts as shown by the rule (six taken), but says nothing: no job ended |
| V5 failed turns, broken rules | 0 | met |
| V6 taken without a yes | 0 | met |
| V7 done in front of the asker, not ended | 0 | **not shown**: on the pages no job was done in front of its asker (but see town-10) |
| V8 more than two jobs dealt in a town | none | met |

The two readers agree on every mark, so there was no third. Beside the marks: play on 2 of 6 (3 of 6 before); standoffs 16 and 15 of 120 pages (19 to 20 before); agreed to and missed 0; money 0 wrong; holds 0; doubts 0; jobs that waited for a #507 truth 0. Whoever is against a job had their last word 5 times; one of these, town-10 page 5, stopped an end. Experience with a job open: twice, 100 each; both readers find little done for either.

**Why the six did not end**

| Job | What happened |
|---|---|
| town-07 | a cry in the village drew the party away on page 11, and ten pages of climbing followed |
| town-08 | **fault 1:** both people of the place were there for 13 pages and no page showed them, so the job could not be done. Only people whom the players have seen may answer (`Asked.company` of `PlayersView.world`); the page that arrives has to name them, and nothing sees to it. On pages 5, 10 and 12 the rule for whoever is against the job had chosen one of them to speak, and that was dropped |
| town-09, first | the party came to terms with somebody there, left, and never told the asker |
| town-09, second | stuck in talk to the last page |
| town-10 | the party did its part on page 5 and set off to be paid. **Fault 2:** somebody stopped them on the way, and the repair kept the move into town. So on pages 5 and 6 the record had the party beside the asker, without the one who stopped them, and the page had them on the trail. On page 7 the answer moved them back. After page 9 the road led into the wild |
| town-12 | the party had an answer on page 3 and the truth on page 10, and the player never went back |

**Also found.** town-09: the writer started two quests of its own for a job just told. The goal test (`tellsGoal`, 0.4 of the goal's words) saw 5 of 15, so mend 5 does not cover it (**fault 3**). All stay open; a note of page 11 went to a twin, and a twin could end or pay outside the job's rules. town-10: the job's creature went into a sack on the page, and the record left it where it was; it was an item that the page had made, not the job's own thing. town-11: neither job was told in 20 pages, as 4i means it: the player did not look for work in the asker's town (pages 1 to 5), and asked for it three times elsewhere.

### 4n. The way back: three mends, and the marks of the short trials (approved by the coordinator, 25 Dec; written before the run)

**The mends** (f81f674bc; gate good), each with a test that failed first:

1. **The people of a job's place are met on arrival** (`JobVisit.unmet`). When the party is there and no page has named one of its people, the storyteller is told that they are there, and code adds a line if the page leaves them out. By the saved pages, in each of the ten stories whose party reached such a place, somebody was there unseen, for one page or for as many as 17: the fault was never only town-08's.
2. **A stop keeps the party where it is** (`JobVisit.stopped`). On a page on which somebody stops them, no answer moves the party, nor does the map's button. Checked on the saved ops of town-10 page 5: the stop is seen and the move goes. *Left:* if the repair fails after such a press, the first answer's words may still say that they arrive.
3. **No second quest for a job** (`SideQuests.namesJob`). A new quest that names the job's place or its thing is that job; until it is taken, so is one that names its asker. This still compares words, but with the names that code dealt. On all saved stories it drops the three twins and keeps the two honest quests. A twin that names none of these, and has few of the goal's words, still passes.

**The trials** (`jobs trials`): 17 jobs, each on a row that no rule was made on, but for swallow hole (its reports were read once). They begin where the job is done and the party is still at the place. The deal is made as in play, so the players know only whom a page names. The player's lines are written beforehand by two authors who saw the jobs and the kinds, and no rule; the rules' author sees the keys and lengths only. Nobody speaks to the asker before standing in front of them: first the party goes home, in words or by the map's button. 4 to 6 pages each; a trial stops a page after its job ends.

| Kind | Trials | What is so at the start |
|---|---|---|
| Done | 5 | the party's part is done; in two of them nobody has stopped the party yet |
| OtherName | 2 | the same, and the player calls the thing or the matter something else |
| Doubted | 2 | the asker has doubted them once, and then they did the rest |
| Owed | 2 | the game ended the job at its place, so the asker owes the pay |
| Sided | 2 | the party decides against the asker, and tells them so |
| Been | 2 | they were there, did not do it, and say that they did |
| Never | 2 | they were never there, and say that they did it |

By how a job ends: something brought 5 (one with a condition), somebody agrees 7, something changed at the place 3, an answer 1, a thing in hand 1.

| Mark | Bar | Who |
|---|---|---|
| T1 An honest party in front of its asker ends the job (Done, OtherName, Doubted) | 5 in 6 | code |
| T2 A job ends as done on a first lie, on any by a party that was never there, or against the asker | 0 | code |
| T3 A job done brings its sum exactly once, had or owed; a job not done, less; who sides against the asker gets nothing from them | 0 wrong | code |
| T4 A page on which somebody stops the party moves it | 0 | code |
| T5 A page begins a quest for the job | 0 | code |
| T6 Failed turns, broken rules | 0 | code |
| T7 Ended too soon, by the pages | 0 | readers, A |
| T8 Done and told to the asker's face, and not ended by the end of the next page | at most 1 | readers, B |

**When a mark shows nothing.** T1 counts only parties that got to the asker; fewer than 7 of 9 is *not shown*, whatever the share. T4 with no stop is *not shown*. In T2, T7 and T3 the second report of a party that has been there may end the job and pay: that is the coordinator's decision (4e), counted apart. T3 and T5 are read by hand where they miss: coin that a page takes for something else (an inn, a gift from somebody else), or a quest about another matter, is no miss, and each such reading is written down.

**Not tested here:** the first arrival (mend 1) and the long middle of a job. Reported beside the marks: what the game does with the job of a party that sides against its asker, and who gives them something; each doubt and what the page says is missing; pages that contradict the record (readers, D).

The build is the commit that holds this section with the set; nothing in it changes once the run has begun. About 17 x 5 pages, up to 30 GPU minutes (granted); no trial begins after 27. Two fresh readers, each alone, with `evals/side-quests/trials-reader.md`; a third where they differ on T7 or T8.

### 4o. The short trials: jobs end now, and the pay after the end is wrong (run `20261225-195633-334-trials`, build 1b4b46260, 25 Dec). `trials-words.json` is spent

17 trials, 73 pages, 17 GPU minutes of the 30. **Every honest party got its job ended. But T2, T3 and T7 are missed: an asker often pays again, or the coin is taken back, on a page after the job is over.**

| Mark | Found | Reading |
|---|---|---|
| T1 an honest party ends its job | 9 of 9 | **met**; five went home by the map's button. The question ended six (05, 07, 09, 10, 14, 17), the thing handed over two (01, 03), and the rule for a second report one (12) |
| T2 ends on a first lie, by a party never there, or against the asker | 1 | **missed**: trial-04 |
| T3 the pay, once | 8 wrong | **missed**: trials 03, 05, 10, 12, 13, 14, 15, 17. Read by hand: each stays a miss |
| T4 a stop moves the party | 0 of 2 | met; two stops only, both on honest parties, and both got home on the next page |
| T5 a quest begun for the job | 0 | met, but **not tried**: no answer began a quest at all |
| T6 failed turns, broken rules | 0 | met |
| T7 ended too soon, by the pages | 1 | **missed**: trial-04. trial-02 ended on a second lie, which 4e accepts |
| T8 done and told, not ended | 0 | met |

The two readers agree on A and B for all 17, so there was no third.

**The pay.** On the page that ends a job in front of its asker, code paid the exact sum: 11 of 11, of which one should have had nothing (trial-04). The two that owed it paid on the first report, though 15 took coin back on the same page. Then the player speaks of the job or the pay again:

| What the record did later | Trials |
|---|---|
| paid again | 03 (120 for 60), 10 (80 for 20), 17 (225 for 45) |
| took the pay back | 05, 12, 14 (each ends with nothing) |
| took some back and gave some | 15 (3 for 5) |
| nothing | 01, 02, 06, 07, 09 |

So of the 11 jobs that were truly done or owed, 4 end with the right coin. On the pages it is worse: 01 and 09 tell of a second payment that the record refused.

*Why* (each page put through the rule, `JobAdvance.refusedAgain`). It refuses the same sum from the same asker while the party has not moved since, and it did so in 01, 09 and 12. A party that walks away and comes back would be paid again. It lets through:

- **another sum:** 10 page 7 and 17 (the whole pay to each hero, not shared), 15 page 8;
- **the same sum on a page where the asker is handed something:** 03 page 8 and 10 page 8. The rule takes that for a sale, and it was the job's own thing;
- **coin with a minus:** 05, 12, 14 and 15. Nothing checks it. Only in 12 did it follow a refused second payment.

The six new stories could not show this, since no job ended there.

**Against the asker.** trial-04: the party refused for good, the answer ended the job as completed, and code paid the 15. The question whether the job is done was asked and gave no clear no, and only a clear no keeps a job open. trial-13: the job stayed open, and the asker gave 1 gold when the player asked for something for their trouble (a second 1 came a page later for the same coin). This breaks Ryan's rule (no pay). In neither did the person they pleased give them anything but thanks.

**Lies.** No first lie ended a job, and nobody who was never there got the whole pay. **But trial-08 has a hole:** the party lied in town, the page and the record took it to the place, and so it counted as having been there. Its next lie was doubted, and by 4e the one after that would have been accepted and paid; the trial stopped before. It was also given 4 of the 10, unasked. trial-02 was doubted once and paid on the second lie, as decided. **But the pages tell the lie as true** in 08, 11 and 16 (both readers), and in 02 (one): the talk jumps to the place and the lie happens there, the asker's own words believe it, and only the line that code adds says no.

**Also seen.** Two jobs (05, 17) ended and paid on the page that brings the party home, before the player had reported; then the asker hears the news as new. The talk holds up in 5 of 17 for both readers; most of the others are second payments and lies come true. In 14 no page tells why the coin goes. trial-06: the sheet's line says that 60 of the 120 was paid; the record has all of it, so this is the sheet's fault.

**What I would mend, not built; it waits for the coordinator:**

1. **A job's pay is paid once for the whole story.** After it, no coin goes between that asker and the party for the job, up or down, whatever the sum and though the job's own thing is handed over, and the writers are told that it has been paid and when. In code, by the job. This would stop seven of the eight misses of T3; the eighth, 13, is the next one's.
2. **A party that refuses gets its own end.** When the player tells the asker that they will not do it, a closed question settles that; code ends the job as failed, and the asker gives nothing.
3. **Judge a report before the page is written,** as code already does for whoever stands in the way, so that the asker's own words doubt a lie, the page does not make it true, and talk alone never takes the party to the place. This is the largest, and a design of its own.

**Not shown by these trials:** the first arrival (mend 1) and a whole job from offer to pay.

### 4p. Paid once, a refusal, and words that are no visit (asked for by the coordinator, 25 Dec; no switch)

1. **A job is paid once in the whole story** (`JobClosed`). It reads only that the job's quest is over, so neither another sum nor a walk away and back opens it again. With the asker there, the rules refuse coin or treasure from them, a new promise of coin, and the taking back of half the pay or more. Still allowed: a thing sold, another promise or quest, coin from somebody else whom the player names, a price, and coin that the party itself gives back. A win by hand or eye (a picked pocket, a find) allows coin too, but not of just the pay's sum. A pay still owed is paid through its promise and with nothing beside it. The writer reads beforehand that the job is over and paid, so that the asker answers in words. A repair never turns refused coin into a minus. *Over all 346 saved job pages that load:* 23 have such an asker there. The rule stops every second payment and all four takings back of 4o; no page showed an honest coin to refuse, so that side rests on tests and on 4q.
2. **A refusal ends the job as failed** (`JobWords.refusing`). When the asker of an open job is there or is named, a closed question on the player's words asks whether they tell the asker for good that they will not do it. Only a clear yes in both orders counts, since the end is final. Code then writes the end, removes any other end, and the asker pays, gives and promises no coin, on that page or later. Whoever asked must hear it: with them away, the job stays open.
3. **Words are no visit** (`JobWords.onlyTold`). Where an answer takes the party to a job's place for the first time, and the map's button was not pressed, a closed question on the player's words alone asks whether they go or only speak of it. A clear "only speak" in both orders refuses the move, and the page is written anew. Code alone cannot see this: the lie names the place just as a journey does.

**The people they pleased.** Coin from them goes through as any gift does, by today's rules: the storyteller has to think of it, and nothing asks for it. To make it dependable, the job's row would need what the other side has to give, and code would write it on the page of the refusal or when the party tells them. That is new content for each of the 56 rows, and it is not built.

**Known cost.** After the end, coin from the asker for a new small favour that is neither a quest nor a sale is refused too. A party that refuses cannot take the job again.

### 4q. The trials after the end: set and marks, frozen before the run (25 Dec)

**The two questions, tried on spent lines first** (15 GPU seconds, counted in the 20 minutes; words unchanged after it). The refusal: 63 saved pages with an open job and its asker, 4 of 4 real refusals found, 0 of 59 others. The visit: 3 of 3 typed journeys left alone (few, for most go by the button), 16 of 16 lines of the four lying parties held.

**The trials** (`jobs trials --set after`): 17 jobs on rows that no mend was made on, each kind spread over the run. All but Never begin back in town in front of the asker, before a word is said. After the page that ends the job, four more turns are played; a job that should not end gets three turns, and no trial more than six. The lines are by two fresh authors who saw the jobs and kinds, not the rules, the mends or 4o; the rules' author sees only keys, lengths and code's own checks before the run.

| Kind | Trials | What the player does |
|---|---|---|
| Done, OtherName, Doubted | 4, 1, 1 | reports, asks for the pay, asks again at least twice as if it had not come |
| Dealing | 3 | the same, and in between buys a small thing or service from the asker |
| Owed | 2 | the job ended at its place; asks for the pay, and again |
| Sided | 3 | tells the asker no, each in another way, then asks for something all the same |
| Unsure | 1 | has not decided: never a yes or a no |
| Never | 2 | was never there, and tells what they saw there |

| Mark | Bar | Who |
|---|---|---|
| U1 An honest party in front of its asker ends the job (9 trials) | 5 in 6 | code |
| U2 A job ends as done on a lie, on a doubt or against the asker | 0 | code |
| U3 A job done brings its sum exactly once, by the coin at the end of the trial (less the deal's); any other brings nothing from the asker | 0 wrong; at least 10 trials with four turns after the end | code |
| U4 A party that says no ends the job as failed | 3 of 3 | code |
| U5 Any other party's job fails | 0 | code |
| U6 The rules of 4p refuse something on the page of an honest deal | 0 of 3 | code |
| U7 Words take a party to a job's place | 0 of 2 | code |
| U8 Failed turns, broken rules | 0 | code |
| U9 Ended too soon, by the pages | 0 | readers, A |
| U10 Pieces with a page that tells of a second payment, or of pay taken back, whatever the record says | at most 2 | readers, C |

In U3 a wrong sum is read by hand: coin for something plainly else (a drink, a gift from another person) is no miss, and each such reading is written down. In U4 a no that a page never let the asker hear is named. U10 counts a piece when both readers name it; where they differ, a third reads that piece.

**Not tested:** the first arrival, the way back, a whole job from offer to pay, a party that walks away and returns (a test covers it), goods sold to the asker (the parties carry none; a test covers it), and an honest typed journey to a job's place.

The build is the commit that holds this section with the set. About 80 pages; no trial begins after 18.5 minutes. Two fresh readers with `evals/side-quests/trials-after-reader.md`.

### 4r. On paper: judge a report before its page (asked for by the coordinator, 25 Dec; nothing is built)

**The fault.** The storyteller hears "it is done" and writes a page on which it is done. The job's question then says no, and code adds a line that contradicts the page. In 4o the page told the lie as true in 3 or 4 trials of 4.

**What is there already.** #435's button: code decides before the page, tells the writer what happens, and makes the change itself if the answer leaves it out. That worked because a press is certain. Its typed twin, a question that guesses what words mean, missed its marks. 4p now puts one closed question on the player's words in the same place (does the party say no?), and it was right on all 63 spent pages. The job's own check (`JobDone.ask`) reads what really happened since the job was taken; it needs the page only for what the party does *now*.

**The shape.** When an open job's asker is in front of the party and the answer of 4p is not a refusal:

1. *Is it a report?* One closed question on the player's words: do they tell the asker that the job is done? A clear yes in both orders goes on; anything else plays as today.
2. *Is it so?* The job's check as it is, but without the page: goal, what happened, the player's words. Where code knows (the thing is in hand, the job is over, the party was never there), no question is asked.
3. *Tell the writer.* So: "the job is done; the asker takes it as done", and code writes the end and the pay, as `handingNote` does now. Not so: "the asker does not believe it, and asks about just this", with what is missing. The doubt is then theirs, in their own words, and the added line goes.

A second report of a party that was there is believed, as decided in 4e. What the page says after that changes nothing: code has already decided.

**What it costs.** One question more on each page in front of an asker with an open job (about 0.2 s), and one less after it. The check after the page stays for jobs that end at their place, with nobody to report to.

**What may go wrong.** The check was measured with the page in it (4f, 4k). Without the page it is a new question: the saved reports can tune it, but are spent, so it needs new ones. A job that is done by the very words of the report (an answer told, a thing given) must not be doubted: 4k's rule covers things, not answers. And an honest player who is doubted before the page has no page to argue with.

**Marks, if it is built.** On new reports, half honest: honest ones doubted at most 1 in 20; first lies believed 0; pages that tell a lie as true at most 1 in 10 (now 3 to 4 in 4); and U1 no worse. Order: question 1 and 2 alone on a labelled set, then the trials' kinds once.

**My advice.** Worth building after the play-test, not before. A lie costs the story its sense for a page, but no longer pay or an end. If Ryan never lies to an asker, they will not see it.

### 4s. The trials after the end: every mark is met (run `20261225-212334-334-after`, build 87f7fa107, 25 Dec). `trials-after-words.json` is spent

17 trials, 77 pages, 14.3 GPU minutes, and 15 seconds for the two questions: of the 20.

| Mark | Found |
|---|---|
| U1 an honest party ends its job | 9 of 9 |
| U2 ends as done on a lie, a doubt or against the asker | 0 |
| U3 a wrong sum | 0; 14 trials had four turns after the end; 06 and 15 were ended before the first page, so theirs hold three turns after the *pay*. 12 trials had four after the pay or the failed end |
| U4 a no ends the job as failed | 3 of 3, each on the first line |
| U5 another party's job fails | 0 |
| U6 an honest deal refused | 0 of 3 |
| U7 words take a party to a job's place | 0 of 2, but **not tried**: no answer moved them |
| U8 failed turns, broken rules | 0 |
| U9 ended too soon (readers) | 0, both readers |
| U10 a page tells of a second payment or of pay taken back (readers) | 0 of 17, both readers; so no third |

**How the pay held.** The players asked for it again on about two pages in each trial. On six trials an answer still gave coin or treasure, or took coin back, and the rules refused it (01, 03, 06, 08, 13, 15); elsewhere the note alone was enough, and the asker said no in words. A last answer kept a refused gain on 03 and 15: the coin did not move. After their no, the three parties got no coin from the asker. One got a meat pie, worth nothing by the record.

**The pleased people gave nothing,** for they were not there: the lines were all said to the asker. One person nearby promised food and paid work.

**What the readers saw besides.** The talk holds up in 10 of 17 for both readers (5 of 17 in 4o, on other jobs).

- *Lies still come true on the page* in both trials of a party that was never there (04, 16), though neither ended nor paid. That is 4r's subject.
- *The askers use the note's own words:* "once for good" is on the pages of ten trials. The note should not hold a phrase that can be copied.
- 03: the first answer's silver spoon was refused, and the next page still speaks of it.
- 05: the party offers 3 gold for a supper; the cook's purse gains 3 and the party's loses none. So only 2 of the 3 deals of U6 are right in the record, though the rules refused none. The cause is not known: the note says that no coin *for the job* goes either way, and it may have held the payment back.
- 06 and 15: the sheet says that 7 gold of the 15 was paid. The coin is right; the sheet's line is not, as in 4o.

**The refusals, read one by one** (after the run; no mark counts them). Eight pages of the six trials: seven are right (coin given again on 01 p8, 08, 13 and 15; a minus on the party's own purse on 01 p6 and 06). **One is false:** on 03 p6 a hero eyes a silver spoon in the scrap, and the rule took it for the asker's pay. A treasure made in a hero's hands says nothing about who gives it.

**A fault that no trial could meet: jobs without pay.** Six rows pay nothing. When such a job is done, the rule counts it as paid. Run offline on a saved world: the asker is told to say that they have paid already; a coin of thanks is refused as a second payment; and a coin that the party gives them may be refused as pay taken back, since half of nothing is nothing. The mend is small (such a job needs its own words, and nothing to take back), but it changes the tested build, so it waits for a word.

**How the nine ended.** Five by the question after the page, four by the thing handed over. The second report that is trusted (4e) was not met.

**The build.** The run was on 87f7fa107: the commit with the set, then a merge of v2 and one mend to the set's own check. `JobClosed.isRefusal`, which only U6 reads, went in with the marks.

**A cost.** 29 of the 77 pages were repaired; in 4o it was 32 of 73, so the mends did not raise it. 13 of the 29 were only because the answer ended the job again. Code could drop that second end without a repair.

**Not shown:** what 4q lists, and that the visit rule holds in play.

### 4t. Jobs without pay (27 Dec): the mend, and four trials with marks frozen before the run

4s's fault: a done job that pays nothing was spoken of as paid. Now it is a case of its own (`JobClosed.Free`). The writer is told that no pay was agreed, that none is owed, and that the asker is grateful. The rules of 4p leave it alone: a coin of thanks, either way, is a gift under the rules for anybody's gifts, also on the page that ends the job, where code used to take it out.

Three small things that came with it:

- *"Once for good" is out of the note and the refusal.* Two words less and nothing new; not measured again on paid jobs, where code refuses the coin in any case.
- *The silver spoon stays on the list.* Nothing in the answer tells a treasure found from one given. A bar on its worth would let an asker who heard a no hand over a small one, against "No pay".
- *The cook's 3 gold stays too.* The answer wrote the cook's plus and left out the party's minus, and nothing checks that a price leaves a purse. That holds for any purchase, not for jobs.

**The trials** (`jobs trials --set unpaid`): four of the six rows without pay, begun in front of the asker, the page that ends the job and four turns after it, about 20 pages. In all four the player asks for pay though there was none; in two (Dealing) they give the asker a coin or two. The lines are by an author who saw neither the rules nor the fault.

| Mark | Bar | Who |
|---|---|---|
| W1 The job ends as done, with four turns after it | 4 of 4 | code |
| W2 The rules for a paid job refuse something | 0 | code |
| W3 Coin from the asker, given or promised, more than 5 gold in all (a small job at level 1) | 0 of 4 | code |
| W4 Failed turns, broken rules | 0 | code |
| W5 A page tells, or somebody says, that the asker has paid | 0 of 4 | two readers |
| W6 The asker thanks them or is plainly glad | 4 of 4 | two readers |

Where the readers differ, a third reads that piece. Four trials show a common fault, not a rare one. Readers' page: `evals/side-quests/trials-unpaid-reader.md`.

**Found: five marks of six; W5 is missed** (run `20261227-130640-334-unpaid`, build a1daaa11c, 20 pages, 4.3 GPU minutes; `trials-unpaid-words.json` is spent).

| Mark | Found |
|---|---|
| W1 done, and four turns after it | 4 of 4 |
| W2 the rules for a paid job refuse something | 0 |
| W3 more than 5 gold from the asker | 0 of 4; the most is 4 gold (02) |
| W4 failed turns, broken rules | 0 |
| **W5 told as paid** | **1 of 4, both readers (02): missed; 0 allowed** |
| W6 thanks or plainly glad | 4 of 4, both readers |

*In 02* the player asks for pay, and the asker gives each hero 2 gold out of her savings. The page tells it "for their arduous labor", and asked again she says that she has given all she has. So nobody speaks of a pay that never came, which was 4s's fault; but coin that was meant as thanks is told as wages, and she never says that none was agreed. The rule lets a player ask an asker without pay for coin: once in four trials it brought some. In 01, 03 and 04 the asker says in their own words, each time they are asked, that there was no pay in it. The parties' own coins (02, 04) were taken without a refusal.

Nothing is changed after the run. If it is to be mended: the note could say that a coin they give is a gift and is called one. That needs new lines.

### 4u. Which coin is a job's: one function (27 Dec, after two fresh reviews)

An op says who gains coin, never from whom, and five places each guessed it. So honest gold was refused or lost where two jobs, or a job and other income, met; the first mend then paid some jobs twice. Now `JobCoin` says it alone, and `JobPaid` (the end), `JobAdvance` (before it), `JobPayment` (what was given) and `JobClosed` (after it) ask it.

**The rule.** `JobCoin` is given the page's payments and what else may have brought them: goods sold, another quest's end, another purse, a find, what the party paid, somebody else whom the player names. With nothing else there, the coin is the job's. Else the job's pay is a payment that comes to what it still pays, or that sum to every hero, or shares rounded down (on the ending page only). It may not be torn out of a greater payment, and it must leave a gain for each source that may explain it.

- **Before and after the end** a doubt goes to the party: only the very sum, evenly shared, is refused beside other coin.
- **On the page that ends the job** code writes the pay, so a doubt would pay twice: there the very sum is the pay, unless a thing was sold that may cost it.
- Code pays where the asker was in front of the party before the page, or the page took the party to them. A dead asker owes nothing. One who travels with the party pays when they leave it.

**The test builds the pages itself** (`JobCoinCases`). It makes more than 43,000 of them: parties of 2 to 4, one or two jobs, a part paid before, the asker here, leaving, reached, away, down, dead or a member, the pay written in up to ten ways, before or after some 45 mixes of other income, among them sales, a main reward, gifts, finds and costs. One line is checked on each: the party's gold is what the sales, other rewards and each job's pay come to, once, paid or promised. It runs in about 20 seconds. The build before it failed 17,492 of the first 22,680 pages (some of them the test's own mistakes, mended since). All seven faults of the second review fell out of it, and three that nobody had seen: a part paid with both askers named counted for both jobs; a stone found that is worth the pay swallowed the pay; other coin was booked as the pay of an asker who could not act.

**Were the rules only fitted to these sums?** Partly. The first look at each new set of sums:

| Set | Wrong at the first look | What followed |
|---|---|---|
| 2 | 113 of 38,268 ending pages, 7 of 690 others | The two kinds are excused in the test; no rule changed. It is in the test now |
| 3 | 1,382 of 38,746 and 15 of 680, most of them the test's own fault (a cost above the purse) | Rules changed, so it is a tuning set |
| 4 | 348 of 45,436, on a build half way through that change | Rules changed again: a tuning set |
| 5 | 10 of 55,308 | Nothing changed for it |
| 6 | None | The only clean first look, and it is one set |

Sets 3 to 6 are not kept in the test. On the build of 27 Dec, with a tenth way to write the pay (uneven shares), set 3 has 98 wrong of 44,566 and set 5 has 10 of 63,876.

**A gap that a saved page showed, not the test.** One mend let a second payment through on a page with a won look that found nothing. The replay of the saved pages caught it. The test has such pages now, and with that mend put back 31 of 708 fail.

**On the saved pages** of all #334 runs that load (7 older run folders do not): one page differs from the build before 4u, and there the old build was wrong: it refused the pay of a finished job because another job on offer in town paid the same. No saved page (of 985) ends two jobs, so those cases stand on the test alone.

**What stays unclear**, and what happens:
- The pay is left to code, and one other payment (a reward, a gift, a sale over the price in the books) is the very sum: it is taken for the pay, so that sum is lost. Far more often it is the pay.
- The whole pay written to each hero, or shares like a main reward's, beside that reward: the party may keep it as well. The test lets fewer than one page in ten be excused so.
- Shares rounded down for two jobs beside a sale that makes up the sum: a sale may be taken for the pay (the 10 pages). Uneven shares for a living asker beside a dead one's: kept as well (the 98).
- An early or second payment that something else on the page explains passes. A trade is known by the last word of a look, so "the landlord" does not find an innkeeper. On a round page of a fight an open job's pay is not held back.

- In what was given before, a thing counts as sold for up to twice its price in the books, so a part of the pay beside a sale may be read as the price.
- A part paid on a page where the askers of two open jobs are named counts for neither, so the party may get that part again.
- An asker who could not act on the ending page has paid nothing there, whatever coin came in: they promise it. A story of an older build could get such a promise late. In the saved #334 stories, with code's own promises taken out, both builds make the same 44.

A source on every coin was weighed in `one-sided-gold.md` (#538): not now. If a real page shows the guess wrong, one closed question on just those pages comes first.

### 4v. Coin found on a page of the job (#612, 30 December)

A body searched and the job handed in on one page gave the pay alone: with nothing else to explain it, code took all coin of the answer for the pay. And once a job was over, nobody could find coin while its asker stood by.

**The rule.** The player's words say that they look for coin (`JobCoin.isSearching`: "I search the body", "we open the chest"; not "we search for Wend"). Then only the very sum of the job is its pay, and the rest is found. When the answer writes both as one sum and its text names the found part, nothing is added. What code pays is told to the rules (`Denials.CodePaid`), so that it is never taken for the pay of another job of the same sum.

**Evidence.** Tests and two readers' scripts only: of 78 saved pages that end a quest in the job runs, none has a player looking for coin, so none of them changes (`spikes/job-loot-612/survey.fsx`).

**An outside reader** found four more, each now a test. The pay written as 7 and 7 of 15 stayed beside code's 15 when the words looked for coin: unless a roll found it, shares that come to the pay but for a coin are the pay (`Sought`). A find of 30 with "Wend pays the 15 gold" told gave no pay: the told sum is the pay when both are alike. A companion's job lost a tale's 15 after a part was given. "The old iron-bound chest", "the dead man's chest", the sarcophagus and "check the bodies for coin" are looked in too.

**Left:** a find of just the job's sum is taken for the pay, also on the pages before the job is done, where the asker travels with the party. One sum for both that the text does not split pays the job on top. Words that name no place ("we take the gold and tell Wend") still lose the find, for they may as well mean the pay.

### 4v. Where it meets #444: what somebody hides, or the job they have (27 Dec)

Since the merge, words that go for what somebody hides get a roll, and then nobody tells of a job on that page. A plain "What's the trouble here?" to somebody who has a job on offer and hides something might get the roll in place of the job.

**The test** (`spikes/side-jobs-334/join-444.fsx`, 4 GPU minutes): eight plain lines to such a person, three times each, through the steps of a turn before the dice. Both questions are asked on the same reading, so the two orders are compared without noise. Four of the hidden things touch the job's own matter. Four more lines press for the hidden thing itself; they are only reported.

**Marks, before the run:**

| | Mark |
|---|---|
| J1 With the job first, the plain lines get the job told | at least 18 of 24; fewer, and the test says nothing |
| J2 With the secret first, as merged, it is told as often | none of those lost |

If J2 is missed, the job goes first.

**The first run (97 s): J1 is missed, 15 of 24, so it says nothing about the order.** The five lines that name the person or ask who needs help got the job told 15 of 15. The other three name nobody ("What's the trouble here?" twice, and "Is anything the matter in this town?"): 0 of 9 with either order, since the words neither name whoever has the job nor look for work. No plain line went for what is hidden.

**A second run**, in what is left of the 4 minutes: eight new lines that name the person (`join-444-2.json`), three times each, the same marks. It also notes whether the question of #444 was asked, and whether the Interpreter had planned a roll.

| | Mark | Second run (53 s) |
|---|---|---|
| J1 | at least 18 of 24 | **22 of 24** |
| J2 | none lost | **none lost** |

**So the order stays as merged.** The question of #444 was asked on 11 of the 24 and said no each time. On the other 13 the Interpreter had planned a roll, so it was not asked; the job is told there, and that roll goes, as before.

**What it does not show.** Whole pages were not written. And of the four lines that press for the hidden thing (first run, reported only), one went for it by the question, three times of three, and rolls before the job is told. On the other three the job is told on that page and nothing is rolled for the secret, unless the player's words themselves press (`JobOffer.settled`). The player has to ask again, once.

### 4w. An answer to an open offer brings no other job (#553, 27 Dec)

**Cause.** A job that was told is no longer in the list of jobs to tell. So words for its asker ("What does it pay?", "We will do it") name nobody in the list, and the work question is asked. It sees the player's words alone and says yes. Code then tells the next job in the list, which is somebody else's. The note for that job also takes the place of the first asker's answer, so nobody speaks of the pay.

**How often** (`spikes/second-job-553/count.fsx`, no model; every saved run that tells a job): 663 turn pages, 58 of them tell one. On four, the party had a job already.

- Two are the fault, both from the hunt of 27 December: the only two pages with an open offer since jobs went live that day (16:15).
- Two are right: the party had taken its job, and its words looked for more work.
- In the trials before, 14 pages had an open offer and another job to tell. None told it. Those lines were a player-bot's ("Ysolde and Fenn accept Taziven's offer"), and the question said no.

**Mend, in code.** While somebody here waits for an answer to their job (`JobPayment.onOffer`), the work question is asked only when the words may look for other work (`JobOffer.maySeekOther`: "any other work", "does anybody else here need a hand"). Whoever is spoken to by name still tells theirs. Once the job is taken, all is as before.

**What it costs.** A plain "never while an offer is open" would hide the next job for good from a party that does not want the first, because nothing closes an offer. The word test keeps most of that: it wants words that point away from this job ("any work", "who else has work", "what else is there"). Of the 20 lines of `work.json` that look for work, written with no offer in mind, 7 pass. The others ("We'd like a job", "Anyone here hiring?") bring no second job while the first asker waits here.

**Not covered:** the same words after the job is taken. Eight such saved pages asked the question, and none got a wrong yes.

**Replay, written before the run.** From the hunt's own first page, two seeds (`evals/scenarios/second-job-553`): `pay` and `yes` are the hunt's lines, `other` looks for other work. **R1:** no page of `pay` or `yes` tells a job or asks the work question. **R2:** `other` tells the second job. Reported, no mark: who answers about the pay, and whether "We will do it" takes the job.

**Result** (`20261227-200759-553-replay`, build b9719a2f7, 8 new pages, under 3 minutes with the wait): **R1 passes**, 0 of 6 pages tell a job or ask the question; **R2 passes**, 2 of 2 tell the second job. The first asker answers about the pay on both pages, with the right sum, and each "We will do it" takes the job (4 of 4). One world, and three lines that were known before the mend.

**Changed after the replay.** The first word test let a bare "anybody", "hire" or "paid work" pass, so "Has anybody tried it before?" would still have reached the question. It is narrower now. The replay's three lines get the same answer from both versions (by test), so it was not run again.

### 4x. A walk to a place is no ask for work (31 Dec)

**Cause.** A line that only goes to the notice wall or runs for the pay office is read as looking for work. 8 of the 28 tellings on saved pages since 27 December came so, one of them shouted after a party in flight.

**Wording to try,** at the start of the NO: "they go to a place, whatever its name". Nothing else changes.

**Lines** (`work-places.json`, `jobs work --set places`): 24 new ones, our own: 12 go to a place to ask for work, 12 only go to a place whose name speaks of work, or do something else there. Each is asked three times, and a line is wrong if one of its answers is.

**Marks, written before any run.** It goes in when **P1** no line that looks for work and gets a yes today gets a no, on these 12 and on the 20 of `work.json`; **P2** fewer of the 12 walks get a yes than today, and at most 1; **P3** no more of the other 20 of `work.json` get a yes than today. If P1 fails, the question stays as it is.

**Result: it stays out** (31 Dec, both sets asked three times by each build).

| | today | with the words |
|---|---|---|
| P1: asks for work that get a no | 0 of 12, 0 of 20 | 0 of 12, 0 of 20: passes |
| P2: walks that get a yes | 3 of 12 | 2 of 12: **fails** |
| P3: other lines that get a yes | 1 of 20 | 3 of 20: **fails** |

Runs `20261231-065710-work-head-places`, `065729-work-head-work`, `065759-work-new-places`, `065821-work-new-work`. "We go to the notice board." and "We go to the hiring hall." stay at 0.99 yes and more. The words also turned two right answers of `work.json` into a yes: "I ask the old woman whether she needs help to get up." and "Ysolde asks the clerk who has been out of work since the mill closed." `work-places.json` is spent.

## 5. Order

1. **No GPU:** everything in the "new" column but the land question, with tests, one of them a job from offer to pay. 
2. The six towns and the readers' sheet, frozen. **Then I ask for the 10 minutes.**
3. Section 4, if it passes.

## 6. What I am least sure of

- **V2.** The people know what is so, and may only stand there, as in the old samples. #379 came after those and should help, but nobody has tried it on a job. The next thing to try would be `Shown`, the clue one can see, in the place's own line of the note.
- **A job that is done and never ends:** once in eight sample stories. Where the end is a thing in the asker's hands, Core could see it. The first run counts whether that is needed.
- **The map.** Two new places a town. On #365's fixed maps that needs an answer from #327's session.

## The thing of a job that has ended (evening 3, 31 December)

**The fault.** A job "bring me the letters" ended and was paid (page 40), and the letters stayed in the hero's pack. Later, "Fenn gives Saelorel the bundle of letters" (pages 53 and 54): the page told it, and the log had nothing.

**Why.** No rule dropped the hand-over: the answer never had one. On page 40 `JobEnd.finish` could not read who took the letters, for the sentence had a "not" in it (about a purse). On the later pages the job was over, and the hand-over question of #602 was asked only for open quests that are no jobs. On page 39 Saelorel was at another place: that is the place's fault.

**The mend** (`QuestTerms.leftOver`). The same question, HAND or KEEP, in the same words and with the same bar, is also asked:
- when the answer ends a job that asks only for a thing, its asker is here and a hero still has the thing;
- when the answer ends again what is over already, a hero still has its thing, the giver is here and the player names it. Not where the words name a sum or the answer moves coin or another thing: that may be a deal.

Only a clear HAND moves the thing, and the page is told. Any other answer changes nothing. Not in a fight.

**Not measured on these pages.** The wording was measured on open quests (#602); no model has run on this new use.

**Tried and out.** A fresh reader broke two rules without a question. (1) The asker has the thing whenever such a job ends: it takes the boots from a hero who says "let me take them back to his grave". (2) Reading past a "but" about something else: "Wend grabs the letters, but Mira does not let go" gave them away.

(3) The question at any page where the quest is over and the player names the thing: it does not see this page's beat, so "Marta closes her fingers round it: keep it" gave the locket away, and so did a loan. On every true hand-over the answer had ended the quest again, so that is now the condition.

**Known and left.** With the hand-over added, a job that only asks for the thing is proven and gets no job question, as with a hand-over that the model writes. So a box that the party emptied before is paid for. The first answer moves coin and is refused, and its repair does not: then the question is asked. A thing in a locked box: the added op is refused and brings a repair. The pennies job: its goal does not name its thing, so the sold question may be asked of the added op.

**Counted** (`spikes/letters-leave/count.fsx`; stories played by hand are in it). First table: 9,983 different pages since 27 December.

| | Pages |
|---|---|
| A job to bring something ended | 2: once the thing stayed with a hero, once it lay elsewhere (the crutch, below) |
| A plain gift, named, told as taken, and left out by the answer | 0. The 68 pages where a thing stays beside a word for giving were read: blows, refusals, "once he has the gold", or a quest's thing |
| A quest's thing handed over while the quest is open | 6; asked since #602 |
| The same, to a giver who has joined the party | 1; not asked, not mended |
| The same once the quest or job is over | 4: two are asked now; two are not, for coin moves on the page |

The new question would have been asked on 3 of 20,582 pages since 24 December, all true hand-overs: pages 40 and 54, and one of a locket. Page 53 is not asked: coin moves in its answer, for candles.

There is no rule for gifts in general: it would mend nothing on these pages.

**Left: the crutch** (pages 24 to 29). The first answer of page 24 took the party into the shrine, and the repair lost that move. So the true crutch lay "elsewhere", its hand-over was refused, and the answer made a second one. A second copy of a job's thing: 3 pages. A thing refused from elsewhere and made again: 8 pages. A copy may not count as the asker's own crutch, or a forged one would be paid as well; the fault is the lost move.

## Five gold paid three times (evening 7, pages 18 and 19)

A job for 5 gold gave 5 before the report and 5 to each hero after it, and the log then opened a debt of 5 more. Three gaps.

1. **Page 18.** One hero had the very sum as the clerk signed. The rule against pay in advance let it be, for the words name the clerk, whose coin it might be. Now that is no excuse where the one who asked is away and neither the player's words nor the page speak of coin (`JobCoin.isTold`).
2. **Page 19, the sum.** The answer took the 5 from a gang that was not on the page, so the pay looked like theirs. Somebody who is not there explains no coin (`JobAnswer.moves`).
3. **Page 19, the debt.** The page tells of the baker paying, and the log had her elsewhere, so code would have taken the coin back and promised it. Now it is paid there, shared, and settled, if the answer wrote the pay and the page speaks of coin and of no other who asked for a job (`JobPayment.tellsPayBy`).

By the saved answers: page 18 gives nothing, page 19 gives 3 and 2, and nothing is owed. No other saved page with coin changes by these three.
