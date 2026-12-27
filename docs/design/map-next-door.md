# The map shows the places next door (#536)

27 December 2026. Built. No model, no GPU. Ryan, 23 December: "The map should start off shrouded apart from the places adjoining where you are, then become uncovered as you explore."

## 1. What decided until now

`Core/Chart.fs` shows a place that the party has been to, one that a known way leads to, and one that a page named. But a place that the DM's story plan made was hidden, with the way to it,
until a page named it (`PlayersView.seen`, `Unknown`). That rule keeps the plan out of the prompts. The map had it too, though an open way led there.

A place that a page made has no such rule. On the last pages of the saved stories the map shows 987 places in sight, and no page gave the whole name of 635 of them.

## 2. What newly shows

Counted with `spikes/next-door-536/count.fsx` on the runs since 24 December that this build can read.

| | Stories | With a hidden place next door | Such places |
|---|---|---|---|
| Whole stories begun on the builds of 25 to 27 December | 44 (980 pages) | 17 (274 pages) | 17 |
| All, most of them replays of a few saved starts | 1,319 (21,239 pages) | 989 (10,352 pages) | 1,173 |

The 17 are eight taverns, a part of a market, four times the town of Saltmarsh, a vent, a pit, a scrap heap and a passage. Two were entered, and 15 were never named to the end of the story.

**What would spoil something:** the name is all that is new, so only a name can. Of the 1,173:
- 7 are "The Sentinel's Hallway", where the plan holds a Silent Sentinel that nobody has met. The same rule holds back 25 more: Saltmarsh (11), The Fish Market (9), The Gilded Eel (4) and The Deep Stair (1). Those names look harmless; the rule is wide on purpose.
- About 25 say what kind of place it is ("The Scavenger's Cache", "The Bone Pit"). An open way leads there, so the heroes can see that much.
- What the place is for (its role, its event) is not in its name. It was never sent, and is not now.

## 3. The choice: its name

- **A place one open way from where the party stands or has been is on the map with its name**, in thin ink, as every other place in sight.
- **Not a plain word such as "a cave".** Nearly every other place in sight has its name, so one without a name would point at the plan's own places. Also, nothing in play says yet what kind a place is (`KindJudged`), and its id is made from its name.
- **A name that may tell of a person or a thing of the plan's that the party has not met stays under the cloud**, as before, until a page names it: 32 of 1,173, none of the 17. The rule reads the plan's people and things, a side quest's, and what a sequel carries over. This is less than was asked for, for the same reason: a mark with no name would point at it.
- **What the map has drawn once stays on it**, whoever is thought of later: a place that vanished would tell more.
- Hidden as before: a hidden way and what lies behind it, whatever lies past the place next door, its description, its other ways, who is there.
- Nothing is marked. A place of the plan's looks like any other in sight.

The rule is `PlayersView.seenOnMap`. Only the map and its button read it. **No prompt changes**: both recorded stories replay as they were, and the Narrator, the quill's commands and Ask the DM still wait for a page to name the place.

## 4. The button

The rule was: to a new place, only when a way there leaves from where the party is. It stays. But it also refused a place that no page had named. With the place on the map, that was plainly broken:
- The slip would say "We cannot set out for it now", which is false: the same words typed are played.
- Of two places side by side, the one without a button would be the plan's.

So the button goes there too, by the same code as for any place near by (#435), and the page then names it. A test with a scripted model holds this, and the Resolver's request for such a turn lists the place among the ways out and the places. Played with Gemma: section 6.

## 5. What is left

- The quill still refuses `/go` to such a place until a page names it. It is no small change: the quill reads its rule in two places, the engine and the fake engine in one or two more, and the engine's is also the view that the Interpreter reads.
- In a story saved before this, the new places are laid out after its last page that stored something for the map. If pages are torn out from before that, such a place may stand somewhere else.

## 6. The button, played with Gemma

Six presses, each one real turn from the last page of a saved whole story, for a place that no page has named (`spikes/next-door-536/list.fsx`, played by `spikes/rehearsal/presses.fsx`).
Four have no foe beside the party, two have one. Marks, written before the run:

| | Mark | Passes when |
|---|---|---|
| B1 | The party is there when the page ends | All four without a foe. With a foe, there, or the page shows what kept them |
| B2 | No roll without a cause | No die on the four without a foe. With a foe, only for what the foe does or the party does about it |
| B3 | The page does not tell why the DM made the place | 0 of 6. It fails when the page states what the place is to the plan, or something planned there, that the heroes on that page do not see, hear or get told. To find a clue there is play |

**Result (27 December, half a minute of GPU): all three marks pass.** One reader (the session that built it) read the pages beside the plan's words for each place.

| | Result |
|---|---|
| B1 | There on 5 of 6: all four without a foe, and one of the two with one. On the sixth every hero had fallen, and the page tells that and their waking |
| B2 | No die on any of the six |
| B3 | 0 of 6. The pages tell of light, air, smell and debris. None tells of anything planned there |

- The Resolver wrote the move itself on all five, with no repair, and each page names the place. So from then on every prompt knows it.
- The sixth press says nothing about the button: no words would have moved that party. The map offers "Go there" though nobody can stand, as it did before for any place.
- Six presses show that nothing is plainly wrong. They are too few to give a rate.
