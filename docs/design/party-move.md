# Party movement as a focused question (#182)

From the #179 prose audit (`docs/design/prose-audit.md`). Written 11 Dec, before any model run.

## 1. The fault

The party moves when the Resolver writes `MoveParty` or a `CreateLocation` with `PartyEntersNow` true, inside its
large answer. On the Resolver main set (6 saved runs, 3 repeats each) `moved` was right 61 of 72 times. The shore
path item ("We follow the shore path to wherever it leads") was right 8 of 18. Of the 11 misses:

- 8 were a lone `MoveParty`. It can only name a place that exists, so it named the party's own place, and
  `Mechanics.shapeMoves` dropped it (#131).
- 2 made the place with `PartyEntersNow` false.
- 1 did not move at all.

#137 tried a `"new"` value in `MoveParty`'s enum. Gemma wrote it 0 times in 504 answers, and the per-op enums
displaced other ops. So the Resolver's request stays as it is.

## 2. The question

After the Resolver, as the fourth side question in `Pipeline.settle` (after the hostile, quest and slip checks),
on the first answer and on a repair:

**When it is asked** (`PartyMove.question`). Outside a fight, when the answer shows a move that does not land:

- the answer does not already move the party (after `shapeMoves`, no `MoveParty` to another place and no entering
  `CreateLocation`); and
- it has a sign of a move: a `MoveParty` that `shapeMoves` drops (to where the party stands), or a `CreateLocation`
  with `PartyEntersNow` false.

Every other page asks nothing, so its requests and ops are unchanged. Moves the Resolver already makes stay its own.

**What it asks** (`Prompts.moveQuestion`, one word, read from first-token odds like the other side questions).
"Where is the party at the end of this?", from the party's place, the player's words and the beat:

- `STAY`: still at the party's place.
- With no place created in the answer: `NEW`, a place not yet in the story.
- With places created and not entered: `ONE`, `TWO`, `THREE` (the first three, by name). `NEW` is not offered.

The words share no two-letter prefix, so `Llm.parseOdds` cannot count one token for two answers. Two option orders
(as given, and reversed).

**What code does** (`PartyMove.choose`, `PartyMove.rewrite`). The question moves the party only when one word other
than `STAY` is the top answer in both orders with at least half the offered words' mass (threshold 0.5, fixed now;
the offered words must hold at least half the mass in each order). Anything else, including missing odds, changes
nothing: the answer goes on as today (`shapeMoves` drops the move).

- `ONE`/`TWO`/`THREE`: that `CreateLocation` gets `PartyEntersNow` true (and `ConnectTo` "here" if it had none).
- `NEW`: one small JSON call (`Pipeline.newPlace`, the Resolver's agent, schema `PartyMove.Sketch`: name,
  description, visual, way there, way back), from the party's place, the player's words and the beat. Code builds the
  `CreateLocation` with `ConnectTo` "here" and `PartyEntersNow` true, at the place of the dropped `MoveParty`, so ops
  before it happen where the party was and ops after it where the party arrives. A sketch with a blank name or
  visual, or a failed call, changes nothing.

In both cases the answer's `MoveParty` ops and party members' `MoveCharacter` ops are removed: by the trigger, all of
them were moves to where the party stood, which `shapeMoves` drops anyway.

A code-made place can never cause a repair: `Decide` refuses a `CreateLocation` that enters only for a blank name or
visual, no connection, a fight, or no route, and code checks or sets each of those. A new name that clashes gets a
unique id (`Slug.unique`), not a refusal.

## 3. How it fits with the Resolver's `MoveParty`

The Resolver keeps `MoveParty` and `PartyEntersNow`, unchanged. Its moves that land are kept and never asked about.
The question only settles the cases the audit found wrong: a move named to where the party stands, and a place made
but not entered. No schema or prompt change to the Resolver, so the #184 schema change merges without conflict.

Declined:

- **Always ask** (every turn page outside a fight). It would reach the 1 miss with no sign of a move, but adds two
  calls to every page and puts every `not-moved` page at risk of a false move. The trigger keeps `not-moved` items
  safe unless the Resolver itself made a place.
- **Offer the exits** of the party's place. Every measured miss was a new place; a known place the Resolver names
  by id already lands.
- **Ask on a member's `MoveCharacter` to here** ("Mira climbs ahead"). That is the `not-moved` case.

## 4. Recording

- Timings: `movecheck` (seconds of the question and the sketch call) and `movemade` (1 when the question moved the
  party on the kept answer). Both are new keys, read only by the gate below; no scorecard metric changes.
- The Resolver set's outcomes keep each asked question's words and odds and the choice (`MoveChecks`), so the
  threshold can be read again with no model.

## 5. Gate (written before any run)

Head is v2 at the merge base, new is this branch merged with v2; both in eval mode, side by side, as in
docs/evals.md "Eval mode". Two runs each of the main set, one each of the confirm set, one dev run each.

Pass, all of:

1. **Resolver main set `moved`**: pooled new (2 runs, 3 repeats, 24 answers per item) strictly above pooled head
   on the 4 `moved` items together, and the shore path item at least 12 of 24 (head's rate from saved runs is
   8 of 18).
2. **`not-moved`** ("Mira climbs toward the cave mouth"): no answer lost against head (head is 18 of 18 in saved
   runs).
3. **Every other Resolver label** (main and confirm sets): no item lost beyond the head pair's spread (the
   `compare` majority view).
4. **Dev stories**: TurnFailures 0, no invariant violations; OpRejectionFirst and repair pages no worse than head
   plus the head pair's spread from saved eval-mode runs.
5. **Every page where the question moved the party** (`movemade` 1) on the dev run is read: the beat must take the
   party somewhere. Any wrong move found there is reported with the page; more than one fails the gate.

Report also: how often the question was asked (`movecheck` > 0) per page, its seconds p50 and p95, and the
`MoveChecks` odds on the main set (STAY against the rest), so a later threshold change can be read offline. The
threshold is not tuned on the main set; if it ever is, only a new frozen set counts as evidence for it.

The confirm set has no `moved` item, so rule 3 is the only confirm-set check.

## 6. Offline evidence

See the "Offline" section of DECISIONS 11 Dec for #182 (trigger counts over saved runs, tests, which cassette
pages miss).
