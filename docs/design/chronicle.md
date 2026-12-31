# The chronicle: length (#269, #292)

The chronicler re-tells the story every eight pages (#29). It tends to add to the last entry instead of condensing it,
so the answer goes over the 1,600-character limit. Since #269 code then writes the entry: the last whole story and
every page summary since. Since #292 the chronicler may use 800 tokens and is asked once.

Open: a code-written entry does not limit the length. If the model keeps appending, the story so far grows to about one
line per page. After one code entry the model condensed 8 of 18 times, and 9 of 12 times after a second.

## Ideas, not built

- **Append the answer's new-pages account** instead of eight summaries. No new call or prompt change. Grows about a third
  as fast, with less detail; needs the continuity quiz.
- **Shorten only the last entry** in a second call when the answer is too long, then append the summaries. Holds the
  story so far near 2,500 characters. One more call at about half of the due points; needs a new prompt and a gate.
- **Separate calls** for the old story and the new pages. The answer already has a new-pages account, so this is the two
  ideas above together.

## 31 December: code's account stays short (#582)

This takes the place of "saved whole" below.

**The fault.** In a story of 98 pages the chronicler failed on pages 71, 79, 87 and 95. Its answer copied the old story and then the pages' own prose, until it ran out of its 800 tokens. Code then joined all the captions to the old story: 2,560 letters, then 5,877, where 1,600 is the limit. The next answer had to shorten that, and failed again. The Journal's "In brief" showed captions in the present tense, with code's notes in them.

**The mend**, by code; no prompt was changed:

1. An answer that is cut off still has a whole account of the new pages, for that is written first. All four had one: past tense, no notes, every page told. Code now keeps it (`TablePrompts.cutOffChronicle`), for the Journal and for the story so far.
2. What code writes is never longer than the chronicler may be: 1,600 letters. Of what is older, every other sentence goes, from the oldest on; the first sentence and up to 1,200 letters of what is new stay (`Slice.shortAccount`).
3. An account that is shorter than a third of its pages' captions is not trusted for the story so far, since many of the short ones tell of the last pages only. The captions are used, as before. Of 5,010 saved accounts about half are that short.

**Replayed with the saved answers** (`spikes/recap-holds/replay.fsx`):

| Page | Before | Now |
|---|---|---|
| 39 | 1,856 | 1,572 |
| 47 | 2,875 | 1,588 |
| 71 | 2,560 | 1,539 |
| 79 | 3,718 | 1,527 |
| 87 | 4,886 | 1,545 |
| 95 | 5,877 | 1,547 |

**The price.** Old sentences are lost from what the storyteller reads, sooner than before: after four failures in a row, eight sentences told of the first 87 pages. A sentence that is left can point to one that went ("It showed the long road"). The test of #608 (below) says that a short account can lose a promise or move a death. Quests, promises and who has died stand in the request beside it. The captions stay in the log. A good answer of the chronicler's has 760 to 1,450 letters in this story, so the storyteller reads as much as after a good one.

**Not known:** whether the next answer now succeeds more often. That needs the model. If it fails, the account stays as short.

**Asking the DM** (`/ask`) read only the last six captions, beside its own earlier answers without a date. On page 73 it gave the answer of page 26 again. It now reads the story so far, as the storyteller does. An earlier answer is told again only on its own page; the facts and lore that it set are still told. Not tried with the model.

## 30 December: saved whole, and told how long it is (#608)

The account that code writes is saved whole again; what a request holds of it is cut to its newest 10,000 letters, or less (`Slice.withShortAccount`, `Slice.within`).

**Tried, and not built: one more line in the request.** Only where the last account is over the limit, the line told its length and asked for at most 200 words. 60 saved accounts of 1,614 to 7,629 letters, one answer from each arm (`spikes/account-size/condense.fsx`, eval mode). Marks set in the ticket before the run:

| Mark | Head | New line | |
|---|---|---|---|
| 1. Kept, of 60 (at least 36, and 12 more than head) | 21 | 58 | passes |
| 2. Kept over 3,100 letters, of 19 (at least half) | 2 | 17 | passes |
| 3. Blind reader, 15 pairs (`pairs.fsx`): invented events | 4 | 4 | fails: none was allowed |
| 3. The same: an open quest, promise or companion left out | 0 | 1 | fails: more than head |

**Why it would not have helped yet.** A second reader took 12 of the longest accounts. Every one of them goes into a request whole, for only what is over 10,000 letters is cut. The short account that replaced it lost an open promise of 50 gold in all three late pages of one story, and moved a hero's death to another place in one. Accounts got worse as the stories grew.

**So:** a long account is better sent whole than told short. No saved story has one over 10,000 letters. When one does, tell only the sentences that would be cut in a call of its own, and keep the open quests and promises beside it, for the state holds them anyway.
