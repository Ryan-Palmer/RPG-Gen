# The story arc (#211)

16 Dec; Ryan's decisions of 17 Dec are folded in (§12). No code is written for it yet. It builds on the DM's
notebook (#30, on v2, with fail forward deleted) and follows the code-first rule (`docs/design/code-vs-model.md`).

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
| **Fronts and clocks** (Dungeon World [2], Apocalypse World [3], Blades in the Dark [4]) | A front is a set of dangers. Each has a motive, steps it takes if nobody stops it (grim portents), an outcome, and stakes questions that play answers and the GM does not decide in advance. A clock is a counter that code-like rules advance. A clock that no longer fits is crossed out. | Each act has a **front**: someone who wants something, with steps. It becomes a notebook clock when the act begins. It ticks only outside safe places; when it fills, the act's turning point is rewritten to fit. The act's question is the front's stakes question. |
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

Opening: the strong start (place, situation, who is there) -> the opening page is written from it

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
- **A broad arc up front; each act detailed as the party reaches it** (Ryan, 17 Dec). The next acts have a
  question, a front and a turning point. Their nodes and routes are written at the act break, from what the party
  did.
- **The arc comes first, the opening page second** (Ryan, 17 Dec). The opening is act 1's strong start, as BG3's
  tadpole story starts on a crashing ship: a start that could not be worked out from the place alone.
- **An act ends only when its turning point happens**, never after a page count (Ryan, 17 Dec). Side quests and
  backtracking make an act longer, and that is allowed.

A sketch of a bell story (made up for this doc, not from a run):

- Throughline: the guild that rules the canals is melting down the city's bells to make a weapon.
- Ending question: will the bells ring again over Saltmere?
- Act 1, question "Who took the chapel bell?". Front: the fence Oriel ships the bell out of the city in 4 steps.
  Nodes: the keeper's bad conscience; the customs ledger with a false entry; the fish-market lookout. Turning point:
  the bell is found broken up in a guild foundry, with others beside it.
- Act 2 (sketch): question "What is the guild making?". Turning point: the party learns that the metal is for a
  sea-gate that would drown the poor quarter.
- Act 3 (sketch): the ending question.
- Opening: the chapel at dawn, its bell frame empty, the keeper wringing his hands, a crowd at the door.

How act 1's turning point comes about, page by page (§7 has the rules):

1. The arc is drafted before the opening, and the opening page shows its strong start at the chapel. Act 1 begins:
   Oriel's front becomes a notebook clock. The aim is the
   customs ledger beat, so its lead ("the bell went out under a false entry to the guild foundry on Tallow Quay")
   becomes a notebook secret, with the routes that are sited on bound cast or anywhere as its clues.
2. Pages 2 to 7: the party questions the keeper and searches the customs house. Two clues are found (the
   notebook's rules, unchanged). The secret is earned; the Resolver's note tells the lead for 3 pages.
3. The foundry is now due cast. The note offers it by its exact name. The party goes there; the Resolver creates
   "the guild foundry on Tallow Quay", and code binds it.
4. With the party at the foundry, the note holds "THE STORY'S NEXT TURN, if the party's action allows it here: the
   bell lies broken up in a guild foundry, with other bells beside it". The Resolver decides how it shows.
5. The beat question asks whether the page showed it. YES in both orders: `BeatReached`, `ActEnded`.
   Act 2 is detailed from what happened.

If the party never goes to the foundry, and they are out in the city (not a safe place, §7), the push sends the
lead anywhere after 8 turn pages without progress, and after 8 more the beat comes to them as the stall nudge's
complication. If Oriel's clock fills first, its outcome happens (the bell leaves on a guild barge), and a revision
rewrites the turning point to fit (the party finds the barge at the foundry's dock). The act still ends only when
that turning point happens on a page.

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
      Safe: bool                       // places only: the arc writer's choice (§7, safe places)
      MayJoin: bool                    // people only: may become a companion (the companions ticket; unused before it)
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
      Steps: string list               // the last step is the outcome
      Pace: Plot.Pace }                // turn pages per step, as the plotter's clocks

/// Act 1's strong start: the opening page is written from it.
type Opening =
    { Place: CastKey                   // the start place (in a scenario set: the scenario's own, bound at once)
      Situation: string                // one or two sentences: what is going on as the book opens
      Present: CastKey list }          // who is there

type Act =
    { Number: int
      Question: string
      Front: Front
      Began: int option                // page
      Ended: int option
      Detailed: bool }                 // its node beats and routes are written

type Arc =
    { Throughline: string
      Ending: string                   // the ending question
      Opening: Opening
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
| ArcDrafted of Arc                              // once, among the opening page's own events
| ActDetailed of act: int * beats: Beat list * cast: CastEntry list
| ActBegan of act: int
| ActEnded of act: int                           // only when its turning point is reached
| PlaceJudged of LocationId * safe: bool         // the safe-place question's answer for a new place (§7)
| BookClosed                                     // after the last act's turning point (§6)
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
    | FrontFilled of act: int    // the front's outcome happened: the turning point must fit the new situation
    | Drift of pages: int        // the party has ignored the arc
    | ActBreak of act: int
```

Evolve copies them in, as for every event. Decide-like checks (§8) live in `Arc.fs` and run before an event is
made. All of these are bookkeeping to the stuck test (`Pacing.substantive`), as `NotebookUpdated` is. This changes
`World` and `Event`, so it needs a DECISIONS entry (PLAN: Core contracts are load-bearing).

## 5. Who decides what

| Part | Owner |
|---|---|
| When the arc is written; when an act is detailed; when an act begins | Code |
| When an act ends | Code, and only on its turning point reached (the beat question) |
| How many acts, beats and routes; every key | Code |
| Whether a place is safe | The arc writer's choice for its own places; for a new place, one narrow yes/no question (§7) |
| Where pacing pressure applies | Code: only outside safe places |
| Whether a draft is usable: counts, links (every route's `Via` and every `Needs` is a cast key; every beat has 3 routes; every cast entry is used), lengths, no party member in the cast | Code |
| Which beat the story leans toward now (the aim); when the turning point is pushed | Code |
| Binding a cast entry to a world id | Code: the exact-name match (§6) |
| When a revision happens, and which parts it may touch | Code (§8) |
| Whether a revision's edits are legal | Code (Core refuses) |
| The arc's words: throughline, questions, opening, beats, routes, cast, fronts | Model: the **arc writer**, constrained calls, before the opening and at act breaks only |
| "Did this page show <beat>?" | Model: one narrow yes/no side question, both option orders, odds, threshold |
| Which edits a revision makes | Model: the **reviser**, one call that picks from a menu of legal edits (enums of keys that code allows), and writes the words |
| How a beat shows on the page | Model: the Resolver's beat and ops, checked by `Decide` as always |

The Resolver's schema does not change. The Interpreter, the Narrator and every players'-view prompt (asker,
suggester, chronicler, titler, player-bot, quiz) never see the arc.

## 6. When the arc is written

**Before the opening page** (Ryan, 17 Dec). The order of a new story becomes: the world and party (today the world
roller and the new-story form; later the quest builder, §6.1), then the arc, then the opening page written from the
arc's opening. The arc's events (`ArcDrafted`, and `CastBound` for anything already in the world) are among the
opening page's own events, after `StoryBegan`.

**The calls** (each a small JSON schema from `Engine/Schema.fs`, each checked by code before the next):

1. **Spine:** throughline, ending question, the opening (start place, situation, who is there), and for each act
   its question, its front (name, owner as a cast entry or nobody, wants, 3 to 5 steps, pace) and its turning point
   (one sentence).
2. **Act 1 in detail:** three node beats, each with what happens, its lead and the cast it needs; new cast entries
   with name, kind, role, wants, and for a place whether it is safe (an enum: Safe or Dangerous).
3. **Routes:** three for each beat of act 1, turning point included, each sited on a cast entry or anywhere.

**The opening page from the arc.** The opening's place becomes the start (`OpeningSpec.StartName`, its description
and visual come from the cast entry). The opening's people are created on the opening page and bound. The opening
page's request gains the situation as its brief. In a scenario set (bell, compass, greyhollow) the start place is
the scenario's own: call 1 is told that the story starts there, and only the situation and the people are new. So
the sets keep their bible, place and party, and only the opening page differs between head and new.

**Cast already in the world.** The world may hold places, people and things before the arc is drafted (the start
place, and in a later book everything of the earlier one). Calls 1 and 2 may name them as cast by id, from an enum
of the world's non-player ids (the plotter's `OwnerId` does the same), and such entries are bound at once. Party
members are never cast: code drops one that a draft names (22 Dec; it refused the draft before, and the retry often
named them again, #223).

**Companions' stakes.** Call 1 is asked to tie at least one beat of each act to a party member's concept line (BG3,
§2). Code does not check it; step 1's read does.

A failed or refused call is tried once more. If the spine still fails, the story opens as today (the opening page
from the form alone) with no arc, and the arc is asked for after the next turn page, as in the first design. If a
later call fails, the arc keeps what passed, and the missing part is asked for after the next page.

**Size.** Three acts. No page budgets: an act ends only when its turning point happens (Ryan, 17 Dec).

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
- **Clues are sited at once** (Ryan, 17 Dec: "Site clues at once", after smoke runs 1 to 4 ended no act). When a beat
  becomes the aim, code makes or picks the people, places and things its routes are at: an entry whose namesake is in
  the world is bound to it; otherwise a person or thing is made where the party is, a place with an exit from where
  the party is, by setup-style ops (`ArcStep.siteRoutes`, `StoryArc.unsited`). So the clues can be found as soon as
  the party looks. Three routes a secret, two clues on offer before it enters the notebook, three beats an act: all
  kept. The page's rest between finds (`Notebook.clueRest`) is kept: in smoke runs 3 and 4 it cost one page a secret,
  while the losses were pages with no clue on offer (sites not made) and offered clues not found
  (`docs/design/story-arc-step2.md`). This replaces the plot step's rule of writing no world ops, for these entries only.

A near miss ("Oriel the Fence" for "Oriel") is the known risk. The smoke run measures the bind rate (§11 step 2).
If it is poor, a narrow question ("Is <new person> the story's <name>, <role>?") is the next step, not a looser
code match.

**After the ending the book closes** (Ryan, 17 Dec). The page on which the last act's turning point is reached is
the climax. The next turn page is the last: its Resolver note asks it to close the story by the ending question's
answer. Then code records `BookClosed`, and the book takes no more turns. Starting a new book with the same world and
party, gear and powers carried over, is its own ticket (§13).

### 6.1 The quest builder (its own later ticket)

Built as #222: see `quest-builder.md`.

Ryan (17 Dec): a new story begins with a question-and-answer session about the world, the main quest, the major
people and what they are like, and places to visit. It fills gaps without saying so, steers the player away from
what will not work, and fleshes out what was left open. The player may ask questions too. Its output is the input to
the spine call. Only the shape is given here; the ticket designs it.

| Part | Owner |
|---|---|
| The topics and their order (world, main quest, people, places), when a topic is covered, when the builder ends (all topics covered, or the player says "begin") | Code |
| What is in range: the SRD 5e classes, gear and creatures. Code lists them; class and gear stay enums | Code |
| A follow-up question, an answer to the player's question, a suggestion for a gap | Model, in words, one call a turn |
| "Does this answer fit a fantasy world with the SRD's classes and gear?" | Model: a narrow yes/no question. On NO the builder offers the nearest fantasy form: a spaceship becomes a sailing ship of the void with a spelljammer helm, never lasers |
| The brief: a typed record of the answers (premise, main quest, people with name and nature, places with name and whether safe), filled in where the player left gaps | Model: one constrained call at the end; code checks it |

What the player says is a fixed input to the arc: the spine call must use the brief's people and places as cast and
keep its main quest as the throughline. What the arc adds (the secrets, the fronts' steps, the turning points) the
player is not told. Each scenario set gets a frozen brief, so evals need no dialogue.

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
   - The act ends when its turning point is reached (`ActEnded`), and only then. The next act begins and is
     detailed (an act break revision, §8). After the last act, the book closes (§6).
   - When the front's clock fills, its outcome happens off-page (a `Meanwhile` note, as for any clock step) and a
     `FrontFilled` revision rewrites the turning point to fit the new situation (§8). The act goes on.
   - **The push**, outside safe places only. After `driftAfter` (8) turn pages without progress the aim's unfound
     routes move to anywhere, as stranded secrets do today (`Notebook.resite`). After 8 more, the aim comes to the
     party: the next stall nudge (`Complication`) carries the beat instead of a clock step. This is the proactive
     node of node-based design, triggered by code.
4. **Code: the tension level** (#211 asks code to own it): whether the party is in a safe place, and how full the
   act's front is (low, rising, close). It is shown to the plotter and the reviser, never to the Resolver.
5. **Code: the aim.** The beat the story leans toward now: the waiting node beat with the most found routes (the
   first of equals), or the turning point when it is in reach. One beat at a time.
6. **Code: callbacks.** Every 8 turn pages, code picks one bound cast entry, or a person or place that the party
   met at least 8 pages ago, alive, and not seen in the last 5 pages. It is given to the plotter as "bring back".

**Safe places** (Ryan, 17 Dec). Pacing pressure depends on the place. In a safe place (a town, an inn, a camp)
the party can rest, explore, trade and talk with no pressure. Elsewhere the story pushes them on.

- **Which places are safe.** The arc's own places carry the arc writer's choice. For any other place, when a page
  creates it, one narrow question: "Is <place> a safe place to stop, where the party can rest, talk and trade
  without danger, such as a town, an inn or a camp?" Both option orders, odds, as the other side questions. A YES
  in both orders at the threshold makes it safe; anything else, a failed call included, makes it not safe. The
  answer is stored once (`PlaceJudged`) and never asked again. The start place is asked on the opening page.
- **In a safe place:** the front's clock does not tick (a long rest there does not tick it either); drift is not
  counted; no push. The notebook's own side clocks and its stall nudge follow the same rule, so a party that sits
  and talks in camp is not nudged. This changes the notebook's default play, so the stuck mark (§11 mark 7) counts
  only pages outside safe places, and safe-place stuck pages are reported.
- **Lingering in a safe place is the player's decision, not drift** (Ryan, 17 Dec). The arc never pushes the party
  out of a safe place: no note, push, complication or revision asks them to leave, and the drift trigger (§8), the
  stall nudge and every idle-page count skip safe-place pages. A safe-place page neither adds to a run of idle pages
  nor breaks one.
- A safe place stops being safe only by a revision or a later ticket; a fight there does not change the answer.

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
- **Clocks.** When an act begins, its front becomes a notebook clock, owned by the front's owner once bound, with
  `Every` from the front's pace (`Notebook.pagesPerStep`). It ticks only outside safe places. It takes one of the two
  running slots; the plotter may write one side clock. A front whose owner dies stops, as any clock does; that
  triggers a `FrontStopped` revision (§8).
- **`Notebook.needs`** is then mostly met by code. The plotter is asked for a scene after every answered scene, as
  now, and for a secret or a clock only when the arc leaves a slot free.
- **The plotter's request** gains three lines: the act's question with the tension level ("act 2 of 3, a safe
  place, the front close to its end"); the aim beat; and the callback when one is due. In a safe place the plotter
  is asked for a calm scene (rest, talk, trade, a callback) rather than a push toward the aim. Its scene questions stay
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
| **Front stopped** | The front's bound owner is `Dead` (its notebook clock stops, as any clock does). | `NewFrontOwner` and up to 1 more edit. With no edit, the act goes on without a front, and the push still applies. |
| **Front filled** | The front's notebook clock is full. | `RewordBeat` of the turning point, and up to 1 more edit, so that the turning point fits what the outcome changed. |
| **Drift** | `driftAfter` (8) turn pages outside safe places in a row with no arc progress: no route clue found, no beat reached, no cast bound. Counted like `strandedAfter`. | Up to 2 edits, most often `AddRoute` sited on someone or something present now. |
| **Act break** | `ActEnded` (the turning point was reached). | The next act is detailed. Up to 6 edits to later acts, and the throughline and ending question may be reworded. |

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
revision must `MoveBeat` a node beat into the turn or `RecastBeat` it: Core refuses a revision that leaves the act
with no turning point that can still happen. If no legal revision comes, the reviser is asked again after the next
page. The act stays open meanwhile; it never ends without its turning point.

**Distance**, computed by code for each revision: the number of edits; their kinds; the share of the arc's waiting
beats that changed; whether the throughline changed. Ryan's "slow and coherent" becomes: few revisions, small
distance, and the throughline unchanged except at act breaks.

## 9. What is stored

- `ArcDrafted` and the opening's `CastBound` events are the opening page's own events. After that, the plot step's
  line in `notebook.jsonl` gains `Arc: Event list`, the arc events of that step. `Store.load`
  merges them onto the page, and `Evolve.pageEvents` folds them after the page's events and before
  `NotebookUpdated`. So a torn-out page takes its arc events with it, and a fork keeps the arc as it was at its
  page. A revision is undone by tearing out the page that caused it.
- `StoryView` and `Bound` never read the arc. Leak tests as for the notebook: `PlayersViewTests`,
  `StoryViewTests`, `BoundTests`, and a prompt test that no players'-view prompt holds an arc line.
- **What the arc makes** (#238). A cast entry's role is written in secret, so it stays on the DM's side: in the cast
  entry and a person's `Concept` (read only by the DM's prompts). A person the arc makes looks and is described as "an
  ordinary-looking person in everyday clothes"; a place or thing is described by its name. Until the words the players read
  name it (a page's narration, summary, picture shot or a table answer; one identifying word of the name, as the name
  writes it), the party has been there, or it is in the party or their hands, everything the arc made, the opening's people
  included, is hidden from the players by one rule, `Core.PlayersView`: the book, the quill's commands and checks, the
  turn's own command parse, the asker's prompt and schema, the picture's cast, and the eval player-bot. The DM screen
  shows the opening's arc-made people as "the DM's arc changes" unless spoilers are on. Follow-up #243: the plain look
  stays after the reveal.
- **The DM screen** (`docs/design/dm-screen.md`) shows the arc behind a spoiler toggle, like the notebook (Ryan, 17
  Dec): fetched only when the reader opens it, never in the live stream; arc events read "the DM's arc changes"
  until then.
- No switch. Ryan's rule (16 Dec): a feature that passes its gate has no switch, and an A/B compares a head build
  with the new build. Stories saved before the arc get one after their next turn page (its opening is then the
  story's present place and situation).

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
| **Latency.** The arc calls add seconds before the opening page and at act breaks. | Story-start seconds; plot step p50 and p95. | Before the opening there is nothing to hide them behind: a wait of a few calls at the start. At act breaks they run behind the picture. Ryan has said a few seconds do not matter. |
| **An act that never ends.** A passive party finds nothing, or sits in a safe place. | Acts ended on the passive set; pages per act. | Outside safe places the push brings the aim to the party, and a filled front rewrites the turning point to come to them. In a safe place nothing pushes, by Ryan's rule. |
| **A wrong safe-place answer.** A bandit camp judged safe stops all pressure there. | Hand read of every `PlaceJudged` in the smoke run. | YES in both orders at the threshold; a failed call means not safe. |
| **The opening from the arc is worse** than today's opening from the form. | Hand read of the 9 openings (step 1); the judge on page 0. | The scenario's place, bible and party stay fixed; only the situation and people are new. |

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
  an old secret found, no step of an old clock seen, no old quest noted). Safe-place pages are skipped: they neither
  add to a run nor break one.

**Today's runs have no safe-place data.** Step 0's figures on saved runs therefore count every page. They describe
today's play and are not the comparison for a mark. Every mark built on idle pages (`LongestUnlinkedRun`, stalls,
stuck pages, drift) compares new with the head runs of step 4, whose places are judged offline by the same safe-place
question before the runs are compared.

Runs to rescore: the notebook-on long runs in the main checkout's `evals/runs` (`20261212-184303-nb-long-new`, with
fail forward on, and the `rc-long` and `rc2-long` pairs, whose arms must be checked first). No soak run exists yet
(#32's GPU run was never made), so the soak figures wait for step 4's head run. If these show no drift on today's
long runs, the arc is built anyway (Ryan, 17 Dec): step 0 is the baseline that the arc must beat, not a gate.

**Step 1: the arc writer (spike, `spikes/phase7/arc_draft.fsx`, the real `Prompts`).** For the 9 openings (bell,
compass and greyhollow, 3 seeds each), drafted before the opening with the scenario's start place given: the share
of arcs that pass code's checks on the first try and after one retry, and the call times. A fresh reader reads the 9
arcs and their opening pages with one rule: each beat is page-sized, a situation and not a deed, and the opening is a
strong start that fits the scenario. Mark: 8 of 9 pass code's checks, and 7 of 9 pass the read.

**Step 2: the smoke run** (`run long --seeds 1`, not counted). It must show an arc written, an opening page from it, a cast entry bound, a
beat reached, an act ended, a place judged, and no turn failure. It reports the bind rate (due entries brought in with the matching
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

1. *Act progress, long set:* at least 4 of 6 stories end act 1 within 24 turn pages. An act ends only on its
   turning point, so this is not met by construction; a turning point rewritten after a filled front counts.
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
7. *Stuck, passive set:* `StuckPages` and `LongestUnlinkedRun` on pages outside safe places, on new, no higher than
   the higher of step 4's head runs on the same kind of pages (head has no judgement of places, so its pages are
   judged offline by the same question, once, before the runs are compared; the step 0 baseline is not used here). Stuck pages in safe places are reported: Ryan's rule allows them.
8. *Leaks:* every `ArcLeaks` hit (a 5-word window shared with an unreached beat or an unbound role line) and every
   `NoteEchoes` hit read by hand; none gives away a beat before it is reached.
9. *Health:* `TurnFailures` 0 and no invariant violation on every run; dev `GameWords` at most 5%, `LengthOk` at
   least 80%, `OpRejectionFirst` at most 25%; long quiz from page 8 no worse than 5 points below head.

**Reported, not marks:** arc counts per story (acts ended, beats reached, beats lost, cast bound, bind rate,
pushes, revisions by trigger, distance, places judged safe, pages in safe places); story-start seconds; plot step and arc call p50 and p95; the judge's Coherence; the dev and soak
figures that have one run each, with no noise.

## 12. Decided (Ryan, 17 Dec)

Ryan's answers to the six questions of the first draft, relayed by the coordinating session. Also in DECISIONS.

1. **The arc comes before the opening**, and the opening page is written from it (BG3's tadpole story starts on a
   crashing ship, which nobody could work out from the ship). New stories get a quest builder (§6.1), its own ticket.
2. **An act ends when its key event happens, never after a page count.** Pacing pressure depends on the place: safe
   places add none, so the party can rest, explore, craft and talk; dangerous places push the party on (§7).
3. **After the ending the book closes.** The player may start a new book with the same world and characters, gear
   and powers carried over (they will max out in time). Companions are new too: some of the arc's people can join
   and leave the party over the story, as in BG3. Both are their own tickets (§13).
4. **A broad arc up front; each act refined and fleshed out as the party reaches it.**
5. **Build anyway.** Step 0's counts are the baseline the arc must beat, not a gate.
6. **The DM screen shows the arc behind a spoiler toggle**, like the notebook (§9).

## 13. Proposed tickets

- Quest builder: a question-and-answer session that writes the story's brief before the arc (§6.1)
- Sequel books: start a new book with the same world and party, gear and powers carried over
- Companions: the arc's people who can join and leave the party
- DM screen: the arc behind the spoiler toggle
- Relationship graph: typed links between people, places, factions and secrets (§14)
- Side quests: small arcs drafted when the party takes up a hook (§15)

## 14. Relationships as a graph (Ryan, 17 Dec)

**The gap.** `Character.Attitude` (`World.fs`) records only how a character feels about the party. Nothing records
how characters feel about each other (Hilde distrusts the mayor), kinship, who serves whom, factions, who knows
which secret, or which clue points to which place or person. Fronts, the Three Clue Rule and node-based design are
all graphs, and the arc (§4) holds part of one already: routes point to beats, beats need cast.

**Built (#226, 21 Dec; Core only).** `Core/Links.fs` decides changes, `Core/Graph.fs` answers questions, and the
types are in `World.fs`. Nothing in play writes or reads links yet. No prompt or schema changed.

```fsharp
type Node = Entity of EntityRef | Faction of FactionId | Secret of BeatKey   // a secret is an arc beat's lead

type LinkKind =                     // no case has a field, so it can become a schema enum as it is
    | FriendlyTo | HostileTo        // person to person, both outside the party
    | ParentOf | SiblingOf | SpouseOf | RelativeOf
    | Serves                        // person to person or faction
    | MemberOf | Leads              // person to faction
    | BasedAt                       // person or faction to place (a home, a seat)
    | Concerns                      // secret to anyone or anything

type Link = { From: Node; Kind: LinkKind; To: Node }        // a claim, true or not; its own key

type Supposed = { Holder: CharacterId; Other: CharacterId } // Holder thinks Other takes it as true

type LinkRecord = { Link: Link; Holds: bool; KnownBy: Set<CharacterId>; Supposed: Set<Supposed> }
```

- **Who knows what** (Ryan, 18 Dec). `KnownBy` holds everyone who takes the link as true. `Supposed` is the second
  level, and the types allow no third. Falsehood is worked out, never stored: a link that does not hold but has a
  knower is a lie or old news, and a missing `Supposed` pair means "thinks they do not know", which may be wrong. A
  liar is in `Supposed` but not in `KnownBy`: they know that the listener believes it.
- **The party** (changed 22 Dec, for companions, #224). Each person's mind is their own, party members too. What one
  member hears or finds out, every member of the party at that moment learns (`Links.sharing`). "The party" is
  `world.Party` when reading, so no record changes when a companion joins or leaves. They bring what they knew, and
  they keep what they heard. Members can disagree: a companion knows what they hid before they joined, and can tell it.
- **Requests** (`Links.Request`), each checked by `Links.change`:

| Request | Effect |
|---|---|
| `Found name` | A new faction. Its id is unique across all kinds of id |
| `Make(link, openly)` | It holds. `openly` know it, and know that the others know. The person it starts from always knows it, except for kinship (a lost child may not know) |
| `End link` | It no longer holds. The person it starts from knows (except for kinship); everyone else goes on believing it |
| `Tell(link, by, hearers, overheard)` | True or not. Both groups believe it, except the person the link starts from: nobody can be told what they feel or whom they serve, and a party member denies a false claim to the party. Speaker and hearers know that they all know. An eavesdropper knows that they know, and they do not know about the eavesdropper. All must be up (not down or dead) and in one place |
| `FindOut(who, link)` | They learn whether it holds |

- **Checks.** Both ends exist and differ, and the kind fits them. A sibling, spouse or relative link is the same link
  both ways round. One person has one feeling for another, a pair has one kinship, a person has one home and a faction
  one seat. A new one displaces the old one, and nobody believes both. `Invariants.check` covers all of this.
- **Events.** `FactionFounded` and `LinkChanged(record, cause)`. The event carries the whole record after the change,
  so the fold only copies it in. The cause (made, ended, told, found out) keeps who told whom in the log.
  A link that gives way to a rival has its own cause, `Displaced by`, whether it held or was only believed.
- **Old logs** load as before. The world is folded and never stored, an old log has none of these events, and no stored
  record gained a field, so `LogVersion` stays. The web follows tear-out and fork.
- **Questions** (`Graph`). A view is a list of links: `truth`, `believedBy who`, `supposedOf holder other`,
  or `secretFrom holder other` (what they know and think the other does not). Each takes a list of people: one person,
  or `world.Party`. `touching`,
  `within steps` and `path` work on any view and walk links both ways. So "what does X know about Y" is
  `touching y (believedBy [ x ] world)`. The order of answers is fixed.
- **Hidden or known.** There is no `Known` flag. The players' view starts from `believedBy world.Party`. It is not ready
  to show as it is: names that `PlayersView` still hides and `Secret` keys must be left out, and so must what a companion
  has not told. It must also never say which links are false: `truth` is for the DM.

**Changed from the 17 Dec sketch, and why.**

- No `SetLink` and `EndLink` ops yet. Nothing may ask a model for them in this ticket, and a new `Op` touches every
  match on ops. The Resolver ticket adds them and passes them to `Links.change`.
- `Knows` is gone: every link has knowers. To know a secret about Oriel is to know the link "a1 concerns Oriel".
- `Feels of Attitude` is `FriendlyTo` and `HostileTo`. Indifferent is no link.
- No `Since`: the page that holds the event says when.

**Left out.**

- Notebook secrets that are not arc beats: they have no key, and giving them one changes a stored record.
- `ClueTo` links from the arc's routes: set pieces (#254) are changing that code, and no question needs them yet.
- What an NPC wants to hide or show, and doubt. A caller leaves out of `hearers` anyone who does not believe it. The
  NPC's choice to tell, hide or lie belongs with #263.
- New feelings to or from a party member (a companion keeps those from before they joined): `Character.Attitude` holds the first, and the players decide the second.
- News: a link change does not count as progress in `Pacing.substantive`. The ticket that first writes links in play
  decides this.

**Later tickets.** Each is its own change with its own eval.

1. *The arc writer* gives its cast links and factions. Core turns them into `Make` requests with nobody told, in the
   page's `Arced` events, once both ends are bound. The reviser gets `within 2` of a dead front owner to pick a new one.
2. *The prompt slice* lists `believedBy world.Party` links that touch the people present, capped at a few lines. A name that
   `PlayersView` still hides must be left out. The Resolver also needs the truth behind a lie it plays: decide there
   what it may see.
3. *The NPC question* (#263) gets that person's own `believedBy`, and `secretFrom` them to the party. Its answer
   becomes a `Tell` (true or a lie).
4. *Writers in play*: the Resolver's ops, or a narrow question ("On this page, did <A> tell <B> that ...?").
   A refusal can give the truth away. "The link holds already" and "they know that already" depend on what is true, so
   a model that speaks for the players' side must not read them in a repair.
5. *Sequels* (#223). A `Secret` is a beat key of this book's arc. A new book has a new arc, so its carry-over must drop
   or rekey `Secret` links, or `Invariants.check` fails (or, worse, the key names another beat).
6. *The DM screen* (#225) draws the web behind the spoiler toggle, with lies marked. Until then a link event reads
   "the DM's web of links changes".

**Uses.**

- **The arc.** Fronts (an owner who leads a faction, people who serve them), factions, routes as `ClueTo` links,
  and later the companions' bonds. The reviser can ask "who else is linked to the dead owner?" to pick a new one.
- **The prompt slice** (`Engine/Prompts/Slice.fs`). Today the slice lists who and what is present. With the graph
  it also lists the party's links of the people present, and the people and places one or two links away, capped at
  a few lines, so the Resolver knows that the mayor's clerk is Hilde's brother when only the clerk is in the scene.
- **The DM screen** (#225) can draw the graph later, hidden links behind the spoiler toggle.

**Who writes links.**

| Writer | What |
|---|---|
| The arc writer | Its cast's links, hidden, checked by code with the arc (§6) |
| The Resolver | Later, through ops of its own, with node enums of what is present and the kind enum, checked by `Links.change` |
| A narrow yes/no question | Where a judgement is needed, for example "On this page, did <A> turn against <B>?", asked only when both are present and linked |
| Code | Nothing of its own: it checks every request |

**Eval, written before any build.**

- A new quiz kind (its own commit, before the change): `Related`, "Is <A> <link> <B>?", YES for a known link told on
  a page, NO for two people with no link or another kind. Asked as today from the story-so-far lines (memory), and
  once more from the full slice (what the Resolver sees). Mark: from the slice, new at least 10 points above head
  from page 8.
- Hand read: 20 pages of the long set where two linked people are present, read by a fresh reader: does the page act
  against a known link that no page ended (the guild's man helps the guild's rival with no reason)? Mark: new at most
  half of head.
- Reported: links per story by kind, `SetLink` and `EndLink` rejections on the first answer, slice length.

## 15. Side quests (Ryan, 17 Dec; design settled 22 Dec, #227)

The arc's pacing applies to the main quest only. A side quest is a small standalone adventure in the same world: a job
taken in the village, done, and paid for. This section replaces the sketch of 17 Dec. The changes from that sketch, with
the reason for each, are in §15.7.

### 15.1 Hooks

A **hook** is a job someone or somewhere holds: a title and one line saying what is asked and when it is done. It is
only words until the party takes it.

- **Holder.** A place (a notice board, a tavern counter, a guild hall) or a person there, as part of who they are.
- **A hub is a place judged safe** (§7). There is no second judgement. A village, an inn or a guild hall is safe, a
  bandit camp is not, and that answer is already stored.
- **Seeding.** Code says when (`SideQuests.toSeed`): the party stands in a safe place with an arc in play, no side quest
  running, no hook still open there, and none seeded there in this act. One call then writes up to 3 hooks, each with
  its holder from an enum (this place, or a person here who is alive, not hidden and not Hostile): at most 2 held by the
  place and 1 by any person. So a hub is refilled once an act, and only when it is empty. The answer is recorded with its
  place and page even when no hook is kept, or play would ask again on every page there.
- **On offer.** The Resolver's note lists at most 3 hooks whose holder is with the party. None while a side quest runs,
  in a fight, or when the book is closing. Hooks reach no players'-view prompt until a page tells them.

### 15.2 Taking one up

**Code knows by a narrow question after the page**, in the plot step, like the beat question: "Did the party agree to
do this job?" YES or NO, both option orders, threshold 0.8, asked only for the hooks that were in that page's note. The
first YES counts. Any failure changes nothing.

It is not the title word match of the sketch, and not a Resolver op. The Resolver almost never uses a rare choice (0 of
504 for `"new"`, #137), and its request stays byte-identical this way.

On YES, `HookTaken` ties the hook to a quest: the one that the page started, if it started exactly one; otherwise code
starts one from the hook's title and line (`QuestStarted`, in the plot step's events). The draft is a separate step. A
draft that fails is asked for again after the next pages, 3 times in all, and after that the job is an ordinary quest.

### 15.3 The side quest

`SideQuestDrafted`, from one arc-writer call. Five beats, always in this order (the five room dungeon, §2):

| Beat | What it is | Opens |
|---|---|---|
| Hook | The job is taken | It has happened: `HookTaken` |
| Obstacle | A guardian, a puzzle or a talk | At once: the hook says where to go |
| Setback | A twist or a cost | When the obstacle has happened |
| Climax | The job is settled | When the setback has happened |
| Reward | What it was worth | When the climax has happened |

- **The next beat is the only one open**, and each beat's `Lead` says what the party learns that points to it. There are
  no routes, clues or notebook secrets. Three routes exist so that a party can find a beat among several; here the beat
  before leads to the next one. It also keeps side quests out of the notebook's two secret slots, which the main aim and
  the plotter can already fill.
- **When it happens** is as for the main arc (§7): its line is in the note once every bound person, place and thing it
  needs is with the party, needed cast that is not in the world yet is offered by exact name, and the beat question
  decides.
- **`Shape`** is an enum: Rescue, Hunt, Mystery, Heist, Defence, Escort, Feud, Race, Fetch. The enum leaves out the
  shapes of the last 3 side quests.
- **`Stakes`**: a cast person and what they lose if the job fails.
- **`HandIn`**: whom or where the party returns to, or nobody. It must be someone or somewhere the party has seen; being
  in the world is not enough. The hook's holder is always in the quest's cast.
- **A hunt's quarry** (a person its climax needs, but not the holder or the hand-in) may not be someone that a waiting
  main beat needs.

### 15.4 One at a time

A side quest **runs** from its draft until its climax. At most one runs. While it runs:

- no other hook is on offer;
- the main front's clock neither waits nor ticks, a long rest included, and the stall nudge never picks it;
- the page adds nothing to main drift, there is no main push, no main beat is brought to the party, and no drift
  revision is made. A main beat that does happen on such a page breaks the drift run, as on any page. Whether a page
  counts is read on the world before it, so a draft or an end made after the page never makes the count jump. The push
  fires at a count of at least 16, once for a beat;
- main clues, due cast and an open main beat stay on offer: walking into the main story is the party's choice.

**The side quest's own pacing.** Only turn pages outside safe places count. After 12 without a side beat happening, a
cast entry bound or the draft itself, the party has left it behind and it ends. Without this a job taken and ignored
would freeze the main arc for the rest of the book. Nothing brings a side beat to the party: a push like the main arc's
waits until a run shows the need.

**The way back.** With a hand-in, the climax ends the running part (`SideQuestReturning`): the main arc moves again, and
the reward waits, without any push or limit, until the party stands before the hand-in. A side quest that waits does not
count as running, so the party can take another job on the way. Without a hand-in the reward beat is simply next.

### 15.5 How it ends

All by code (`SideQuestEnded` with one of these):

| End | When |
|---|---|
| `Rewarded` | The reward beat happened |
| `QuestOver` | The tied quest failed, or was completed with no hand-in to visit. Completed with a hand-in, before the climax or after it, the reward waits |
| `Broken` | The reward can no longer happen: whom the party was to return to is dead, or only the reward is left and someone or something it needs is gone |
| `LeftBehind` | 12 pages outside safe places with nothing (above) |

The quest's status is read from the world, not from the last page, so a plot step that times out loses nothing. An act
that ends in mid-quest changes nothing for the job, and the new act's front waits. Once the last act has ended, a side
quest has no line, no due cast and no limit; it stays as it was when the book closes.

**Other cast that dies ends nothing.** The usual way to win a hunt is to kill the beast in a fight, and a fight's pages
are asked no beat question. So an obstacle or setback whose cast is gone counts as happened, and the next beat opens. At
the climax code cannot tell a slain beast (done) from a slain captive (failed): the Resolver's `CompleteQuest` or
`FailQuest` says so. Until it does, the climax is not due, and the 12-page limit still holds.

The quest itself stays in the log as it was: a side quest that breaks or is left behind becomes an ordinary quest, which
the Resolver may still finish or fail. Code never writes a quest's outcome, since that is told on a page and carries XP.

### 15.6 State and contract

`World` gains `Hooks` and `Sides`. Neither is stored: they are folded from new events, so every older log loads with
both empty, and undo and fork need nothing. No existing event or type changes shape. A side quest has its own beat type
and its own cast list (keys `s1k1`, never `k1`), so the main arc's rules, metrics and prompts do not see them. The code
is `SideQuests.fs`; the main arc asks only `World.sideRunning`.

### 15.7 What changed from the sketch of 17 Dec

| Sketch | Now | Why |
|---|---|---|
| Each beat has three routes | None: each beat leads to the next | §15.3. It also makes the draft one call. In step 4 the main arc reached 7 beats in 6 stories of 24 pages, so a side quest that needs two clues a beat would outlast the act |
| Hook taken when a quest's title matches | A narrow question | Word matching misses, and a miss is silent |
| `hub: bool` on `PlaceJudged`, its own question | A hub is a safe place | One stored answer less, no change to a stored event |
| Every page judged for which quest it serves, a question on ties, `Serves` stored | At most one runs, and it pauses the main arc | No model decision, no per-page state |
| Several open at once | One runs; any number may wait for the way back | As above |

Kept from the sketch: shapes, stakes, giver and hand-in, ties back never required. `TimeBound` waits for the ticket that
can set it (§15.8).

### 15.8 Not built yet (each lands apart, with its own frozen set or spike)

Parts 1 and 2 are planned in `side-quests-in-play.md`, with marks and costs (22 Dec).

1. **Hooks in play:** the seeding call, the note's lines, the taken question. Frozen set of pages for the question.
2. **The draft in play:** the call, its schema (which leaves out the last 3 shapes: Core does not check that again), the
   note's lines, due cast, the beat question for side beats. The draft comes last in the plot step, after the main push
   and the revision trigger, since both are held back once it runs.
   A spike as §11 step 1, then a story run. Two points it must settle:
   - *The plotter.* `ArcPrompts.plotLines` still leans it toward the main aim; while a side quest runs it must lean toward
     the side beat.
   - *The reward.* With a hand-in it is paid on a page that completes no quest, so the legality question (#245) may ask
     about the coin or the item and refuse it. The likely fix is an open promise, made at the taking and paid by
     `PayPromise`, whose terms the draft or the hook names.
3. **`TimeBound`** (a front that keeps moving during a side quest): nothing sets or reads it yet. A field in the spine's
   schema would change every story's request, so it is a yes/no question asked when the first side quest of an act is
   taken.
4. **Ties back** (an extra route to a main beat, an ally, a companion's own quest) and **counts for each quest**: side
   quests taken, finished and left, pages each. Taking side-quest pages out of the main stall and thread counts changes
   metrics, so it is its own commit before any run it scores.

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
