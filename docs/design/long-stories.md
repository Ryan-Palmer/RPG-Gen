# Stories of hundreds of pages

31 December 2026. What does a story of 200, 400 or 800 pages still send to the model? Worked out by code; no model was used.

## What is open

- **Since the evening of 31 December code's own account has at most 1,600 letters** (`chronicle.md`). The tables below were made before that, when it was saved whole.

- **No model has read a thinned account** (below). It reads like the old one with gaps. Whether pages get better or worse is not known.
- **At 800 pages little of the story itself is left:** its first sentence and its newest dozen pages. In one of the four (words) that is so at 400 too: without its account its world takes about 22,000 of the 23,000 letters, so no bound on the account can help.
- **Nobody has shown that an old fact is needed less than an old sentence.** That order is a choice (change 2 below).
- **The arc writer's longest request leaves about 2,000 to 3,500 tokens for its answer.** Five requests of its reviser had 3.3 to 3.9 letters a token, with the letters counted again by today's code, so roughly. An answer may use 3,000; the longest to a request of this kind was 930 in the endurance run. Nothing was changed.
- **The grown stories have no notebook and no steps of the plan after page 60,** so what those add to a request is not in these numbers.

## How it was measured

The four stories of the endurance run (60 pages each) were grown to 800 pages (`spikes/long-stories/grow.fsx`). The grown pages tell the saved ones again, and make their people, places, things, facts, lore and quests anew under other names. Two cases: code writes every account of the story, and the chronicler's own short one is kept every second time. In the run code wrote 14 of 28. The grown stories have no quests, for the saved ones had none.

## Does it fit?

Yes, at every length that was grown. A request never has more than 32,000 letters, and the Resolver's state never more than about 24,200. In the endurance run the state had 3.6 to 4.6 letters a token, and what stands beside it did not grow with the pages (`tokens.fsx`, `plans.fsx`). So the Resolver's longest prompt is about 9,100 tokens of 12,288.

## What was cut away

| | Code writes every account | Every second one is the chronicler's |
|---|---|---|
| The first page where something is cut | 110 to 125 | 225 to 710 |

The oldest sentences of the story went first, so its beginning was lost: at page 200 a stretch of 34 to 109 pages was missing, at page 400 one of 266 to 337. The chronicler read the same cut account, so an entry of its own would have lost the beginning for good. And facts were cut last of all: in a story with a new fact every second or third page, page 400 sent 126 facts, no lore and two pages of the story.

## What was changed

Only what is sent. The account is saved whole, as before (#608), and a request that fits is the same as before, so both cassettes replay.

1. **The old story is thinned.** Every other sentence goes, from the oldest on; then every other one of those left. The first sentence and the newest 1,600 letters stay whole. The chronicler's request does the same above 10,000 letters.
2. **Old facts go before the story does**, while they hold more than 8,000 letters. With the first change alone, tale at page 400 still missed a stretch of 327 pages, and words sent no lore. To take it out: one line in `Slice.shorter` and one test.

Quests, promises, the party, who is here, names and ids are never cut (`LongStoryTests`).

When code writes every account, of the pages after 60:

| Story | Page | Longest stretch missing, before | After | Lore sent, before | After |
|---|---|---|---|---|---|
| tale | 200 | 81 | 6 | 13 of 13 | 13 of 13 |
| land | 200 | 58 | 8 | 12 of 12 | 12 of 12 |
| campaign | 200 | 34 | 2 | 17 of 17 | 17 of 17 |
| words | 200 | 109 | 7 | 20 of 20 | 20 of 20 |
| tale | 400 | 327 | 42 | 12 of 19 | 19 of 19 |
| land | 400 | 299 | 28 | 22 of 22 | 22 of 22 |
| campaign | 400 | 266 | 14 | 35 of 35 | 35 of 35 |
| words | 400 | 337 | 328 | 0 of 37 | 37 of 37 |

The price: fewer old facts (tale at 400: 65 of 108, before 108; words at 400: 67 of 151, before 126; words at 200: 67 of 76, before all, for a stretch of 7 pages and not 13).

**Not chosen:** each entry's own short account of its pages (`ThesePages`). It has 43% of the letters of the summaries (65 saved entries), which is still too long at 400 pages, so thinning would be needed as well.

## A long rest that the rules refuse

16 hours must pass between two long rests. In all saved runs six pages have such a refusal, four of them since it is told in plain words (30 December). On those four the storyteller told a night without sleep, or (land) a fitful one. But two of the four summaries tell of a rest or a night in bed ("The party takes a long rest in the Jam Sheds"), and every later page reads the summary. 

- Code adds to the beat and the summary: "But nobody gets a night's sleep: it is too soon after the last one." This is the mend that holds.
- The order that code adds for a rest said "sleeps through the night" beside the refusal. It now says "The party lies down for the night". That may help and is not shown: one of the two wrong summaries had this order, and so had a right one.

Tests: `NoNightTests` (a whole turn) and `LongRestTests`. The hours may still pass, as they may when somebody lies awake.
