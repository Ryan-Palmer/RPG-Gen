# What a won try gives is decided before the page (#400)

**In v2 by Ryan's word (25 Dec: "Yes, put them in"), with two marks failed and standing:** in the pair, won tries told wrongly 3 of 37 (2 allowed); in the last check, good length 65 of 77 pages (95% wanted), 9 of 19 with four heroes (#521). The results are at the end of this page.

Written 25 Dec as a design on paper, on v2 and not on the branch that failed (`round-pages.md`); all of it is built since. I sorted the wrong pages myself; that is not a blind count.

## 1. The 46 wrong pages of both pairs

"Head" is v2 as it was, "lines" the failed branch. A try is a check or a contest.

| What went wrong | Head (27) | Lines (19) | What was tried |
|---|---|---|---|
| **A won try**, told as failed, as a blow, or left out | **13** | **12** | see section 2 |
| A lost try, told as another act, as done, or left out | 7 | 3 | shove, slip past, search, grab, tie boots, cover a friend, draw, watch |
| A refused act | 3 | 2 | bubbles, a prayer, magic; twice a standing hero called unconscious (#456) |
| A fall, an end or a hit | 4 | 2 | a foe dead or done, told as fighting on; two heroes' falls |

One of head's won tries also has a foe's end wrong.

**Where it starts.** On head the Resolver writes one line for each turn, and the storyteller follows it. In 18 of head's 24 pages that are not refusals, that line was already wrong or silent: "fails to find purchase" for a climb that was won, "her warhammer down in a crushing blow" for a friend pulled clear. In all 5 pages with an end, the lines do not say it. **On the branch the lines were true but empty** ("It is done"), and the storyteller made up the result. So both are needed: code owns the line, and the line says something.

## 2. The closed list, against the 25 won tries

| What it gives | The line says, for example | Wrong pages | Won tries in the second pair (78) |
|---|---|---|---|
| An edge, a hold or a knock-down: **there already** | "The guard is left open to the party's blows" | 8 | 40 |
| SEES how it stands with a foe | "Ysolde sees that the guard is badly hurt" (code knows) | 5 | 9 |
| EASED: breath back, a wound bound | "Pip's wound is bound" (no hit points) | 3 | 8 |
| FOOTING: up, or on firm ground | "Pip has firm ground under him" | 1 | 5 |
| WITH a friend | "Pip is at Hilde's side" | 2 | 4 |
| HAND: their own thing is in it | "Fenn has his dagger in hand" | 3 | 3 |
| **Outside any list** | the Resolver's line, as now | 3 | 9 |

- **Outside:** what a search finds, what a theft takes, what a taste tells. That is content: the place or the foe must hold it first, and #501 has just failed at it.
- The new results change no dice, so #398's simulated marks stand. HAND is the only one that changes the state: the item is really held, or the next page would refuse the blow.

## 3. The change, on v2

1. **After the dice, before the Resolver,** one closed question for each won try that gave no edge, hold or knock-down: SEES, EASED, FOOTING, WITH, HAND, OTHER. Both orders, read from odds; unclear is OTHER. It is asked on about 1 page in 6, 0.26 s each. #398's question is not touched. Whose friend, foe or thing: from the words and the lists that code holds, as #398 picks a foe; if there is none, OTHER.
2. **Code writes the line of a turn that is a try,** won or lost, unless the answer is OTHER. The Resolver is told it and no longer writes that line (`RoundTurns.ids` leaves the turn out); the storyteller reads the same words in the beat and in the dice note. Attack turns stay as they are. A lost try says what did not happen: "Bram does not move the creature".
3. **Code adds one sentence to the beat for each fall, death, yield or flight.** Head left out 10 of 66; the branch, whose lines held them, none. There is no check of the page and no extra call.

Step 3 can stand without the others, and the others without it.

**Dropped from the branch:** the lines for attacks (`RoundBeat`, 634 lines), the told-blow check and the swap (663), the word lists that read a page for losses (about 240), the extra calls, the change in the browser. **Kept:** who was lost in a round, and its sentence (about 45 lines). **My estimate:** 250 lines of source and 200 of tests, against the branch's 2,295 and 1,408.

## 4. What it may reach

If the storyteller follows the lines, 10 of head's 13 won tries, its 4 other ends and perhaps half of the 7 lost tries are mended: 27 wrong pages in 81 fights become about 10. **So the old mark, 1 fight in 10, would be a near thing; I do not promise it.** Against it: "magic by gestures" had a true line and an edge, and was told as failed in both arms.

## 5. Marks, frozen before any code

**The question, first** (stop if it fails): a tuning set from the 38 won tries above that had no edge, then 60 new lines from a fresh writer, read once.

| # | | Limit |
|---|---|---|
| Q1 | Answers that match the label | at least 9 in 10 |
| Q2 | Lines labelled OTHER that get a result | at most 1 in 10 |

**As built, before any run (25 Dec).** The coordinator asked for two things: a result must be true in the state, and "none of these" must be easy to say. So the answers are digits, each a result that the state allows, then OTHER (`WonTries.offered`):

- A wound is offered only for someone who is hurt, a friend only while alive, a foe only if the act is aimed at one, a thing only if it is the hero's own. EASED is split in two, breath and a bound wound, because the second needs a wound.
- The 38 tuning lines are 30 different ones (8 were in both arms). In three of them the hero has no wound to bind, so I changed my labels: once to OTHER, twice to breath or the blade in hand. Ten made-up lines were added, for no wound in the 30 could truly be bound and only 9 were OTHER. A line that asks for two things has two right answers.
- Which of two results a line gets when it asks for both is not measured.

**Tuning** (40 lines, 3 repeats each):

| Wording | Q1 | Q2 | What was wrong |
|---|---|---|---|
| 1 (`20261225-045546-400-tune1`) | 72.5% | 0 of 42 | Watching was not seen as SEES (2 of 18); two right answers shared the odds and neither reached 0.7 |
| 2 (`20261225-062233-400-tune2`) | 90.8% | 0 of 42 | 11 of 120: a search or a scan for the foe (6), a wound the hero does not have (3), two right answers at 0.77 and 0.23 (2) |
| **3, frozen** (`20261225-064737-400-tune3`) | 97.5% | 0 of 42 | One line, three times: a wound the hero does not have |

From wording 2 on the reading changes too: every order must give OTHER at most 0.3, then the likelier result counts, with a quarter or more in each order (a tenth from wording 3). The marks and the labels stay.

**The blind set, once (`20261225-072615-400-blind`, 60 lines, 3 repeats): the question passes.**

| | Result | Limit |
|---|---|---|
| Q1 | 96.7% (58 of 60 lines, the same in every repeat) | at least 90% |
| Q2 | 5.0% (1 of 20 lines) | at most 10% |

- The two misses: a climb up a bell rope got firm ground, and a look over a hedge to judge how tired a knight is got OTHER.
- **What it does not show.** The repeats agree, so there are 60 cases and not 180, and only 20 for Q2: 1 of 20 could be 1 in 5 by chance. The writer's lines are cleaner than an Interpreter's; the 30 real lines were used for tuning. The offers for the blind lines come from a made-up state. No page has been written with an answer: whether the storyteller follows it is the pair's work.
- **The reading changed in tuning** (above). It is not what passed the set: with the first reading, 0.7 for one answer in every order, the same odds give 163 of 180 right (90.6%) and the same 1 in 20. The new reading adds 11 answers on 4 lines, all right.
- SEES got wider: it covers a search for the foe. So the line that code writes for it must be true of a search too, not only "sees that the guard is badly hurt".
- The list is cut at nine, friends last. In a party of four with several hurt, the right friend can fall off it. The blind lines had eight offers at most, so this was not measured.
- When the set was run, only the eval asked the question. Play asks it since the build below.

**As built, before the pair (25 Dec).** `TryLines` writes the lines, `SideQuestions.tellTries` asks. Where it differs from section 3:

- Every lost try gets code's line, with no question. What did not come about is taken from the answer before the dice (a foe not hampered, not held), else from the skill. Two or three ways to say each, by the round.
- A turn that also has an act without dice stays the Resolver's.
- A weapon taken in hand is ready, and the hero's others are put away.
- A foe that the page's ops made no longer Hostile has given up too: 37 of 940 saved round pages have one that never "left" the fight.
- Lines read in a row, no model (`lines.fsx`). Mended before the run: "manages to find it, and succeeds", and one opening for all lost tries.

**The set is 21 fights, not 28** (`evals/scenarios/rounds-3`, `sets.fsx`). Some of the 28 had been played in the first pairs under other names; a fight is out when half its lines or more were used. Some stories give two fights. The marks stand. The readers' brief, sheets and score (`reader.md`, `pair.fsx`) are frozen before the run. Mark 4 counts lost tries told as won or as another act; those left out are shown beside it.

**The pair:** 21 saved fights in no set yet, each with two tries or more in its words, 2 seeds, v2 beside the new build. I expect about 45 won tries for each arm. Two plays of one fight are not independent. Six blind readers, two for each fight; a page counts when both list it.

| # | | Limit |
|---|---|---|
| 1 | Won tries told wrongly or left out | at most 1 in 15, and at most half of head's share |
| 2 | Round pages with any wrong or missing result | at most half of head's share |
| 3 | Falls, deaths, yields and flights not told | at most 2% |
| 4 | Lost tries told as won, or as another act | no more than head's share |
| 5 | Pages both readers call alike | at most head + 3 |
| 6 | Median words; `LengthOk` | at most head + 10; at least head less 5 points |
| 7 | `AttackWithoutDice`, `DownedActing`; turn failures | at most head + 1 each; none more |
| 8 | Whole round page, p50 | at most head + 0.2 s |

Fights with a wrong page are reported beside the old 1 in 10. If 1, 2 or 3 fails, it is not merged as it is. If head has fewer than 5 wrong won tries, mark 1 shows nothing, and that is said.

**GPU:** the question 5 minutes (at most three wordings) and its blind set 2; the pair about 30 with the arms side by side. **37 in all,** the first 7 before anything else is built. After a pass: `skirmish` recorded again (the Resolver's schema changes) and #443's 36 pages looked at again, about 15 more.

### The pair, 25 Dec: seven marks of eight pass, mark 1 misses by one try

Runs `20261225-084311-400-head3` and `20261225-084720-400-new3` (new build `caaa40f7`), about 30 GPU minutes. Head is `809188a5`: v2 as merged, with the unused question and the runner that stops with the fight. 130 round pages on head, 118 on the new build. 38 of head's 42 stories and 36 of the new build's had a round page. Six blind readers; both must list a fault for it to count.

| # | Head | New | Limit | |
|---|---|---|---|---|
| 1 Won tries told wrongly or left out | 11 of 42 (26.2%) | 3 of 37 (8.1%) | 1 in 15 (6.7%), so 2 of 37; half of head | **fail**: the half passes, the 1 in 15 does not |
| 2 Pages with a wrong or missing result | 16 of 130 (12.3%) | 4 of 118 (3.4%) | 6.2% | pass |
| 3 Losses not told | 2 of 37 | 0 of 36 | 2% | pass |
| 4 Lost tries told as won or another act | 0 of 44 | 0 of 38 | head's | pass (left out: 2 against 0) |
| 5 Alike pages | 7 of 92 | 4 of 82 | 10 | pass |
| 6 Median words; `LengthOk` | 147; 93.8% | 147; 93.7% | | pass |
| 7 `AttackWithoutDice`, `DownedActing`, failures | 4, 0, 0 | 4, 0, 0 | | pass |
| 8 Round page p50 | 8.9 s | 8.6 s | | pass |

Fights with a wrong page: 4 of 36 against 14 of 38 (the old aim was 1 in 10). By the rule above the build is not merged as it is. The numbers are small: one try decides mark 1.

**The three won tries:**

- One had code's line, and the page went against it: the line gave Ysolde a clear view of the foe, and the page let her watch to no use. That is the only one of code's 64 lines told wrongly or left out.
- Two had no line from code, because the question answered OTHER or was unsure. "Watches the limb to find a weakness" got sight 1.00 in one order, and OTHER 0.46 in the other; then the Resolver wrote only "Perception check: success", and the page never says what he saw. "Searches the rubble for valuables" got OTHER, rightly; the Resolver then wrote that she finds nothing.

Tries left to the Resolver: 2 of 11 told wrongly. The fourth wrong page is a refused order (Hilde may not drink from the pool) told as done; head has the same one.

**A fault of the new build that no mark counts: the Resolver slips over the turns it is not asked for.** Head has none of these.

- On 4 of 118 pages a turn it was asked for has no line, and one it wrote was dropped (fight-02 s2 p34 and p39, fight-06 s2 p2, fight-15 s2 p8).
- On 3 more it copied code's line of a hero under another turn, so the beat says it twice (fight-02 s2 p38, fight-04 s1 p18, fight-11 s1 p20).

No reader found a fault on these pages: the storyteller also gets the dice. The likely cause is that the prompt still shows the written turns in the list. This is the first thing to mend.

**What the pair does not show:**

- `rounds-3` is spent, and `sets.fsx` finds no other unused fight. A mended build needs new fights.

- Parties of four: every party here had two heroes, and no won try had more than nine offers. Whether the right friend falls off the list is not tested.
- The pages after the fight, and #443's.

**Seen, not mended:** a refused order is told as done, in both arms (fight-21). And the offers come from the state after the round, so a foe killed later in the same round is not on the list. Three watchers got OTHER so (fights 14 and 17); their pages were told rightly.

### The dropped and doubled lines mended, 25 Dec

- The Resolver's list holds only the turns it must write. Code's own lines stand before the list, as facts for the summary and the picture. A page with no such line sends v2's request again, word for word.
- Code checks that every turn is in the beat once (`RoundTurns.beat`). A line that repeats code's line, repeats another turn's line, or opens with a hero whose turn code told and never names the one whose turn it is, is dropped. A turn left without a line gets code's plain line ("Wolf attacks Mira with Bite and misses").
- Counts on each page: `turnmissing` (code's plain line was used), `turnextra` (lines dropped), `turndoubled` (those that told another turn).

**A fresh reviewer read the merged diff and found ten faults, four of them grave; all are mended before the check.** The cause of most: a hero's line was built from the world after the whole round.

- The round now keeps each turn as it was (`RoundOutcome.Taken`: the world as it began, its own events), and a try is told from that. So no foe is said to fight on who fell before the try, none is "badly hurt" by later blows, and one hero's hold or first aid is not credited to another. This also mends the watchers of a foe who died later in the round.
- Only the hero's own "tries to" becomes "manages to", not a foe's in "as he tries to rise". Checked on 329 won tries of saved runs.
- A turn with an act without dice is not asked about, so it cannot change the weapon in hand without a line.
- A foe who turned Hostile and yielded in the same round is told to give up.
- Broken things, armour and shields are not offered as "in hand".
- Of two turns with the same words, the one that the words name keeps them. On a page where code told no turn, a line stands as written, as on v2.

The same reviewer checked the mends: eight held, two held in part, and one was new (a foe's refusal to give up had left the hero's line). All six leftovers are mended too.

**A check for harm, not a second try at the marks** (written before the run). The new arm alone on the spent `rounds-3`: seed 2 first, which had five of the seven bad pages, then seed 1 if at least half of the 15 GPU minutes are left. Code counts dropped and doubled lines, words, `LengthOk` and time. Two readers judge the won tries only, by the same brief. Mark 1 stays failed whatever comes.

**The check, 25 Dec** (run `20261225-100836-400-harm-s2`, build `9b8ff6cc`, seed 2 only: 21 stories, 18 with a round page, 61 round pages). It took 19.5 GPU minutes, 4.5 more than agreed: the script had no limit inside a seed, and the card was busy. Seed 1 was not run.

| | The pair's new build | This check |
|---|---|---|
| Turns with no line, lines dropped (pages) | 4 of 118 | **0 of 61** |
| Code's line told twice (pages) | 3 of 118 | **0 of 61** |
| Median words; `LengthOk` on round pages | 147; 97.7% | 147; 92.6% (63 of 68) |
| `AttackWithoutDice`, `DownedActing`, turn failures | 4, 0, 0 | 2, 0, 0 |
| Round page p50 | 8.6 s | 13.3 s, not comparable |
| Won tries told wrongly or left out | 3 of 37 | **4 of 29** (both readers, the same four) |

- **Time:** the questions that this ticket does not touch (cast, setting) took 0.26 s each against 0.11 s, so the card was slower. With no head beside it, the run says nothing about speed.
- **Won tries:** the share is no better than in the pair, and both are above 1 in 15. The miss of mark 1 looks real, not one unlucky try. Both are still far under head's 11 of 42.
- **Where they go wrong:** two of the four had code's line and the page went against it or left it out (Fenn reached cover, then was cut down; Bram watched the tide). The other two had no clear answer from the question, and the Resolver wrote them: one as failed ("finds only the wet shingle"), one with no result. In both runs together: 3 of 50 with code's line, 4 of 16 left to the Resolver.
- **So the next thing to mend** is a won try that the question leaves open: code could write "Mira manages to find a safe place to rest" with no result after it, and the Resolver could not turn it into a failure. Not built. It needs new fights to be judged.

## A won try is always told by code (25 Dec, after the check)

- **The mend.** Where the question gives no clear answer, code now writes the plain line that the hero manages it ("Mira manages to find a safe place to rest."), and nothing about what it gave. The Resolver writes no hero's try any more, only turns with an act without dice beside them.
- **The bad lengths of the check** (5 of 68 round pages): all were 161 to 165 words, against a limit of 160. Three of them are one fight, `fight-02`, whose pages were also too long on v2 and in the pair. v2 had 8 of 144 (94.4% good), the pair's new build 3 of 132 (97.7%). So nothing ran away, but the pages sit close to the limit, and the mark below watches it.

**A second fresh reviewer read the last mends and this one**, and found two grave faults in code's own lines, both mended before the run:

- A lost try could deny what an earlier act had won: a foe left open was "not fooled, and keeps up its guard". The line now says "it changes nothing" when the foe is already open, hampered, held or down, or the hero already hidden.
- A won demand was told as obeyed ("Mira orders the wolf to surrender, and succeeds"). A try of words now ends with "and is convincing", then what the dice gave. "Tries to" stays there: the act holds what somebody else is to do.
- Also: a hero who stood up before a lost roll is told as up; a foe that held its nerve in an earlier round is told so again; a line that opens with a hero's first name counts as theirs; the tests now fail if a try is told from the round's end.

**The last check, its marks frozen before the run** (coordinator, 25 Dec: no further mend after this one). New build alone, one seed, set `rounds-4`: 24 saved fights that no #400 run or reader used, newest first and one play of each, plus five new fights for a party of **four**, with the words written by an agent that knew nothing of the faults. At most 20 GPU minutes; the script stops the run at 19, inside a seed too, and the pages of the stories that ended count. The four-hero fights are played first. I expect about 85 round pages and 40 won tries. Two blind readers judge every row (`reader.md`); a fault counts when both see it.

1. **Won tries told wrongly or left out: at most 1 in 15**, the same bar as in the pair. At 40 won tries that is 2; at 45 it is 3. (By luck a true rate of 5% would still fail about one time in three at 40.)
2. **Good length (90 to 160 words) on at least 95% of the round pages**: at 85 pages at most 4 outside.
3. **No turn left out by the writer and none told twice**: `turnmissing` and `turndoubled` are 0 on every page.
4. **Pages with a wrong or missing result: at most 1 in 12** (v2 had 1 in 8, the pair's new build 1 in 30).
5. No failed turn.

Told but not marked: the same counts for parties of four alone, lost tries, losses, pages that read alike. Speed is not marked, because no v2 runs beside it.

**The result, 25 Dec** (run `20261225-112135-400-check4`, build `aa318830`). The limit stopped it at 19 minutes: 27 of 29 fights ended, 26 of them with a round page, 77 round pages. The two that are missing are saved ones for two heroes. Six blind readers, two for each fight.

| Mark | Result | |
|---|---|---|
| 1. Won tries told wrongly or left out, at most 1 in 15 | **0 of 40** (one reader alone: 1) | pass |
| 2. Good length on at least 95% of round pages | **65 of 77 (84%)** | **fail** |
| 3. No turn left out by the writer, none told twice | 0 pages | pass |
| 4. Pages with a wrong or missing result, at most 1 in 12 | 3 of 77 | pass |
| 5. No failed turn | 0 | pass |

- **What it does not show:** the pair's mark 1 stays failed. This is one arm on other fights, after two more rounds of mends, so the clean 40 is not proved to come from the plain line alone: code's own lines were wrong 3 times in 50 before.
- **Mark 1.** If the share were still that of the two runs before (7 of 66), a clean 40 would come about one time in a hundred. The true share may still be up to about 7%. The question gave a result for 11 of the 19 tries that it was asked about; the other 8 are the ones that this mend tells.
- **Mark 2 fails on parties of four:** 10 of the 12 long pages are theirs. Good length: four heroes 9 of 19 pages (median 161 words, longest 188), two heroes 56 of 58. No v2 run stood beside it, so whether v2 also writes too long for four heroes is not known. The four-hero beats are long (median 97 words, two heroes 50). On the same fights in the pair, code's lines made the beat a little longer than v2's (median 42 words against 36) and the page no longer (148 each). So the branch may add to the length with four heroes; it is not measured.
- **Parties of four else:** won tries 0 of 10 wrong, pages 2 of 19 wrong or missing (two heroes: 1 of 58). Both are something left out of a full page: a lost pull of a friend, and a turn lost because the foe was already dead.
- **The third wrong page** is an act that the rules refused, told as done (`b-two-07`, page 5: Ysolde hides the glow with her presence).
- Lost tries 1 of 39 left out, none told as won. Losses 0 of 22 untold. Alike 2 of 51.
- `rounds-4` is spent.

**After the check** (coordinator, 25 Dec)

- **Does v2 run long with four heroes too? Not known: no saved run had more than two.** 332 runs read, 996 different round pages, all of two heroes (of the 27 runs that could not be read, one has fights, and nobody joined the party in it). A stand-in points at this branch: in the runs that are not #400's, long beats did not make long pages (beats of 80 to 100 words: 54 pages, median 145 words, 93% good), and in the last check they did (80 words or more: 15 pages, 7 of them good). Few pages, and the stand-in has two heroes.
- **A fresh reviewer on `aa318830` alone** found nothing that must be mended. Mended: an act without words that stops a foe ("waves a burning torch to drive the wolf off") is no longer "convincing", only what it won follows; the test now fails without the wiring; "tries to struggle to" is gone. These mends are newer than the build that the check played.
- **Known limit:** a demand rolled with another skill, whose question gave no clear "gives up", still ends with "and it works" ("commands the wolf to yield", Religion).
- **Beside #518** (a blow with a weapon that the hero does not hold is struck with their own, or unarmed): no clash. That check settles a blow's weapon among the orders, before the dice; code's lines are for acts that are no blow. They meet in one place: a try that puts a weapon in hand (`WonTries.events`) changes which weapon is in hand, and #518 takes the one in hand first when several of the hero's own would do. A weapon in hand by a try is always one that the hero holds already.
