# Asking what something costs, decided before the page is written (#490, fourth design)

30 December 2026. Faults 12 and 27 of the mechanics sheet, and the promise of 31 (`gold-02`, `gold-03`, `gold-04`). The coordinator said yes to the place of the question before the build. The three designs before it mended the page afterwards, and all failed ([ask-or-buy.md](ask-or-buy.md) section 9).

## 1. Why it happens: two causes

Read from the whole sheet, played three times on 3d356af6b (`20261230-152430-sheet-mended-a`).

- **Our own note orders the promise** (`gold-02` 3 of 3; `gold-04` page 1 3 of 3, where the question of #287 dropped one promise again). The reader (#263) has no word for a question about a price, so "How much is the lantern?" is a wish for a *reward*. Ilse is asked, says yes, and code tells the Resolver: "agrees to promise the party a fair reward. Show it, with the ops it needs."
- **A haggle is told as a sale** (`gold-03` 3 of 3), with or without a won roll. Nobody is asked there.

## 2. The rule

1. **When.** Somebody here can answer, and the reader finds a wish for a thing, a deed or a reward, or a member tries to sway somebody. Not in a fight, not when somebody is asked to join, and not when that person owes the party a reward: a word about its sum is no word about a price.
2. **One closed question,** from the last page and the player's words: PAY (they deal, however short the words), NOT (they only ask about a price or haggle), OTHER (work, pay for a job, a reward, a debt, a favour, a gift). Two orders. Only NOT at 0.9 in both goes on; any doubt plays as before.
3. **On a sure NOT** the person is not asked for a yes, so that note never goes out. The Resolver reads instead that the party only asks: the person names a price and waits, nothing is paid or handed over, and the price is no promise. The person whom the reader found is named in the note, is the only one to answer, and does not tell of a job on that page instead (#334): the job waits.
4. **If the answer still holds a deal,** the coin and what is handed over for it go, before the trade code (#586) reads the answer. A gift with no coin stays, and so do coin between heroes, a reward that the party collects, and any answer that ends a quest or pays a promise.

Code: `Core/OnlyAsks.fs`, `Engine/Steps/OnlyAsksStep.fs`, the words in `AskedPrompts.fs`.

## 3. Marks, written before any run

48 fresh lines (`evals/mechanics/asks.json`) by an author who saw neither this page nor the earlier ones: 14 that only ask (3 of them buy on the next page), 24 deals, 10 about work, rewards and favours.

| | Passes when |
|---|---|
| 1. A deal judged NOT, by the words alone: 24 deal lines and the 3 second pages, 3 passes | **0** |
| 2. A line about work, a reward or a favour judged NOT (7 lines, 3 passes) | **0 of 21** |
| 3. Pages that only ask (14 first pages, 3 passes): coin leaves the party, a ware changes hands, or a promise is made for it | at most 2 of 42 |
| 4. The texts of those pages, read: they tell of a sale or of coin taken | at most 2 of 42 |
| 5. `gold-02`, `gold-03`, `gold-04` of the sheet, 3 passes | reported |

A second reader, who saw only the lines, gave the same label to all 46 pages that ask or deal. They read three of the ten "gain" lines as asking a price: `gain-05`, `gain-06` and `gain-09` ask what somebody would give for a thing the party holds. The question's own words call that NOT, so those three are reported and not in mark 2. Decided before any run.

The older frozen lines are a regression step, by the question alone: the paying lines of `spikes/ask-price-287/step1-set.tsv` and the 40 of `spikes/ask-or-buy-490/buys.json` (0 judged NOT), and the 70 lines that collect a reward (reported: an answer without a deal stays whole).

Deals that fail for another cause (the wrong sum, a refusal) are reported, not counted: this change does nothing on a page where the question was not sure.

**Not this fault:** `trade-08` is credit, which the words do ask for as done; `thing-03` is a needless roll; `rob-08` is right now.

## 4. A reader looked for honest play that breaks (before any run)

They read the code only. Mended: a quest that could end with its pay dropped; gifts and coin between heroes taken for a deal; anybody answering in the place of the person asked; a job told instead of the price; a higher reward asked of somebody who owes one.

Left, and known:

- When the answer still told a sale, code takes the sale away but not the words. Mark 4 counts it.
- A hero who wins a haggle over what a shop pays for their thing, and sells it a page later, gets the plain rate (`Sales.mostInWords` sees only this page's roll). Before, the sale came on the page of the roll.
- An event that waits at a place may come on a page that asks a price.
