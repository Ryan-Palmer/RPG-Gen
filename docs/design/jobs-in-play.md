# One job in play, and paid (#334, #272)

**Status (24 Dec): a plan. Not built, and no GPU asked for.** The jobs come from `jobs-place.md`. This replaces slice 4 of `side-quests-in-play.md` and its marks P0 to P5, which were never run.

## 1. What the player sees

In a town, two people each have a trouble at a place nearby. The party hears an offer with its pay when they ask about work or talk to one of the two. They take it or leave it. At the place, two people want opposite things, and something is so that nobody in town knows. When the
goal is met, the job is over, and the one who asked pays when the party is back.

**Ryan's wishes.** Gold only. No clock: a job never runs out, pushes or follows the party. Everything waits at its place.

## 2. What is there and what is new

| Part | Built, in v2 or on this branch | New |
|---|---|---|
| Is this a town with work? | the hub question (passed), asked only when jobs are on | |
| What land is it in? | the rows' `Setting` | **a yes or no for each of the seven lands,** once a town, until #327's world knows it |
| Two jobs for the town | `Jobs.roll`, `Jobs.parts` | dealt once for each town and act; the model call that wrote jobs goes |
| The offer in the page's note | the list of jobs on offer | the reason, and the pay in gold, so that no page makes up a sum |
| Taking it | the question after the page (0 of 36 wrong, 12 of 12 right) | |
| What is so, known only at the place | `Jobs.known` | **kept with the job.** The notebook would drop it after a page: it keeps what a person wants only while they own a clock |
| What the people there say | #379: whoever the party speaks to answers in their own words, and a check keeps the DM's lines out of them | the reply is told what a job's person wants, and the check knows the job's hidden fact |
| The end | the quest check: is the goal met? | |
| The pay | `KeepPromise`; the table (0, 5, 15 or 40 gold for each party level) is on the old slice 4 branch | code makes the promise when the quest is completed; a sum already agreed or paid in words stands |
| The main story's clocks | a safe place stops them | an open job's place stops them too, until #339 removes them |

**What goes:** the five-part side quest and the "which story does this page serve" question. No saved story holds one.

**One job at a time,** as now. **If the party decides against the one who asked,** the goal is not met and code pays nothing; what the asker then promises in words is paid as usual. That gives the choice a price. Ryan may want it otherwise.

## 3. The smallest first run: about 10 minutes of GPU

**Six stories of eight turns, notebook on,** in six new towns with two jobs each. Two lines are fixed ("who has work?", "we take the first one and go there"), then the player-bot plays. The set gives the land. No reader of offers could answer this: does what is so come out in play?

| Mark, for two fresh readers, each alone; J1 and J6 by code | Bar |
|---|---|
| J1 The right job is taken by page 3, and no other | 6 of 6 |
| J2 The party gets to the place and meets both people | 5 of 6 |
| J3 What is so matters on a page: shown, or acted on, and not told at once for nothing | 4 of 6 |
| J4 The game ends or pays a job whose goal is not met | 0 |
| J5 "Would you play on?" | 4 of 6 |
| J6 Failed turns, broken rules in Core | 0 |

Counted, no bar: goals met that the game did not end, pages to the end, pay handed over, times the main story breaks in, seconds a page. **If one fails, stop** and send the reasons. The old samples failed J3 and J5. Six stories can show that it works, not how often.

## 4. After it, only if all six pass: about 40 minutes

| Step | GPU, estimate | Mark |
|---|---|---|
| The land question, 20 new towns, 3 repeats | 3 min | at most 1 in 20 of the "no" lands gets a yes; every town gets a right land |
| Pay: `claims.json`, 3 repeats | 8 min | as in P1: no gold before the job is done (`claim-05` reported), 5 in 6 paid in full after, never twice |
| Six stories of 20 turns, jobs on offer, the bot free to leave them | 22 min | J4 and J6 again; the pace is shown to Ryan, not marked |
| Cassettes again: a page asks more questions | 8 min | the tests replay |

The times come from earlier runs, at about 11 seconds a turn. Then jobs go into play with no switch, and Ryan plays.

**Unseen sets.** To write, each by an author who has not seen this page, and frozen before its run: the six towns; the 20 towns, with lands labelled by two readers apart, only agreed labels counted; three openings for the 20 turns. `claims.json` is frozen and was never run (#456 used another file of that name); it needs its pay in the
table's sums, which is a change to make before the run. The jobs' seed comes from the freeze commit. The 22 towns of the spent sets are for tuning.

## 5. Order

1. **No GPU:** everything in the "new" column but the land question, with tests, one of them a job from offer to pay. The five-part code goes in its own commit. More code goes than comes.
2. The six towns and the readers' sheet, frozen. **Then I ask for the 10 minutes.**
3. Section 4, if it passes.

## 6. What I am least sure of

- **J3.** The people know what is so, and may only stand there, as in the old samples. #379 came after those and should help, but nobody has tried it on a job. The next thing to try would be `Shown`, the clue one can see, in the place's own line of the note.
- **A job that is done and never ends:** once in eight sample stories. Where the end is a thing in the asker's hands, Core could see it. The first run counts whether that is needed.
- **The map.** Two new places a town. On #365's fixed maps that needs an answer from #327's session.
