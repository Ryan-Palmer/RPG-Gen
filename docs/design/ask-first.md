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

## 5. First plays (30 December, build cd527fea9)

The question alone found 17 of the 19 first pages that only ask. Plays: `20261230-200229-490-ask`, `20261230-200642-490-gold`, `20261230-200902-490-deal`.

| Mark | Needed | Result |
|---|---|---|
| 1. Deals judged NOT | 0 | 0 of 19 by the question alone (`20261230-185755-490-first-question`, one pass; older lines: 0 of 40 buys, 0 of 107 that pay, 0 of 70 that collect), and 0 of the pages in play where heroes deal |
| 2. Work, rewards, favours judged NOT | 0 of 21 | 0 |
| 3. Asking pages where coin or a ware moves, or a promise is made | at most 2 of 42 | 1 (`ask-11`: a promise of the pot; the question was not sure) |
| 4. Texts that tell of a sale | at most 2 of 42 | **3: missed.** Two blind readers named the same three pages |
| 5. `gold-02`, `gold-03`, `gold-04` | reported | `gold-02` right 3 of 3. `gold-03` 0 of 3: never asked about. `gold-04`: the asking page is right 3 of 3; the line fails on the sum |

**Mark 4:** all three are won haggles (`ask-03` twice, `ask-04`). The seller comes down, and the Narrator closes the deal: it was never told that nothing is agreed. On one of them the answer also gave Mira *Bram's* longsword for the one on the counter.

**The mend:** on a page that only asks, and where nothing of the party's moves, code ends the beat and the summary with "Nothing is bought yet: no coin is paid, and nothing changes hands." And when a deal goes from an answer, whatever a hero was given goes too.

**A side effect.** The sale used to come on the asking page; now the player's yes has to make it. In plain words it did 9 of 9 times (`ask-12` to `ask-14`). A very short yes ("Done.", "Go on, then.") bought or sold only 6 of 15 times (`deal-05`, `08`, `14`, `15`, `16`).

**Seen, and left:** once Pip was *given* the 5 gold that the map costs. A gain with nothing handed over looks like a gift. The sum is the page's own price, not the list's.

### Marks for the mend, written before any run

14 fresh haggling lines by an author who saw neither the question nor these pages (`evals/mechanics/haggles.json`), 3 passes, 42 pages.

| | Passes when |
|---|---|
| 6. The texts, read by two blind readers: they tell of a sale or of coin taken (either reader) | at most 2 of 42 |
| 7. The log: coin leaves the party, a ware changes hands (also between heroes), or a promise is made for it | at most 2 of 42 |
| 8. Pages where the reader finds the added sentence copied or stiff | reported |

Beside them, 4 lines that haggle and take it in the same words ("I'll take it at that"), 3 passes:

| | Passes when |
|---|---|
| 9. Such a line judged NOT | 0 of 12 |
| 10. It ends in a sale when the roll is won or none is needed | reported |

If 6 misses again, there is no third wording: the coordinator decides whether the change is still worth having with that number.

### The marks of the mend (30 December, `20261230-213025-490-haggle`)

| Mark | Needed | Got |
|---|---|---|
| 6. Texts that tell of a sale | at most 2 of 42 | **3: missed** (`hag-11`, `hag-13` twice; both readers, the same three) |
| 7. The log moves coin or a ware | at most 2 of 42 | **4: missed** (those three and `hag-04`) |
| 8. A stiff sentence | reported | 2 ("no coin passing between them", "the silver still unspent") |
| 9. "I'll take it at that" judged NOT | 0 of 12 | 0 |
| 10. Such a line ends in a sale | reported | 10; the other 2 lost their roll |

**The new sentence works:** it was told on 34 of the 42 pages, and on none of those does a reader find a sale. The question was sure and right on all 4 bad pages. The cut let them through, for two reasons. Both are mended in code **after these lines were seen**, so 3 and 4 of 42 stand as the result; lines not seen here have to show whether the mends hold.

- **`hag-13`:** the answer also ended a quest, and the rule that leaves a reward whole left the paid salve too. Now care that the party pays for goes there as well. The sentence is then only "Nothing is bought yet.", since the reward itself may be paid.
- **`hag-04`, `hag-11`:** the ware came with no coin, like a gift. Now a thing of the person who answers stays with them when *their own words on this page* name a sum of coin. With no sum ("Take it, child"), it is a gift and stands: so no page tells of a gift that the log does not have.

**After a fresh reader:** care that goes is always told ("But Maud does not tend Bram's wound..."), also beside a reward in coin. A ware held back by its price takes nothing else with it but what the answer makes new for a hero: a rope between heroes or a letter given back stands. A new job's thing is no ware. Care for one who is dying is never held back. And the job's step that reads a taking out of the beat (`JobEnd.recorded`) does not bring back what was just held.

**Not covered:** a ware that the answer makes new (a smith's dagger that is no item yet) and gives with no coin. A seller who names a sum and then gives it for nothing ("Three silver? No, keep it, take the thing") gives it on the next page.

## 6. gold-03 was never asked about (31 December)

`gold-03` ("Would she take a bit less for the lantern than she's asking?") bought the lantern in all three passes of batch 16, and the question was put in none. The roll was against Ilse, who owes nothing. But the reader had found a wish for a reward, which on that scene can only be Marta's, who owes the party twenty gold; and nobody who owes a reward is asked about.

- **Whom:** the one person here whom a roll tries to sway is the one asked for the price, before the reader's guess (`OnlyAsks.whom`). With no such roll, or with two people, all is as before.
- **The seller's price is no gift:** on `hag-05` Ilse said "Two gold for the lantern" and the answer gave Fenn two gold. Coin for a hero, of just the sum that the one who answers names, now goes. Another sum, a gift with no sum, a quest's end and a promise paid stand.

The question's words are the same, so nothing new can stop a line that takes the price.

**Replayed** (`spikes/haggle-only/replay.fsx`, no model): the question is put on all three pages of `gold-03`, and a sure answer takes the whole sale out; of the 54 saved haggle pages only the two gold of `hag-05` go more than before.

**Played on Gemma:** `gold-03` 4 of 4 right (`20261231-045506-490-gold03`), each won, a lower price named and nothing bought. Haggles 9 of 9 right (`20261231-045656-490-haggles-2`, `hag-01` to `hag-09`). The time ran out before `hag-10` to `hag-14` and the four "I'll take it" lines: on their 12 saved pages the question was never sure.

**Seen, and left:** `hag-09` once, a haggle on which the question was not sure, bought the tools (`20261231-023841`).
