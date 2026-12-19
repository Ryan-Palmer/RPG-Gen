# The revealed look (#243)

Written 19 Dec. Follows #238 (`Core.PlayersView`) and #239 (what the Narrator sees).

## 1. The problem

Since #238, what the DM's arc makes (the opening's people, and what `ArcStep.siteRoutes` sites in the plot step) is
made with a plain public look, so its secret role cannot leak: a person's `Visual` and `Description` are
`PlayersView.publicLook` ("an ordinary-looking person in everyday clothes"), a place's are its name, a thing's
`Description` is its name. Nothing ever replaced it. The book, the portrait and the picture kept the placeholder after
a page named the person.

## 2. The design

Structural, three parts: Core picks and checks, the model writes only the look text, and the writer is never told the
role.

1. **Core picks** (`PlayersView.plain`): what the arc made (`arcMade`) that still wears its plain look, at most
   `looksPerStep` (4) a step. What the players already know (not `unrevealed`) comes first, then the rest in the order
   made. A thing destroyed is skipped.
2. **The writer reads only what the players may know** (`PlayersView.lookAsk`, `LookPrompts.user`): the world's genre
   and tone, the kind ("person", "place", "thing"), the name, and the words of the newest 2 pages that named it (each
   page's narration, summary, shot and table answers that name it; none before a page has). Never the cast entry's role
   or aim, nor a person's Concept. A new agent, `describer` (temperature 0.7), with its own instructions: what the eye
   sees, keep to the story's words, no thoughts, aims, secrets or history. Its schema is `{ Look: string }`.
3. **Core keeps or refuses** (`PlayersView.lookWritten`): refused if blank, if it already has a look, or if the look
   uses a word of its secret lines (`PlayersView.leaks`: the roles and aims of the cast entries bound to it, and a
   person's Concept). A secret word is one of 5 letters or more, matched as the word or one that begins with it, unless
   the name or the pages' words already hold it (then it is the players'). The guard is a second line: the writer
   never sees the role, so it can only coincide.
4. **The event**: `LookWritten(target, visual, description)`, only in a page's `Arced`, made by Core. A person's and a
   place's `Visual` becomes the look, and its `Description` too while that is still the plain one (a description a page
   wrote since stays). A thing's `Description` becomes the look. `Visual` stays frozen otherwise; this is its one
   exception, once.

### When

In the plot step (`PlotStep.plotStepWithin`, `LookStep.write`), after the arc's own events, so what the step sited is
written in the same step, before any page names it. A page that names it later reads its look (the Narrator's slice
shows it once named, #239). A failed call or a refused look keeps the plain look and is asked for again at the next
step (the problem is logged with the step's).

Not in the opening's pipeline: the opening's people are written in the plot step after page 0. That keeps the turn
pipeline and its cassettes as they are (a cassette miss is an exception, and the opening's arc draft is recorded in
both `compass` and `skirmish`). The cost: the opening page's own picture draws them with the plain look, and so may a
page whose picture was drawn before a failed look was retried.

### Portraits and pictures

`Portraits.looksOf` folds each page in two parts: its own events and asides (what its picture is drawn after), then
the DM's step (`Arced`, `Plotted`). A look written in the step is a new look even on the page that made its owner, so
its portrait is a file of its own (`portraits/<id>/<hash>.png`) and the plain portrait already drawn for the page's
picture is never taken for it. No existing story changes: before #243 nothing in `Arced` changed an existing
character's look. Later pictures sit the new portrait and their prompts use the new `Visual`; a place's `Visual` is the
picture's setting line.

## 3. What is not done

- The look prompt is unmeasured: no model run (the coordinator holds the GPU; Ryan is away). The fake writer tests
  check the wiring, the prompt's contents and Core's guard only. A first live check: play a story to its first named
  arc person and read the look, the portrait and the next page's picture.
- No eval metric scores the look. The #238 spoiler instrument (`spikes/spoilers-239/leaks.fsx`) does not read it.
- The fake engine has no arc, so the e2e run does not exercise this.

## 4. Tests

- Core (`RevealedLookTests`): what is plain and in which order, the writer's words, the guard, the event for a person,
  a place and a thing, a page's description kept, and the refusals.
- Engine (`ArcStepTests`, "revealed look step"): after the opening a fake writer's look reaches Netta (made on page 0)
  and the sited ledger, no secret reaches any prompt, the Narrator sees the look once a page names her; a failed writer
  keeps the plain look and the next step asks again with the words that named her; a look with a word of the ledger's
  role is refused; the look written after page 0 is a second portrait on page 0 with its own path, and its prompt draws
  it.
