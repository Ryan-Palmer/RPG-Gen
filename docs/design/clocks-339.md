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
| 11 | "This scene has run N pages. Let this page bring it to one of its endings" | `NotebookPrompts.notebookNote`, `sceneLong` = 6 | **told on 56%** | no | scenes closing by themselves | **ask Ryan**; I would delete it |
| 12 | "Bring back" someone, every 8th turn page | `StoryArc.callback` | 5.5% | camp visitors, partly | old faces turning up unasked | **ask Ryan**; I would delete it |
| 13 | A secret's clues can turn up anywhere after 6 pages out of reach | `Notebook.stranded` | 0 | no | a secret nobody can finish | keep: it only makes a clue findable, and a clue is still given only when earned |
| 14 | A danger strikes the page after its warning | `Dangers.fs` | | no | | keep: it answers a hostile foe who stands there, and Ryan approved it |
| 15 | The reviser when an act ends, a needed person dies, or a front's owner dies | `StoryArc.trigger` | rare | no | | keep: real causes |
| 16 | A front's name, owner, wants and steps | `Front` | | no | | keep: a later slice can move it for a real cause |

Not a push, so left alone: the chronicle's and chapters' page counts, promises (they lapse by death or loss, never by time).

## 2. Side jobs (#272, #334)

Jobs are drafted as beats with routes and clues, on the same code as row 9. Ryan, 22 December: "Keep my sketch". On 23
December he approved that beats and routes go. While jobs keep them, the shared code (`Thread`, `sideAim`, `nextTurn`,
`feed`, `withRoutes`) must stay for the jobs, and only the main story's use of it goes. The pushes (rows 4 and 5) go for
jobs too: #334 says "No forced clocks".

## 3. Old stories

Every step is recorded as an event or a notebook on its page, so replay runs none of the code above. The event cases, their
folds and the record types stay (`BeatPushed`, `Drift`, `Complication`, `ProgressClock`, ...). An old story that goes on
keeps its clocks where they stand.
