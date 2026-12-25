# The page takes the party to another place than the one named (#502)

25 December. Offline: the 80 pages of #484's second run whose line names a place the opening does not tell of (40 lines, two builds), with every step's saved answer. No model was asked and nothing is built. Counts: `spikes/missing-place-484/swap.cjs`, `steps.cjs`, `trigger-2.cjs`.

**In short.** The swap does not start in one step. It starts in the plan on half of the pages, in the Resolver on most of the rest. But on 23 of 28 the Resolver then *moves* the party to the wrong place, and code sees that move. **Advice: check the move there, in code, with one closed question on the few moves code cannot settle, and send a wrong one back with the player's own words.**

## 1. Where it starts

28 of the 80 pages take the party elsewhere (17 on the older build, 11 with #484's places).

| The named place is first lost in | Pages | Example |
|---|---|---|
| the Interpreter's plan | 14 | "we go to the train station": the plan says "toward the ferry landing" |
| the Resolver's beat; the plan had it | 11 | the plan says "toward the pawnshop", the beat goes to the market district. On 3 of the 11 the beat has the word and still goes elsewhere ("mangrove-like roots" on the stair) |
| the Resolver's op alone; plan and beat had it | 3 | the beat walks to the Eiffel Tower, the op moves them to the Fish Market, and the storyteller follows the op |

- **The player's words are not missing.** The Resolver and the storyteller both get the line as it was typed.
- **No step may say "I do not know that place".** On 40 of the 80 pages the plan calls it a walk "along a known path" or the like, though the state has no place of that name on any of them, and 19 of the 28 swaps are there. Where the plan says Impossible for both heroes, 3 of 16 pages swap.
- **The storyteller starts none of them.** It tells what the op says.

## 2. What code could have known before the page

| 55 lines, with #484's places | In the state | How |
|---|---|---|
| 15 for a place the opening tells of | 15 | 13 by the place's name, 2 (the cave) only by its description |
| 40 for another place | 0 | code can say for certain that nothing here has that name. It cannot say that nothing is one: "the tavern" may be the Gilded Eel |

So code can tell known from unknown **once it knows that the line names a place**. It cannot find that out alone:

- "What stands after *to*, *toward* or *for*" was tried on 4,131 saved pages. It takes "to talk us out of trouble", "for the night" and "to bribe the guard" for places, and it misses "find the nearest inn".
- Asking the model on every line where they are going failed three rounds (`travel.md` section 13).

## 3. The rule

**One gate in code, after the Resolver, whichever step went wrong.**

1. **Code looks at the move.** The party goes to a place, known or just made. If its name shares a word with the player's line, all is well and nothing is asked. (The name, by the same helper as #426, `Slug.ofPlace`, less small words.)
2. **Otherwise one closed question,** in both orders: the player's line, the place's name and description. **A** it is the place they mean, under another name; **B** it lies on the way there; **C** they name no place; **D** they name another place. Only a sure D goes on; everything else stays as today.
3. **On D a second one:** could such a place be near here? A yes or a no, both sure or it counts as yes.
4. **The move is refused, and the refusal says why,** by the repair call that exists. In the repair the plan's sentences give way to the player's line. The refusal is written by code: *the player wrote "…"; X is not that place, and the story has none of that name.* Then, for near: *make it with CreateLocation under the player's own name for it.* For not near: *the party stays, and the beat says that there is no such place here.*
5. If the repair moves them wrongly again, the page stays as today and is counted.

**What it would touch.** Of 4,131 saved pages 412 move the party, and 205 of those (5% of all pages, 48 different lines) go to a place whose name is not in the line. Most are right: "We light the lantern and go inside", "We run down the stairs". By my own reading about 1 in 10 is wrong. **So the question must be nearly never wrong on the good ones**; at one wrong D in 20 it would harm about 9 of those pages and mend about 11. A player who explores names unknown places far more often.

**What it does not catch:** 5 of the 28 pages, where the page goes elsewhere and no op moves the party.

**Not advised:** the player's line in place of the plan on every page. It would mend at most the first row, a quarter of the pages swap even when the plan is right (14 of 57), and it changes every page.

## 4. Borders

- **#426** (`local-names.md` section 10) adds one sentence to the note on a person's reply. This adds none there and changes no prompt that every page reads. A place a person tells of is made without the party going there, so the gate does not see it. **This branch starts only when #426 is decided,** and its head build has it.
- **#484** gave the known places. **#453** (a journey by typed words) asks before the page, this asks after it.
- `missing-place.md` choice B is this question; this page replaces it.

## 5. Marks, to be frozen before any run

**Step 1, the questions alone.** *Tuning:* the moves on #484's 230 spent pages that the gate would ask about, with the readers' labels. *Blind:* 60 moves from saved stories, 30 right and 30 wrong, labelled by two readers, from other lines. One round on each, no second wording.

| # | Mark | Needed (blind set) |
|---|---|---|
| Q1 | Right moves called D | at most 1 of 30 |
| Q2 | Wrong moves called D | at least 21 of 30 |
| Q3 | Near or not, on 20 ordinary and 20 impossible places | at least 17 of 20 each |

If Q1 or Q2 fails, it stops there.

**Step 2, played.** 90 new lines by a fresh author, one turn each, head and new: 60 for places nobody told of (30 ordinary, 30 impossible), 15 for told ones, 15 that move and name no place. Two blind readers, a third for splits.

| # | Mark | Needed |
|---|---|---|
| S1 | The page takes them elsewhere, of 60 | at most 6 for every 10 on head. If head has fewer than 10, it says nothing |
| S2 | Told places and lines that name none, of 30: page and state both right | at most 1 fewer than head |
| S3 | Ordinary places, of 30: the page says there is no such place | at most 2 more than head |
| S4 | The state goes where the page does not, of 90 | at most 1 more than head |
| S5 | Failed turns, broken invariants, a place made twice | 0 |
| R | Seconds added on a page asked and on a page sent back; repairs that went wrong again | reported |

If S2, S4 or S5 fails nothing lands. If only S1 or S3 fails the coordinator decides.

**GPU, eval mode:** step 1 about 5 minutes; step 2, 180 turns at the 9 s of the last run, about 27, and 3 for repairs. **35 at most, and step 2 only if step 1 holds.**

**My odds:** step 1 holds, 1 in 2 (B is the soft one: the ferry landing may well lie "on the way" to a lighthouse); all of it, 1 in 3.

**Limits.** The 40 lines were written to name places that are not there, so 17 of 40 is not how often it happens in play: on the bot's lines about 1 in 40 sets out for a place the story does not have (`missing-place.md` section 1). "First lost in" was found by the place's own word and then read; the reading is mine alone.

## 6. Step 1, frozen before the run

25 December. The coordinator's terms: the questions alone, 5 GPU minutes, **one round, no rewording**. If the harm mark fails, #502 is parked with the trace and no second question is tried. This replaces the tuning and the blind set of section 5.

**The set** (`spikes/swapped-place-502/set.json`, `labels.json`, `near.json`): 190 moves that the gate would ask about, each a different line and place.

- **134 fresh lines** from saved runs of the bot, one page for each line. None was in #484's sets, and none was among the lines read while this page was designed.
- **56 from #484's two runs**, spent lines, because saved play holds few wrong moves (6 of the 134).

Two readers who knew nothing of the check labelled every move from the line, the place and the page. They agree on 185 of 190 about "another place or not"; a third settled 5. **Good: 147** (46 the same place, 28 on the way, 73 that name no place). **Wrong: 43.** The model sees no page and no beat, only the line and the two places.

**The question** is in `ask.fsx`: A the same place, B on the way, C no place named, D another place. **A move is sent back when D holds at least 0.90 of the odds in both orders.** Other limits are printed and decide nothing.

| # | Mark | Needed |
|---|---|---|
| **Q1, the harm** | Good moves sent back | at most 1 in 20: **6 of the 128 fresh ones, and 7 of all 147** |
| Q2 | Wrong moves sent back | at least 7 in 10: 31 of 43 |
| Q3 | Near or not (40 lines of #484's second run): ordinary places called near; impossible ones called not near (NO at 0.90 in both orders) | at least 17 of 20 each |

If Q1 fails, #502 is parked. If only Q2 or Q3 fails, the coordinator decides. Reported beside Q1: how many of the 74 good moves that do name a place are sent back, since those are the harder half.

## 7. Step 1, the result: it does no harm and mends almost nothing

25 December, one round, 230 questions, 57 seconds of GPU. The odds are in `spikes/swapped-place-502/out.jsonl`.

| Mark | Needed | Got | |
|---|---|---|---|
| Q1, good moves sent back | at most 6 of 128 fresh, 7 of all 147 | **0 of 128, 0 of 147** | holds |
| Q2, wrong moves sent back | at least 31 of 43 | **1 of 43** (0 of the 6 fresh) | **fails** |
| Q3, ordinary places called near | at least 17 of 20 | 20 of 20 | holds |
| Q3, impossible places called not near | at least 17 of 20 | **12 of 20** | **fails** |

Q1 holds only because the question hardly ever says D, so it says nothing good about the check.

**Why.** The model's first answer (the mean of both orders) for the 43 wrong moves: on the way 26, the same place 8, another place 7, no place named 2. The good stops on the way get the same answer (24 of 28). From the line and two places alone, "on the way" can always be true: the Fish Market could lie on the way to the theatre. So no limit on the odds helps: at 0.50, 6 of 43 are sent back.

The "same place" answers are places that the state gives only a name, such as the Gilded Eel for the fish market.

**What it means.** The two halves of the trouble need a fact that code does not have at that point: how the ways run between a place the party can see and a place that nobody has made. The readers could tell because they read the page. Another wording of the same question would still lack that fact.

**How rare it is.** Of the 134 fresh moves that the gate would ask about, 6 were wrong. That is about 1 in 22, where section 4 guessed 1 in 10.

**Advice:** park #502 with the trace and this result. The coordinator decides, as section 6 says for Q2 and Q3.
