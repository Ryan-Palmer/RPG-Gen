# The clocks go alone (#339)

24 December 2026, on v2 `303ad7d7`. #335 and #336 are in the Backlog, so this asks what can go without them. No code is
written for it yet. It replaces the page of the same name on `claude/clocks-go-339`.

**Answer: the clocks can go alone. The pushes and the beats cannot.**

## 1. What still counts pages

64 different saved stories with an arc and 20 or more turn pages, 2,324 turn pages, played by bots
(`spikes/clocks-339/pushes.fsx`; the same story saved in several runs is counted once).

| What | How often | If it simply went | Verdict |
|---|---|---|---|
| A clock steps every 2, 3 or 5 pages ("MEANWHILE, away from the party") | told on 15.9% of pages | the villain's plan stays where it is | **goes** |
| The stall nudge: two stuck pages bring a complication | 6.0%, with the late push | a party that waits is left to wait | **goes** |
| "Did the party set this plan back?" | asked for each running clock, each page | nothing: it only delays a step | **goes** |
| The reviser is asked because a front filled | 21 stories | nothing: no front fills | **goes** |
| "This scene has run N pages. Let this page bring it to one of its endings" | told on 54% | scenes end only when their question is answered | **goes** (agreed 23 December; changes a prompt) |
| An opened beat comes to the party after 4 pages; the aim after 16 idle pages | 45 of 64 stories | **acts could never end** | section 3 |
| After 8 idle pages the aim's clues can turn up anywhere, and the reviser is asked | reviser: 18 stories | a lost pointer | with the pushes |
| "Bring back" someone, every 8th page | 5.9% | old faces return less | stays for now (agreed) |

A long rest already moves nothing (#338). What people want ("WHAT THEY WANT") stays: it needs a clock that has not
ended, and now none ends except by its owner's death. The plotter still writes a plan with steps, which then waits.

## 2. The clocks: what I would build

Only deletions, in three commits:

1. **The clocks**: `tick`, `fullest`, the nudge, `hindered`, the hinder question, `World.waitingFront`, the
   front-filled trigger. The same deletion on the older branch was about 160 lines of app code and 260 of tests. Kept:
   the event and note types, for old stories; `Complication`, which the late push still writes; #348's notes that wait
   through a journey; #389's pages outside the plot.
2. **The eval runner** records a plot step that changed nothing, as the server does. On its own, because
   `MissingPlotSteps` counts it.
3. **The scene line** and `sceneLong`. A prompt change, so the cassettes are recorded again if they no longer replay.

**Marks without a model**

| Mark | Bar |
|---|---|
| 90 saved stories go on for 18 quiet pages (`goon.fsx`): stories where a clock moves | 0 (unchanged v2: **80**) |
| The same pages: beats opened, pushed and reached, with their page numbers | the same as unchanged v2, line for line (it pushes a beat in 53 of the 90, and two runs of it agree exactly). For the proof, all 1,663 different stories with an arc or a clock |
| Every saved story that loads today folds to the same worlds (`folds.fsx`) | all (3,642; 19 files do not load today) |

The second mark is the one for "can acts still end": it is exact. A played run cannot show it, because an act ended on
only 3 of the 2,324 pages.

**Result (24 December, tips `4bc5ac06` to `54efb74c` on v2 `303ad7d7`): all three pass.** No clock moves in 1,677 stories
(unchanged v2: 1,464 of 1,663). The beats of all 1,663 stories of the baseline are the same, line for line (2,134 lines,
1,110 stories with a push). All 3,661 saved stories fold as before; the same 19 cannot be read. The cassettes replay as
they are, so none is recorded again.

**Marks for one run**: the long set's three openings, 15 pages each, a player who acts (`run long --turns 15`). Four arms:
head twice, the clocks gone, and the clocks and the scene line gone. 180 pages. Two readers who do not know which is
which (`spikes/clocks-339/reader.md`, frozen before the run). The gap is the difference between the two head runs, and at least 5 points.

| Mark, for each new arm | Bar |
|---|---|
| Failed turns, broken rules, missing plot steps | 0 |
| Pages that answer the player's action and where something comes of it (both readers) | below the worse head run by no more than the gap |
| Reported, not marks: `StuckPages`, `Stalls`, scenes answered, beats reached, seconds for a plot step | |

- **If only the arm without the scene line fails,** the line stays and the clocks still go.
- **Not judged: a player who only waits** (the passive set). Its stuck pages will rise, and that is the point: a party that
  waits is left to wait. In December they were 26 to 31% with no notebook and 4 to 6% with it, and the nudge was built on
  that count.

**GPU: about 45 minutes** (15 s a page, from #336's second run; less if two arms run side by side), and about 5 for the
cassettes, which is a guess.

**Result of the run (25 December, v2 `76b83b9a`; runs `20261225-000030-339-head-a`, `20261225-010943-339-head-b`,
`20261225-010643-339-clocks`, `20261225-003928-339-both`): the clocks' arm misses the readers' mark, so the marks as frozen are not all met.**
Failed turns, broken rules, missing plot steps: 0 in both new arms.

| Pages with yes to both | head a | head b | floor | clocks gone | clocks and scene line gone |
|---|---|---|---|---|---|
| Reader one | 80.0 (36 of 45) | 75.0 (33 of 44) | 70.0 | **68.3 (28 of 41): fails** | 76.7 (33 of 43) |
| Reader two | 82.2 (37 of 45) | 75.0 (33 of 44) | 67.8 | 68.3 (28 of 41) | 76.7 (33 of 43) |
| Reported: stuck pages | 7 of 45 | 7 of 44 | | 6 of 41 | **16 of 43** |
| Reported: scenes answered; beats opened, reached | 9; 4, 1 | 2; 3, 1 | | 6; 3, 0 | 7; 1, 0 |

- The failure is one page for one reader. The rule written before the run covered only the other order (the arm without the scene line
  fails alone), so it does not say what to do now.
- **The run was too small for its bar**, which is a fault of the design: with about 43 pages an arm's share moves by 6 or 7 points by
  chance, and the gap was 5 to 7. It can neither show harm nor rule it out. The same goes for the pass of the other arm.
- **Looked at after the result, so a hint and no proof:** on head, 15 of 19 pages right after a clock moved or a nudge came had yes to
  both, and 54 of 70 other pages. In every arm most of the empty pages are ones where every check failed (#500).
- The stuck pages of the arm without the scene line were not a mark, but they are more than twice head's. A second run should
  make them one.

**The second run: marks frozen on 25 December, before its builds and pages.** The first run's miss stands, and its pages are not counted
here. The scene line is back in the prompt; only the clocks are gone. Both arms are on v2 `80a0ee99`, so both have #393. Head and clocks gone,
the long set's three openings, seeds 2, 3 and 4, 15 pages: 9 stories and about 135 pages an arm. The same brief for two fresh readers (`reader.md`; the score and
gap at its foot are replaced by these). An arm's jobs are counted as one.

| Mark, for the arm without clocks | Bar | An equally good build fails | A worse build fails |
|---|---|---|---|
| Failed turns, broken rules, missing plot steps | 0 | | |
| Yes to both, each reader | at most 8 points below head | about 6 in 100 | 15 points worse: about 91 in 100 |
| Stuck pages | at most 10 points above head | about 4 in 100 | 20 points worse: about 96 in 100 |

- **How the chances were found:** pages of one story are alike, so the story is what is counted. Between stories of one opening the readers' score
  spreads by 11 points (12 stories of the first run) and stuck pages by 12 (78 saved long stories since 15 December). For two arms of 9 stories
  the difference then spreads by 5.1 and 5.7 points. An equally good build fails something about 1 time in 10. The test cannot see a build that is
  worse by less than about 8 points.
- **All marks pass: the clocks go. Any mark fails: they stay, and #339 is parked.** No third run with these marks.
- Reported only: scenes answered, beats reached, stalls, plot step seconds.

**Result of the second run (25 December, runs `20261225-034614-339b-head-s2`, `-035938-339b-head-s3`, `-040813-339b-head-s4`,
`-034812-339b-clocks-s2`, `-035703-339b-clocks-s3`, `-041147-339b-clocks-s4`): all marks pass, so the clocks go.**

| Mark | Head | Clocks gone | Bar |
|---|---|---|---|
| Failed turns, broken rules, missing plot steps | 0, 0, 2 | 0, 0, 0 | 0 |
| Yes to both, reader one | 79.1 (91 of 115) | 85.0 (102 of 120) | 71.1 or more |
| Yes to both, reader two | 80.0 (92 of 115) | 85.0 (102 of 120) | 72.0 or more |
| Stuck pages | 7.0 (8 of 115) | 5.0 (6 of 120) | 17.0 or less |
| Reported: scenes answered; beats opened, reached; stalls | 24; 7, 2; 0 | 16; 7, 2; 0 | |

- 235 pages, not about 270: fights' round pages are not judged. The arms are 5 and 6 points apart in favour of no clocks, which is within chance: it shows that
  nothing was lost by more than about 8 points, not that the pages got better.
- **"Missing plot steps, 2 against 0" is a difference of the harness, not of the build** (corrected 25 December). Only the arm without clocks
  had the changed line in `Runner.fs` (section 2, commit 2). Head's 2 are steps that ran and changed nothing. In the new arm the count could not be
  anything but 0, because that line recorded a failed step too; so this mark could not fail, in either run. What stands in its place is the
  log: a step that failed writes `NO PLOT` there, in every build, and none of the ten logs of the two runs has one. The other marks do not read it.
- Fewer scenes were answered without the clocks (16 against 24). It was not a mark, and in the first run the arms ran from 2 to 9. To watch when Ryan plays.
- The first run's miss stands beside this. The two runs are not pooled.

## 3. The pushes: not without a rule in their place

- **In the code:** a beat's line is due only when everybody and everything it needs that is in the world is with the
  party, or when it was pushed. On v2 nothing else brings them together (that was #335). A turning point whose person is
  in another place than its own then never comes unless a page happens to bring them together, and only a turning point
  ends an act.
- **In the stories** (`spikes/clocks-339/acts.fsx`): 7 turning points opened, and 2 were due at some page with no push.
  3 acts ended, all after their turning point was pushed. That is few, and a push after 4 pages hides what would have
  come by itself. Of the 88 node beats that opened, 44 were due with no push.

**What it needs, one of these:**

| | Rule | Gain | Cost |
|---|---|---|---|
| A | An opened beat is due at once, wherever the party is, outside a safe place. It opens only by clues the party found | no page count left; `drift`, `comesHome`, `Pushed` go; no dependence on Core's place | the story's turn can come away from its place, up to 4 pages sooner than now. 12 of 88 node beats and 1 of 7 turning points opened without clues, and would not |
| B | It waits at its place (#335) | what `player-paced.md` wants | blocked: Core's place is often wrong (#435) |
| C | Leave the pushes | nothing breaks | a count of pages still moves the story in most stories |

**Decided (Ryan, 24 December): not A.** "No we should go to the place where the act happens, as in most games." So C for now:
the pushes stay until the turn can start at its place. Ways to do that without trusting Core's place are in
`act-endings.md` (branch `claude/events-336-record`): a "Go in" button at the place, and the map's "Set out".

## 4. The beats, routes and clues: not yet

They are the only pointer to the turning point, and the only key that opens it. #337's belief replaces the pointer and
#335 the key.

## 5. A correction

The first `goon.fsx` (23 December) had no arc writer in its fake, so the arc's part of the plot step never ran. Its "no
beat is pushed" showed nothing. The check now runs that part, and finds the pushes on unchanged v2. `claude/clocks-go-339`
deletes the pushes too, so it must not land without #335.

## 6. What is left after #469 (27 December, no model)

#469 kept the beats and gave them a place: an act's event **is** a beat, its lead tells the way there, and its routes are the finds. So sections 3 and 4
are answered for every event that has a place: it is never pushed.

**What the ticket asked for**

| | Now |
|---|---|
| No front moves by a count of pages or a long rest; no stall nudge | done (section 2, #338) |
| The old beats and routes go | **not wanted any more**: #469 and side jobs are built on them |
| The pushes go | done for an event with a place. **Still needed for one without:** nothing else brings it to the party |
| Old stories still replay | yes (below) |

**The pushes in play** (`spikes/clocks-339/after-469.fsx`, 42 saved stories with an arc and 865 pages, from runs after #469 landed): 18 of 216 events of the acts
written out have no place in the world, and 1 push came, for one of those. Side jobs can still be pushed too; none was. So the push is live code and stays. **#551** (acts 2 and 3 ask for a place too) is what
would make it needless; then `comesHome`, `Pushed` and the drift push can be looked at again.

**Taken out:** the fields that only the ticking read: `Every` and `Waited` of a clock, `Pace` and `TimeBound` of a front, and `pagesPerStep`.

**Kept on purpose, for the logs of older stories:** the notes `Meanwhile` and `Complication None`, the cause `FrontFilled`, `Filled` and its words in the plotter's notebook
and on the DM screen, the `hindercheck` stage (it hides that question behind the spoiler toggle), and the eval's clock counts (`rescore`).

**Words that say what is no longer so, not touched** (a prompt change needs a run): the plotter is told that a clock "moves on by itself" and is asked for its steps and pace. Of that
answer play uses only what the owner wants. In a new story the front is always "far from its end". The push's note still says that "the scene has stalled".
