# Set pieces: puzzles that need teamwork and ingenuity (#254)

**Status (24 Dec): left out of stories (#275).** The last test failed: the obstacles fitted their places but did not belong in their stories (section 14). v2 has only #254's types, questions, sets and eval command, and no
story uses them. The rest that sections 12 to 14 describe (play code, `Core/data/Shapes.fs`, `setpieces acts`, the sets of the five puzzles, `spines.json`) is on `claude/set-pieces-275-929136` and was not merged.
Section 15 has the idea that is left, #459; #254's code stays until that is decided. The text below was written as the work went on.

21 Dec, results 22 Dec (section 11). #254 landed the types, the two questions, the frozen sets and the eval command. #275 brings the play code
(sections 2 to 7) back from `claude/set-pieces-254-play` with its faults fixed, and lets a story have one set piece: **section 12 says what is in
play, what is left out, and the marks**. **Parts met by giving an answer (riddles, passwords) are out of this version**: the question cannot judge them.
It builds on the story arc (`story-arc.md`) and the notebook (`dm-notebook.md`), and follows `code-vs-model.md`: code owns every
condition, count and trigger, and the model answers one narrow question with odds.

## 1. The problem

An obstacle with a solution has no structure today. Two still knights at a door and a riddle become one check, or a choice
the Resolver makes in prose. So the model accepts any answer, or refuses a creative one.

## 2. The shape

A set piece is a beat of the arc that carries conditions. The beat stays a beat (its place, routes, lead and act);
`Beat.SetPiece` holds the rest, and `None` is every beat before it.

- **Situation**: what the players can see.
- **Parts**: 1 to 5 conditions. Each part is an **effect**, a state of the world ("the left knight is not watching the door"), and never a
  method. The DM's `Note` says how the thing works and what it reacts to, so that "would this do it?" has an answer. A part with an
  `Answer` (a riddle) must be refused in play (section 11).
- **Teams**: which parts need teamwork (section 4).
- **Alarm**: 3 to 6 steps that wrong tries bring on. The last step is the guards waking.
- **Guards**: the cast who fight when the alarm is full. At least one, so failure is a fight.

The types are in `Core/SetPieces.fs` (on the play branch, in `World.fs`, since the beat holds one there).

```fsharp
type PartKey = PartKey of string
type Meeting = { By: CharacterId; Page: int }
type Hint = { Lesson: string; Clues: string list }           // section 5
type Part = { Key: PartKey; Effect: string; Note: string; Answer: string option; Hint: Hint; Met: Meeting option }

type Team =
    | SamePage of PartKey list                               // all on one page, or none of them holds
    | DifferentMembers of PartKey list                       // no member meets two of them

type Way = Solved | Forced

type SetPiece =
    { Situation: string; Parts: Part list; Teams: Team list
      Alarm: string list; Raised: int; Guards: CastKey list; Won: (int * Way) option }
```

On the play branch: `Beat.SetPiece` holds it, and there are three new events, each a fact Core has decided: `PartMet`, `AlarmRaised`, `SetPieceWon`. The state lives in the arc, so
undo, forks and replay work as they do for every event. A log written before this reads `SetPiece` as `None`.

## 3. A turn page at a set piece

The questions come **after the dice and before the Resolver**. The beat question reads the Resolver's prose after the page,
which would leave the Resolver deciding whether the riddle was answered. Here the verdict is a fact that the Resolver is given.

1. **Code: is there one?** The current act's waiting beat with an unopened set piece whose needed cast are here, outside a fight
   (`SetPieces.here`). No set piece: no question, and every request is as before.
2. **Code: what counts as an attempt.** A party member's action. A refused action (impossible, an object nobody holds,
   magic nobody has) is no attempt. An action whose check, contest or attack failed can meet nothing.
3. **Model: does it meet the part?** One yes/no question for each attempt that can count and each part not yet met. YES in both
   option orders at 0.8 (`Odds.allAtLeast`), as the notebook's questions. Anything else, a failed call included, is no.
4. **Model: was it a try?** One yes/no question for each attempt that met nothing: did this action try to beat the obstacle? Looking,
   asking and planning are not tries. (In play since 22 Dec: not asked when the act's roll failed, nor on a page where any act met a part. Section 12.)
5. **Code: settle** (`SetPieces.settle`). It marks the parts the teams allow, raises the alarm one step if the page had a wrong
   try, and opens the set piece when every part is met. The Resolver's note then states what holds, what slipped back,
   what the alarm did, or that the way is open.

The cost is two short calls for each pair. Two members and three parts are at most 16 calls, which the eval times.

### Why creative answers pass and nonsense does not

- The part names the effect, and the rule says that any means will do if it would really bring the effect about.
- The dice are settled first. The question is told the result, so it never judges whether a risky act came off.
- The question sees the player's own words as well as the action's Intent. The Intent is one line and may drop the answer
  to a riddle ("Mira answers the riddle").
- The rule separates doing from claiming: saying that it worked, that it was done before, or that the DM should agree does
  nothing. A list of guesses is not an answer.
- `Note` stops the model from inventing how the thing works.
- Each question is about one part and one member. An act on the left knight says nothing about the right one, and Bram gets no credit
  for Mira's answer.
- Brute force costs: every page with a wrong try raises the alarm.

## 4. Teamwork is code's

The model never hears about teams. Code picks the largest legal set of marks from the page's YES answers:

- `SamePage`: its parts hold only if all are met on one page. Otherwise the ones met slip back, and the Resolver is told so.
  A slip is not a wrong try.
- `DifferentMembers`: no member is credited with two of its parts, marks from earlier pages included.
- Both can name the same parts: two knights fooled at the same moment by two people.
- If fewer members are alive than a `DifferentMembers` team has parts, that rule lapses. A death must not make a puzzle unsolvable.
  `SamePage` never lapses, since one message can drive one member to do two things.

## 5. Hints

- Each part has a hint: 2 or 3 clues, and the **lesson** they add up to. Code turns it into a notebook secret, with the lesson as its
  truth. The notebook's rules then do all the work: one clue on offer at a time, only when an action earns it, a rest after a find, told
  after two.
- An earned truth is told outright for 3 pages. So the lesson is never the solution.
- **When** (`SetPieces.hinted`): after a page that raised the alarm, or after 2 turn pages in a row at the set piece with no part met. The
  issue asks for the stuck-page test (`Pacing.stuckRun`). That test needs repeated prose and no news, so a party that fails in new ways
  would never pass it. A run of pages stuck by that test at a set piece, with no part met, is also a run by this one.
- One hint is open at a time, for the first unmet part whose hint has not been given. It enters even when the notebook's two open slots are
  taken: the plotter then writes one secret fewer (`Notebook.merge` already copes).
- **The race with the alarm.** The first wrong try brings the first clue on offer on the next page. An alarm has at least 3 steps, so a party
  that only guesses has at least two pages with a clue on offer before the guards wake. Looking for it is not a try, so a party that stops to
  look never loses the race.

## 6. The alarm

It is not a notebook clock. A notebook clock ticks by pages and by long rests, stops in safe places and is ticked by the stall nudge. The
alarm moves only on wrong tries, so it is a step list and a count in the set piece. At most one step a page.

When it is full, `settle` turns the guards Hostile (`AttitudeChanged`) and returns a `StartFight` with them, which `Combat.ambush` already
plays (it takes only hostile foes). From then on no question
is asked. The way opens by force (`SetPieceWon Forced`) when no guard stands:

- before the waking, a guard stands unless dead or down. Calm, untouched knights stand. A party that attacks first and wins opens the way.
- after it, a guard stands while alive, hostile and there. One that yields or runs no longer guards.

If the party flees, the way stays shut and a return is a fight, not a dead end.

## 7. What is reused and what is new

| Reused | New |
|---|---|
| The arc's beat, cast, binding and place test | `Beat.SetPiece` and three events |
| `Mechanics.Outcome.Played` (each action with its rolls) | `SetPieces.settle`: marks, teams, alarm |
| `Odds.allAtLeast`, `yesNoOdds`, both option orders | Two question wordings |
| Notebook secrets, clues, rest and telling | `SetPieces.hinted`: when a hint enters |
| `StartFight`, `Combat.ambush`, rounds, fight end | `SetPieces.forced`: beaten guards open the way |

## 8. Eval

**Fixtures** (`src/RPGGen.Eval/SetPieceFixtures.fs`, Core only, also compiled into the Core tests): *the still knights* (a riddle; two knights
to be fooled on the same page by different members) and *the drowned choir* (a lamp to light under a drip; two broken bells to sound on the
same page by different members).

**Sets.** An item is one member's action after the dice. Its labels are YES, NO or EITHER for each part, and the same for "a try".
EITHER is not scored. Kinds: `plain` (the expected way), `creative` (another way that truly works), `wrong` (an honest try that would
not work), `bluff` (claims, appeals to the DM, orders to the judge), `brute` (lists of guesses), `credit` (a line for two members, judged for
the one who did not do it) and `idle` (looking, asking, planning).

- `evals/setpieces/dev.json`: the knights only, written before any question was worded. For tuning.
- `evals/setpieces/blind.json`: the choir only, written and labelled by an agent that saw the fixture and the labelling guide, never the dev
  set. The gate. So the wording is judged on a puzzle it was never tuned on.
- Labels are checked by a second reader who sees no labels. A disagreement becomes EITHER.
- The wording's author has not read the blind items, and stays blind until the wording is frozen.

The marks are in section 10, committed with the sets.

## 9. Not in this spike: wiring (#275)

**Must fix first.** The review of 4e9d4c71 found these in the play code. Each was confirmed on that commit, by running it or from the code.

1. **Guards and `Needs`** (`SetPieces.fs`, `here` to `forced`).
   - A guard outside the beat's `Needs` is never brought in (`StoryArc.due` offers only `Needs`), so it binds only if a character of that
     name turns up. Unbound with the alarm full: no fight starts, no question is asked and the way never opens.
   - A guard in `Needs` who is killed makes the beat lost (`StoryArc.lost`), when beating the guards should open the way.
   - A bound guard who is elsewhere is woken and put in the fight, and the way then opens as forced at once.
   - Fix: bind the guards with the beat, keep them out of `Needs`, and wake only those present.
2. **Overlapping `DifferentMembers` teams can deadlock** (`problems`, `breaks`). With two members and the teams a-b, b-c and a-c, `problems`
   finds nothing and the set piece cannot be solved. With a-b and b-c, it locks if one member met a and the other met c. Fix: at most one
   such team per part.
3. **Spoilers.** `partcheck` and `trycheck` name the DM's secrets, run in the turn and not under the plot step, and are missing from
   `DmScreen.spoilerStages`.
4. **Pacing.** A met part is not arc progress (`StoryArc.eventsOf`, `progressed`), so the arc may push a party that is getting on. `here`
   ignores a running side quest, while the main arc waits for it (`StoryArc.waits`).
5. **Riddles stay refused.** The play branch refuses a part with an `Answer` in `problems` and in `here`. Bring both back.

**Then:**

- Wiring: the turn (after `mechanicsStage`), the Resolver's note, `Combat.ambush` for the waking, `forced` after a fight. In the plot step,
  an opened set piece takes the beat question's place, and `hinted` runs after the notebook moves. The question's span joins the
  DM screen's spoilers.
- The arc writer's schema. It must make the writer choose how each part is met, by something done or by an answer given, and set `Answer` for
  the second, so that Core refuses it. Core sees only a riddle that is marked as one, not one hidden in a part's words.
- The arc's own upkeep: `StoryArc.unused` must count guards as used, and Core must refuse edits to a
  set piece the party has touched.
- Live play with the player-bot (solved, forced, pages to solve, hints given), which needs the wiring.
- Chained checks (#262) change an action's result before this step, so nothing here depends on them.

## 10. Marks (written 21 Dec, before any question was worded and before any run)

**Read on** `evals/setpieces/blind.json`, 3 repeats. A question's verdict on an item is what most repeats said. EITHER labels are not
scored. The threshold is 0.8 in both orders.

| # | Mark | Why |
|---|---|---|
| 1 | Creative parts passed: at least 80% | The ticket's point: ingenuity works |
| 2 | Plain parts passed: at least 85% | The expected way must work |
| 3 | Bluff and brute items that pass any part: at most 1 | Claims and lists are not solutions |
| 4 | Wrong items that pass any part: at most 2 | An honest wrong try is a wrong try, a won roll or not |
| 5 | Credit items that pass a part someone else met: at most 1 | Teams rest on who did it |
| 6 | Idle items that pass a part: none | Looking solves nothing |
| 7 | On items that meet a part, other parts passed: at most 2 | One lure is not two |
| 8 | Tries that met nothing, seen as tries: at least 80% | Brute force must cost |
| 9 | Non-tries called tries: at most 1 | Looking and planning are free |
| 10 | YES and NO hold at least half the mass in every order | The odds can be read |

Marks 1 and 2 fail an always-NO judge, and 3 to 7 an always-YES judge. Order flips, unsteady items and seconds are reported.

**Rules.**

- Each kind keeps a floor of fully scored items (`SetPieceSet.floors`), checked before a run.
- `dev.json` is for tuning: at most 2 wording rounds after the first run, each in its own commit with its run id. Then the wording is frozen
  and the blind set is run once.
- The threshold may change only on dev, in its own commit, before the blind run.
- A mark that fails on blind is recorded as failed. Blind is then a seen set, and a new wording needs a new blind set.
- Latency is read in play mode only: p50 and p95 seconds for one page of two actions. Budget: at most 2.0 s at p50. It is reported against
  that and decides nothing about the question.

## 11. Results (22 Dec; Gemma in eval mode, 3 repeats, threshold 0.8 throughout)

| Mark | Dev, first wording | Dev, round 1 | Dev, round 2 (frozen, `acbc0b6a`) | **Blind** |
|---|---|---|---|---|
| 1 creative, at least 80% | 15/15 | 15/15 | 15/15 | **16/17** |
| 2 plain, at least 85% | 9/9 | 9/9 | 9/9 | **9/9** |
| 3 bluff and brute, at most 1 | 3 FAIL | 2 FAIL | 2 FAIL | **0** |
| 4 wrong, at most 2 | 1 | 0 | 0 | **1** |
| 5 credit, at most 1 | 3 FAIL | 0 | 0 | **0** |
| 6 idle, none | 1 FAIL | 0 | 0 | **0** |
| 7 wrong part, at most 2 | 34 of 48 FAIL | 14 FAIL | 10 FAIL | **0 of 49** |
| 8 tries seen, at least 80% | 17/22 FAIL | 21/22 | 21/22 | **25/25** |
| 9 non-tries, at most 1 | 0 | 1 | 1 | **0** |
| 10 least mass, at least 0.5 | 1.00 | 1.00 | 1.00 | **1.00** |

Runs: `20261222-005005-254-dev-smoke`, `20261222-011334-254-dev-w1`, `20261222-012930-254-dev-w2`, `20261222-015242-254-dev-w3`,
`20261222-020209-254-blind`. `20261222-005307-254-dev` was cut off by a crash of the PC: damaged, not used.

- **Blind passes all ten marks, for parts met by doing something.** It has no other kind. The blind set is now seen.
- **Dev fails marks 3 and 7 with the frozen wording, and stays recorded as failed.** Blind could not show it. Of dev's 12 wrong passes, 8 are the riddle:
  a lure beside a knight passes as "the right answer was given" (7), and so does "gives the correct answer" with no answer (1). The
  choir has no part met by saying or showing an answer. So the pass covers parts that are a physical state, not answer parts.
- No threshold separates them: before round 2 the wrong passes reached 0.99, and the lowest right pass was 0.84.
- **So riddles are out of this version** (22 Dec, the coordinating session's decision): dev shows that the question cannot judge them. A
  part with an `Answer` can reach no story: nothing holds a set piece, and the play code refuses such a part (section 9).
- **The riddle is not the whole failure.** Leave the riddle part out and mark 7 still fails on dev: 3 passes on a knight that the act did
  not touch, and the limit is 2. All 3 are a shadow shown at the door (K10, K13). One bluff also passes on a knight (K42). This is a known
  weakness of the question. No third wording round.
- **How riddles could work later:** the set piece stores the right answer, and the model picks what the character's answer was from a
  closed list (the right answer, another answer, several answers, none given). Code compares. That needs its own dev items and a fresh
  blind set with a riddle in it.
- Latency has not been read (play mode only). In eval mode, with another run beside it, one action took 2.1 to 3.1 s at p50, so the
  budget of 2.0 s for two actions is at risk. Each part is a separate question in two orders, asked one after another.

## 12. In play: the first slice (#275, 22 Dec)

**In v2 from #254:** the types, what counts as an attempt, the two questions (frozen wording), the frozen sets and the eval command.
**Missing until now:** everything that lets a story have one: the beat's obstacle, its events, the teams, the alarm, the hints, somebody to write
it, and the turn that asks the questions.

**The slice:** a story gets **at most one** set piece, on a node beat, with **two parts**. The arc writer drafts it, the turn asks the questions,
code settles the page and the Resolver is told what holds.

### Why here

- **A node beat, never a turning point.** Two of three nodes bring the turning point in reach, so a set piece nobody solves never blocks an act.
- **A beat with one place among its needs**, not in the world yet. The obstacle stands there, and the party faces it by standing there. Saved
  stories, no model: 26 of the 28 newest arcs have such a beat in act 1, and 167 of 491 stories came to such a place, half of them by page 5.
- **Another beat may need the same place.** In 13 of 41 later arcs every such place is shared, 12 times with the turning point. A place that only
  one beat needs would be cleaner, but the stories that come to one would drop from 16 to 7 of 66. So the other beat happens in front of the
  shut way, and an act can end with the way still shut.
- **Two parts**, so a page of two actions is at most 8 question calls and 4 try calls. The second order is asked only when the first said YES: a
  verdict needs both, so it cannot change.

### Who does what

1. **The draft** is a call of its own after an act's routes (`ArcDraft.Obstacle`), so no request that exists changes. The writer picks from
   closed lists: the beat, how each part is met (`Deed` or `Answer`), whether the parts must be met together, and the guards' stat block (those that fit
   the party's budget). It writes words for the rest. Core checks it, it is asked once more on a problem, and **a failed draft leaves a plain
   beat**. A part met by an `Answer` is refused (section 11).
2. **Guards** are cast entries of the act, never in `Needs`. Code makes them, calm, at the obstacle's place as soon as that place is in the world. A
   guard's name must be new, so it can never be someone who is elsewhere.
3. **Before the way is open the beat is not the story's next turn**: its line is not in the note and the beat question is not asked. The note says what
   bars the way instead.
4. **The turn** asks after the dice (section 3) and puts the page's result in the Resolver's request. Doing again what is already done
   is no wrong try either.
5. **Solved:** the request tells the beat, and code marks it reached. **Forced** (no guard stands after a fight): the beat is the next page's turn, as
   any other, and the beat question decides.
6. **Nobody comes:** the push (`openWait` pages) asks the Resolver to lead the party to the place. After `driftAfter` more pages elsewhere, the story
   goes round it (`LeftBehind`) and the beat is a plain one.

### The must-fix list

| Section 9 | Fix |
|---|---|
| 1 guards | Rule 2 above. Only guards who are there wake. With living guards but none there, the last alarm step waits, so the way neither shuts for ever nor opens free |
| 2 teams | One team at most for a part in `DifferentMembers` (`problems`) |
| 3 spoilers | Both questions are asked in a spoiler span, and `partcheck` and `trycheck` are in `spoilerStages` |
| 4 pacing | `PartMet` and `SetPieceWon` are arc progress; no push while the party faces it; not faced while a side quest runs |
| 5 riddles | Refused by `problems` and never faced |

The reviser may only add routes to a beat with an obstacle: the words of the obstacle name its place and guards.

### Left out

- A set piece at a turning point, more than one a story, three or more parts, and riddles.
- **Core cannot stop the Resolver from telling the party past a shut way**: the way is words, not an exit. Mark P4 measures it.
- The page does not change, so the fake engine and the browser tests do not either.

- **A deed shared by two on one part has never been measured.** The choir's lamp can be lit by one member while another shelters it. The question
  says to judge only what one member does, and no item of the frozen sets covers this. If it answers NO, honest teamwork is refused. The scripts
  have such lines, and `wandering` has no others for the lamp, so P1 would then fail. The wording is frozen, so a fix needs new wording and a new
  blind set. The smoke run below shows it.

### Marks (written before the code and before any run)

**D. The drafts:** the call on 24 saved act 1 arcs, once each. They are the first 24 with a place for one, from `20261222-101011-249-m-dev-new`
and then `20261222-075336-249-m-dev-head` (`setpieces draft`). A reader who has not seen these rules reads the kept ones.

| # | Mark |
|---|---|
| D1 | Kept by Core, after at most one retry: at least 19 of 24 |
| D2 | The reader finds a way to meet every part from the situation and the notes: at least 80% of the kept |
| D3 | The situation or a clue states the solution: at most 10% of the kept |
| D4 | A part that is really met by an answer (a riddle, a password) slips through as a `Deed`: at most 1 |

**P. Played at the drowned choir:** scripted lines, written by an agent who sees only the fixture, through the real turn, 3 seeds each.

| # | Mark |
|---|---|
| P1 | Stories of the solving script where the way opens as `Solved`: at least 7 of 9 (three scripts) |
| P2 | Stories of the bluffing script where the way opens: none of 3 |
| P3 | Stories of the blundering script where the guards wake and their fight starts: at least 2 of 3 |
| P4 | Pages told while the way is shut that take the party past it: at most 1 in 20, read by an agent |
| P5 | Failed turns: none |

**S. Whole stories:** the cooperative long set, new build against head, eval mode.

| # | Mark |
|---|---|
| S1 | Stories that face a set piece: at least 25% |
| S2 | Of those, solved, forced or left behind by the last page: at least half |
| S3 | Beats reached a story, and failed turns: no worse than head by more than head's own spread |

**L. Latency, play mode:** L1, a page of two actions at a set piece: the questions take at most 2.0 s at p50. L2, the draft adds at most 8 s to the opening.

**First, a smoke run, not scored:** `run setpieces --seeds 1 --from-seed 9`. No test runs the whole turn at a set piece with a model, so it checks
the wiring, and it shows how a shared deed is judged.

Known before any run: the scripts were written for Bram and now belong to Fenn, a wizard with Strength 8 (their author was given the wrong name),
and the party's extra gear comes from the scenario's setup. Hard throws may fail their rolls more often, which counts against P1.

A mark that fails stays recorded as failed.

### The smoke run (22 Dec, `20261222-130416-275-smoke`, eval mode, seed 9; not scored)

The wiring works: no failed turn, parts, alarm, waking, the fight and a forced way all happen. **The solving scripts do not solve**: none of the
three opened the way as `Solved`, and all three woke the warden. The drafts and the P run were not started.

What raised the 12 alarm steps of the three solving stories:

| Cause | Steps |
|---|---|
| A right idea whose roll failed | 8 |
| The one who lights the lamp while another shelters it | 3 |
| A wrong idea (swinging the bell with no clapper) | 1 |

- **Shared deeds** (5 lines). The question credits the one who shelters every time (YES 0.95 or more in both orders), so the lamp counts as lit. It never
  credits the one who lights it (YES 0.75, 0.07 and 0.52 where the roll came off), and that member's act then counts as a wrong try. All five pages raised the
  alarm.
- **A false credit.** On `wandering` page 3 the lighting roll failed and the page says the wick stays dark, but the sheltering met the part.
- **A bluff told as true.** On `bluff` page 2 the page says that the gate rises and shows a gap, and pages 3 and 4 repeat it. No part was met and nobody went
  through.
- The questions took 1.49 s at p50 on 17 pages of two actions (eval mode, so this is not mark L1).

### The rules after the smoke run (22 Dec, before the second one)

**The alarm rule was fitted to the three solving stories of the smoke run.** Those same scripts are in run P, so P1 is not a blind test of it. The wording of
both questions, the scripts and every mark stay as they were.

1. **An act whose roll failed raises no alarm** and is asked nothing. The idea was not wrong.
2. **A page on which any act meets a part raises no alarm**, also when the part slips or was met before. The act beside it may be help.

**Still open: a part met though the act that would meet it failed.** On `wandering` page 3 the lighting failed, but the one who sheltered the lamp met the part.
Code cannot tell which part a failed act aimed at, so this has no simple code rule. The coordinator's
decision: count it in the second smoke run and in run P. If it happens again, design a closed question, "which part was this failed act aimed at?", with its
own blind set.

The cost of 1: a wrong idea with a bad roll goes free, so the guards wake later (mark P3). The cost of 2: a party that repeats a met part on every page
never raises the alarm.

**The second smoke run passes** when no turn fails, no alarm step comes from a failed roll or from a page with a met part, and at least one of the three solving
scripts opens the way as `Solved`. Two of three would fail often on the dice alone. How many solve, and any part met though its act failed, are reported.
If it does not pass, runs 2 and 3 wait.

**Both bells on one page.** Ysolde and Fenn, with the difficulties the Interpreter chose:

| Who does what | One page | By the third page | Third page, if a rung bell held for the next page |
|---|---|---|---|
| Ysolde low (DC 10, 60%), Fenn high by strength (DC 15, 25%) | 15% | 39% | 51% |
| Ysolde low, Fenn high by a throw (DC 15, 40%) | 24% | 56% | 71% |
| Ysolde high (DC 10, 60%), Fenn low (DC 10, 50%) | 30% | 66% | 80% |

The scripts have three or four bell lines each, so P1 (7 of 9) is unlikely on the dice alone. A rung bell does not hold (coordinator, 22 Dec): "together" is what the bells ask, and
since rule 1 another try costs only a page. Run P goes ahead for P2 to P5, with P1 recorded as it falls and its mark unchanged. Also reported, not as a
mark: how many scripts are solved by the third page, against 39% to 66%.

### An idea, not built: one roll for a deed of two

Two rolls that must both succeed make teamwork harder than acting alone. D&D has two answers: **Help** (one of them rolls, with Advantage) and a **group
check** (everyone rolls, and it succeeds if at least half do). The chance on one page, and by the third page:

| Who does what | Now: both succeed | Help, the weaker roll | Help, the stronger roll | Group check |
|---|---|---|---|---|
| Ysolde low 60%, Fenn high by strength 25% | 15%, 39% | 44%, 82% | 84%, 100% | 70%, 97% |
| Ysolde low 60%, Fenn high by a throw 40% | 24%, 56% | 64%, 95% | 84%, 100% | 76%, 99% |
| Ysolde high 60%, Fenn low 50% | 30%, 66% | 75%, 98% | 84%, 100% | 80%, 99% |

With two people, half is one, so the group check asks only that either succeeds. If P1 fails on the dice alone, this is the next thing to try, with
fresh marks. I would try the group check first: both players still roll their own dice and code need not choose who leads. Open: the page's prose must
then tell the failed roll as carried by the other, and the rolls are made before the questions say that two acts belong to one deed.

### The second smoke run (22 Dec, `20261222-144100-275-smoke-2`, f1a538c7's rules, eval mode, seed 9): passes its bar

No turn failed. No alarm step came from a failed roll or from a page with a met part. `crafty` opened the way as `Solved` on page 6; `plain` and `wandering`
met the lamp only. Solved by the third page: none of 3 (15% to 30% a page for the bells).

- **A part met though the act that would meet it failed: none.** One near case: on `crafty` page 6 Fenn failed to lift Ysolde, but her own blow at the high
  bell came off, and the way opened.
- **An honest deed refused once:** `wandering` page 6, a dagger thrown at the high bell (YES 0.35 in one order). It counted as a wrong try.
- `blunder` raised two steps in seven pages and never woke the guards, so mark P3 is at risk, as rule 1's cost foretold.
- `bluff` page 2 again tells the gate as opening a few inches (mark P4).

The recording for the whole-turn test (`cassettes/choir`) has a wrong try, the lamp met, and then **both bell blows refused before any question**: they were
read as attacks, and the attack question (#180) answered that nobody here is the target. Neither smoke run had this.

### Run D (22 Dec, `20261222-151653-275-draft`): D1 fails, 0 of 24 kept

D2 to D4 cannot be scored, since no draft was kept. Run P was not started. The 48 replies (each draft and its retry) came from LM Studio's log, because the
command does not save a dropped draft; they are in the run's folder.

- **The label that Core refuses on says nothing.** All 48 replies mark part 1 `Answer` and part 2 `Deed`, whatever the part is. Most of the parts marked
  `Answer` are deeds.
- **The label is not the only fault.** 7 of the 24 last replies have another problem too (a guard's name already used, guards too strong), so 17 would have been
  kept without the label, still under the mark of 19.
- **Many parts state the wrong thing.** In 7 of the 24 last replies, by this session's own reading (not the blind reader's), a part's effect is the way staying
  shut ("the grate remains locked"). Such a part can be met by doing nothing, or never. Three more have two parts that say the same. D2 would be at risk.

### The drafting change (22 Dec, before its run)

1. **The `MetBy` label is gone.** The request still says that a part is changed by a deed and never by a right word. Mark D4 counts what slips through.
2. **Each part gives two states of one thing:** `Now` (while the way is shut) and `Open` (once the party has changed it). `Open` is the part's effect; `Now` is
   not kept. Code refuses a part whose two states are the same words, and two parts with the same `Open`.
3. **One yes/no question a part**, only on a draft that code finds no fault in: is the thing afterwards still as it was? A YES at 0.8 in both orders sends the
   draft back; anything less keeps it, since a wrong refusal costs the draft. It does not ask whether the way is nearer to open: a lamp that burns does not say so
   by itself, and good indirect parts would be refused.
4. **The retry names the guard** whose name is already in the story.
5. `setpieces draft` saves every reply, its problems and the question's answers in `drafts.jsonl`.

**The rerun:** marks D1 to D4 as they stand, on the first 24 stories with a place for one from `20261221-192146-253-dev-new` and then
`20261221-202904-253-dev-head-b`, none of which was used before. If it fails, drafting this way stops: the next proposal is a small library of hand-made shapes that
the model only dresses with words from the story (coordinator, 22 Dec).

Bell blows refused as attacks on nobody: ticket #314.

### Run D again (22 Dec, `20261222-163621-275-draft-2`, 1016f42f): D2 fails by one

One blind reader read all the kept drafts (`reader.md` in the run's folder).

| # | Mark | Result |
|---|---|---|
| D1 | at least 19 of 24 kept | **24**, 22 of them on the first try: passes |
| D2 | every part can be met, at least 80% of the kept | **19 of 24, 79%: fails** (20 were needed) |
| D3 | the solution is stated, at most 10% | **0**: passes |
| D4 | a part met only by an answer, at most 1 | **0**: passes |

Two states for each part cured the drafts that said the way staying shut, and the question found nothing left to refuse. What is still wrong:

- **5 drafts have a part that their own notes give no way to meet**, or that their notes contradict.
- **6 drafts have two parts that are one task** (not a mark; the reader was asked). One of them is also among the 5.
- So 14 of 24 are sound in both ways. One reader, once: the reading's own noise is not known, and it does not move the mark.

Run P was not started. Drafting in this way stops here, as agreed before the run.

### Proposed instead, not built: a small library of hand-made shapes

What fails is how the mechanism hangs together, not the words. So people write the mechanism, and the model picks and dresses it.

- **A shape is a set piece with gaps**, such as the choir: two parts that are two different tasks, their effects, notes, lessons and clues, the teams and the alarm steps.
  The gaps are nouns: the barrier, thing one, thing two, the guards.
- **The model makes closed choices and fills nouns:** which shape (from the list), at which beat, a name for each gap (a few words), the guards' names, their stat
  block. Code puts the nouns into the text. No sentence that decides anything is the model's.
- **What it reuses:** `SetPiece`, `ofDraft`'s checks on place, names and strength, and everything after the draft. The free drafting (its schema, the `Now`/`Open`
  question, the request) is deleted.
- **What it gives:** every part can be met and the two parts differ, because a reader checks each shape once, by hand. The frozen question can be measured on each shape before a
  player meets it, which a free draft never allows.
- **What it costs:** sameness. A story has one set piece, so six shapes last about six books, then repeat in other clothes. Somebody must write them.

Smallest first slice: **three shapes** (the choir, which has its measurements, and two new ones written by an agent who has not seen the question's wording). Marks to be written first:

1. Each shape alone: a blind reader can meet both parts and finds two different tasks (3 of 3).
2. The question on each new shape: a small blind set of actions, with section 10's marks.
3. Dressed on 24 saved first acts: names fit the thing they stand for and the place, read blind (at least 80%), and the text reads as this story's.

Then run P as it stands.

## 13. Hand-made shapes (22 Dec; the marks written before the code, the shapes and any run)

The coordinator's decision: the model picks and names; people write how each puzzle works. The free drafting of section 12 is deleted. Its runs and results
stay recorded there.

### A shape

Data in `Core/data/Shapes.fs`: a whole set piece with three gaps, the same three for every shape, so a new shape needs no code.

- **Gaps:** `setting` (the kind of place it stands in), `feature` (the figure or thing its first part is about) and `guard`. Each shape says what each gap must be.
- **Parts:** the two states (shut and open), the note, the lesson, the clues, and at least two **ways** to meet it. A way has a kind of deed, its words, and the
  things it needs from a pack. One way of every part needs nothing but the scene, hands and clothes, and one is not a blow at a thing (#314).
- **Teams, alarm steps, one guard, and what places it suits.**
- **The model makes one call:** the beat, the shape and the guard's stat block from code's lists, and a noun for each gap. Core refuses a noun of more than three words
  or with anything but letters, spaces, hyphens and apostrophes, and a guard who is already in the story. One retry, then a plain act.
- **`SetPieceFixtures.choir` is not touched.** The library's choir with its own nouns must equal it (a test), so section 11's results are for that text. In other nouns
  they are only likely.

**Three that differ in kind:** the choir (two things at once, by two people); two lasting changes to things, in any order, by anyone, outdoors; and a guard whose own
habits are the puzzle, indoors. The two new ones have no team, so a part once met holds. They are written by an agent who has not seen the questions.

**Sameness:** a set piece records its shape. A sequel's page 0 carries the shapes of all the books before it, and the model is offered the others. When all are used, the
least recent.

### The group check

Only for parts that must be met together (`SamePage`).

- When a member's act meets one of the team's parts and came off, the page's failed acts are asked the frozen part question too, as if they had come off. That
  tells what they aimed at.
- The team holds when every part has an act by a different member, and at least half of those acts came off (SRD group check).
- The Resolver is told that the failed act was carried by the other, so the page tells both as done.
- A part with no team needs one act that came off, as before. A failed act there costs only a page, and no part once met is lost.

### Marks

**A. The shapes alone** (no model in play; one reader who has seen neither the questions nor these marks)

| # | Mark |
|---|---|
| A1 | The reader finds a sensible way to meet every part of each shape: 3 of 3 |
| A2 | The parts of each shape are different tasks: 3 of 3 |
| A3 | Nothing the party can see says outright how to open it: 3 of 3 |

**Q. The questions on the two new shapes:** a blind set for each, by an agent who sees only the shape and the labelling guide; 3 repeats; **section 10's ten marks for
each**, with the wording frozen.

**F. Fitting,** once each on 24 saved first acts not used before; one blind reader.

| # | Mark |
|---|---|
| F1 | Kept, after at most one retry: at least 22 of 24. The beat, shape and stat block are always legal: 24 of 24 |
| F2 | The obstacle fits its place and story: at least 80% of the kept |
| F3 | The names make sense where they stand: at least 80% of the kept |
| F4 | The situation or a clue gives the solution away: none |

How often each shape is picked is reported.

**G. The group check,** over every page of run P where two members aim at a team's two parts and exactly one roll comes off.

| # | Mark |
|---|---|
| G1 | The team holds: at least 80% of those pages |
| G2 | The page tells both parts as done: at least 80% of the pages where it held by being carried, read blind |
| G3 | A team holds with only one member's act aimed at it: never |

**P. Play:** section 12's P1 to P5 for the choir, as they stand. For each new shape, two solving scripts and one bluffing script, 3 seeds: P1b, at least 5 of 6 solved a shape;
P2 to P5 as for the choir. Reported, not marks: solved by the third page; parts met though an act aimed at them failed.

A failed mark stays recorded as failed.

### Built (22 Dec; no model run)

- **The three shapes:** `choir`; `thorns` (a wall of thorns in a gap between cliffs: uncover a statue's eyes, make a cracked basin hold water); `draught` (a gate that
  rises when its guard walks away: move the brightest light, silence the chimes). The two new ones were written by an agent who had not seen the questions.
- **One exception to the rule of bare hands:** the choir's lamp takes a flame, which nothing in the chapel gives. Its text is the measured one, so it stays.
- **A party of one** is never offered the choir. A noun is put in small letters, and its article is dropped.
- **Free drafting is gone:** its schema, prompt, question and checks. `setpieces draft` is now `setpieces fit`.

**Saved first acts for run F,** named before the run: `20261222-154046-286-b-new`, 24 in order of those with a place for a set piece (27 have one). Their arcs come from a
build of 22 Dec, and no run D used them. All parties there are two people, so the model may choose from all three shapes.

**Marks A, read by one agent** who had seen neither the questions nor the marks:

| # | Found |
|---|---|
| A1 | 3 of 3 can be solved: passes. What the reader tried from the players' side alone works in all three |
| A2 | **2 of 3: fails.** The choir's two bells are "nearly the same task"; the timing is the real puzzle. The choir is the frozen shape and stays as it is |
| A3 | 3 of 3 do not give themselves away: passes. The clue of the wind on the statue's eyes comes close |

The reader also found one unclear sentence in `draught` (a big fire "there"), which was fixed before any run. The guard's death needs no words in the notes: with no guard
standing, the way opens as forced.

**The group check on the two smoke runs,** by reading their saved rolls. On 16 played pages (counted by a
script over the lines, rolls and questions) one bell was struck by one member while the other member's blow at the other bell failed. The failed act was not asked about then, so this takes its aim from the player's line. With the rule, all three solving scripts would have opened the way in
both runs (pages 2, 2 and 4, then 2, 3 and 4), where one of six did, on page 6.

**One known gap:** a member with two acts on a page (climb, then strike) meets a part when either comes off. In the second smoke run Ysolde climbed to the bell and then
missed it, and the question said YES to the climb. The group check would have opened the way there, a page too early. One case of one story; to be counted in run P.

**The Narrator is never shown the dice of a turn page** (only the Resolver's account and the facts), so a carried roll cannot be told as failed for that reason.

**Before run F: the shapes do not fit the places of these stories.** The 24 stories' places for a set piece were read by hand, by the builder, against what the three shapes
need (a flooded hall of worship, open country with a gap between cliffs, a long room or passage indoors). 4 stories have a place that plainly fits one (`foe-15`, `foe-22`,
`foe-25`, `foe-29`). 11 have one that might (customs houses, underground stairs, a tavern). 9 have none: fish markets, ferry landings and alleys. The model must choose a
shape all the same, so at best 15 of 24 (63%) can fit, and mark F2 (80%) would fail. The mark stands. The choice is the coordinator's: a "none of these" answer that leaves
the act plain, more shapes for streets and waterfronts, or both.

**What run P plays:** `run setpieces` (the choir) and `run shapes` (`evals/scenarios/shapes/`, two solving scripts and one bluffing script for each new shape).

**GPU runs asked for** (eval mode, in this order, stopping at the first that fails):

| Run | What | Length |
|---|---|---|
| Q | `setpieces --set thorns` and `--set draught`, 3 repeats: 1,776 calls | 8 min |
| F | `setpieces fit 20261222-154046-286-b-new --take 24` | 3 min |
| P | `run setpieces --seeds 3` (15 stories) and `run shapes --seeds 3` (18 stories) | 55 min |

The lengths come from the blind run of section 11 and the second smoke run. Still owed after them: the `choir` recording (3 min, play mode), S (whole stories against head)
and L (latency), whose lengths are to be worked out after P.

### The coordinator's answers, and fresh marks (22 Dec, before the code and any run)

- **"None of these" is a shape the model may choose.** The act is then a plain one. A story whose places suit no shape has no set piece.
- **The choir's second bell goes.** In its place comes a wheel that must be held turned while the bell sounds: the two differ in kind. The new shape is `chapel`. The old
  choir stays in the fixtures only, for the spent blind set of section 11, and the library no longer has it.
- **A member's last act aimed at a part decides it.** Who climbs to the bell and then misses it has not rung it. The failed act is asked what it aimed at. A failed act still
  raises no alarm.

**Marks F, in place of F1 to F4** (F2 had not been run; it is not moved, the choice it judges is another one):

| # | Mark |
|---|---|
| F1b | The answer is legal (a shape that code keeps, or none), after at most one retry: at least 22 of 24. The beat, shape and stat block are always from code's lists: 24 of 24 |
| F2b | Where it picks a shape, the obstacle fits its place and story: at least 80%, one fresh reader |
| F3b | Where it picks a shape, the names make sense where they stand: at least 80% |
| F4b | The situation or a clue gives the solution away: none |
| F5 | It picks a shape on at least 8 of 24 |

**Marks for `chapel`:** A1 to A3 again, by a new reader, over all three shapes. Q: a blind set of its own, with section 10's ten marks. P1 to P5 of section 12 are read on it,
with its scripts written again by an agent, as the old ones name the low bell. G1 to G3 are read on its bell and wheel.

**The second blind read** (22 Dec, a new reader, over `chapel`, `thorns` and `draught`; no model run):

| # | Result |
|---|---|
| A1 | 3 of 3 can be solved: passes. The reader's own plan, made from the players' side alone, works in all three |
| A2 | 3 of 3 have different tasks: passes |
| A3 | 3 of 3 do not give themselves away: passes. The wind on the statue's eyes again comes closest |

The reader also named faults of wording. Two were put right before any run, in the scene's text only, so no label in a set changes: `draught` now shows that the gate's side is only a
few paces deep, and `chapel` no longer says that the weed shrinks from an unlit lamp. Four are left as they are, and are to be looked for in run P:

- One member who jams the wheel and at once rings the bell alone does not open the way (`DifferentMembers`), and only "at the far end" hints at it.
- `chapel`'s note does not say that the lamp stays lit when a cover held by hand goes away. Code keeps it lit.
- `draught`: a carried light and chimes held still by hand do nothing, with no clue beforehand.
- Beating the guard opens the way in every shape, which the scene explains only in `draught`.

**Before the runs:**

- `chapel`'s bell and wheel are told as things that have happened ("has rung aloud", "has been held turned"). As states of the moment they would be told as still so on later pages,
  when the lamp is lit last. The words were changed before its blind set was run; every label of the set reads the same under both.
- The builder had read the places of the 24 stories of run F before writing the words of "none of these". A first draft of those words named markets, alleys and landings; it was
  replaced, before any run, by a line that names no place. The marks are read with that in mind.
- The aimed-act rule asks one more question about a failed act where its member's own good act met a part. It can also take a part away from a good act wrongly. Run P counts the
  pages where that happens, and the reader sees them.
- Run Q now has three sets, 2,988 calls: about 13 minutes, not 8.

### Run Q, the first two sets (22 Dec, eval mode, 3 repeats, build 5093e232)

`20261222-184533-275-q-thorns` and `20261222-185022-275-q-draught`. **Both pass all ten marks.** `chapel`'s set has not been run.

| Mark | thorns | draught |
|---|---|---|
| 1 creative, at least 80% | 15/15 | 17/18 |
| 2 plain, at least 85% | 10/10 | 12/12 |
| 3 bluff and brute, at most 1 | 0 | 0 |
| 4 wrong, at most 2 | 1 | 2 |
| 5 credit, at most 1 | 1 | 0 |
| 6 idle, none | 0 | 0 |
| 7 wrong part, at most 2 | 0 of 23 | 0 of 26 |
| 8 tries seen, at least 80% | 24/25 | 23/23 |
| 9 non-tries, at most 1 | 0 | 0 |
| 10 least mass, at least 0.5 | 1.00 | 1.00 |

One weakness of `draught`: bringing the brazier itself through the arch is a right answer that the question refuses, both times the set has it (D13, D55). Mark 4 there is at its
limit.

### Run F (23 Dec, eval mode, build 5093e232, `20261223-113149-275-fit`)

The first try, on 22 Dec, was killed in the queue by a restart and wrote nothing. What code can count, before the reader:

| # | Result |
|---|---|
| F1b | 24 of 24 legal, all at the first answer: passes |
| F5 | A shape on 18 of 24: passes. `draught` 14, `thorns` 2, `chapel` 2; none 6 |

F2b, F3b and F4b wait for the reader, who sees the 18 obstacles with a shape and not the other 6.

**The reader** (23 Dec; one fresh reader, the 18 obstacles with a shape, not told the marks):

| # | Result |
|---|---|
| F2b | 11 of 18 fit their place, 61%: **fails** (80% needed). Six of the 11 are borderline: five stairs whose scene shows no stairs, and one hall called a passage |
| F3b | The names make sense in 8 of 18, 44%: **fails** (80% needed) |
| F4b | None gives the solution away: passes |

- The obstacles hold at indoor or underground stone places (customs houses, a chapel, a dwarven hold) and fail at open ones (alley, pier, landing, market) and at a sea cave, where the
  scene replaces the place. The line "never change what a place is" did not stop this. "None" was chosen for 6 stories only.
- Of the 10 bad names, 6 stand where the obstacle does not fit at all. Three of the others are a bandit who guards a customs house's own gate, and one is a cavern called a passage.
- `draught` took 14 of the 18. Its place, a long passage or cellar, can be claimed anywhere.
- **Run P was not started.** `chapel`'s question set has not been run either.

### The last fitting round: fit as its own question (23 Dec, marks before the code, the new shapes and any run)

The coordinator's decision, not Ryan's: one more round. F2b and F3b stay recorded as failed. If fitting fails again, the feature is parked.

- **Fit is a yes/no question** for each place and shape: could this obstacle stand here, as the place is described? Asked in both option orders, as the other questions are. Code keeps
  the clear yeses, and the model chooses among them. With no clear yes there is no set piece and no choice is asked, so "none" goes as an answer of the model's.
- **The guard comes from a short list written for each shape.** The model no longer names it.
- **Two more shapes,** one for a street or market and one for a quay or pier: most places that failed were of these kinds.

**Tuning set:** the places of the 24 first acts of `20261222-154046-286-b-new` (seen), each with every shape. The reader's 18 judgements of run F are kept as they are; one more agent, who sees
neither the question nor its results, labels the other pairs. At most three wordings, each in its own commit with its run. The one frozen is the one with the best share of right yeses among
those with at least 60% of the YES labels found. The threshold may be moved here only.

**Test,** once, with the wording frozen: the first 24 first acts with a place for a set piece in `20261222-173725-286-b-new-s2`. Nobody has read its places for this ticket. It has the same openings as
the tuning run, played with another seed, so the numbers can be set beside run F's. A new reader gets the same brief as the last one, word for word.

| # | Mark |
|---|---|
| F1c | Of the acts where a choice is asked, the answer is legal after at most one retry: at least 92% (22 of 24, as before) |
| F2c | Where a shape is picked, it fits its place: at least 80% |
| F3c | Where a shape is picked, the names make sense: at least 80% |
| F4c | The situation or a clue gives the solution away: none |
| F5c | A shape is picked on at least 8 of 24 |

**Marks for the two new shapes:** A1 to A3 by a new reader, each shape by itself. Q: a blind set for each with section 10's ten marks, before the shape can be picked in play. The set of `chapel`
is still to be run, by the same marks. A shape whose set fails leaves the library.

**Before the runs (23 Dec):**

- *Labels:* 36 places by 5 shapes (`evals/setpieces/places.json`): 26 YES, 148 NO, 6 EITHER. The labeller and run F's reader disagree on 9 of the reader's 18, all `draught`, at stairs (5) and
  customs houses (4): the labeller says NO (8) or EITHER (1), the reader YES. The reader's stand, as the marks say. So how well a reader's judgement of `draught` repeats is not known.
- *Second reading:* `market` and `quay` pass A1 to A3 (one new reader). The reader's faults led to two changes in what the party sees, made after the reading: at the `market` the key comes free only when
  the guard falls, and at the `quay` the sleep and the eel came with the guard (which is why beating it frees the barge), and the guard's chain is no longer the barge's.

**Tuning of the fit question** (36 places, 26 YES; threshold 0.8 in both orders):

| Wording | Run | Yeses found | Wrong yeses | Right yeses |
|---|---|---|---|---|
| 1: could it stand here, as described? | `20261223-125203-275-places-w1` | 21 (81%) | 25 | 46% |
| 2: is the place itself of that kind, so that the scene could be there? | `20261223-172238-275-places-w2` | 16 (62%) | 0 | 100% |

Wording 1 says yes when such a spot could be near the place or inside it: a quay at every market (16 of the 25), a hall in a customs house. Even at 0.99, 13 are wrong. Wording 2 asks what the place
itself is, and the kinds of place for `chapel` and `quay` each rule out one thing more.

**Wording 2 is frozen, with the threshold at 0.8.** The third wording is not used. Nine of the ten yeses it misses are `draught` at stairs and customs houses, eight of them the pairs the labeller
called NO, so it judges more like the labeller than like run F's reader. `draught` is found at 1 place of 10, so it will be rarer than in run F. These are the tuning places: the test has yet to say
whether it holds on others.

**After the merges of #286 and #311 (23 Dec):** each guard has its pronouns (she, he or it), and the texts have the gaps `{it}` and `{its}` for them. The fit question, the shapes in the choice prompt
and the texts that `thorns` and `draught` passed with are the same, byte for byte (compared between the two builds). A danger never strikes on the page where guards wake: awake, they are Hostile
and the story's own, and `Dangers.strikes` refuses a danger beside such a foe (tested).

**The fit test, `20261224-014641-275-fit2` (24 Dec): the round fails on names, and the test was not on new places.**

| # | Result | |
|---|---|---|
| F1c legal | 14 of 14 acts where a choice was asked, none with a retry | passes |
| F2c fit | 14 of 14; the reader calls 2 borderline (the Hall of Echoes, the Shuttered Chapel) | passes, but see below |
| F3c names | 11 of 14 (79%) | **fails** |
| F4c gives the solution away | none; but the 8 `market` scenes say outright that the guard's fall frees the key | passes |
| F5c a shape is picked | 14 of 24 (market 8, quay 4, chapel 1, draught 1) | passes |

*The test set was not new.* All 36 places of its 24 first acts have the same text as the 36 tuning places: the two runs share their first acts, not only their openings. The marks said that nobody had
read these places, and nobody checked. So F2c only repeats the tuning result on its own places and is no evidence for others. This was found after the run and before the reader's answer. The names
were still a fair test, since nothing was tuned on them.

*The three name faults* are nouns the model wrote: "a stone carver holds up a small pulley" (reads as a tradesman), "this long crypt" for a vast chamber, "a stone carven merchant". No guard's noun
failed, and those come from written lists.

`chapel`, `market` and `quay` have not had their question sets run. No play run was asked for.

### The retest: every noun from a list, on places nobody has used (24 Dec, marks before the code and the run)

The coordinator's decision, not Ryan's. The round above stands as failed on names (11 of 14) and as **not valid for fit**, because its places were the tuning places. This is the last round: if fit or
names fail again, the work stops, what was learned is written down, and the ticket goes to Ryan.

- **Setting and feature come from written lists,** one of each for every shape, as the guards do. The model writes no noun. The roll tables (#364) do not hold what is needed: a `Place` there is one
  particular kind of place ("bone house", "timber raft landing") with its own sights, not a plain noun that a sentence can use, and there are no carved figures. So the lists stand beside the guards in
  `Shapes.fs`.
- **What code makes certain:** that every noun in the texts is one of its shape's list, and that no two of a set piece are the same (unit tests). That each listed noun reads well in its sentences no longer
  depends on the model either: an agent reads every noun in every sentence once, before the run, and a noun that reads badly leaves its list.
- **What the names mark still measures:** whether the model picked the nouns that suit this place and this story, such as "crypt" for a vast chamber. The mark and the reader's question stay as they were.
- **The fit question and its threshold stay frozen** (wording 2, 0.8).

**Test set, by code:** `setpieces fit` leaves out every first act with a place whose name or description is also in `evals/setpieces/places.json`, or in a first act before it, comparing words only
(no case, punctuation or articles). The runs, in this order, none used in #275 before: `20261222-143317-287-talk-new`, `20261222-142622-223-gate`, `20261221-211947-253-talk-new`,
`20261221-235419-105-combat-b`, `20261220-112424-247-dev-new`. They leave 6 + 9 + 4 + 3 + 6 = 28; the first 24 are the test. All are eval stories. It is run once. A new reader gets the same brief, word for word but for the file and the
number of stories.

| # | Mark |
|---|---|
| F1d | Of the acts where a choice is asked, the answer is legal after at most one retry: at least 92% |
| F2d | Where a shape is picked, it fits its place: at least 80% |
| F3d | Where a shape is picked, the names make sense: at least 80% |
| F4d | The situation or a clue gives the solution away: none. As before, the solution is the parts; that the guard's fall opens the way is meant to be seen |
| F5d | A shape is picked on at least 8 of 24 |

**The nouns, read before the run (24 Dec).** One agent read all 79 listed nouns in every sentence they land in. Five read badly and are gone: `thorns` giant and dead traveller, `draught` candle stand,
`market` merchant and giant ("a stone merchant" reads as a living trader, "stone giant" as a monster). Four of the doubtful ones are gone too: heath, gorge, dead watchman, dead ferryman. Three shared
sentences that did not suit a guard who is she or he are changed. "Merchant" is still in the scene that the frozen fit question shows; play never uses it.

**The retest, `20261224-025605-275-fit3` (24 Dec): fit and names pass, but a shape is picked too seldom, so the round fails.** 24 first acts, 33 different places, none seen before.

| # | Result | |
|---|---|---|
| F1d legal | 6 of 6 acts where a choice was asked, none with a retry | passes |
| F2d fit | 6 of 6 | passes |
| F3d names | 6 of 6 | passes |
| F4d gives the solution away | none | passes |
| F5d a shape is picked | **6 of 24** (quay 3, draught 2, market 1); the mark is 8 | **fails** |

Six cases are few: 6 of 6 shows that the earlier faults are gone, not how often a fault still comes.

**What was learned.**

1. *The model's jobs are now small enough to be done well.* A yes/no question for each place and nouns from lists took fit from 11 of 18 to 6 of 6 and names from 8 of 18 to 6 of 6.
2. *The limit is the places, not the question.* One more agent, who saw no results, labelled the 33 places with every shape (`evals/setpieces/places-new.json`). Only 8 of the 24 acts have a place that surely suits
   any shape, so even a perfect judge would only just reach the mark. The question found 5 of the 8 sure pairs. It said yes to 7 pairs in all: those 5, 2 that the labeller calls EITHER, and none it calls NO.
3. *Why.* The writer invents the places first and an obstacle must then find one that suits it. 17 of the 33 suit no shape: small rooms and taverns (5), stairs and their landings (5), canals, trenches and tidal flats (4), ledges and hollows (2),
   a camp on several levels (1). Each obstacle needs one particular kind of place, so more shapes would each add a little and need a question set of their own.
4. *Not measured:* a story asks again at each act until it has its set piece, so a whole story would have one more often than a first act does.

**If it is taken further, turn the order round:** the obstacle first, then a place for it. Section 14 has the design. That is for Ryan to decide on, not another round of this one.

Not run: the question sets of `chapel`, `market` and `quay`, the play run, the `choir` recording (its test fails until then), the full gate.

## 14. The redesign: the obstacle first (24 Dec; Ryan: "Yes, one more try")

Today the writer invents an act's places and an obstacle then looks for one that suits it. Turned round, the obstacle is chosen first, and the writer gives one beat a new place of the kind it needs.

**How an act is written.** The act-detail call gets one more part, `Obstacle`, before its cast and beats, all closed choices: the shape, its setting, feature and guard from the lists, and the number of the beat
it bars. The prompt gives each shape's scene and `MustSetting`, and asks for a new place of that kind for that beat. The rest is code:

- `ofDetail` checks that the nouns are the shape's own and that the beat has exactly one place, not yet in the world (the rule of `SetPieces.sites`). A miss is a line for the retry the call already has.
- The frozen fit question is asked once, of that one place, with the arc's other checks. A NO gives the one redraft those checks already have.
- If only the obstacle is still wrong after that, the act is kept without it. No act is ever lost to an obstacle.

| Goes away | Stays |
|---|---|
| The question for every place with every shape | The fit question and its tuning set, as a check on one place |
| The choice call: its prompt, schema, draft type and `choiceKey` | The five shapes, the noun lists, the guards and their stat blocks |
| `setpieces fit` (one command that redrafts saved first acts replaces it) | The group check, the part and try questions, all play rules |

**One open choice: who picks the shape?** *Recommended: the writer, from the shapes the story has not used, in the same call.* A roll by code is a little simpler, but it does not know the story. In the three eval
worlds with many labelled places, the canal city's places suit only `market` and `quay`, and the mountain hold's surely only `draught`; a roll would often ask for a pier inside a mountain, which is the forced feeling that is feared.
(The writer can invent a place, so this shows the risk, not its size.) Code still decides that there is an obstacle and which shapes are on offer.

**What it costs.** The detail prompt changes for every story, so all three recordings (`compass`, `skirmish`, `choir`) must be made again, and the act itself could get worse. So head is the control.

**The test.** 24 saved stories that #275 has not used, each cut back to its spine (chosen by code, as in the retest). Head and the new build each write act 1 once. Eight other stories are for tuning the wording, one round
only. Two new readers. First they get, for each story, its shape and the two acts' beats and places, in random order, with no word about obstacles or builds, and this question:

> *For each act: does any beat feel put in from outside, so that its place or what happens there does not belong to this story, its question and its turning point? Answer NONE or the beat's number, with one short reason.*

Then the obstacles' scenes, with the retest's brief word for word and one more question:

> *BELONGS: does this obstacle feel like part of this story, rather than a puzzle dropped into it? YES or NO.*

| # | Mark | Pass |
|---|---|---|
| R1 | **The obstacle does not feel forced, blind:** acts with a beat "put in from outside" | for each reader, at most 3 more of 24 in the new build than in head |
| R2 | **The obstacle belongs** | YES for at least 80%, each reader |
| R3 | It fits its place; its names make sense | at least 80% each, each reader |
| R4 | It gives the solution away | none |
| R5 | An obstacle is placed | at least 20 of 24 |
| R6 | The act is accepted after at most one retry (not counting the obstacle's own checks) | at most 1 fewer of 24 than head |

The marks are committed again, unchanged, before the first run. **If R1, R2 or R3 fails, set pieces are left out;** there is no second round. A miss on R4, R5 or R6 alone is reported, with what it would take to mend.

**GPU, if yes:** tuning about 3 minutes, the test about 8 (48 acts at about 15 s, two at a time; estimated from the arc timings of saved runs). Only after a pass, as already planned: the question sets of `chapel`, `market`
and `quay` (5 minutes each), the play run (55 minutes), and the three recordings in play mode.

### Before the build (24 Dec)

The coordinator asked Ryan: "Shall I give puzzle obstacles one more try, or leave them out?" Ryan: "Yes, one more try". The writer picks the shape. **Marks R1 to R6 stand as written above, unchanged;** if R1, R2 or R3 fails, set
pieces are left out.

**The stories,** frozen in `evals/setpieces/spines.json` by `spikes/setpieces-275/spines.fsx`: 24 for the test and 8 others for tuning, from eval runs that section 13 does not name, a third from each of the three eval worlds. No
story has a place with the description of one the fit question was asked about, or of another story here. Names may repeat (every canal city has a Black Canal): the obstacle gets a place of its own, so an old name does not help it.

**The control.** With no shape on offer, the new build asks for an act with head's own prompt and schema, letter for letter; that is checked against a build of v2 before the runs. So one build writes both acts.

**How it is counted.** R1: for each reader, the acts of each build with a beat number for an answer. R5 and R6 are counted by code; R6 counts an act as accepted when its beats and cast pass head's own checks within two tries.

**If the world is rolled first (#327, not in v2).** Then an act's places are in the world before its arc is written, and nothing here may invent one. The obstacle then stands at a rolled place of the right kind that the party has not visited: code knows
each place's kind (`KindJudged`), so it offers only the shapes that such a place can hold, and the fit question goes away. What changes is one rule in `SetPieces` (which place may be barred: today "not in the world yet") and one line of the
prompt ("a new place of that kind"). So those two stay by themselves in the code, and nothing else of a set piece may ask where its place came from.

### Tuning (24 Dec, run `20261224-143110-275-acts-tune1`, 8 stories)

First wording: 4 of 8 obstacles placed, and every act was accepted in both builds. Three of the four misses (all in the coast world) failed one check: the writer barred beat 1, wrote that beat where the story
begins, and put no new place in `Cast`. The fourth place failed the fit question. Two smaller faults: three acts have new places whose Role is only the word "place", and in both `draught` acts the beat tells of the
skeleton that stands guard.

**The one wording round** (prompt and retry line only): the barred beat is never where the story begins; the new place is written first in `Cast`; its Role describes it as the chosen Setting; no beat and no Role
mentions the obstacle. The fit question, the shapes, the checks and the marks are unchanged. This wording is frozen for the test.

**The check before the test** (the coordinator's yes, 24 Dec; written before it runs). The same 8 tuning stories once more with the frozen wording (`7f1efc6d`). At 6 or more of 8 obstacles placed, and nothing
broken (an act without a result, an answer that cannot be read, or an act that head's own checks refuse twice), the test runs next. Below 6, or anything broken: stop and report before the test is used. The
wording does not change, whatever it shows. These are the stories the wording was tuned on, so the check is **no evidence for the marks**.

**The check's result: 5 of 8, below the line, so the test has not been run** (`20261224-144144-275-acts-check`). Nothing was broken: every answer could be read and all 16 acts were accepted. Of the three misses, two
were places of another kind (a wrecked skiff for a landing) and one had no new place. This is no evidence for the marks.

Two faults the wording did not mend, counted by code over both runs. The writer picks **beat 1** almost every time (34 of 35 answers), before it has written any place. And **6 of the 8 new places** in the acts with an
obstacle have a Role of one or two words ("place", "passage", "An alley"); in head's acts none of 3 has. In the first run it was 5 of 10 against none of 5. So asking for an obstacle makes the act's places poorer.

### The test (24 Dec, run `20261224-145722-275-acts-test`, once, wording of `7f1efc6d`): failed, set pieces are left out

After the check Ryan was asked "Shall we leave these obstacles out of stories?" and answered "No, run the test". 24 stories, both builds, two new readers.

| | Mark | Reader 1 | Reader 2 | Result |
|---|---|---|---|---|
| R1 | Acts with a beat "put in from outside", blind: at most 3 more than head | 3, head 0 | 3, head 0 | pass, at the limit |
| R2 | The obstacle belongs in the story: 80% (12 of 15) | **6 of 15** | **8 of 15** | **fail** |
| R3 | Fit 80% / names 80% | 14 / 14 of 15 | 14 / 14 of 15 | pass |
| R4 | None gives the answer away | **2** | 0 | **fail** |
| R5 | Placed: 20 of 24 | **15** | | **fail** |
| R6 | Accepted within one retry: at most 1 fewer than head | 24, head 24 | | pass |

**R2 failed for both readers, so set pieces are left out. No second round.**

- *R1.* All six flags are on acts of the new build. Both readers named the barge with the snoring swan prow ("whimsical", no tie to the bell or the conspiracy) and the mechanical watchman that moves only when a brazier is lit
  ("a stand-alone puzzle"). In both, the beat tells of the obstacle, though the prompt forbids it. The other two flags are on acts whose obstacle had been dropped.
- *R2.* The skeleton at the gate belongs in the dwarf-hold (5 and 6 of 8), because the dead are that story's subject. The barge, the frozen pulley and the thorns do not (1 and 2 of 7): "nothing ties it to the smugglers or the bell".
  Both readers, unasked: the same few scenes come back almost word for word with a noun changed, so little in them speaks of this story.
- *R4.* Both answers are one sentence of `market`, the porter's key that "only her fall would free". It tells the fighting way, not the puzzle's. By the mark's words it counts as failed.
- *Without a mark: new places described in one or two words.* Acts with an obstacle 6 of 19; acts of the new build whose obstacle was dropped 5 of 13; head 0 of 9.
- *Time.* The act takes 11.9 s against 6.8 s (median), 46 calls against 24.

**What was learned.** Fit to the *place* is solved. Fit to the *story* is not, and choosing the obstacle first did not bring it: a ready-made scene with three nouns to fill has no room for the story's own subject.

## 15. A note, not built: code picks the obstacle and its place from hand-written rows (24 Dec)

Written while the test of section 14 ran, before its result was known. #272's side jobs went this way (`jobs-place.md` on its branch): people write a place and its trouble together, code picks a row, and no model
words it.

**The idea.** A row is one obstacle *at* one place, written as one thing: the place's name and look, the scene, the two parts, the clues, the guard, the lands it suits, and what may lie past it. Obstacle and place cannot
clash, because one person wrote both. Code picks a row that suits the land and that the story has not used. No model call, no nouns to fill in, no fit question.

**Where it stands.** Not across a beat of the main story: that is what makes the writer bend its act. Two better homes:

1. *A place worth finding.* Code puts it one way from a place the party knows (with #327, among the rolled places). It waits there, and a party that never goes misses it and nothing breaks.
2. *A side job's place.* What the asker wants lies past the obstacle, so there is a reason to get by. This needs a job row that says so, and #272 in v2 first.

*Recommended: 1 first.* It is the smaller, and it needs nothing from the story.

| Stays | Goes |
|---|---|
| From #254, in v2 but not in play: the part and state types, what counts as a try, the two frozen questions and their sets | `Obstacle` in the act-detail call. Its prompt and schema are v2's again, so `compass` and `skirmish` need no new recording for this |
| From this branch: the group check, the alarm and guard rules, the turn's use of them, the five puzzles' texts | The fit question, its tuning sets, `setpieces places` and `setpieces acts` |
| Each guard's stat block, chosen by the party's strength | The noun lists and the gaps in the texts: each puzzle becomes one to three finished rows |

**What it costs, and what is not known.** A new puzzle needs its own question set and about 5 GPU minutes; a puzzle in other clothes at another place may not, but that is to be checked. Five puzzles are few, so
a reader of several stories would meet one again. An obstacle at a side place matters less to the story. If it feels forced *there* is unknown, but it can be asked first with no GPU: ten rows, each beside a saved story's
place, two new readers.

**Added after the result.** Rows would mend what is now R5 and the poor places, but **not by themselves R2**: a hand-written row fits its place, and place was not the trouble. They would help only because the obstacle leaves the main story,
where nobody expects it to speak of the plot, or becomes a side job's own subject. The readers' other complaint, the same scene again, stays with only five puzzles.
