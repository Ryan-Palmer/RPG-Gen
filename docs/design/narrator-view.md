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
288 turn pages each.

| Mark | Head | New | Met |
|---|---|---|---|
| 1. Narrator only (`leaks.fsx`) | 2 | 5, each traced (below) | yes, by trace |
| 2. `ArcLeaks` | 12 | 16 | **no** |
| 3. `NoteEchoes` / `SecretLeaks` | 2 / 3 | 7 / 3 | **no** (NoteEchoes), yes (SecretLeaks) |
| 4. `TurnFailures` | 0 | 0 | yes |
| 5. `GameWords` / `LengthOk` | 0% / 97.6% | 0% / 97.2% | yes |
| 6. `WordsMedian` / `EchoMean` | 145 / 0.0168 | 144 / 0.0172 | yes |
| 7. Hand read, 10 pages | | see below | yes |

Reported: `OpRejectionFirst` 9.3% head, 10.1% new; summary or shot only 0 on both.

Mark 1, the five new hits read by hand. None comes from what the Narrator sees:

- bell-canals/2 p4 "The Fish Market": the opening place's own description (visible) says "an alley leads off toward the
  fish market".
- greyhollow-descent/2 p5 "The Deep Stair" and greyhollow-trouble/1 p3 "the-rusted-armory": false matches ("Deep within
  the hollow of a skull", "ancient, rusted iron").
- compass-trouble/1 p11 "The Gilded Eel": the Resolver moved the party there (`MoveParty toward the-gilded-eel`), so it
  is the party's place.
- bell-canals/1 p7 "The Fog-Slicked Alley": the Resolver's own `AddLore` op wrote the notebook secret's truth ("A strange,
  rhythmic splashing echoes from the Fog-Slicked Alley"), and the Narrator's facts show lore. A Resolver path this
  change leaves alone (follow-up).

Marks 2 and 3. Both count 5-word runs shared by the narration and lines the Narrator never saw, on head or on new
(unreached beats and leads, unbound cast roles; the notebook's scene question, agendas, Meanwhile). They reach the page
only through the Resolver's beat and ops, which are unchanged. The new hits read by hand are scenery that the plotter's
scene questions borrowed from earlier pages ("the bustling chaos of the Fish Market", "the silence ... heavier than
before"), not a secret told. Earlier dev runs with the same Narrator input: NoteEchoes 10/288 (`20261218-135759-arc-dev-new`),
5/284 (`20261218-144442-arc-dev-head`), 2/288 (head here); ArcLeaks 11 and 12. New's 7 and 16 are inside or near that
spread; the noise floor of these two metrics is not measured.

Mark 7, ten pages that bring in an arc-made person or place (the five traced above, and bell-night/2 p11 the Customs
House, bell-night/3 p3 the Silt-Rat Alley, compass-trouble/1 p3 Old Man Harl, compass-trouble/2 p1 Elowen,
compass-woods/2 p9 Saltmarsh): each name comes in as the beat names it ("Old Man Harl emerged from the shadows of the
nets"), with no role words.
