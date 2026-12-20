# The revealed look (#243)

Written 19 Dec; revised the same day after the coordinator's review of 6405ee1. Follows #238 (`Core.PlayersView`) and
#239 (what the Narrator sees).

## 1. The problem

Since #238, what the DM's arc makes (the opening's people, and what `ArcStep.siteRoutes` sites in the plot step) is
made with a plain public look, so its secret role cannot leak: a person's `Visual` and `Description` are
`PlayersView.publicLook` ("an ordinary-looking person in everyday clothes"), a place's are its name, a thing's
`Description` is its name. Nothing ever replaced it. The book, the portrait and the picture kept the placeholder after
a page named the person.

## 2. The design

Structural: Core decides what gets a look and when, keeps or refuses each look, and builds one itself when the model
keeps failing. The model writes only the look text, and is never told the role.

1. **When: once a page names it** (`PlayersView.plain`): what the arc made (`arcMade`), not `unrevealed` (a page's
   words named it, the party went there, or it is in the party's hands), still wearing its plain look, not dead or
   destroyed. Never before: a look written blind would have only the name to go on and could contradict the role ("an
   old blind beggar" drawn as "a tall young man with a sword"), then stay frozen.
2. **What the writer reads** (`PlayersView.lookAsk`, `LookPrompts.user`): the world's genre and tone, the kind (a
   `CastKind`), the name, and the words of the newest 2 pages that named it (each page's narration, summary, shot and
   table answers that name it). Nothing of the cast entry's role or aim, nor a person's Concept, and nothing guessed
   from them. A new agent, `describer` (temperature 0.7), with its own instructions: what the eye sees, keep to the
   story's words, no thoughts, aims, secrets or history. Its schema is `{ Look: string }`.
3. **Core keeps or refuses** (`PlayersView.lookWritten`): refused if blank, only its name or the plain look (either
   would leave it plain and asked again forever), already written, or if it uses a word of its secret lines (the roles
   and aims of the cast entries bound to it, and a person's Concept). The guard compares telling stems: words of five
   letters or more, not a stopword ("their", "under"), cut by a short list of endings ("smuggled", "smuggler",
   "smuggles" share "smuggl"; "lighthouse" never matches "light"). A stem the name or the pages' words hold is the
   players' and allowed. It is a second line: the writer never sees the role, so it can only coincide.
4. **Refusals, and Core's own look** (`PlayersView.lookJobs`): a refused or failed look is recorded as `LookRefused`
   (it changes nothing in the world). Jobs are ordered by fewest refusals, then by the order made, and at most 4 are
   asked a step, so a few that keep failing never hold the rest back. After 3 refusals Core builds the look itself, with
   no call and outside the cap: the newest sentence of the pages that names it, which the players have read.
5. **The event**: `LookWritten(target, visual, description)`, only in a page's `Arced`. A person's and a place's
   `Visual` becomes the look, and its `Description` too while that is still the plain one (a description a page wrote
   since stays). A thing's `Description` becomes the look. `Visual` stays frozen otherwise; this is its one exception,
   once.

### Where in the plot step

Last (`PlotStep.plotStepWithin`, `LookStep.write`): after the plan, so looks never take its time, with their own
deadline (45 s) linked to the caller's (Plots.deadline, 3 minutes). A call the deadline stops is a refusal. Never after
a round page. Looks are kept apart from the notebook: they are `PlotStep.Looks` and `LookProblems`, not `Arc` and
`Problem`, so a step that only wrote looks is not a notebook change (`Notebook` stays None), and the eval's plot-step
counts and "NO PLOT" lines do not move because of them. They are logged on their own line ("LOOK:" in the runner, "the
look writer:" on the server). Stored, they go after the arc's events in the step's notebook.jsonl line; a step with
looks and no notebook change records the notebook as it stands, since the line needs one.

Not in the turn's pipeline: the turn and its cassettes stay as they are (a cassette miss is an exception, and the
opening's arc draft is recorded in both `compass` and `skirmish`).

**The cost.** The page that first names something is written and drawn with the plain look: the Narrator sees the plain
description, and the page's first picture sits the plain portrait. Every later page, and a redraw of that page, use the
written look.

### Portraits and pictures

`Portraits.looksOf` folds each page in two parts: its own events and asides (what its first picture is drawn after),
then the DM's step (`Arced`, `Plotted`). A look written in page N's step is a new look on page N, so its portrait is a
file of its own (`portraits/<id>/<hash>.png`) and the plain portrait drawn for page N's first picture is never taken for
it. A redraw of page N uses the look from page N's step. No existing story changes: before #243 nothing in `Arced`
changed an existing character's look. A place's `Visual` is a picture's setting line.

## 3. The first live check (20 Dec, run `20261220-102757-243-looks`)

Build 073f931, `run dev --seeds 1` (8 stories, 13 pages each, play mode), every look read by hand beside its secret lines
with `spikes/revealed-look-243/looks.fsx` (output kept beside the run as `looks.txt`). TurnFailures 0, no NO PLOT line.
(An earlier start, `20261220-102427-243-looks`, stopped after its header line and holds nothing.)

| | People | Places | Things |
|---|---|---|---|
| Named and plain at some point | 3 | 4 | 0 |
| Written by the model | 3 | 1 | 0 |
| Refused by the word guard | 0 | 9 (3 places, 3 each) | 0 |
| Built by Core after 3 refusals | 0 | 2 | 0 |
| Still plain at the end | 0 | 1 (The Descent Stairs: found by going, no naming sentence) | 0 |
| Looks that hint at the role | 0 | 0 | 0 |

(The opening's people in compass-shore and compass-trouble were written after page 0; compass-woods' Elder Varick after
page 10.) People: every look keeps to the page's words. Silas, "a frantic smuggler", is "a man in soaked, commoner's
clothing"; Elder Varick's "milky" gaze and "weathered" hands are the page's words, so the guard let them through.

Two faults, both on places:
1. **The word guard refuses only false positives.** All 9 refusals are appearance words: a place's role line mostly says
   what it looks like ("A narrow, damp passage...": narrow, passage; "a district of stalls and narrow alleys": stalls,
   narrow; the stairs: staircase, stone, winding). None was a secret, and nothing flowed from the role: the writer never
   saw it. It found no true leak in this run.
2. **Core's built look is not a look.** The newest sentence naming the place was an action line ("It was a dark, silent
   shape gliding toward the Alley of Sighs...") and a picture's shot ("A low-angle shot from the water's surface...").
   For a place that becomes the picture's setting line.

Minor: The Salted Eel's look carries the scene's props (a ledger in a puddle), not only the place.

## 4. What is not done
- Sex and people as constrained fields on the cast entry (the review's choice over guessing them from the role): not
  done. It changes the arc writer's spine and detail schemas and so needs both cassettes re-recorded (GPU). With looks
  written only after a page names the thing, the page's words already carry what the players saw.
- Pre-existing, from #238 (not changed here): `Illustrate.lead` reads a person's sex and people from `Visual`, then from
  `Concept`. For an arc-made person the Concept is the secret role, so a portrait or picture prompt (served as
  `ImagePrompt`) can carry "goblin" from "a goblin spy posing as a halfling pedlar" while the look says neither.
- The People tab shows a person as last seen with the party (`Bestiary`): a look written after the party parted from
  them shows when they are next seen.
- Story eval runs (`Runner`, `PlotStep.plotter`) make the look calls: story runs across this change differ (DECISIONS),
  and the plot step's time grows by one call per look.
- The fake engine has no arc, so the e2e run does not exercise this.

## 5. Tests

- Core (`RevealedLookTests`): nothing is written before a page names it; the dead and destroyed are left out;
  refusals send it to the back, more than four stuck never starve the rest, and after three Core builds the look from
  the page's sentence; what the writer reads; the guard both ways (the role's words, other forms and the disguise's true
  people refused; stopwords, read words, short words and "light" against "lighthouse" allowed); the event for a person,
  a place and a thing; a page's description kept; the refusals (blank, only the name, the plain look, written, quest).
- Engine (`ArcStepTests`, "revealed look step", fake writer): no look before a page names them, then looks for Netta and
  the ledger from the naming page's words, no secret in any prompt, the Narrator sees the look; a disguise and an aim
  never reach the prompt; a refusal is `LookRefused` and a look problem, not the plotter's, and the next step asks again;
  looks alone leave the notebook and the arc's events as without them; no looks after a round page; a writer past the
  deadline is a refusal; a look with the ledger's role words is refused; a look from page 0's step is page 0's second
  portrait, and a redraw of page 0 uses it.
- Server (`PlayersViewTests`): once a page names her, the People tab shows the look, and the JSON holds neither the
  plain look nor the role.
