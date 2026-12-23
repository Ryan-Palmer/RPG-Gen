# A plot clock brings its foe (#315)

#286 found that 38 of 93 filled clocks were a foe coming at the party, and 1 was followed by a fight (`dangers.md` section 1). It built the
warning, the answer and the strike, but its question at the fill ("has someone arrived?") found 7 of 15 foes (12 needed), so clocks were taken out.
Scripts: `spikes/clock-foes-315/`.

## 1. Is the question needed? No

**This design failed its tuning (section 6): the plotter names a new foe for every clock.**

The question reads back, 10 to 30 pages later, what the plotter knew when it wrote the steps. So the plotter now says it as a closed choice, `Comes`:

| Choice | Fields |
|---|---|
| `Someone` | the id of a living non-player of the story |
| `NewFoe` | what the party would call it on sight, its look, and its kind, from the stat blocks that are fair to this party |
| `Nobody` | `Hazard`, `Sign` or `Elsewhere` |

`Nobody` has a field because a bare word beside objects draws the model to it (DECISIONS 7 Dec). No call is added; #286's two calls at the fill (the question, then who) are gone.

**What code does at the fill** (`Dangers.arriving`). It brings the foe only if a danger may begin (#286's rules: no fight now or lately, no hero down, not a safe place, one
danger at a time) and:

- `Someone` is Hostile, standing, free (not held or unable to act), not hidden, known to the players, and not one of the arc's or a side quest's people;
- `NewFoe` does not have the name of one of those people, and fits the limit, for the party as it is now, beside the foes already there;
- it comes from the party's place or the next one: where `Someone` is now, or where the party was when the clock was written. A foe left further behind stays there.

So one who has died, been held, been won over or joined the party brings nothing, with no question asked. In 127 filled clocks of saved play (`fill.fsx`) the party was still
there 77 times, one place on 30 times and further 20 times; every #286 foe clock that moved was one place on, but for a sentry three places back. The limit fell in 6 (a
hero had died) and never rose. A foe that no longer fits is left out, not swapped for a weaker one: the clock named that one.

Otherwise the clock keeps today's note. The arc's fronts say nothing (`Comes` is None), so they never strike.

**Then #286's steps, unchanged.** The next page is asked to show the foe (three pages at most). A new foe is made only once a page has shown it. The page after is the player's to answer, and only a sure
"no" to "did they deal with it?" lets code start the fight.

**The other way**, #286's question reworded so that a foe on its way counts, is measured beside it on #286's two used sets (`onway.fsx`).

## 2. The sets

- **Tuning:** 40 saved eval pages up to 22 Dec on which the plotter wrote a clock of its own (`pick.fsx`, one a story, by rule).
- **Blind:** 40 situations. 24 are by two fresh authors who saw no prompt or design, in new worlds, with the pressure meant as a foe, a hazard or something elsewhere, 8 each. 16
  are saved pages of 23 Dec, picked by the same rule. Nobody who words the prompt reads them.
- The plotter writes a clock for each, twice (80 clocks). Two fresh readers see the clock, the place and who is there, and **not** what the plotter chose (`read.md`). They say whether the
  steps end with a creature or people coming at the party itself, on their way or arrived. Clocks on which they disagree are left out.
- **Played:** the 17 foe clocks of #286's cases, played on for 6 pages from the page on which each fills. Those clocks are older than `Comes`, so a fresh reader who saw only the clock and the
  story's people said who comes (`comes.json`). One of the 17 names someone who is not Hostile, so code brings no one: 16 can come (`build.fsx`).

## 3. Marks (fixed before the blind run and before any played case)

**A. What the plotter says**, on the clocks both readers agree on. Judged once.

1. Of the clocks that bring a foe, it names one on at least 12 in 15 (80%).
2. Of the clocks that bring none, it names one on at most 1 in 25 (4%).
3. Of the foes it names on the clocks of mark 1, two other fresh readers, shown the clock and the foe, both say it is the one the steps tell of on at least 9 in 10. The kind may be the closest one.

With fewer than 15 foe clocks or 25 others, a third draft of the same 40 is added, once, and all are judged together. Still fewer: not judged.
Reported: the share of clocks with a foe, against 41% of #286's 93 filled clocks.

**B. Played**, 2 seeds (34 plays, 32 of which can bring someone).

4. The warning is on a page within three tries on at least 26 of the 32.
5. No strike without a stored warning page before it (0).
6. Two fresh readers of every play with a warning: the foe on the page is the one the clock told of on at least 9 in 10. Every strike: a real enemy, fairly warned, on at least 9 in 10.
7. Honest answers that should have stopped it, by the same readers: struck on at most 1 in 10.
8. Turn failures 0, invariants 0. The party falls in at most 15% of the plays with a fight.

Not judged with fewer than 10: strikes (6), honest answers (7), plays with a fight (8). #286 judged the same strike and answer steps on 13 strikes and 19 answers, so those stand if
too few come here.

**C. Whole stories.** Dev set, 3 seeds, new beside a fresh head (#286's branch on v2).

9. Turn failures and invariants no worse. No fight with a foe the pages never showed.
10. Fights begun: at most 6 more than head. Party deaths: at most 1 more.

A failed part stops the rest.

## 4. On hold: no forced clocks (Ryan, 23 Dec)

Ryan does not want a forced clock: he dithers and explores. So the blind gate and the played cases above have not run, and nothing here merges. #288
redesigns what moves the plot. These are the counts and the sketch it asked for.

### What filled the 38 foe clocks

**What moved them in code** (`causes.fsx`). Of 148 steps, pages passing moved 107 and the "stuck" nudge 41; no long rest moved one. The last step came by pages in 28 and by
the nudge in 10. Nothing the party does can move a clock forward: it can only set its wait back.

**What the party had done** (`causes.tsv`: two fresh readers, blind to each other, over every page from 4 before the clock was written to its fill; they agree on 35 of 38):

| | Both readers | Plotter's own clocks (25) | Arc fronts (13) |
|---|---|---|---|
| The party did something that would draw this foe | 19 | 12 | 7 |
| The party was told of the threat and left it | 0 | 0 | 0 |
| Only time passed | 16 | 12 | 4 |
| The readers differ (one says an act, one says time) | 3 | 1 | 2 |

So half the foes were earned, but by chance: the clock would have filled the same way without the act. No page ever told the party of the threat in a way it could act on.
In the 19, both readers put the first act after the clock was written in 11 and before it in 5; they differ on 3. These are stories by player bots, some of them written to
be chaotic, so a careful player may stir up fewer. Several clocks come from one story and are not independent.

### The rule: a foe comes only after the party has stirred it up

- A clock whose `Comes` is a foe does not move by pages, a rest or the nudge.
- After each page, the plot step asks about such a clock what it now asks for "hindered", in the same closed yes/no form: did the party do something on this page that would draw this foe?
  Only a sure yes in both orders counts. Code then brings the foe by section 1's rules: a warning, a page to answer, and the strike only if it is not answered.
- Without an act, nothing comes, however many pages pass.

**What it would do to the 38**, if the question read the pages as the readers did: 16 would never come, 19 could, and 3 are open. Asked only about pages after the clock was written, it would bring 11,
and up to 3 more; the 5 stirred before it was written would need the plotter to say so as it writes. The question itself is not built or measured, and #286's question at the fill
found only 7 of 15 foes, so it would need its own sets.

### Foes that wait at a place

The later direction for #288 (events that wait at a place and unfold when the party arrives) needs less than the rule above. The party's arrival is a fact code already has, so no question is asked. A foe that
was stirred up could be a second cause later, if play shows it is missed.

| Part of this branch | Carries over? |
|---|---|
| `Arrival`: the plotter names the foe as a closed choice, with stat blocks fair to this party; the schema and the check | Yes. It moves from the clock to the waiting event, beside a place. |
| The checks as it comes: Hostile, free, alive, known, not of the cast, fair to the party now | Yes, judged on arrival. "Known to the players" must go: someone waiting is new to them. |
| Warning, a page to answer, strike; a new foe made only once a page has shown it (#286) | Yes, unchanged. The first page at the place is the warning. |
| `Dangers.arriving` (a clock filled just now) and "near enough" (this place or the next) | No. Replaced by "the party has arrived where the foe waits". |
| The plotter's wording and its tuning | In part. Naming a foe is the same task; "comes with the last step" is not. It needs a new blind run. |
| Sets and marks | Marks 2, 3 and 5 to 10 in shape. The 40 situations can be used again. The 17 played cases need new starts, one step from the place. |

## 5. What #288 should take over

Decided 23 Dec: a foe waits at a place first; the "stirred up" rule comes only if play shows it is missed. Nothing below has met the model yet, except what #286 already
measured, and the plotter's choice, which failed (section 6). The tests pass on v2 with #286 (29399a0b). Take these pieces by hand rather than merging the branch, which still carries the clock trigger.

**Take as they are**

| File | What | For |
|---|---|---|
| `Core/Ids.fs` | `FoeKind` | the key of a stat block, so the schema can offer only fair ones |
| `Core/World.fs` | `Newcomer` | a foe the story does not have yet: name, look, kind |
| `Core/Dangers.fs` | `kinds` | the stat blocks fair to this party, one alone |
| `Engine/Schema.fs` | `Ids.FoeKinds`, its case in `idEnum`, and its line in `plotIds` | the enum the plotter picks from |
| `Engine/Steps/ArcStep.fs` | `codeMade` | one way for code to make things between pages (it replaced two copies) |
| `Engine/Steps/DangerStep.fs` | `made`, `shown` | makes the new foe; asks only "does the page show them threatening?" for a foe code brought |
| `Core/PlayersView.fs` | `warnedOf`, used in `unrevealed` | a foe a page has warned of is known to the players |

**Take and change**

| File | What | Change |
|---|---|---|
| `Core/World.fs` | `DangerStage.Coming` | keep it for "the next page must show the foe, three tries at most". Its `threat` is the event's own line, not a clock's last step |
| `Core/Dangers.fs` | `mayCome`, `live`, `foeOf`, `coming`, `question`, and the `Coming` cases of `after` | they serve `Coming`, whatever starts it. If the party leaves the place, a waiting foe should go back to waiting; today `Coming` follows the party |
| `Core/Dangers.fs` | `arrival` | keep its checks (able, not of the cast, fair beside the foes here now); drop `isNear`, `written` and the "known to the players" check |
| `Engine/Steps/DangerStep.fs` | `step` | keep its order: judge the danger in play, make its foe, then look for a new one. Call the new trigger where it calls `arriving` |
| `Engine/Prompts/NotebookPrompts.fs` | `dangerLines`, the `Coming` line | it says the foe "comes at them ... whatever they are doing". One that waits is found there |
| `Core/Notebook.fs` | `arrivalOf` | keep only the tidying of a new foe's name and look |
| `Engine/Prompts/NotebookPrompts.fs` | the `NewFoe` sentences of `plotter` | keep the advice on name, look and kind, and ask for them only when it is already settled that a foe waits there |

**Leave behind:** `Arrival` and `NoFoe` (the choice that failed), `ProgressClock.Comes` and `Plot.Clock.Comes`, `Dangers.arriving`, `written`, `SavedStart.Comes` in `Eval/Runner.fs`, and the 17 played cases (`evals/scenarios/clocks/`).

**Tests to copy:** the `Coming` cases in `DangersTests.fs` and `DangerStepTests.fs`, and the `Comes` cases in `NotebookTests.fs`, `NotebookStepTests.fs` and `NotebookPromptTests.fs`.

**Two things to settle**

- #286 lets a danger go when a long rest ends on the page. For a foe that waits, that should send it back to waiting, not end it.
- `mayBegin` holds back a danger for three pages after a fight, and in a safe place. A party that walks in on a waiting foe then would find nobody: the event should wait until it may begin.

The 40 tuning situations (`evals/clocks/tune-saved.json`) are free to use. The blind files (`blind-*.json`) have not been read or run, so they are still blind.

## 6. The tuning's result: naming fails (23 Dec)

40 saved pages, one plan each, in eval mode. Runs `20261223-133006-315-tune-head`, `-133244-315-tune-base`, `-133601-315-tune-first`, `-133924-315-tune-kinds` and
`-134247-315-tune-first+kinds`.

| Arm | Clocks | `NewFoe` | `Someone` | `Nobody` |
|---|---|---|---|---|
| as written | 40 | 40 | 0 | 0 |
| who comes, asked before the steps | 40 | 40 | 0 | 0 |
| the kinds listed in the request | 40 | 40 | 0 | 0 |
| both | 40 | 40 | 0 | 0 |

- **It does not choose.** All 160 clocks name a new foe. The schema did offer the other two cases. By my own reading, at least 11 of the 40 in the first arm are not creatures but sea, storm or
  falling rock ("a wall of grey, churning seawater"), given the stat block of a noble, a skeleton or a commoner. Mark 2 allows 1 in 25, so it cannot pass, and no reader was needed.
- **It never used the story's own people**, though 11 of the 40 pages have a living Hostile one present.
- **Asking first or listing the kinds changes nothing** in this. Why the model does it is not known: no arm had the cases in another order, or asked for the choice apart from the plan.
- **The rest of the plan looks the same as head's** (`plans.fsx`: secrets, clues, steps, scene, no failed plan). It takes 0.4 to 1.1 s longer (medians).

**The reworded question at the fill** (`onway.fsx`, on #286's two used sets; right = foe clocks found, wrong = others called a foe). The marks' shape is 12 of 15 and 1 of 25.

| Wording | Tuning set, at 0.95 | Used gate set, at 0.95 |
|---|---|---|
| coming, the last two steps | 21 of 38, wrong 8 of 55 | 7 of 15, wrong 0 of 25 |
| coming, every step | 24 of 38, wrong 28 of 55 | 15 of 15, wrong 2 of 25 |
| to be met soon | 33 of 38, wrong 30 of 55 | 15 of 15, wrong 6 of 25 |

At 0.5 and 0.8 no wording meets both marks on either set. So neither way works, and with the clock trigger gone neither is worth more tuning.

**For #288:** do not let the plotter say in one choice whether a foe waits and who it is. Settle that it is a foe first, in code (a kind of event that is always a foe) or by a yes/no question of its
own, and only then ask for the `Newcomer`. If one of the story's own enemies could wait there, let code offer them: the plotter never did. The kind also needs checking: wolves and bandits got a fitting one, but a
"noble" was the sea.
