# The lore store in play (#516)

25 December 2026. **Half a page before any code** (belongs to #515). The store is built (`regions.md`, "A lore store"). Ryan wants it for world building: "people, places, characters, quests, items, history etc etc".

**Rule one.** Only a story from a known world reads it (the region's `World` is filled in). Our own worlds never do, and without the folder nothing changes.

**The store is read once, when a region is opened, not on each turn.** Code picks the region's cards and saves them with the story. After that the turn reads only the story's own files, and a replay needs no store. A card is a name, a kind and one line: half of the store's summaries have 24 words or fewer.

| When | What code looks up | Who gets it |
|---|---|---|
| A region is opened | each place's entry by its exact name or other name; then the entries whose own facts give that place as home, seat or location | saved as the region's cards |
| The party comes to a place | that place's cards: at most 4 people, 1 group, 1 thing of the past | the step that brings in people, as people it may use instead of new ones |
| A person is made | nothing new: a card that fits the trade asked for is taken first | the same step, so a known person comes with their name and look |
| The player asks the DM | cards whose names stand in the question | the answer, under the rule that hides what the heroes do not know (#121) |
| A thing or a quest | not in the first step | |

**No model call.** The search is names and links. A name that finds nothing gives nothing: no guess, no nearest match. The full text is never searched in play.

**Prompt size.** At most 6 cards in one request, one line each, about 250 tokens. The cap is in code and is measured, not hoped for. The full text of an entry never goes into a prompt.

**Four things that can go wrong**

1. **Time.** The store covers thousands of years. A campaign file must state its year. Code leaves out anybody whose facts say they died before it. Many have no dates: those are taken only if the campaign or region file names them. **Open:** each region file has its own year, 1481 to 1501, so a story that goes from one region to the next can jump years.
2. **Secrets.** One line can give a villain away. Every card is the DM's until a page shows it.
3. **The story wins.** What a page has shown stands against the card, and somebody who died in the story stays dead.
4. **Words.** The text is under a licence that asks for credit. It stays on the player's PC, in the ignored folders, and never in a test, an example or an eval file. Tests use a small made-up store.

**First step, no GPU.** For one region file, print the cards of each place, and read them. **Marks, set now:** at least 9 of 10 places find their entry; at least 9 of 10 cards belong to that place in that year; no card is longer than 40 words. Only if that holds is it worth an A/B in play: pages with cards against pages without, by blind readers.

**What the first look showed (25 December).** Matching places by name missed the first mark: 96 of 162 found an entry, and at least three of those were the wrong one. So names alone will not do. Proposal: a region file states the exact title for each place (`Page`, or `Near` for the closest entry), its year and its people, written once and checked by a script. Code then looks up no place by its name. 108 places have their own entry and 48 a near one, whose card is about the land around and not the place. The other 6 give no card from the store. The mark for places needs a new wording before the first step; the other two stand and are not tested yet.

**Least sure of.** Whether the model already knows the famous places so well that the cards change little. The A/B must ask that for a place that few people know, too.
