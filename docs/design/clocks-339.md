# The clocks and beats go (#339)

23 December 2026. Slice 4 of `player-paced.md`. It stands on #336's tip (`2e73e215`, which holds #335) and lands after it.

## 1. Everything that counts pages or pushes the party

Counts: `spikes/clocks-339/pushes.fsx`, saved eval stories with an arc and 20 or more turn pages (73 stories, 2,659 turn
pages). They were played before #335, by bots. "Told" means it was in the note the page was written from.

| # | What | Where | How often | Slice 1 replaces it? | Lost with it | Verdict |
|---|---|---|---|---|---|---|
| 1 | A clock steps every 2, 3 or 5 pages | `Notebook.advance` | told on 15% of pages | no | the villain's plan moving by itself | **go** |
| 2 | A long rest steps every clock | `Notebook.advance` | bots hardly rest | no | the same | **go** (#338 has done it) |
| 3 | The stall nudge: two stuck pages bring a complication | `Notebook.advance`, `Pacing.stuckRun` | with 4: 7% | events wait at places | help for a player who is stuck; a dithering one is not | **go** |
| 4 | Drift: after 8 pages the aim's clues can turn up anywhere; after 16 its beat is put in front of the party | `StoryArc.drift`, `ArcStep.after` | pushes 2.4%, with 5 | yes, the turning point waits at its place | | **go** |
| 5 | An opened beat comes to the party after 4 pages | `StoryArc.comesHome`, `openWait` | in 4 | yes | | **go** |
| 6 | The reviser is asked because of drift, or because a front filled | `StoryArc.trigger` | 1.4% and 0.8% | nothing drifts or fills now | | **go** |
| 7 | "Did the party set this plan back?" | `PlotStep`, hinder question | every turn page with a clock | it only delays a step | one or two model calls a page saved | **go** |
| 8 | The plotter writes new clocks | `Notebook.needs`, plotter prompt | when none runs | no | plans that never move | go, **prompt** |
| 9 | Node beats, routes, their clues and "the story's next turn" | arc prompts, `mainAim`, `feed`, `toOpen` | next turn told on 42% | the turning point and events, by place | clues that point to the turning point: #337's belief takes over | go after #337, **prompt** |
| 10 | "Let the scene give the party a reason to go there", "Let the scene move toward the story's direction" | `ArcPrompts.plotLines` | plotter calls | #337's journal line | | go, **prompt** |
| 11 | "This scene has run N pages. Let this page bring it to one of its endings" | `NotebookPrompts.notebookNote`, `sceneLong` = 6 | **told on 56%** | no | scenes closing by themselves | go, **prompt** (the coordinator's call, 23 Dec; Ryan was told and did not object) |
| 12 | "Bring back" someone, every 8th turn page | `StoryArc.callback` | 5.5% | camp visitors, partly | old faces turning up unasked | keep for now (the same call) |
| 13 | A secret's clues can turn up anywhere after 6 pages out of reach | `Notebook.stranded` | 0 | no | a secret nobody can finish | keep: it only makes a clue findable, and a clue is still given only when earned |
| 14 | A danger strikes the page after its warning | `Dangers.fs` | | no | | keep: it answers a hostile foe who stands there, and Ryan approved it |
| 15 | The reviser when an act ends, a needed person dies, or a front's owner dies | `StoryArc.trigger` | rare | no | | keep: real causes |
| 16 | A front's name, owner, wants and steps | `Front` | | no | | keep: a later slice can move it for a real cause |

Not a push, so left alone: the chronicle's and chapters' page counts, promises (they lapse by death or loss, never by time).

## 2. Side jobs (#272, #334)

Ryan said yes to `jobs.md` (#272's branch) on 23 December: a job is a few facts of the world, with no beats, routes, clues or
serving. #272 removes the jobs' use of the shared code (`Thread`, `serving`, `serves`, `sideAim`, the job draft). This
issue removes the main story's use (row 9) after #337. The one who lands second deletes what then has no caller. The
pushes (rows 4 and 5) are gone for jobs too: #334 says "No forced clocks".

## 3. Old stories

Every step is recorded as an event or a notebook on its page, so replay runs none of the code above. The event cases, their
folds and the record types stay (`BeatPushed`, `Drift`, `Complication`, `ProgressClock`, ...). An old story that goes on
keeps its clocks where they stand.

## 4. State

Done, no prompt changed: rows 1 to 7. Offline proof, no model:

| Check | Result |
|---|---|
| `folds.fsx`: a hash of the world after every page, before and after the deletions | 3,059 saved stories, all the same (15 files could not be read before either) |
| `goon.fsx`: 12 quiet pages added to each, the real plot step after every page, a fake model that says NO to all, then YES | 3,042 stories go on (953 with an arc, 1,318 with a clock still running): no clock moves, no beat is pushed, no invariant breaks. The other 17 are saved without their opening page |
| `compass` and `skirmish` cassettes | replay unchanged |
| Full gate at `db1dcf5b` | build, four test projects and Fantomas pass; browser tests 144 of 146. The other two ran out of time with five gates side by side, and pass 3 times out of 3 on their own |

`goon.fsx` leaves the arc's writer and the plotter out, so a reviser's or plotter's answer on an old story is not covered.

Until row 8 goes, the plotter still writes a clock when none runs, and the clock never moves.

To do, each in its own commit, behind frozen marks: rows 8, 10 and 11; row 9 after #337.
