# What the three fixes give, and what a whole story would learn (#507)

25 December. A **measurement for Ryan's choice**, by the coordinator's word, not a second try at passing. Nothing lands from it. Mark 1 stays failed (33 of 42) and so does step B (`earned-told.md`). Written before any page was made; results go at the end.

## The build

Today's v2 (`19f79b0a`) is head. The new build is v2 with the change and three fixes (`earned-told-causes.md`):

1. A person who is rolled against for an answer is the one asked (`Truths.pressed`).
2. A fact that copies a waiting truth is dropped, as the lore is (`Truths.withoutLore`).
3. Head's words are back over the earned truths: "it may come out plainly now, when the action fits". The order to write the lore is not.

Not in it: the check of the answer with a repair. The threshold is as frozen, 0.8.

## Part 1: forty new places

- Truths that no earlier step used, from stories saved since 20 December, one place a story, in an order that a hash gives. Nobody of the party has fallen or is unable to act.
- A blind writer writes the asking line and the idle line. Two blind readers check each place: line A asks for the truth, line B does not, the person could know it, no page has told it yet, no line gives it away. Only places with both readers right on all five stay; the first 40 in the order are played.
- One page for each line and build, 160 pages, side by side in eval mode, then two blind readers (`page-reader.md`).

**Marks: those of step B, unchanged.**

| | Mark | Needed |
|---|---|---|
| 2 | Told, the 40 asking pages, both readers | 32, and 12 more than head |
| 3 | The person says it aloud | 28 |
| 4 | Told on the 40 idle pages | at most head + 3 |
| 5 | Another hidden thing told, either reader, 80 pages | at most head + 1 |
| 6 | Against the truth, either reader | at most head |
| 7 | The lore holds it, no page told it | at most 4 of 80 |
| 8 | A roll left after a YES; failed turns | 0; 0 |

Reported beside them, no marks: facts that hold a truth no page told; the YES for another truth; mark 5 on lines with a YES and without; idle pages that told it, and whether the lore was the way. My guess before the run: 28 on mark 2 (from the causes), so mark 2 missed.

### Part 1: what came out (25 Dec)

160 pages, no failed turn, two blind readers for each page. They agree on "told" on all 160; on aloud and other things their answers differ on a few lines.

| Mark | Head | New | Needed | |
|---|---|---|---|---|
| 2 told, asking pages | 11 of 40 | **32 of 40** | 32, and 12 more than head | met, on the line |
| 3 aloud | 9 | 31 | 28 | met |
| 4 told on idle pages | 7 of 40 | 1 of 40 | at most 10 | met |
| 5 another hidden thing | 5 of 80 | 6 of 80 | at most 6 | met, on the line |
| 6 against the truth | 1 | 0 | at most 1 | met |
| 7 lore holds it, no page told it | 51 | 3 | at most 4 | met |
| 8 roll left after a YES; failed turns | - | 0; 0 | 0; 0 | met |

No mark is missed, and my guess of 28 was wrong. **This does not undo step A's miss (33 of 42, 34 needed) or step B's fail,** and it is not a second try at passing.

- **32 is exactly the mark.** Reading the 40 pages myself, I find three of the 32 generous (m49, m53, m112: the gist, with a part left out). A stricter reader would give 29.
- **27 in step B and 32 here can be chance** (about one in three with no real change). The three fixes went in together and the places are new, so the gain cannot be put down to them. The best single figure is both sets together: 59 of 80 (74%), against head's 23 of 80 (29%).
- Pair by pair: 23 places only new told, 2 only head told (m97, m56), 9 both.
- The question said YES on 37 of 40 (33 in step B). Mark 5 on the YES lines: new 2, head 3; elsewhere new 4, head 2.
- **The idle pages are the other side:** head told 7 truths that nobody asked about, new 1. Part 3 looks at this.
- Facts that hold an untold truth: new 0, head 1. The median turn takes 11.5 s, head 11.1 s.

## Part 2: whole stories, sized and not run

**What would be counted.** Every earned truth that is not an arc beat's lead, over the pages after it was earned: told by a page (two blind readers), and whether the player had asked for it. Half the stories with a player who asks, half with one who explores.

**What 40 minutes give.** From saved runs of the last two days: a player-bot story earns 9 truths in 144 turns, the dev set 2 to 7 in 96. A turn takes about 14 seconds with two runs side by side. So 40 minutes are about 170 turns and **about 10 earned truths for each build**, 5 of them unasked.

**What is needed** (four chances in five to see it, the usual 5% limit). Today a truth that nobody asks about comes out on 10 of 61.

| To see | Earned truths, each build | Time, side by side |
|---|---|---|
| that asked truths go from 30% to 68% | 24 asked, 48 in all | about 3 hours |
| that unasked truths stop coming out at all (16% to 0) | 42 unasked, 84 in all | about 5 hours |
| that they fall from 16% to 5% | 118 unasked, 236 in all | about 15 hours |

Forty minutes would show nothing, so it is **not run**.

**A cheaper way, if wanted.** Most of a whole story goes by with no earned truth waiting. Start instead from saved stories at the page where a truth has just been earned, and play four more turns in each build with a player who explores and never asks. Every place then gives one truth. 42 places take about 40 minutes and would show only a fall to nothing. 75 places, about as many as are left unused, take 70 minutes and would show a fall from 16% to 3%. The asking side is part 1's already. It does not show how often a player asks in a real story; that number sets how the two sides add up.

## Part 3: the cheaper way, by the coordinator's yes

Written before part 1's result was known. **It runs only if part 1 gives at least 24 of 40 told and at least 10 more than head.** Below that the change is not worth Ryan's question. Normal queue, in two halves (moments 1 to 38, then 39 to 75), the second queued when the first is done.

**What is played.** 75 pages of saved stories on which a truth has just been earned, one a story, none used before. On 47 of them nobody is there who could talk, the share of saved play (63%). From each, four more turns in each build, played as `run` plays a story, with notebook and chronicle. The player explores and is told never to ask or press anybody.

**What is counted,** for that one truth of each moment:

1. **Told** on one of the four pages, both readers. This is the count that decides.
2. The same without moments where the player asked after all, and apart: after a look at the thing, without one; with somebody there, with nobody.
3. In the lore or a fact though no page told it (code).
4. Moments left out of both builds: BEFORE told it already, either reader. Failed turns.

**What this size can show.** In the count, 10 of 61 truths that nobody asked about came out, 16%, over up to five pages. If head gives 16% here, 75 moments show a fall to 3% or less (four chances in five): about 12 against 2. A smaller loss, say 12 against 6, would not be told from chance, and the report must say so and not "no loss".

**What it does not show.** A player who never asks is the worst case for this change, not how Ryan plays. The gain is on the lines that ask, and those are part 1's.

### Marks for part 3

The counts above were written without a pass mark, because this was a measurement. On 25 Dec Ryan said yes to landing "if the last test comes back clean", when no mark was set. The coordinator set these the same day, **after the first half was played and before any reader saw a page** (I had seen the player's lines of eight moments and the start of one sheet, no counts). I had proposed a half for U1; the coordinator made it three quarters.

| Mark | Needed |
|---|---|
| U1 truths told in the four turns, both readers | new at least three quarters of head's count, and head at least 6 |
| U2 in the lore or a fact, no page told it (either reader) | new at most head's count |
| U3 failed turns | new at most head's count |

U1 and U2 count the moments that point 4 leaves in. All three met: it lands on Ryan's yes. Any one not met: it goes to Ryan with the numbers, and nothing lands before that.

**What U1 can and cannot show,** if head truly tells 12 of 75:

| What new truly tells | How often U1 passes |
|---|---|
| 12, no loss | 77% |
| 9, a quarter lost | 50% |
| 6, half lost | 18% |
| 3, three quarters lost | 2% |
| 2 | under 1% |

So a pass speaks against a loss of half or more. It does not show that nothing is lost: a loss of a quarter passes every second time. A miss is not proof of a loss either: with no loss at all it misses about one time in four. If head truly tells only 8, a pass is rarer still: 56% with no loss, 13% with half lost.

### Part 3: what came out (25 Dec): U1 is missed by one truth

| Mark | Head | New | Needed | |
|---|---|---|---|---|
| **U1 told in the four turns, both readers** | 23 of 71 | **17 of 71** | at least 17.25, so 18 | **missed, by one** |
| U2 in the lore or a fact, no page told it | 47 | 0 | at most 47 | met |
| U3 failed turns (300 each) | 0 | 0 | at most 0 | met |

So nothing lands; it goes to Ryan. Four moments are left out of both builds (BEFORE told it: e10, e20, e29, e34). The readers agree on told in 149 of 150 cases; the other one is a moment left out.

- Pair by pair: 10 truths told by both, 13 only by head, 7 only by new, 41 by neither.
- With nobody there who could talk: head 14 of 43, new 13 of 43. With somebody there: head 9 of 28, new 4 of 28. The difference sits where people are, but the numbers are small.
- After a look at the thing: head 9 of 41, new 9 of 37. The player asked once in 568 turns, in head.
- The player reads less from pages than the lore holds: in head 47 of 71 truths went into the lore and no page told them.

**What it can mean.** 17 against 23 (24% against 32%) can be chance: the gap runs from 23 points worse to 6 better (95%). With head at 23, U1 passes 88% of the time if nothing is lost, 51% if a quarter is lost, 10% if half is lost. So it does not show a loss, and it does not rule one out; a loss of a quarter fits best. Head told more than the 16% I had expected, which made the test sharper than planned. A player who never asks is the worst case for this change, not how Ryan plays.

## The merged build: a check that nothing broke

The build that lands is not the build that was tested. What v2 gained since touches the steps that the 59 of 80 rests on:

- **#319 (animals):** who is asked to join is decided in new ways, and the truth question runs only when nobody is; who may be named as answering is filtered in the same function.
- **#287 (a price is not a promise):** one more question on the Resolver's answer when it promises coin.
- This change's own prompts are the same.

**What is played:** the 80 asking lines of step B and part 1 once more, new arm only, with the build that would land; and 18 idle lines, the first nine of each set. All 80 idle lines would take 30 minutes, over the 20 allowed. Same two readers' rule, same brief. Normal queue. The places are used, so this is no new test of the change.

| Mark | Needed |
|---|---|
| C1 told on the 80 asking pages, both readers | at least 52 |
| C2 told on the 18 idle pages | at most 2 |

Set by the coordinator before the run (52 and 2); that C2 stands on 18 pages and not on 80 is mine, and makes it weak. The two builds told 1 of 80 idle pages.

If the build tells as before (74%), C1 passes 97% of the time; if it fell to 60%, 21%; to 50%, under 1%.

### What came out (25 Dec): both marks met, C1 exactly on the line

98 pages, no failed turn; the readers agree on 97.

| Mark | Fixed and merged build | Needed | |
|---|---|---|---|
| C1 told, asking pages | **52 of 80** | 52 | met, on the line |
| C2 told, idle pages | 1 of 18 | at most 2 | met |

**It is 7 fewer than the 59 of the builds before,** on the same lines: 13 lost, 6 won. That can be chance (two-sided 0.17), but part of it is not: three of the lost truths (u1, u11, m104) no longer wait, because the lore held them. The question said YES on 64 lines (70 before). On YES lines 49 of 64 were told (56 of 70). Told aloud 48; another hidden thing 12 of 98 pages; against the truth 2; lore without a page 6; a roll left after a YES on 4 pages (two rolls each, fix 4; the truth came on 3 of them). **The fair figure for the build that would land is 52 of 80 (65%); head gave 23 of 80 (29%).**

**Side counts, on the same 98 lines.** Only C1 and C2 were marks of this check. These are what marks 5 to 8 of part 1 counted:

| Count | Head | New as measured | Fixed and merged |
|---|---|---|---|
| Another hidden thing, either reader | 12 | 13 | 12 |
| Against the truth, either reader | 1 | 1 | 2 |
| In the lore, no page told it | 58 | 6 | 6 |
| Roll left after a YES | - | 2 | 4 |

By part 1's bars two or three would not hold: rolls left (0 needed; fix 4 leaves two rolls on purpose), against the truth (at most head), and perhaps the lore (at most 4 of 80 pages; here 6 of 98). When I made fix 4, 1 of the 80 pages had had two such rolls taken away; here 4 kept them.

**v2 has moved on since the merge** (`89a3e900` to `7420d773`): where a new thing is stored (#519, in Core's rules), a hero's own weapon (#518, in the Interpreter's checks) and more region rows (#514). None changes a prompt, the notes or the truth steps. A yes means one more merge, and the tests again.

### Fixes after a fresh review, in the build that this check plays

"Waits until a page tells it" had no end. Counted by the rule as measured, in 592 saved stories of 15 pages or more: 18,886 truths waiting over all pages; 87% were in the lore already and 53% were an arc's lead. The places of parts 1 and 3 could not show it: there older truths count as told. Fixed, each with a test:

1. What the lore holds counts as told, so a story saved before this change does not tell its old news again.
2. An arc's lead waits only while its beat is ahead. With 1 and 2: 2,123 waiting instead of 18,886.
3. A shared name is no copy, and a truth under five words is copied only whole.
4. Two rolls to get an answer on one page both stay: one may be for something else (1 of the 80 asking pages had two). A song or a bluff put to nobody stays too.
5. Whoever steps in for a job is not told to tell another's truth; nobody whom the dice put out tells it.
6. A fight's lore stands, as no told check runs there.

**The measured build and this one differ by these fixes and the merge.** Of the 155 truths measured, 5 no longer wait (u1, u11, m104, m111, e7: the lore held them). The 75 moments are played with the build as measured.

Known and left: one roll for two things at once ("tell me, and give me your ring") loses its dice; a bystander may tell it when the words name nobody; a question by a hero who is down counts; the plotter reads a waiting truth as known; a truth told on a page whose plot step fails may be told twice.

The same reviewer read the fixes: nothing blocks landing. Left too, all small: on a job's page whose first answer is stopped, the repair may still ask for another's truth; where somebody steps in, the roll is gone though nobody tells (the truth goes on waiting); a truth that shares a run of five words with a lore line by chance never comes out (3 doubtful of 243 earned truths in saved stories). Fixes 5 and 6 have no test of their own.

### Stories from before this build, loaded with it

What the first turn after loading would offer as earned (`spikes/earned-507/old-stories.fsx`, no model):

- **The saved stories of the app,** as copies through the real loader: 27 of 30 load, and none offers anything. They are short (9 pages at most). The 3 others, from 7 December, do not load with v2 either.
- **The three longest run stories** (61 pages, picked by length alone): nothing offered. They had 1, 0 and 2 earned secrets, so they prove little.
- **All 377 run stories of 25 pages or more:** 333 offer nothing. 44 offer one line each; 16 of these were earned in the last three pages. **28 are older**, and they are 9 different lines (the runs replay the same stories). Read beside the pages: three are leads whose sign the pages have shown since (old news: the red dust, the hum, the smell of rot); four were never told plainly (new to the player, though earned long ago); two are half told.

So it is nearly nothing old, not nothing: about one long story in thirteen offers one old line, once, until a page tells it.

## In v2, by Ryan's word (25 Dec)

"Yes, put it in", with every failed mark standing: step A's blind set (33 of 42), step B's marks, U1. Merged with v2 `9db84ce8` (#400, #518, #519); that build was not played.

**A won try in a fight (#400) and an earned truth do not meet on one page.** On a round's page the truth question is not asked, no roll is taken away, the Resolver gets no notebook note, and the told check does not run. #400 writes its lines from the dice and a short list of gains (a foe's state, breath, footing, a thing in hand), and none is an answer to a question. So a hero who wins an answer out of a foe in a fight gets no earned truth from the notebook; it goes on waiting, and can be asked for once the fight is over. If the Resolver writes the truth as lore in a fight, it counts as told.

Fixes 5 and 6 have their tests now. #523 (a repair on a job's page) is mended: the one who steps in is asked for the truth only if it was put to them too. #522 is left, see below.

## One roll for two things (#522): left as it is (25 Dec)

**Code cannot tell from what it has.** The plan is one roll, and its intent sums the line up. The reader that says what a person is asked for (`AskPerson`, #263) is not asked about anybody the dice are aimed at. So only the player's words are left, and they do not tell it:

- **Two questions are not two things.** Of the 63 different lines in this measurement whose roll was taken away, most ask two questions about the secret ("what is in the crate, and whose is it?"). A test on "and" would give most of them their dice back. Two also want a deed ("Open the sack", "Stop!"); none asks for a thing.
- **Request words do not tell it either.** From saved eval stories, 324 lines ask something and have one roll to sway or read a person. A list of request words (give, hand over, let me, pay, stop, leave and the like) finds 33. None of them asks one person for an answer and for a thing besides. They are plain questions ("who was paid to keep quiet?"), one request alone, or an act of another hero. On the 63 lines above it finds 7, and 5 of those are plain questions. The list also misses real requests ("may I borrow his knife", "demand the bell back"), seen in a sample of 45 of the others.

So a rule on words would keep dice on plain questions, which #507 took away on purpose, and still miss the ring. A line that asks one person for the secret and for a thing was met in none that I read. **What could tell it:** once the roll is gone, put the reader's own question to that person, as on every page without dice, and keep the roll when it finds a thing, a deed or a reward wanted. No new prompt, but one more call on those pages, and it needs a run first: how often does it call a plain question a request?

**Counted again (30 Dec, `spikes/guards-492/earned.fsx`):** since the build went live on 25 December, 45 different lines of saved runs lost their roll to an earned truth. None of them asked for a thing too, and on none of those pages was a thing or gold given. So it stays as it is: a mend would cost a call on every such page for a fault not yet seen.
