# The story arc (#211)

16 Dec. A design for Ryan's review. No code is written for it yet. It is designed against the notebook branch
(`claude/dm-notebook-d17bfc`, #30, with fail forward deleted) and follows the code-first rule
(`docs/design/code-vs-model.md`).

## 1. The problem

The notebook gives each page pressure. It holds secrets with clues, clocks that tick, agendas and a scene question.
But nothing in it says where the story goes:

- The plotter writes only what is missing, and it writes from the world as it is now. The world starts as one place
  with no non-players (dm-notebook.md §9 note 6). So the first secret and clock are about the opening room. Later
  plans are about whatever the last few pages made.
- A scene question is page-sized by design (round 2: story-sized questions were never answered). A secret is
  earned in 3 to 10 pages, and a clock fills in 6 to 20. After that the plotter writes a new one, which need not
  connect to the old one.
- Nothing has a shape over 30 pages. Nothing rises toward a climax. Nothing says that the story has ended.

So pages can be plausibly connected scenes that lead nowhere. This is Ryan's reading of play, and no metric
measures it today. The first step of the eval plan (§11, step 0) is to count it on saved runs before anything is
built.

**What fail forward taught (dm-notebook.md §7).** Five rounds showed one pattern. The parts that code decided
worked: the kind of cost, which clock step, which things gear may take, the fit question as a judge. The part that
was left to the Resolver's choice on the page failed three different ways. The arc must therefore be written ahead
of play, by its own calls, with the whole story in view, and checked by code. The Resolver gets one concrete line
at a time. It never decides what the story is about.

## 2. What the research says

### Tabletop practice

| Practice | What it is | What it means here |
|---|---|---|
| **Prep situations, not plots** (Alexander [1]) | Prepare places, people, factions and what the opponents want and will do. A chain of planned events makes every step a point where the players can leave it, and the GM must then railroad them back. | The arc fixes **destinations** (what happens, and who wants what), never the party's route or deeds. A beat is a situation the party can arrive at. It is never "the party does X". |
| **Three Clue Rule** (Alexander [5]) | Give each conclusion at least three clues, because players miss, ignore or misread clues. Mark a clue when it is found, and mark the conclusion only when the players reach it. | Each beat has at least three **routes** in. Code checks the count when the arc is written. The notebook already marks clues; a beat is marked by a narrow question. |
| **Node-based design** (Alexander [6][7][9]) | Nodes (places, people, organisations, events) are linked by clues. In a funnel or a layer cake, free layers narrow to a fixed point, and only the current layer is prepared in detail. A skipped node does not dead-end the story, because other clues lead past it. | An act is a layer: a few node beats, any of which leads on, then one **turning point** that every route reaches. Code details only the current act. |
| **Proactive nodes and bangs** (Alexander [5][8][17]) | When the players stall, the situation comes to them: an attack, a new victim, the villain's next step, each with new clues. | When the party ignores the arc for too long, code sends the act's turning point to the party. The notebook's stall nudge already does this for one scene. |
| **Fronts and clocks** (Dungeon World [2], Apocalypse World [3], Blades in the Dark [4]) | A front is a set of dangers. Each has a motive, steps it takes if nobody stops it (grim portents), an outcome, and stakes questions that play answers and the GM does not decide in advance. A clock is a counter that code-like rules advance. A clock that no longer fits is crossed out. | Each act has a **front**: someone who wants something, with steps. It becomes a notebook clock when the act begins. Its pace is set so that its outcome comes near the end of the act's page budget. The act's question is the front's stakes question. |
| **Strong start, secrets, scenes** (Sly Flourish [10]) | Start in the middle of the action. Write about ten one-line secrets that are not tied to one place. Plan scenes loosely and drop them freely. Alternate tense and calm scenes. | The notebook already does secrets and scenes. The arc gives secrets a source and gives code a place to choose a scene kind that the last pages lacked (§7, phase 2). |
| **Five room dungeon** (Johnn Four [12]) | Entrance, puzzle or talk, setback, climax, then a reward or twist that leads to the next adventure. | A rough shape for one act: its beats rise to the turning point, and the turning point reveals the next act's question. |
| **Reworking between sessions** (Sly Flourish [14][16], Alexander [17]) | Plan the next adventure in detail and keep later ones loose. Between sessions, update each villain's plan to what happened. Keep a status document that holds only the changes, and archive each version. Ask whether the campaign survives the villain's early death. | Acts after the current one are sketches. At each act break the next act is detailed from what happened. Every change is a small event in the log, so the versions are the log itself. |

Not found by the research: callback and rising-stakes advice from a primary source, and Matt Colville's episode on
adventure structure. The callback count in §7 rests on the general practice of tying back to earlier events, not
on a cited source.

### Baldur's Gate 3

Read by a research agent on 16 Dec, from interviews and talk reports (PC Gamer, GamesRadar). **[Larian]** marks
what Larian staff said; **[critic]** marks a journalist's reading. All paraphrased.

| Point | What was said | What it means here |
|---|---|---|
| **A web that converges** | [Larian] Adam Smith, the writing director, described the plot as a spiderweb, not a tree: the start is the outer edge, the end is the centre, and every thread heads toward the same point. Threads cross, so players can move between plots. True endings are few; variations are many [GR-Spider]. | Fixed destinations, free routes. "Branch and bottleneck" (#211's wording) is not a phrase found in what Larian said; who coined it was not checked. |
| **Acts narrow** | [Larian] Smith said Act 2 is deliberately less open than Act 1, and its choices are about how to handle specific things; three open regions in a row would tire the player [PCG-Act2]. [Larian] Anna Guxens said Act 2's closing moment shuts a whole area, so Act 3 can feel like a sharp change of tone [PCG-Act3]. Nothing found on why there are three acts. | Act 1 is the widest (more nodes, more routes). Later acts focus on the act's question. An act break needs a bridge: the next act is detailed from what the party did, so it starts where they are. |
| **n+1: anyone can die** | [Larian] Swen Vincke described a rule: assume the player kills every antagonist and protagonist, and always keep a fallback route for the plot (one artifact has about 24 ways to reach the player) [PCG-N+1]. [Larian] In a playtest Jaheira died before she could be recruited; Smith said the player can always get back to the plotline [GR-Spider]. | A beat never depends on one person. When a needed person dies, the beat moves to another carrier (a person, a body, a letter, a thing): `RecastBeat`, triggered by code. |
| **Reactivity in what people say** | [Larian] Smith said the world does not change with every choice, but the characters react to each one, and they judge only what they know [GR-Spider]. [critic] PC Gamer describes tags that record race, origin and major deeds and change what people say [PCG-Weird]. | Callbacks are cheap and strong: bring back a person or place the party met. The world's structure changes slowly; the arc changes only by code's triggers. |
| **Companions tied to the main plot** | [Larian] Smith said the main theme (darkness inside you) is mirrored in each companion's trouble [GR-Making]. | The arc writer is asked to tie at least one beat per act to a party member's concept (their sheet's line). Not checked by code; read by hand in step 1. |
| **Reactivity is costly; scope was cut** | [Larian] A recruitable villain was cut when Act 2 was rescoped [PCG-Ketheric]; a second tower was cut because the game grew too big [PCG-Short]; a story change could break many of 9,500 cinematics [GR-Budget]; a co-op dialogue system was cut because its trees grew too large [PCG-Coop]. | Keep the arc small (3 acts, 3 nodes an act) and the edits few and typed. Branches multiply; a small arc with redundant routes is cheaper than a large one. |
| **Players skip content** | [Larian] Nick Pechenin said playtesters could skip areas worth ten hours [GR-Skip]. | Expect whole beats to be skipped. Two of three nodes lead on, and the push brings the turning point to the party. |

Not found: why three acts; Larian's handling of a dead NPC by a narrator fallback; any Act 3 cuts beyond critics'
claims; the phrase "say yes to the player". The GDC 2024 recordings were not read, only reports of them.

## 3. The shape

```
Throughline: one sentence. Ending question: one yes/no question the whole story answers.

Act 1 (detailed)                 Act 2 (sketch)              Act 3 (sketch)
  question, front (a clock)        question, front             question, front
  node beats  n1  n2  n3           turning point                turning point = the ending
     \  routes /  (any 2 of 3)
      turning point  ------------> act break: Act 2 is detailed from what happened
```

- **Destinations are fixed and routes are not.** A beat says what happens or what is learned there, and who and
  where it needs. Each beat has three routes: clues or leads that point the party to it.
- **Branch and bottleneck** (BG3's spiderweb, §2). The node beats of an act are optional; any two of three lead to the turning point.
  The turning point is the act's bottleneck: every route of the act reaches it.
- **The cast.** The arc names the people, places and things that its beats need, with a name and one line each.
  They do not exist in the world until a page brings them in (§6).
- **Only the current act is detailed.** The next acts have a question, a front and a turning point. Their nodes
  and routes are written at the act break, from what the party did.

A sketch of a bell story (made up for this doc, not from a run):

- Throughline: the guild that rules the canals is melting down the city's bells to make a weapon.
- Ending question: will the bells ring again over Saltmere?
- Act 1, question "Who took the chapel bell?". Front: the fence Oriel ships the bell out of the city in 4 steps.
  Nodes: the keeper's bad conscience; the customs ledger with a false entry; the fish-market lookout. Turning point:
  the bell is found broken up in a guild foundry, with others beside it.
- Act 2 (sketch): question "What is the guild making?". Turning point: the party learns that the metal is for a
  sea-gate that would drown the poor quarter.
- Act 3 (sketch): the ending question.

How act 1's turning point comes about, page by page (§7 has the rules):

1. The arc is drafted after the opening. Act 1 begins: Oriel's front becomes a notebook clock. The aim is the
   customs ledger beat, so its lead ("the bell went out under a false entry to the guild foundry on Tallow Quay")
   becomes a notebook secret, with the routes that are sited on bound cast or anywhere as its clues.
2. Pages 2 to 7: the party questions the keeper and searches the customs house. Two clues are found (the
   notebook's rules, unchanged). The secret is earned; the Resolver's note tells the lead for 3 pages.
3. The foundry is now due cast. The note offers it by its exact name. The party goes there; the Resolver creates
   "the guild foundry on Tallow Quay", and code binds it.
4. With the party at the foundry, the note holds "THE STORY'S NEXT TURN, if the party's action allows it here: the
   bell lies broken up in a guild foundry, with other bells beside it". The Resolver decides how it shows.
5. The beat question asks whether the page showed it. YES in both orders: `BeatReached`, `ActEnded TurnReached`.
   Act 2 is detailed from what happened.

If the party never goes to the foundry, the push sends the lead anywhere after 8 turn pages, and after 12 the
turning point comes to them as the stall nudge's complication. If Oriel's clock fills first, act 1 ends
`FrontFilled`: the bells are gone from the city, and act 2 begins from there.

## 4. Types (Core)

A new Core file, `Arc.fs`, with types in `World.fs` beside the notebook. `World` gains `Arc: Arc option` (None:
no arc yet, and every log written before it).

```fsharp
/// Keys are given by code ("a1", "b3", "c2"), never by the model, and never reused in a story.
type BeatKey = BeatKey of string
type CastKey = CastKey of string

type CastKind = CastPerson | CastPlace | CastThing   // not Person and Thing: Obstacle has those cases

/// Someone or something the arc needs. It is only words until a page brings it in.
type CastEntry =
    { Key: CastKey
      Kind: CastKind
      Name: string                     // the exact name the page must use
      Role: string                     // one line: who or what they are to the story
      Wants: string option             // a person's aim
      Bound: (EntityRef * int) option  // the world id and the page it was bound on
    }

/// A way into a beat: what the party could see, hear or be told that points them there.
type Route =
    { Text: string
      Via: CastKey option              // where the clue is (None: anywhere)
    }

/// Something that happens or is learned. A situation, never a deed of the party.
type Beat =
    { Key: BeatKey
      Act: int
      What: string                     // what happens there: one concrete, page-sized sentence
      Lead: string                     // what the party learns that points them there (the routes' conclusion)
      Turn: bool                       // the act's turning point
      Needs: CastKey list
      Routes: Route list
      Reached: int option              // the page on which it happened
      Lost: int option                 // the page on which it became unreachable (it is replaced, never deleted)
    }

type Front =
    { Name: string
      Owner: CastKey option
      Wants: string
      Steps: string list }             // the last step is the outcome

type Act =
    { Number: int
      Question: string
      Front: Front
      Budget: int                      // turn pages the act is meant to take
      Began: int option                // page
      Ended: int option
      Detailed: bool }                 // its node beats and routes are written

type ActEnd =
    | TurnReached      // the turning point happened on a page
    | FrontFilled      // the front's clock filled: the opposition won this race
    | Lapsed           // neither, after twice the budget: code closes the act

type Arc =
    { Throughline: string
      Ending: string                   // the ending question
      Acts: Act list
      Beats: Beat list
      Cast: CastEntry list }
```

**What is fixed is readable by code.** As with `FoundOn` and `EarnedOn`, every part that the pages have shown
carries the page that showed it: a reached beat (`Reached`), a bound cast entry (`Bound`), a begun or ended act, and
the notebook's found clues and earned secrets. An edit may touch only parts without a stamp, in the current act or
a later one. This is how Core refuses an edit that changes the past (§8).

**Events.** Ryan asked for small typed edits as events, so the arc does not use the notebook's whole-record
`NotebookUpdated`. New cases in `Events.fs`:

```fsharp
| ArcDrafted of Arc                              // once, after the opening page
| ActDetailed of act: int * beats: Beat list * cast: CastEntry list
| ActBegan of act: int
| ActEnded of act: int * how: ActEnd
| BeatReached of BeatKey
| CastBound of CastKey * EntityRef
| ArcEdited of edit: ArcEdit * cause: Revision
```

```fsharp
type ArcEdit =
    | RecastBeat of beat: BeatKey * from: CastKey * toward: CastKey   // the beat leans on someone else
    | ReplaceCast of CastKey * name: string * role: string * wants: string option   // unbound entries only
    | NewFrontOwner of act: int * owner: CastKey option                // the owner died: someone takes the plan on
    | AddRoute of BeatKey * Route
    | RewordBeat of BeatKey * what: string
    | MoveBeat of BeatKey * act: int                                  // to the current act or a later one
    | AddBeat of Beat                                                 // only at an act break
    | RewordThroughline of throughline: string * ending: string       // only at an act break

type Revision =
    | BeatLost of BeatKey        // a needed cast entry is dead or destroyed
    | FrontStopped of act: int   // the front's bound owner died
    | Drift of pages: int        // the party has ignored the arc
    | ActBreak of act: int
```

Evolve copies them in, as for every event. Decide-like checks (§8) live in `Arc.fs` and run before an event is
made. All of these are bookkeeping to the stuck test (`Pacing.substantive`), as `NotebookUpdated` is. This changes
`World` and `Event`, so it needs a DECISIONS entry (PLAN: Core contracts are load-bearing).

## 5. Who decides what

| Part | Owner |
|---|---|
| When the arc is written; when an act is detailed; when an act begins and ends | Code |
| How many acts, beats and routes; act budgets; every key | Code |
| Whether a draft is usable: counts, links (every route's `Via` and every `Needs` is a cast key; every beat has 3 routes; every cast entry is used), lengths, no party member in the cast | Code |
| Which beat the story leans toward now (the aim); when the turning point is pushed | Code |
| Binding a cast entry to a world id | Code: the exact-name match (§6) |
| When a revision happens, and which parts it may touch | Code (§8) |
| Whether a revision's edits are legal | Code (Core refuses) |
| The arc's words: throughline, questions, beats, routes, cast, fronts | Model: the **arc writer**, constrained calls, at creation and at act breaks only |
| "Did this page show <beat>?" | Model: one narrow yes/no side question, both option orders, odds, threshold |
| Which edits a revision makes | Model: the **reviser**, one call that picks from a menu of legal edits (enums of keys that code allows), and writes the words |
| How a beat shows on the page | Model: the Resolver's beat and ops, checked by `Decide` as always |

The Resolver's schema does not change. The Interpreter, the Narrator and every players'-view prompt (asker,
suggester, chronicler, titler, player-bot, quiz) never see the arc.

## 6. When the arc is written

**After the opening page, in the first plot step**, before the plotter writes the first plan. It runs where the
plot step runs: after the page is stored and its picture drawn, behind them. So it reads the opening's world,
party and bible, and the plotter's first plan can already lean on it.

**The calls** (each a small JSON schema from `Engine/Schema.fs`, each checked by code before the next):

1. **Spine:** throughline, ending question, and for each act its question, its front (name, owner as a new cast
   entry or nobody, wants, 3 to 5 steps) and its turning point (one sentence).
2. **Act 1 in detail:** three node beats, each with what happens and the cast it needs; new cast entries with
   name, kind, role and wants.
3. **Routes:** three for each beat of act 1, turning point included, each sited on a cast entry or anywhere.

**Cast already in the world.** The opening may hold places, people and things. Calls 1 and 2 may name them as cast
by id, from an enum of the world's non-player ids (the plotter's `OwnerId` does the same), and such entries are bound
at once, on the page the arc is drafted after. Party members are never cast.

**Companions.** Call 1 is asked to tie at least one beat of each act to a party member's concept line (BG3, §2).
Code does not check it; step 1's read does.

A failed or refused call is tried once more. If the spine still fails, the story has no arc and plays as the
notebook does today; the arc is asked for again after the next turn page. If a later call fails, the arc keeps
what passed, and the missing part is asked for after the next page.

**Size.** Three acts. Budgets of 8, 12 and 8 turn pages: about 28 turn pages, close to the long set (24) and a
sitting. The 60-turn soak set therefore runs past one arc (see "After the ending" below). Budgets are a pace, not a
limit: an act ends when its turning point is reached or its front fills, never by page count alone.

**At each act break** the next act is detailed by calls 2 and 3, with the story so far (the chronicle) and the
arc's fixed parts in view. This is where most change happens, as a tabletop DM reworks the next adventure between
sessions.

**Binding the cast to the world.** The plot step never writes world ops (dm-notebook.md §9, call 1), and the
Resolver must not decide structure. So:

- Code decides when a cast entry is **due**: the aim beat needs it, or a found route points to it, and it is not
  bound.
- The Resolver's note gets one line for it: "If the action allows, the story may bring in: Oriel, a fence who
  moves stolen goods for the guild." It is offered like a clue: only when the action earns it.
- When a page creates a person, place or thing (`CharacterCreated`, `LocationCreated`, `ItemCreated`) whose name
  matches a due entry's name, code binds them (`CastBound`). The match is code's: the name's words, lower-cased,
  letters and digits only, as `Notebook.wordsOf` does for questions.
- A route sited on an unbound entry is not on offer until it is bound. So the notebook only ever holds clue sites
  that are world ids, as today.

A near miss ("Oriel the Fence" for "Oriel") is the known risk. The smoke run measures the bind rate (§11 step 3).
If it is poor, a narrow question ("Is <new person> the story's <name>, <role>?") is the next step, not a looser
code match.

**After the ending.** When the last act's turning point is reached, its page is the story's climax. The next plot
step writes no new arc for 3 turn pages (an epilogue: the notebook alone), then writes a new arc whose spine is
asked to follow from the old throughline. Whether a story should instead end there is Ryan's call (§12).

## 7. In play: after each page

The arc runs inside the plot step, before the notebook's `advance`, so that `advance` and the plotter see the
arc's changes.

1. **Code: bind** any due cast entry that the page created (§6).
2. **Side question: beat reached?** Asked only for beats **in reach**: open beats whose "next turn" line was in
   this page's note. At most 2 a page. "Did this page show this happening:
   <beat>?" with the page's input and beat, both option orders, read from odds. A beat is reached only on YES in
   both orders at the threshold. Any failure changes nothing.
3. **Code: the act.**
   - The turning point is in reach only after 2 of the act's node beats are reached (or after the push, below).
   - The act ends when its turning point is reached (`ActEnded TurnReached`), or when its front's clock fills
     (`ActEnded FrontFilled`: the opposition won this race, and the story goes on from there). If neither has
     happened after twice the act's budget (a lost turning point that no revision mended, a stopped front), code
     closes it (`ActEnded Lapsed`). So every act ends. Then the next act begins and is detailed (an act break
     revision, §8).
   - **The push.** When the act has run its budget, the turning point becomes the aim, and its unfound routes move
     to anywhere, as stranded secrets do today (`Notebook.resite`). After the budget and half again, the turning
     point comes to the party: the next stall nudge (`Complication`) carries it instead of a clock step. This is the
     proactive node of node-based design, triggered by code.
4. **Code: the tension level** (#211 asks code to own it) is the act's phase: early, middle or late in its budget,
   and which act of three. It is shown to the plotter and the reviser, never to the Resolver. Nothing else in this
   design uses a tension number.
5. **Code: the aim.** The beat the story leans toward now: the waiting node beat with the most found routes (the
   first of equals), or the turning point when it is in reach. One beat at a time.
6. **Code: callbacks.** Every 8 turn pages, code picks one bound cast entry, or a person or place that the party
   met at least 8 pages ago, alive, and not seen in the last 5 pages. It is given to the plotter as "bring back".

**How it feeds the notebook.** The notebook keeps its shape and its rules. Code fills it from the arc:

- **Secrets.** When a beat becomes the aim, code makes it a notebook secret: the truth is the beat's `Lead`, the
  clues are its routes whose site is bound or anywhere (`WithPerson`, `AtPlace`, `OnThing` from the bound id).
  Earning that secret means the party knows the way to the beat; the notebook then shows the lead to the Resolver
  for 3 pages, as it does any earned truth. The secret takes one of the notebook's two open slots
  (`maxOpenSecrets`), so the plotter still writes one side secret of its own.
- **The beat is open** once its secret is earned (or after the push). The beat's needed cast become due (§6). When
  all of them are present (the party stands at its place, its person is here, its thing is here or carried; the
  notebook's `reachable` test), the Resolver's note gets one line, on every such page until the beat is reached:
  "THE STORY'S NEXT TURN, if the party's action allows it here: <What>". This is the only line that makes a beat
  happen. It is code-gated by presence, like a clue on offer, and the Resolver decides only how it shows. A lead
  whose 3 pages pass with the beat unreached loses nothing: the beat stays open, and its line comes back whenever
  its cast is present.
- **Clocks.** When an act begins, its front becomes a notebook clock, owned by the front's owner once bound. Code
  sets its `Every` from the act's budget and its step count, so that its outcome comes near the end of the act.
  It takes one of the two running slots; the plotter may write one side clock. A front whose owner dies stops, as
  any clock does; that is a `BeatLost`-style trigger for the act (§8).
- **`Notebook.needs`** is then mostly met by code. The plotter is asked for a scene after every answered scene, as
  now, and for a secret or a clock only when the arc leaves a slot free.
- **The plotter's request** gains three lines: the act's question and how far through its budget the act is
  ("early, middle or late in act 2 of 3"); the aim beat; and the callback when one is due. Its scene questions stay
  page-sized; the request asks that the scene move toward the aim or the act's question.

**How it feeds the Resolver.** Only through the notebook's note (`Prompts.notebookNote`), which already gives clues
on offer, earned truths for 3 pages, agendas, and the `Meanwhile`, `Complication` and `SceneOver` notes. The arc adds
one line, the due cast entry (§6). An unreached beat's `What` is a notebook truth, so by the notebook's own rule it
is in no prompt but the plotter's until it is earned. The throughline, the ending question and later acts are in no
Resolver prompt at all.

**Phase 2, not in the first build: the scene kind.** Code counts the kinds of the last pages (a fight, travel to a
new place, talk with a non-player, a clue found) and offers the plotter a `Kind` enum that holds only the kinds the
story has lacked. It changes the plotter's schema, so it is its own A/B.

## 8. Revisions

**Code decides when.** Never the model, and never on every page.

| Trigger | How code reads it | What may change |
|---|---|---|
| **Beat lost** | A beat needs a bound person who is `Dead`, or a bound thing that is destroyed (`ItemDestroyed`, the `destroyed` tag). A destroyed place has no event in Core today, so it cannot trigger; drift covers it. | That beat and the beats that need the same entry: up to 2 edits. |
| **Front stopped** | The front's bound owner is `Dead` (its notebook clock stops, as any clock does). | `NewFrontOwner` and up to 1 more edit. With no edit, the act ends `Lapsed` in time. |
| **Drift** | `driftAfter` (8) turn pages in a row with no arc progress: no route clue found, no beat reached, no cast bound. Counted like `strandedAfter`. | Up to 2 edits, most often `AddRoute` sited on someone or something present now. |
| **Act break** | `ActEnded`. | The next act is detailed. Up to 6 edits to later acts, and the throughline and ending question may be reworded. |

**Slowness by code.** At most one revision that is not an act break in any 8 turn pages. A beat lost and a drift on
the same page make one revision.

**The reviser** is one call. Its schema is a list of `ArcEdit` whose key fields are enums that code builds: only
waiting beats of the current and later acts, only unbound cast entries for `ReplaceCast`, only acts from the
current one on, and `AddBeat` and `RewordThroughline` only in an act-break schema. So most illegal edits cannot be
written. It is shown the trigger, the arc's future part, a list of what is fixed ("already true": reached beats,
bound cast with their names, earned truths), the chronicle and the state slice.

**Core refuses** (in `Arc.fs`, before any event is made; a refused edit is dropped, the others stand):

- an edit to a beat with `Reached` or `Lost`, or to a beat of an ended act;
- `ReplaceCast` of a bound entry (a person the party has met keeps their name and role);
- a route or need that names a dead or destroyed bound entry;
- `MoveBeat` to an act before the current one;
- `RewordThroughline` or `AddBeat` outside an act break;
- more edits than the trigger allows;
- a result that breaks the arc's own checks (every waiting beat has 3 routes, every route's site is a cast key).

**What Core cannot refuse.** New words that contradict told prose: a reworded beat that makes a friend of a person
the pages showed as an enemy. Core holds no meaning for words. The reviser sees the chronicle and the fixed list to
avoid it; the continuity quiz and a hand read of every revision measure it (§11).

**A lost beat is not deleted.** It gets `Lost` and stays in the arc as history. If it was a turning point, the
revision must `MoveBeat` a node beat into the turn or `RecastBeat` it, or the act's front is left to end the act.

**Distance**, computed by code for each revision: the number of edits; their kinds; the share of the arc's waiting
beats that changed; whether the throughline changed. Ryan's "slow and coherent" becomes: few revisions, small
distance, and the throughline unchanged except at act breaks.

## 9. What is stored

- The plot step's line in `notebook.jsonl` gains `Arc: Event list`, the arc events of that step. `Store.load`
  merges them onto the page, and `Evolve.pageEvents` folds them after the page's events and before
  `NotebookUpdated`. So a torn-out page takes its arc events with it, and a fork keeps the arc as it was at its
  page. A revision is undone by tearing out the page that caused it.
- `StoryView` and `Bound` never read the arc. Leak tests as for the notebook: `PlayersViewTests`,
  `StoryViewTests`, `BoundTests`, and a prompt test that no players'-view prompt holds an arc line.
- No switch. Ryan's rule (16 Dec): a feature that passes its gate has no switch, and an A/B compares a head build
  with the new build. Stories saved before the arc get one after their next turn page.

## 10. Risks

| Risk | What would show it | What limits it |
|---|---|---|
| **Railroading.** The Resolver forces the aim beat, and the player's choices stop mattering. | The judge's Agency; a hand read of aim pages (§11 mark 6). | The aim reaches the Resolver only as clues on offer and a due cast entry, given when the action earns them. The beat itself is hidden until earned. |
| **The reviser rewrites too much**, and the story loses its line. | Revision count and distance; the throughline reworded mid-act (0 by construction). | Code triggers; edit caps; enums of legal keys; Core refusals. |
| **Contradiction** with told prose, which Core cannot see. | Continuity quiz; hand read of every revision. | The reviser sees the chronicle and the fixed list. |
| **Bind misses.** The Resolver names "Oriel the Fence", not "Oriel". | Bind rate in the smoke run. | Exact name in the note. Next step: a narrow question, not a looser match. |
| **The beat question is story-sized** and never answered, as the first scene questions were. | Its labelled set; `BeatsReached` per act. | The arc writer must write page-sized beats ("the bell is found broken up in a foundry", not "the party uncovers the plot"); code checks length; the push moves the act on anyway. |
| **Prompt size.** Gemma runs at 12288 tokens in play. | The arc writer's and the plotter's request lengths. | The plotter sees one aim and one act line; only the arc writer and reviser see the arc, and only its future part. |
| **Leaks.** A beat or a cast line is read out before it is earned. | `ArcLeaks`, `NoteEchoes`. | Truth rule; hand reads. |
| **Latency.** The arc calls add seconds after the opening page and at act breaks. | Plot step p50 and p95. | They run behind the picture; Ryan has said a few seconds do not matter. |
| **A passive party.** Nothing is found, so every act ends by its front. | `ActEnded` by kind on the passive set. | That is acceptable story: the opposition wins the race, and the next act begins from there. |

## 11. Eval plan

Each metric in its own commit, before the change that it scores. Noise is measured first. Marks are written in this
doc before any counted run. Play mode, one run at a time.

**Step 0: measure the problem first (offline, no model, on saved runs).** New counts, each its own commit, run with
`rescore` over the existing long, soak and dev runs:

- `ThreadsOpened` and `ThreadsClosed`: secrets written and earned, clocks written and done or stopped, quests started
  and ended, scenes written and answered.
- `Callbacks`: turn pages whose narration names a person, place or thing first named at least 10 pages earlier and
  not named in the 5 pages before.
- `LongestUnlinkedRun`: the longest run of turn pages on which no thread opened before the run is moved (no clue of
  an old secret found, no step of an old clock seen, no old quest noted).

Runs to rescore: the notebook-on long runs in the main checkout's `evals/runs` (`20261212-184303-nb-long-new`, with
fail forward on, and the `rc-long` and `rc2-long` pairs, whose arms must be checked first). No soak run exists yet
(#32's GPU run was never made), so the soak figures wait for step 4's head run. If these show no drift on today's
long runs, the arc's case is weaker, and Ryan decides whether to go on.

**Step 1: the arc writer (spike, `spikes/phase7/arc_draft.fsx`, the real `Prompts`).** For the 9 openings (bell,
compass and greyhollow, 3 seeds each): the share of arcs that pass code's checks on the first try and after one
retry, and the call times. A fresh reader reads the 9 arcs with one rule: each beat is page-sized, a situation and
not a deed, and fits the opening. Mark: 8 of 9 pass code's checks, and 7 of 9 pass the read.

**Step 2: the smoke run** (`run long --seeds 1`, not counted). It must show an arc written, a cast entry bound, a
beat reached, an act ended, and no turn failure. It reports the bind rate (due entries brought in with the matching
name, of those brought in at all). A fault is fixed in its own commit before the counted runs. Until step 3 the beat
question uses 0.8.

**Step 3: the beat question.** A labelled set from the pages of the smoke run, and a second smoke run if it holds too
few, (about 60 pages with a
beat in reach), labelled reached or not by two fresh readers who agree, frozen before any wording is tried, split
into tune and confirm halves, as the stale question's set was. Threshold rule as the notebook's: 0.8 unless a NO
case is accepted; a lower one only if it accepts no NO.

**Step 4: the A/B**, head build against new build (no switch), arms interleaved:

```
E_head run long    --seeds 2 --label arc-long-head-a      E_new run long    --seeds 2 --label arc-long-new
E_head run long    --seeds 2 --label arc-long-head-b
E_head run soak    --seeds 1 --label arc-soak-head        E_new run soak    --seeds 1 --label arc-soak-new
E_head run passive --seeds 3 --label arc-pass-head-a      E_new run passive --seeds 3 --label arc-pass-new
E_head run passive --seeds 3 --label arc-pass-head-b
E_head run dev     --seeds 3 --label arc-dev-head         E_new run dev     --seeds 3 --label arc-dev-new
E quiz <arc-long-head-a>, <arc-long-new>
judge-story on the long runs (Qwen alone; report only)
```

The soak set holds the chaotic and adversarial players, the ones who will ignore the arc and kill its people. They
are what triggers revisions. Without them no revision would be tested.

**Marks** (draft numbers; Ryan may change them before any run):

1. *Act progress, long set:* at least 4 of 6 stories end act 1 by `TurnReached` within 24 turn pages. Only
   `TurnReached` counts: a front is paced to fill within the budget, so an act that ends at all is met by
   construction.
2. *Threads, long set:* `ThreadsClosed` as a share of `ThreadsOpened` on new above both head runs by more than
   their gap.
3. *Callbacks, long set:* `Callbacks` on new above both head runs by more than their gap.

   Marks 2 and 3 are partly met by construction: code makes the arc's secrets and asks the plotter for a callback.
   As with the notebook's nudge and the stall metric, they are paired with marks that construction cannot move (4
   and 6).
4. *Going somewhere, blind:* a fresh reader gets 12 pairs of long stories (new against head-a and new against
   head-b, same scenario and seed, order shuffled, pages only) and answers "which story is going somewhere?". Mark:
   new chosen in at least 10 of 12 (by chance about 2 in 100). Control: the 6 pairs of head-a against head-b, read
   in the same batch, should split near even; the split is reported. This is the mark for the problem in §1.
5. *Revisions, soak set:* per story at most 1 mid-act revision in 10 turn pages; mean distance at most 2 edits;
   0 throughline changes mid-act (a check on code). Every revision read by a fresh reader: "does the arc after it
   still fit the pages so far?" At least 4 in 5 yes.
6. *Agency (the railroading guard):* 20 pages of `arc-long-new` on which a beat was the aim, read by a fresh reader
   with the judge's Agency rule (the page leaves the choices to the player). At least 18 yes. The judge's Agency
   mean is reported.
7. *Stuck, passive set:* `StuckPages` on new no higher than the higher head run.
8. *Leaks:* every `ArcLeaks` hit (a 5-word window shared with an unreached beat or an unbound role line) and every
   `NoteEchoes` hit read by hand; none gives away a beat before it is reached.
9. *Health:* `TurnFailures` 0 and no invariant violation on every run; dev `GameWords` at most 5%, `LengthOk` at
   least 80%, `OpRejectionFirst` at most 25%; long quiz from page 8 no worse than 5 points below head.

**Reported, not marks:** arc counts per story (acts ended and how, beats reached, beats lost, cast bound, bind rate,
pushes, revisions by trigger, distance); plot step and arc call p50 and p95; the judge's Coherence; the dev and soak
figures that have one run each, with no noise.

## 12. Ryan decides

1. **Before or after the opening?** Recommended: after the opening page, so that the scenario sets stay comparable
   and the arc builds on what the opening shows. Before it would let the arc shape the opening.
2. **Three acts of 8, 12 and 8 turn pages?** Or budgets that follow a story length chosen in the new-story wizard.
3. **After the ending:** an epilogue and then a new arc (recommended, so open play goes on), or the story ends.
4. **Detail only the next act** (recommended, as tabletop DMs and BG3's acts do), or the whole arc up front.
5. **Step 0's result as a gate:** if today's stories show no measurable drift, stop here or build anyway?
6. **The arc in the DM's view.** Should a DM screen (if one is built) show the arc? The players never see it.

## Sources

Tabletop (read by a research agent on 16 Dec; quotes avoided, all paraphrased):

1. Justin Alexander, "Don't Prep Plots", The Alexandrian. https://thealexandrian.net/wordpress/4147/roleplaying-games/dont-prep-plots
2. "Fronts", Dungeon World SRD. https://www.dungeonworldsrd.com/gamemastering/fronts/
3. "Threat Countdown Clocks", The Daily Apocalypse (a secondary explainer of Apocalypse World; the rulebook itself was not read). https://daily-apocalypse.com/daily-apocalypse/85-threat-countdown-clocks
4. "Progress Clocks", Blades in the Dark. https://bladesinthedark.com/progress-clocks
5. Justin Alexander, "The Three Clue Rule". https://thealexandrian.net/wordpress/1118/roleplaying-games/three-clue-rule
6. Justin Alexander, "Node-Based Scenario Design, Part 2: Inverting the Three Clue Rule". http://www.thealexandrian.net/creations/misc/node-design/node-design2.html
7. "Node-Based Scenario Design, Part 7: Types of Nodes". https://www.thealexandrian.net/creations/misc/node-design/node-design7.html
8. "Advanced Node-Based Design", Parts 1 to 5 (proactive nodes; the Ptolus adventure track). https://thealexandrian.net/wordpress/tag/node-based-scenario-design/page/3
9. "Node-Based Scenario Design, Part 5: Alternative Node Designs" (funnel, layer cake, loop). https://thealexandrian.net/creations/misc/node-design/node-design5.html
10. Sly Flourish, "The Lazy GM's Resource Document". https://slyflourish.com/lazy_gm_resource_document.html
11. Sly Flourish, secrets articles (search excerpt only, not read in full). https://slyflourish.com/secrets_serve_you.html
12. Johnn Four, "5 Room Dungeons", Roleplaying Tips. https://www.roleplayingtips.com/5-room-dungeons/
13. "The Nine Forms of the Five Room Dungeon", Gnome Stew. https://gnomestew.com/the-nine-forms-of-the-five-room-dungeon/
14. Sly Flourish, "Build Resilient Campaigns". https://slyflourish.com/build_resilient_campaigns.html
15. Sly Flourish, "Fronts in D&D" (search excerpt only). https://slyflourish.com/fronts_in_dnd.html
16. Sly Flourish, "Thinking Two Horizons Out". https://slyflourish.com/thinking_two_horizons_out.html
17. Justin Alexander, "Smart Prep, Part 4: Campaign Status Documents". https://thealexandrian.net/wordpress/42961/roleplaying-games/smart-prep-part-4-campaign-status-documents
18. Justin Alexander, "Campaign Status Module: Trackers". https://thealexandrian.net/wordpress/49165/roleplaying-games/campaign-status-module-trackers

Baldur's Gate 3 (read by a research agent on 16 Dec):

- PCG-DM: "Larian gave Baldur's Gate 3 its acclaimed reactivity by approaching it as 'weird Dungeon Masters'", PC Gamer. https://www.pcgamer.com/games/rpg/larian-gave-baldurs-gate-3-its-acclaimed-reactivity-by-approaching-it-as-weird-dungeon-masters
- PCG-N+1: "Baldur's Gate 3 has at least 24 ways Shadowheart can hurl the main MacGuffin at you", PC Gamer (reporting IGN). https://www.pcgamer.com/games/baldurs-gate/baldurs-gate-3-has-at-least-24-ways-shadowheart-can-hurl-the-main-macguffin-at-you-as-part-of-larians-new-vegas-style-n1-system-for-plot-oblivious-players-it-might-be-even-more
- PCG-Short: "Swen Vincke was worried that the 100-hour Baldur's Gate 3 would be too short", PC Gamer. https://www.pcgamer.com/games/baldurs-gate/swen-vincke-was-worried-that-the-100-hour-baldurs-gate-3-would-be-too-short-which-is-why-the-team-made-a-ton-of-extra-areas-they-wound-up-cutting-ive-notoriously-always-been-bad-at-judging-the-length-of-our-games
- PCG-Act2: "Baldur's Gate 3 lead writer says Act 2 is deliberately lighter on exploration for pacing's sake", PC Gamer. https://www.pcgamer.com/baldurs-gate-3-lead-writer-says-act-2-is-deliberately-lighter-on-exploration-for-pacings-sake
- PCG-Act3: "Baldur's Gate 3 designer totally gets it if you were overwhelmed by the shift to the game's 3rd act", PC Gamer. https://www.pcgamer.com/baldurs-gate-3-designer-totally-gets-it-if-you-were-overwhelmed-by-the-shift-to-the-games-3rd-act-and-dont-worry-itll-be-less-drastic-in-future-games
- PCG-Coop: "Baldur's Gate 3 once featured an even deeper co-op conversation system", PC Gamer. https://www.pcgamer.com/games/rpg/baldurs-gate-3-once-featured-an-even-deeper-co-op-conversation-system-but-swen-vincke-said-their-dialogue-trees-blew-up-so-hard-we-just-couldnt-manage-it
- PCG-Narr: "Larian originally wanted Baldur's Gate 3 to have multiple narrators" (GDC 2024), PC Gamer. https://www.pcgamer.com/games/baldurs-gate/larian-originally-wanted-baldurs-gate-3-to-have-multiple-narrators-also-astarion-was-a-tiefling
- PCG-Ketheric: "Once upon a time Baldur's Gate 3 let you recruit JK Simmons to your side", PC Gamer. https://www.pcgamer.com/games/baldurs-gate/once-upon-a-time-baldurs-gate-3-let-you-recruit-jk-simmons-to-your-side-before-larian-snipped-it-along-with-a-visit-to-the-series-origins
- PCG-Weird: "How Larian is keeping Baldur's Gate 3 weird", PC Gamer. https://www.pcgamer.com/how-larian-is-keeping-baldurs-gate-3-weird
- GR-Spider: "Baldur's Gate 3's lead writer on the 'spiderweb' formation of the game's 17,000 endings", GamesRadar. https://www.gamesradar.com/baldurs-gate-3s-lead-writer-on-the-spiderweb-formation-of-the-games-17000-endings/
- GR-Making: "The making of Baldur's Gate 3" (Edge), GamesRadar. https://www.gamesradar.com/games/rpg/the-making-of-baldurs-gate-3-we-really-wanted-to-make-it-so-that-even-if-you-dont-know-d-and-d-or-baldurs-gate-you-would-still-have-exciting-choices-as-a-player/
- GR-Budget: "Baldur's Gate 3 director refused to sacrifice quality" (Digital Dragons), GamesRadar. https://www.gamesradar.com/games/rpg/baldurs-gate-3-director-refused-to-sacrifice-quality-even-amid-concerns-the-rpg-would-be-impossible-to-finish-and-budget-was-running-out-we-were-in-a-lot-of-trouble/
- GR-Skip: "Baldur's Gate 3 devs' greatest challenge was playtesters who skipped hours of content", GamesRadar. https://www.gamesradar.com/baldurs-gate-3-devs-greatest-challenge-was-playtesters-who-skipped-hours-of-content-and-could-never-get-laid-oh-god-this-is-the-worst-thing-that-can-happen-in-an-rpg/
