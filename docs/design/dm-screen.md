# The DM screen (#212)

A tab in the storybook that shows what the engine did on each page: the events, the dice, the ops and what the rules
did with them, and each stage's model call with its time, its odds and a link to its trace. It is for curiosity and for
diagnosis, like Holly's monitor (`I:\Repos\Holly\app\monitor.py`). It is **read-only**: it never changes the story.

## What it shows, per page

| Item | Words on the screen | Source |
|---|---|---|
| What the player wrote | the input | `Page.Input` |
| Actions | what each actor does, then what the rules are asked, in plain words (`DmScreen.actionWords`, #363) | `Page.Actions` |
| Dice | one line per roll, as the Resolver reads them | `Page.Rolls` through `Prompts.rolls` |
| Refused orders | who, and the reason | `RollResult.Refused` in `Page.Rolls` |
| Ops | each op asked for (JSON, short), folded under a line that counts them (#363) | `Page.Requested` |
| Rejections | the op and every reason the rules gave; also an op left out because it takes a hero's thing nobody spoke of (#284, `LetGo`), which asks for no repair | `Page.Rejected` |
| Repair | "repaired", with the first attempt's ops and rejections | `Page.Repaired`, `FirstOps`, `FirstRejected` |
| Events | every committed event in plain words, with numbers (HP after, DCs, minutes) | `Page.Events` |
| Asides | each table question and the events its answer set | `Page.Asides` |
| Beat and summary | the Resolver's words (the players never see the beat) | `Page.Beat`, `Page.Summary` |
| Stage times | the page's own timings | `Page.Timings` |
| Model calls | stage, start, seconds, failure, question, odds, trace link | `calls.jsonl` (below), live over SSE |
| The DM's notebook | secrets, clues, clocks, scene question | `Page.Plotted` (`notebook.jsonl`), **behind a toggle** |
| The story arc (#225) | once for the story, not per page: throughline, ending question, where it is now, acts with their front and beats, cast with roles and wants | the world after the latest page (`DmScreen.arc`), **behind the same toggle** |

Side questions are asked once per option order (`Prompts.yesNoOrders`, the ruling and move orders). Each order is
its own span, so the screen shows one line per order, in the order asked: the odds in both orders sit side by side.

The events are rendered by a new Server function (`DmScreen.words`), total over `Event` with no wildcard, so a new
event case cannot be forgotten. `Prompts.facts` is not reused: it is written for the Narrator, hides numbers, skips
cases and drops repeats, which is wrong for diagnosis.

## Where each item comes from

- **The log.** Everything on `Page` (events, dice, ops, rejections, repairs, asides, timings, notebook) comes from
  `Store.load`, so an old story shows as well as the live one, and a story opened while the server was down too.
- **Model calls.** Nothing on `v2` records per-call times, odds or trace ids: they are only span tags, and the Aspire
  dashboard keeps traces in memory. The Server adds an `ActivityListener` on our source (`RPGGen`). Each turn and each
  opening runs under a root span `page`, tagged `rpggen.screen.story` and `rpggen.screen.page`; every span that stops
  under it becomes a line in the story's `calls.jsonl` (`Store.CallLine`): page number, run (the root's trace id),
  stage (the span's name), start, seconds, trace and span ids, `rpggen.question`, `rpggen.odds`, and the failure, if
  any. The picture, the reading, the chronicle and the plot step run inside the same root, so their spans are recorded
  against the page too.
- **Tear-out and fork.** `calls.jsonl` is append-only and the tear-out leaves it alone: for each page the screen keeps
  only the calls of the latest run, so a page written again shows its own calls. A fork does not copy the file: a
  forked story shows its inherited pages with no calls.
- **Trace link.** `http://127.0.0.1:18888/traces/detail/<trace id>?spanId=<span id>` (the dashboard's own route,
  `DashboardUrls.TraceDetailUrl`). The link works while the dashboard container has the trace.

## Live

The turn's and the opening's SSE stream get one new event kind, `Screen`, only when the request asks for it
(`?screen=1`, which the page adds while the DM screen tab is open). Its data is one of:

- `Called`: a call line, as each span stops (interpret, each side question in each order, resolve, repair, narrate,
  then the picture's, the chronicle's and the plot step's).
- `PageShown`: the page's screen (every row of the table but the calls and the notebook), built from the page as
  stored, before `StoryView.eventForPlayers` strips it.

The page's committed events arrive at `PageShown`, not one by one mid-turn: they are decided together at commit.
After the stream ends the tab reloads the page from the log, which brings the notebook the plot step wrote.

## Runs that left no page

A turn that fails writes no page, but its spans are recorded under the page number it was writing. The screen shows
the latest such run after the last page as its own card ("a run that left no page"), with its calls as far as they
went: the main diagnosis case. A page torn out leaves its run there too, until a later run writes that page again.

The turn's stream closes after the plot step, so the reload at its end has that page's notebook and arc; an opening's
does the same while the screen is open. A browser reload, or a return to the story, while a plot step still runs reads
the screen a page behind until it is opened again.

## Spoilers

The DM screen is the first route that sends hidden state to the browser. It stays out of `StoryView`, `getStory` and
`Bound`: the players' view is unchanged.

- The notebook is fetched only when the reader opens the toggle (`GET /api/stories/{id}/screen/notebook`); it is not
  in the page JSON and not hidden by CSS.
- The plot step's calls (`plot`, `scenecheck`, `cluecheck`, `hindercheck`) and the arc's (`arc`, `arccheck`,
  `beatcheck`, `safecheck`) name secrets in their questions: their question, odds and failure words are blanked unless
  the notebook is asked for (`?notebook=1`), and the live stream never carries them. Since #238 the rule is where a
  call runs, not its name: the plot step and the arc writer run under a span tagged `rpggen.spoiler`
  (`Telemetry.spoilerSpan`), and every call under one is recorded with `Spoiler: true` in `calls.jsonl`, so a new
  question there is blanked by default. The names cover lines recorded before #238.
- The story arc (#225) is under the same toggle and fetched only then (`GET /api/stories/{id}/screen/arc`). Its events
  read "the DM's arc changes" on the screen, with the toggle on or off.
- `NotebookUpdated` events read "the DM's notebook changes".
- The rest (hidden exits, attitudes, HP of foes, the beat) is shown: that is what the tab is for.

## Routes

- `GET /api/stories/{id}/screen[?notebook=1]`: every page's screen, oldest first, with its calls.
- `GET /api/stories/{id}/screen/notebook`: the notebook after each page that has one.
- `GET /api/stories/{id}/screen/arc`: `{ "Arc": ... }`, the arc as it stands; `{}` for a story with none. A beat's state
  is reached, lost, open (its lead earned or pushed) or not reached; an act is done, in play or to come.
- `POST /api/stories/{id}/turns?screen=1`, `POST /api/stories?screen=1`: as before, plus `Screen` events.

## The fake engine

The fake engine makes the same spans (interpret, a ruling question in both orders with canned odds, resolve, narrate)
through `Telemetry.span`, so the listener, `calls.jsonl` and the live stream run the same code as with the model, and
Playwright can test the tab without the GPU. The canned log (`tests/fixtures/silver-compass`) has rejections, repairs
and a refused order. A turn whose words say "prophecy" gives the story a fixed fake arc (`FakeEngine.arc`).

## Limits

- Calls exist only for pages the Server wrote after this change: eval runs (`RPGGen.Eval`) and older stories show none.
- The model's prompts and replies (the GenAI spans, which the issue comment asks for) are reached only through the
  trace link, while the dashboard holds the trace.
- A page's committed events arrive with `PageShown`, after the narration, not one by one at commit.
- The page asks for `Screen` events on turns only; an opening's spans are recorded and read from the log.
- Recording is a flushed append per span on the thread that ends it (a few milliseconds a span); a single writer
  could take it off the turn if that ever shows in the stage times.
- With spoilers on, an arc event still reads "the DM's arc changes": the arc card shows the state, not each change.
