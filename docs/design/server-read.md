# Eight server files read as a whole (31 December)

No model and no GPU. Asked: are turns or deals lost or doubled, is a lock never freed, what does a request do during a turn, is a secret shown to the player, is a file of the player's touched? Files: `Counter.fs`, `Asking.fs`, `Bound.fs`, `Bestiary.fs`, `NewMusic.fs`, `Dictation.fs`, `Plots.fs`, `CrossSite.fs`.

## 1. What was read and run

- The eight files whole, and what they call.
- `spikes/read-server/leaks.fsx` puts 3,695 saved story runs (since 20 December; many replay one story) through the players' view, the bound book and each trader's counter. Nothing threw. It lists the DM's words that no page told; `where.fsx` says where they stand.
- `spikes/read-server/storm.mjs` sends the fake server hundreds of requests at once (turns, questions, deals pressed twice, tear-outs, forks, books, recordings), a third of them left midway. Six storms, about 2,200 requests: the pen was free at the end each time, no page or deal was doubled, the pages were in order, and nothing answered 5xx.

## 2. Mended

Each has a test that failed first.

| # | Fault | Now |
|---|---|---|
| 1 | The Bestiary said "Fled" and "Left the party's sight" of somebody who came to the party and was then left behind: 41 of the 318 people shown as fled, nearly all met on a road | "Parted". The other 277 are as they were |
| 2 | A new clip of music that could not be saved (a full disk) left the music model on the GPU | It is a failed clip, and ComfyUI is told to free its memory |
| 3 | A log that threw as a clip ended would have stopped all new music until a restart | The state is settled before the log is told |
| 4 | A turn in a story whose folder name begins "counter" did not stop a clip that was being made. Only a renamed folder can have such a name | Only the counter's four routes are let by |

## 3. Secrets: what was looked at

- A role is taken out of a new person's look and out of each later description by Core (`withPublicLook`, `withoutRole`).
- No place that the party has not visited has its description in the view.
- Outside the map, the view, shots and chronicles of the 3,695 runs hold about 30 different texts that are also a concept, a role, a fact or lore, and that no page told. Nearly all are looks ("a wolf with a torn ear"). Four say more: a thing in a hero's pack is "a consecrated silver bell stolen from the chapel", a person's look says that they track "the scent of stolen medicinal tinctures", and two chronicles name "a wealthy silk merchant" and "a relic of a drowned saint". None names a culprit or a cause. See decision 1.
- Deals: a lot count below 1 or above the stock, more gold than there is, a second press and an old tab are all refused.

## 4. Decisions, worst first

1. Core takes a secret role out of a person's description, not out of a thing's. A thing's role ("stolen from the chapel") can so stand in a hero's pack before a page tells it. Seen once in 3,695 runs. Recommended: leave.
2. "Fled" is said of anybody who walks away from the party, friendly people and paid robbers too (157 of the 277). A calmer word for those who are not hostile ("Went away") is a small change. Recommended: do it if Ryan minds the word.
3. The book's download reads each picture after it has listed them. If a page is torn out in that moment, the download fails with an error and must be pressed again. Never seen in the storms. Recommended: leave, since a book that lacks a picture without a word is worse.
