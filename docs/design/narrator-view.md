# What the Narrator and the Resolver see (#239)

Written 19 Dec, before any run. Follows #238 (`Core.PlayersView`, one rule for what the players may see).

## 1. The problem

The Narrator got the full state slice: people and exits tagged hidden, "X appears" facts for hidden people, every
arc-made place under OTHER KNOWN PLACES, and each arc-made person's Concept, which is the arc's secret role. Its prompt
says nothing about hidden things. The Resolver reads the DM's note (clues on offer, agendas, MEANWHILE, the next turn,
the cast it may bring in, with their roles) under one line: "never quote it". Its Summary and Shot reach the players.

## 2. Measured first (no model)

`spikes/spoilers-239/leaks.fsx` over saved story runs. For each turn page it lists what was unrevealed before the page
(arc-made and unnamed, or tagged hidden) and which of the page's words name it. It also counts 5-word runs shared with a
DM-only line (role, agenda, MEANWHILE step, scene question, unreached beat).

| Run | Turn pages | Narrator only | Summary or shot only |
|---|---|---|---|
| `20261218-135759-arc-dev-new` | 288 | 4 | 1 |
| `20261218-094744-arc-long-new` | 137 | 0 | 0 |
| `20261218-132649-arc-pass-new` | 133 | 0 | 2 |
| `20261218-161907-arc-fix-smoke` | 125 | 1 (narration, not the beat) | 0 |

"Narrator only": the narration names it, and neither the beat, the summary nor the shot does. The Narrator could only
have read it from the slice. Most hits are arc-made places (The Customs House, The Fish Market, Saltmarsh).

The Resolver's own path is rare: 3 pages in about 690 name an unrevealed thing in the summary or shot and not in the
narration. Its summary and shot echoes are mostly the scene question (written about the scene in front of the party)
and beats it was told to bring in.

## 3. Decided

**The Narrator: removal, by code.** Its slice is `Slice.playersSlice` and its facts `Slice.playersFacts`, over
`PlayersView.seen pages writing after`. `writing` is the page's beat, summary and shot, so whatever the Resolver brought
in is shown. Removed:

- people and things tagged hidden (in `PlayersView.worldWith`, so arc-made and unnamed counts as hidden);
- hidden exits;
- places the players do not know: arc-made, unnamed and never visited; never visited with every way in hidden
  (`PlayersView.unfound`, moved from `StoryView`); and who is there;
- an arc-made person's Concept (the role), revealed or not;
- facts about any of these ("X appears", "a place:", "leads to", moves, transfers, harm).

Always shown: the party and their things, and anyone in the fight. The opening's storyteller sees the opening's people
(the arc's brief asks it to show them) but not their roles, and no other arc-made thing.

The Interpreter's and the Resolver's slice is unchanged (byte-identical; the compass cassette replays).

**The Resolver: no removal.** It acts on each item, so each stays:

| Item | Why the Resolver needs it |
|---|---|
| Hidden people, things, exits; arc places | To act on them by id: the lurker strikes, the door is found, the party reaches the place. |
| Clues on offer | To give one when the action earns it. Meant to reach the page. |
| Agendas | To decide how the people here react. |
| MEANWHILE | To show its signs where the party could meet them. |
| The story's next turn | To make it happen when the action allows. |
| The cast it may bring in, with roles | To make the person as the arc means them (exact name for the bind). |

Its leak path (summary and shot) is 3 pages in about 690, so a new call or a code check is not worth its cost now.
Left for later if a run shows more.

## 4. Marks (A/B, head = v2 against new, separate build folders, same session)

Runs: `run dev --seeds 3` on head and on new (24 stories each). Leak counts by `leaks.fsx` and the scorecard; every hit
on new is read by hand.

Leaks:

1. **Narrator only** (`leaks.fsx`): new 0 pages, or each hit traced by hand to words the Narrator may see (the world's
   bible, the player's words, the story so far). Head is reported for comparison.
2. `ArcLeaks`: new no more than head.
3. `NoteEchoes`, `SecretLeaks`: new no more than head + 2 pages. These come through the beat, which this change does not
   touch.

Story quality (no regression):

4. `TurnFailures` 0 on both.
5. `GameWords` 0%; `LengthOk` within 3 points of head.
6. `WordsMedian` within 15 words of head; `EchoMean` no more than head + 0.01.
7. A hand read of 10 new pages that bring in an arc-made person or place: the narration still tells the beat (who is
   there, what they do), with no role words.

Reported, no mark: `OpRejectionFirst` (the Resolver's request is unchanged), the summary or shot only count, page
latency. The story judge (Qwen) only if the coordinator runs it.

## 5. Results (19 Dec, eval mode, side by side)

Runs: head `20261219-170151-239-head` (built at e2f597c), new `20261219-170151-239-new` (2fed2fe); `run dev --seeds 3`,
288 turn pages each. Hits read with `leaks.fsx` (its second half classes each metric hit by source and rebuilds the
Narrator request for every page).

| Mark | Head | New | Met |
|---|---|---|---|
| 1. Narrator only (`leaks.fsx`) | 2 | 5: 1 real, 4 not (below) | **no** (1 real hit) |
| 2. `ArcLeaks` | 12 | 16 | **no** |
| 3. `NoteEchoes` / `SecretLeaks` | 2 / 3 | 7 / 3 | **no** (NoteEchoes), yes (SecretLeaks) |
| 4. `TurnFailures` | 0 | 0 | yes |
| 5. `GameWords` / `LengthOk` | 0% / 97.6% | 0% / 97.2% | yes |
| 6. `WordsMedian` / `EchoMean` | 145 / 0.0168 | 144 / 0.0172 | yes |
| 7. Hand read | | 5 pages read as beat against narration; 2 of the 10 bring in nothing (false matches) | partly |

Reported: `OpRejectionFirst` 9.3% head, 10.1% new. A DM-only line echoed in the summary or shot (the Resolver's own path,
roles included): 7 pages head, 10 new.

Mark 1, the five new hits:

- **Real: bell-canals/1 p7 "The Fog-Slicked Alley".** The Resolver's `AddLore` op copied the notebook secret's truth into
  lore, and the Narrator's facts show lore.
- bell-canals/2 p4 "The Fish Market": the Resolver's `MoveParty toward the-fish-market` (its own beat and summary say the
  Customs House); the narration follows the move. The place is the party's.
- compass-trouble/1 p11 "The Gilded Eel": the Resolver moved the party there.
- greyhollow-descent/2 p5, greyhollow-trouble/1 p3: false matches ("Deep within the hollow", "ancient, rusted iron").

Marks 2 and 3, each matched 5-word run by where it also stands (first that applies):

| Source | ArcLeaks head | ArcLeaks new | NoteEchoes head | NoteEchoes new |
|---|---|---|---|---|
| the page's beat | 6 | 17 | 3 | 7 |
| an earlier page of the story | 6 | 0 | 1 | 0 |
| the Narrator request (slice, facts, words) | 9 | 7 | 0 | 0 |
| none (the Narrator's own words) | 4 | 4 | 0 | 3 |

The rise is in runs from the beat: the Resolver wrote unreached beats and notebook lines into its beat, and the Narrator
staged them. Every "request" run, on new and on head, is a line a Resolver op put in the world: lore copying a secret's
truth or a beat ("The Fog-Slicked Alley", "a side-chamber just past the first landing"), or a place or person it made
with the arc line as its description. The noise floor of these two metrics is not measured; earlier dev runs with the
same Narrator input gave NoteEchoes 10/288 (`20261218-135759-arc-dev-new`) and 5/284 (`20261218-144442-arc-dev-head`),
and ArcLeaks 11 (other builds, not a floor).

The direct check over every page's rebuilt request (new code on both runs' pages): no hidden person, unknown place or
arc-made Concept from before the page. Its hits are the party's own place or pack, a player character's concept
("owes the thieves' guild of Saltmarsh"), and the Resolver's ops as above: an unbound cast role copied into lore or into
a person, place or thing the Resolver made (28 pages in 7 stories on new, 14 in 3 on head; Pietro, Pico, the Blackwater
Gondola, "The Debt Collectors: A ruthless gang ..." as lore).

So the Narrator's own view is closed; the open path is the Resolver, which reads the DM lines and writes them into its
beat, summary, shot and ops (lore, descriptions, Concepts). That half of #239 is not done by this change.

Mark 7, pages that bring in an arc-made person or place: bell-night/2 p11 the Customs House, bell-night/3 p3 the
Silt-Rat Alley, compass-trouble/1 p3 Old Man Harl, compass-trouble/2 p1 Elowen, compass-woods/2 p9 Saltmarsh: each comes
in as the beat names it ("Old Man Harl emerged from the shadows of the nets"), no role words. Only the sentence around
the name was read on these.

### Correction (19 Dec, after the Resolver replay)

- The mark-1 "real" hit was by design. At bell-canals/1 p7 the Fog-Slicked Alley secret was already earned, and the
  Resolver's note says "THE PARTY HAS EARNED THIS ... record it with AddLore". It is not a leak, so mark 1 holds by trace
  (0 real hits on new).
- The "unbound cast role copied into world state" pages are the cast the note offered ("IF THE ACTION ALLOWS, THE STORY
  MAY BRING IN"). The Resolver made them with the role as Concept and description (Pietro, the Debt Collectors as lore),
  and the arc bound them on the same page (Pietro: `CastBound k10` on p7). This is the arc bringing someone in as asked,
  not a leak.
- A guard on Resolver ops and on the beat, summary and shot (`DmLines`, replayed offline by
  `spikes/spoilers-239/guard-replay.fsx` over `239-head`, `239-new` and `20261218-135759-arc-dev-new`) catches mostly
  hooks: the plotter writes unearned truths and beats as signs put in front of the party ("a trail of silver-flecked
  residue", "a muffled, panicked voice calls out"). Copying them is the story moving, not a secret told. See
  `docs/design/resolver-view.md`.
