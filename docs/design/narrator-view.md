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
