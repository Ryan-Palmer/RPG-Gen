# The way on: a party is told why to go on (#469, #380)

27 December. **Go** (coordinator, 27 December; landing is Ryan's). Marks frozen before any run. From saved stories (`spikes/event-leads-469/`).

## Where the four leads were lost

The count of 25 December: of 5 further places where an event of act 1 waited, a page pointed to 1. The other 4:

| Place (story) | Written | Due | Offered to a page | Lost |
|---|---|---|---|---|
| Pine Woods (Compass 1) | yes | **never** | no | the story's aim stayed on the Ferry Landing event for all 25 pages |
| The Side-Vent (Greyhollow 2) | yes | **never** | no | never the aim; the place itself was made on page 24 |
| Fish Market (pilot Bell) | yes | on page 28 of 36 | once, on the last page | came due too late; its clues sit at the Market and on the steps left behind (its two later events: never due) |
| back to the Broken Gate (Greyhollow 1) | yes | pages 5 to 24 | 13 pages, 3 with a won look | one clue found (page 22), a second never, so never earned |

None got as far as the wait for a question (#507). Every lead is written, as a sign that names no place (1 of 21
does). The one success (Compass 2, page 9) was not the Pine Woods' own lead: a clue of the Ferry Landing event said that
somebody ran "toward the trees", the party found it, and it went there on the next page.

**Why, in two rules of today** (453 saved stories of 20 pages or more, 624 act-1 events away from the start; few worlds
told many times):
1. **One event at a time.** The notebook holds the lead of the story's aim only. 357 of the 624 were ever the aim (57%),
   255 were ever earned (41%).
2. **The clues sit at the destination.** Of 1,935 clues written for those events, 1,085 (56%) are held by the event's own
   place; 675 by somebody or something else, 175 anywhere. `v2` lets a clue turn up anywhere after 6 pages with none on
   offer (#163, a count of pages): that is how the Broken Gate's clues were offered at the Stair Down.

## The shape: word of another place

**When a hero's look or question succeeds, a friendly person is on the spot, and an event of the act waits at a place
that no page has named since the act began, that person brings word of the place.** By code: "no page has named it" is
the place's name in no page's narration. Not on a fight or danger page, nor one whose note already holds an event, an
asked truth or a clue on offer (two things for one page told 25 of 30): the word waits for the next success. The next
place's word only when the party has been to this one, or after three more successes.

- **Words:** the beat's **lead**, unchanged, as news of that place, in a frame that code writes ("<person> has word from
  <place>: <lead>"), with the place the way leaves from if the party cannot set out from here. **Not the clues:** 11 of 61
  name their own teller ("a local fisherman whispers"), and old clue words stood in another's mouth 19 of 60 times
  (`clue-facts.md`). No lead names a teller, but whether a person can say one is not tested. New model writing failed
  before (clue words 9 of 23, proofs 10 of 40).
- **Who brings it:** chosen by code **then**, from who is there. So nothing has to heal: a dead or missing person was
  never chosen. Nobody there: it waits. After it is told, the party knows it.
- **Delivery:** the Resolver's note asks the page to have it said. If the page does not name the place, **code adds its
  sentence**, as journey pages have code's words above the Narrator's. The note about an event was dropped on 6 of 38
  pages, so expect code's sentence on about 1 page in 6.
- **No forced clock, no hint in the interface:** it comes on the player's own success. A party that never looks or asks
  hears nothing, and may miss big things.

In the eight stories, 8 to 20 pages in 24 (or 36) had a won look or question, the first on pages 1 to 4.

**The word alone is not enough.** It brings the party there; what is there must then happen. `v2` gave one event of four in
36 pages at the Stair Down, and a told thing is missing on arrival 18 times in 33 (#498, `told-places.md`). So the build
is **the word on top of #469's event given once** (`claude/event-469`: told on 24 and 25 of 30 pages), and it lands only
with it.

**Not chosen:** better clue sites alone (the 43% that are never the aim stay unheard); a line on a quiet page (a count of
pages; Ryan wants no forced clocks); proofs.

## Marks, set now

Stories only (no single-page probes). `old` is `v2`, `new` is the build above.

| | Mark | Bar |
|---|---|---|
| D1 | Two blind readers (`spikes/event-leads-469/reader.md`): further places with a waiting event that a page points to | `new` at least 2 in 3 (today 1 of 5) |
| D2 | Log: the player presses the button to that place, or to where the way leaves from, within 5 pages of the word | at least 1 in 2 (people's tellings: about half, #498) |
| D3 | Log: places of act-1 events that the party stands at | `new` above `old` |
| D4 | Two blind readers: act-1 events shown, with the first page (`spikes/event-stories-469/reader.md`) | `new` above `old` |
| D5 | Two blind readers: a word goes against the page, or its speaker could not know it | at most 1 word in 10, each |
| D6 | Failed turns, broken rules | 0 |

## Runs

Bell and Compass, 3 seeds each, 36 turns, the follower: 6 stories for each build. Saved stories had 1.1 such places each
in Bell and 1.0 in Compass, so expect about 6 places per build: **only a large change can show**. Greyhollow is left out.

1. **`old` first,** 6 stories, about 48 GPU minutes. The follower's view has changed and is not piloted, so the pilot's
   stop rule stands: under 3 places stood at in a story, stop.
2. **`new`,** after the build, 6 stories, about 48 GPU minutes.

## As agreed with the go

- **`old`** is `v2` at `3f03464ee` with the follower, and `new` is `claude/event-469` with the same `v2`.
- **Stop rule:** after the first two stories (Bell and Compass, seed 1) and in each one: under 3 places stood at, stop;
  then the player is the fault.
- **D1 has about 6 places:** the counts are reported, and the answer is "a large change" (the bar met) or "none",
  nothing between.
- **Who can bring word** must be able to have heard: not a child too young to speak, not an animal, not a captive of the
  party, not somebody just arrived from elsewhere.
- **Code's sentence reads as somebody speaking.** Its frames are written by hand and every lead at hand is read through
  them before a run; a lead that sounds wrong as news is counted, and the frame stays one that fits a sight.
- **Tests:** a failed look brings nothing; a place already named brings nothing; no word on a fight or danger page.
- `new` runs only when the coordinator has read the build and the 21 lines.

## The rule seldom fires (27 December, no model)

**Stopped (coordinator, 27 December): the word is not built.** The rule and its count (`Rules/WordOfPlace.fs`,
`spikes/event-leads-469/fires.fsx`) are on `claude/event-469-word` only. Run on the eight saved stories, each word put
into its story:

| | Words in 8 stories |
|---|---|
| **As frozen** (friendly person, no clue on offer, place not yet named) | **1** (Fish Market) |
| Any person not hostile | 2 |
| Friendly person, clue or not | 1 |
| Any person not hostile, clue or not | 4 |
| Also a hero's own find when nobody is there, and "not yet stood there" for "not yet named" | 3 with no clue on offer, 5 with |

Of 109 pages with a won look, 20 had a friendly person who could speak and 34 had no clue on offer. The Pine Woods is
never worded as frozen: the opening names it in passing. A story has about 1 place this can act on, so even the loosest
rule gives `new` about 4 cases.

**Events with no place (11 of 24):** 10 list no cast place in `needs`, and 1 lists a place that was never made. So the
plan loses it: nothing asks an event for a place. 7 of the 11 name a place in their own words ("near the Customs
House"). Code could read it from there, but placing events by their words passed only 17 of 30 before (bar 24,
`claude/lead-486`). The fix would be the plan's request and schema asking each event for one of its places, with its own
eval.

## Open

- The follower is a model that stays where the page is busy. D2 measures it, not Ryan.
- A lead is a sight ("a sudden chill settles over the water"); as a person's news some may read badly (D5).
- 11 of 24 events and turning points of the six rehearsal stories have no place. Most such events happen where the party
  stands; in our tales some name a place of the world (`event-place.md`).
