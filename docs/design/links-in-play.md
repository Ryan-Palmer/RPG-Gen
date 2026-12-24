# Links in play: the first use of the relationship graph (#266)

**Parked 22 Dec: two of the three frozen marks failed** (section 7, "Result"). None of the code is here. The ties call,
its tests and the players' view rule of section 6 are on `claude/links-in-play-745cfe` (b8712e8f), and "built" below
means built there. Here: the frozen arcs (`evals/ties`; both files are now seen, so a redesign needs new ones), the
reader's verdicts (`evals/ties/marks-reader.md`) and the tools (`spikes/links-in-play`).

The redesign, #276, is parked too (`ordinary-ties.md`, 24 Dec).

Design of 22 Dec. Go-ahead in stages, same day: the players' view rule (built), the ties call alone, then stop. It builds on #226 (`story-arc.md` section 14, in v2 since
b788ee53).

**The first use: someone the party meets knows someone the party has not met yet, and can say so.** Old Man Kael works
for Silas the Pale. The party meets Kael on page 4, asks who he answers to, and hears the name three pages before Silas
turns up.

## 1. Why this one

Section 14 planned links between cast people once both are in the world, and a slice of what the party knows. Counted
on saved runs (`spikes/links-in-play/reach.fsx`, no model), that would almost never show:

| Run | Turn pages | An arc person is here | Two are here | An arc person here, and an unmet one in the cast |
|---|---|---|---|---|
| `20261218-094744-arc-long-new` | 137 | 45 | 0 | 45 |
| `20261218-111932-arc-soak-new` | 493 | 143 | 4 | 143 |
| `20261221-192147-253-dev-head-a` | 287 | 119 | 31 | 107 |
| `20261221-202904-253-dev-head-b` | 288 | 82 | 20 | 82 |

- An arc has about 3 cast people, and most are never met: 44 of 195 were bound over the four runs.
- The party starts out knowing no link, so a slice of the party's links would be empty.
- So the useful tie has one end here and the other end unmet. That is possible on about 3 turn pages in 10.
- We found no case of it today. On those pages the narration matched an unmet cast name 17 times. In 11 the name's
  distinctive word is not there at all: the match was on a shared word ("Bram" for "Bram's Brother"). The other 6 were
  read: people arriving, a mention by the storyteller, a guild's seal. None was a person here speaking of someone unmet.

## 2. What it does

1. **The arc writer picks ties.** One new call after an act's beats and routes. It picks from lists and writes no prose.
2. **Core keeps them by cast key**, because the people are not in the world yet. When both ends are bound, Core makes
   the real link with `Links.change`.
3. **The Resolver's DM notes get a line** when one end is here. The Resolver decides whether the person says it.

## 3. The call and its schema

Agent and schema like `arcRoutes`. The spine, detail and routes prompts and schemas do not change.

| Field | Values |
|---|---|
| `From`, `To` | the arc's cast people, by name |
| `Kind` | `FriendlyTo`, `HostileTo`, `ParentOf`, `SiblingOf`, `SpouseOf`, `RelativeOf`, `Serves` |
| `Telling` | `Open` (they would say it if asked) or `Secret` (they would hide it, or it gives away what is to come) |

- 0 to 4 ties. An empty list is a good answer. With fewer than two cast people the call is not made.
- Code drops a bad tie (both ends the same, a repeat, two feelings or two kinships for one pair). It never asks again.
- A failed call means no ties. The act's beats and routes stand.
- A tie does not count as a use of a cast entry (`StoryArc.unused`), so ties cannot keep extras alive.
- Many cast "people" are groups ("The Hollowed", "The Toll-Keepers"). `Serves` and the feelings still fit them.

## 4. Core

- `Tie = { From: CastKey; Kind: LinkKind; To: CastKey; Open: bool }`, in a new event `TiesDrafted of Tie list` among
  the arc's events, folded into a new list `World.Ties` (not into `Arc`, which `ArcDrafted` stores). No stored record
  gains a field, so old logs load as before.
- When both ends are bound, code asks for `Request.Make`: an open tie is known to both ends, a secret one to `From`
  only. Code names those people in `openly`, because Core gives a kinship no knower of its own. The party is never told
  by this.
- **A tie with an end in the party is neither made nor shown** in this ticket; #224 decides what a companion says. `Make`
  tells everyone in `openly`, and a party member shares with the whole party (`Links.sharing`), so naming a companion
  there would tell the players at once, a secret kinship too. Core also refuses a feeling to or from a member.
- `ReplaceCast` is refused for an unmet person with an open tie to someone already met. A page may have named them.
  Any other replaced entry loses its ties.
- A tie or a link made by the arc is not news (`Pacing.substantive` is false).

## 5. The prompt

In the DM notes, beside "WHAT THEY WANT", at most 3 lines. The wording is not final:

```
WHO THEY KNOW (they may say so when asked, or when it fits; the other person is not here):
- Old Man Kael [kael] works for Silas the Pale
```

- It gives the other person's name and the tie, never their role or aim.
- Shown when one end is here and alive and the other is unmet and not here. Once both are met, it is no longer shown.
- **Unmet** means not in the world yet, or placed there quietly by the arc and not yet shown on a page
  (`PlayersView.unrevealed`). The table in section 1 counts only the first, so it is a lower bound.
- **It stops.** Code drops the line once a page shown it names the other person (by a word the two names do not share),
  or after 4 pages. Both are read from the saved pages, so nothing new is stored. A false match only costs the line.
- Only the Resolver gets it. It is not in the state slice, which the Interpreter reads too. The Narrator learns it only
  from the Resolver's beat. With no tie to show, the request is byte-identical to today's.

## 6. How a secret stays out of the players' view

**A secret tie is in no play prompt.** "Shown, but do not tell" does not hold with a model, so code leaves it out. It is
stored for #263 and the DM screen. The option earns its place now: it is where the writer puts a tie that would spoil
the story, instead of offering it as open.

- The Interpreter, Narrator, asker, suggester and chronicler are not given ties at all.
- The writer's call sits inside the existing spoiler span. On the DM screen a tie event reads as neutral words.
- Tests: no tie words in any page reply or in the DM screen before the spoiler toggle (extends #225's test); no secret
  tie in any Resolver request.

**A name heard is not a person seen.** Today `PlayersView.unrevealed` counts an arc-made person as known once any page
names them. If Kael names Silas on page 4 and the arc quietly places Silas on page 7, the players' view would show him
there at once. So for people the arc places after a page, the words of earlier pages do not count. A test covers it.
This changes the view in stories with no ties too. So before the build, a replay on saved runs (no model, like
`spikes/spoilers-239/gaps-replay.fsx`) counts the pages whose view changes, and each kind of change is read.

*Built and replayed, 22 Dec* (`spikes/links-in-play/heard-replay.fsx`, every saved run with an arc but the crashed one):
34 runs, 5,847 turn pages, 65 people placed after a page, **0 pages changed**. Today nobody is heard of before the arc
places them. A control that writes each name into the page before the placing page shows that the replay can see a
change: 56, 9 and 0 pages change on three of the runs. Things and places keep the old rule.

*Corrected the same day.* The first version (bb79f585) also ignored the words of the placing page itself. It broke five
tests, and it hid Wenna in the frozen view set's fixture `view-shore` (#247), which would have changed that set's
requests. The numbers above are for the narrower rule. **Known gap:** a person first spoken of on the very page after
which the arc places them is shown at once, as today. Step 2 should count it.

**What this does not stop:** the Resolver already reads an arc person's role as their `Concept`. If the role itself
gives the secret away, it can still leak, as it can today.

## 7. How it is measured

Proposed marks. They are frozen in a commit before the first run, and every run needs the coordinator's yes. Head and
new are separate builds, with no switch.

**Step 0, no model.** The metric, in its own commit: for each story, the ties shown, on how many pages, and the pages
that name the other person. It only finds pages to read, since a one-word match is often wrong. A reader then marks each
page: does it tell the reader of this tie?

**Step 1, the writer alone, on saved arcs** (frozen 22 Dec with this section, before any prompt was written). Each arc in
`evals/ties` is as the arc writer left it with act 1 in detail, before the opening: the moment play would ask.

- `tune.jsonl`: the 6 arcs of `arc-long-new`. Wording is tried here only, in at most two rounds.
- `marks.jsonl`: 22 arcs of `253-dev-head-b` (all have two or more cast people). Run once, 3 repeats, 66 calls.
  `compass-woods` 2 and 3 are left out: their casts were partly read for this design. Whoever words the prompt does not
  read this file.

What counts is a tie after code's checks. A failed call counts as an arc with no tie.

1. **There is one to tell.** At least 17 of the 22 arcs have an open tie in at least 2 of the 3 repeats.
2. **Ties fit.** A fresh reader sees each arc and its ties from repeat 1, without `Telling`: "do both people's roles and
   aims allow this tie, in this direction?" Yes on at least 8 in 10.
3. **Open ties are safe to tell.** The same reader, on the open ties, told nothing of the marks: "if the party heard this
   when they first met either person, would it give away a beat or a turning point?" Yes on at most 1 in 10.

Reported: secret ties and their share, ties by kind, dropped ties and why, seconds (p50, p95).

**If any fails, stop.**

*Tuned, 22 Dec, both rounds used* (6 arcs, one repeat each). Round 1 (`266-tune-1`): 2 of 6 arcs had an open tie, and `Serves`
often pointed the wrong way. Round 2 (`266-tune-2`) says who gives the orders and makes `Secret` the exception: 5 of 6
arcs. Its wording is the one the marks run uses.

**Result, 22 Dec: marks 2 and 3 fail, so this stops here** (`266-marks`, run once; the reader's verdicts are `evals/ties/marks-reader.md`).

| Mark | Needed | Got | |
|---|---|---|---|
| 1. An open tie to tell | 17 of 22 arcs | 20 of 22 | pass |
| 2. Ties fit | 80% | 42 of 55 (76%), 15 of the 42 borderline | **fail** |
| 3. Open ties give a beat away | at most 10% | 9 of 30 (30%), 6 of the 9 borderline | **fail** |

- **`Serves` is the trouble.** It is wrong on 8 of 24, and 6 of the 7 open ones give a beat away ("Captain Vane serves
  the Tide-Callers" says who took the bell). It is also the tie this design is about: "I work for Silas the Pale".
- Of the other 23 open ties 3 give a beat away, but many of them say little: the law hates a smuggler.
- Many cast "people" are groups, spirits or mindless dead, who fit few ties.
- Reported: 163 ties over the 3 repeats, 76 secret (47%). `HostileTo` 75, `Serves` 67, `FriendlyTo` 13, `SiblingOf` 5,
  `ParentOf` 3. 34 dropped: 29 tied a person to themselves, 5 clashed. No call failed. 1.5 s p50, 2.3 s p95.
- One reader, read once. Mark 2 is a near miss; mark 3 is not. The split by kind was seen after the run, so a rule built
  on it needs new arcs to test it.


**Step 2, stories:** `run long --seeds 2` and `run dev --seeds 3`, for head-a, head-b and new. A story
counts when a person with an open tie to someone unmet was here on at least 3 turn pages, told or not. With fewer than 6 such stories the run decides nothing, and more seeds are needed.

4. **Told:** at least half of those stories tell a tie. This is partly met by construction, so mark 5 matters more.
5. **Noticed:** a fresh reader gets 12 pairs, new against head, same scenario and seed, pages only, order shuffled: "in
   which story do the people seem to have lives and ties of their own?" New in at least 10 of 12. The pairs come only
   from stories that count by the rule above, long and dev together, each used once. With fewer than 12, the mark is
   not read and more seeds are needed. Head-a against head-b on the same stories is read in the same batch as the
   control.
6. **No nagging:** at most 1 in 5 of those stories tells the same tie on 3 or more pages.
7. **No secrets:** no page tells a secret tie. `ArcLeaks` and `NoteEchoes` hits read by hand: none gives a beat away.
8. **Nobody arrives early:** people bound while not due, at most the higher head + 1. Naming Silas may tempt the Resolver
   to bring him in. A person the player's own words went looking for does not count: that is the feature working.
9. **Health:** `TurnFailures` 0, no invariant breaks, `OpRejectionFirst` within 3 points and `LengthOk` within 5 of the
   nearer head.

Reported: the call's seconds (it adds to the wait before the opening, and to the plot step after a page that drafts an act; no other page gets a new call), ties by kind, dropped ties.

Section 14's `Related` quiz and its read of pages with two linked people do not fit yet: two are seldom here together.

`compass` holds a whole arc (an earlier line here said it did not). The call is built (`ArcStep.ties`) but not wired into
play, so nothing needs recording now. Wiring it in for step 2 adds a request, so `compass` must be recorded again, and
`skirmish` checked.

## 8. Left for later

- The party learning a tie (`Tell`, `FindOut`), and with it the party's links in the slice. That slice cannot show
  `believedBy world.Party` as it is: it holds what a companion has not told the others, names `PlayersView` hides, and
  `Secret` keys. Until then code only guesses from the page's
  words that a tie was told.
- Lies, false beliefs, and what one person thinks another knows.
- #263's question reading the person's own links, secret ones included.
- Factions, places (`BasedAt`) and `ClueTo`.
- People the story makes outside the arc, and ties to the party.
- The reviser choosing a dead owner's successor from their links; the web drawn on the DM screen.

**For #223 (sequels):** ties are keyed by this book's cast, so a new book must start with none (`World.Ties`), as with
`Secret` links. A link already made between two people carries over.
