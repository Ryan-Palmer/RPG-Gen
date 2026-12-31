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

1. An answer that is cut off still has a whole account of the new pages, for that is written first. All four had one, in the past tense and with no notes. Code now keeps it (`TablePrompts.cutOffChronicle`), for the Journal and for the story so far.
2. What code writes is at most 1,600 letters, and about 1,200 when the answer's own account is used. The old story has the room that the new part leaves, and never less than 500 letters: every other sentence goes, from the oldest on; the first sentence stays.
3. An account shorter than a third of its pages' captions is not used for the story so far, since many of the short ones tell of the last pages only. The captions are used, as before, in at most 1,100 letters. Of 5,010 saved accounts about half are that short.
4. An answer that is whole and only too long is kept (`TablePrompts.tidyChronicle`): thinned from its oldest sentences on to 1,200 letters, its newest 600 whole. Before, it was thrown away. Nothing of code's is added, for it tells the new pages too.

**Why 1,200 and not 1,600.** Of 1,912 saved entries that follow another (`spikes/recap-holds/length.fsx`), so many were too long:

| Letters of the account before | Too long |
|---|---|
| under 600 | 0 of 178 |
| 600 to 1,000 | 74 of 1,079 (7%) |
| 1,000 to 1,200 | 44 of 266 (17%) |
| 1,200 to 1,500 | 63 of 222 (28%) |
| 1,500 to 1,600 | 32 of 60 (53%) |
| over 1,600 | 69 of 107 (64%) |

This is a count, not a trial. The trial (`spikes/recap-holds/asked.fsx`, 31 December, marks committed before it in `774015167`): in ten long stories an entry was made to fail, and Gemma was asked for the next one twice.

| | After about 1,200 letters | After up to 1,600 |
|---|---|---|
| Next answers that fit, of 19 | 15 | 7 |
| Names of the old story left after that answer, of 299 | 219 | 202 |

Two of the 19 were no new test: one is the fork of another, and one had equal accounts. Without them it is 13 or 14 against 6 of 17. The 202 is from before point 4: with it the full account keeps 216, so of the old story the two keep the same. What the short one buys is answers that need no thinning. What it costs is old sentences until the next answer: after one failure 50% of them are left (median of 29), and 86% after the full one. The same request can get another answer: it did for the fork.

**An old heap.** After an account of more than 2,700 letters 2 of 15 answers fitted (the first run, on `f25b2ef71`). The next failure cuts the heap to about 1,150, and the next answer then has the chance of the table.

**The answer that is too long.** Of the 14 in that run, thinned as in 4 (old and new together, for the answer does not part them), the names of the old story left were 169 of 226, and 155 with code's own entry; of the new pages 78 of 102 either way. It is in the past tense and holds none of code's notes.

**Replayed with the saved answers** (`spikes/recap-holds/replay.fsx`):

| Page | Before | Now |
|---|---|---|
| 39 | 1,856 | 1,464 |
| 47 | 2,875 | 1,449 |
| 71 | 2,560 | 1,170 |
| 79 | 3,718 | 1,103 |
| 87 | 4,886 | 1,144 |
| 95 | 5,877 | 1,137 |

**Code's words in the captions.** Where the captions are used (pages 39 and 47 here), the account is still in the present tense. Code's notes are taken out of each caption first (`BookCaption.ofSummary`, `book-notes.md`); what that keeps as news stays, such as who stayed behind.

**The price.** The storyteller loses old sentences sooner: after four failures in a row, one sentence is left of the first 70 pages. #608 (below) found that a short account can lose a promise or move a death. Quests, promises and who has died stand in the request beside it, and the captions stay in the log. More than 1,100 letters of captions lose some of their own sentences, the oldest first.

**Asking the DM** (`/ask`) read only the last six captions, beside its own earlier answers without a page. On page 73 it gave the answer of page 26 again. It now reads the story so far, as the storyteller does. An earlier answer is told again on its own page only, or when it said how somebody looks; the facts and lore that it set are still told. All of these now have their page's number, since a fact may be where the party stood then. The price: a ruling that set no fact is forgotten on the next page. Not tried with the model.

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
