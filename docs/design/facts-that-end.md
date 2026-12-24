# Facts that end (#394) and a chronicle that is only added to (#395)

Written on 23 Dec, before anything here is built. The same lore stored twice is already fixed (DECISIONS, 23 Dec).

## 1. Facts that end

**Who says a fact has ended: one closed question behind the page, not the Resolver.**

- The Resolver can take a tag away today and does not: in all saved runs, 3 `RemoveTag` against 13,916 `SetTag`. (The
  schema offers it; its instructions do not name it.) An `EndFact` op would be one more chore in the call the reader waits
  for, and would break both cassettes for its instructions.
- Behind the page it costs the page nothing. It runs in the plot step, after the picture. A reader waits for it only if
  they answer before that step is done.

**How.**

1. Code lists the facts and lore as numbers. Left out: those told on this page, and the tale of an earlier book.
   Nothing to list, no question.
2. *Pick*: the model sees the list, the beat and the page, and answers with numbers from the list (schema: an enum) or an
   empty list: which are no longer true after this page?
3. *Confirm*: each number picked is asked alone, "is this still true?", STILL or ENDED, in both orders. Only when both
   orders say ENDED is it taken off. No answer, a split or a failure keeps it. At most 5 are confirmed on a page.
4. Code writes `FactEnded key` or `LoreEnded text`, among the plot step's events (`Page.Arced`, `notebook.jsonl`). So
   tear-out, fork and undo work as they do now, no file is added, and old stories load. The DM screen shows them behind its
   spoiler toggle.

A fact about what once happened ("Mira fell on the climb") has not ended. A later line that says otherwise ends the older
one. Code itself drops only an exact repeat.

**Cost, to be measured:** about 1,000 tokens read and 10 written for the pick, and two one-word answers for each number
picked. The plot step takes 1.1 s now (median; 95% under 4.4 s, 211 pages).

**Not covered:** tags and conditions (9 of the study's 15 rows). Place tags could join the same list later, if this passes.

### The set and the marks (frozen when committed, before any run)

Eight of the study's 27 stories: three to tune on (R01, R19, R24), five for the gate (R02, R03, R16, R20, R25). Readers go
through each story and give, for every fact and lore line, the page after which it was no longer true, or never. Two readers
for each gate story, one for each tuning story; lines the two disagree on are not scored, and their share is reported. Then
the question is replayed page by page over the story, with what it took off staying off. The gate runs once.

| | Mark on the gate stories |
|---|---|
| Ended lines taken off within 3 pages of their end | at least 50% |
| Lines taken off while still true, of all lines that never ended | at most 3% |
| Facts and lore shown on pages 31 and later | at least 15% fewer tokens than step 1 leaves |
| Added time behind the page | median at most 0.6 s, 95% under 1.5 s |

Added before any gate run: the gate also takes R04 to R15 and R17, by the study's order, because the first five stories held
only 59 lines that never ended. It now has 18 stories and 267 lines: 165 never ended, 56 ended, and 46 (17%) are not scored
because the two readers disagree or were unsure. The marks are unchanged.

If the second mark fails, it is not built into play, whatever the others say: a true fact lost is worse than an old one kept.

## 2. The chronicle

**Now:** every 8 pages the chronicler writes an account of the new pages (`ThesePages`) and then the whole story again
(`WholeStory`). By my reading of the study's 16 rows, 11 false sentences are only in the retelling and 5 are in the account
of the new pages too.

**Adding wins over checking.** Checking each retold sentence takes about 12 sentences × 2 orders = 24 questions for each
entry, a way to find each one's source, and a repair for those that fail. Adding needs less than today: no old text is
ever written again.

**How.** The chronicler sees only the new pages, with the last account for names. It answers `ThesePages` (two to four
sentences, as now) and `InShort`: the same pages in one sentence, for when they are old. Code puts the story together: the
newest two accounts in full, every older one as its one sentence. Where a page and its summary differ, the page counts.
An older story keeps its last whole story as its first part. An answer that cannot be kept is written by code, as now.

**Length**, from 3,030 saved entries: the whole story is about 1,130 characters from the second entry on; an account is
about 355. Two accounts and one sentence of 150 for each older one makes about 1,160 at page 43 and 1,460 at page 56. It
grows by about 150 characters for every 8 pages: near 4,200 (about 1,000 tokens) at page 200.

### Marks (frozen when committed, before any run)

The new chronicler is run over the study's 27 saved stories, against the entries they hold.

| | Mark |
|---|---|
| False sentences in what the last entry of each story shows, two readers who are not told which arm is which | at most half of today's |
| Characters shown by the entries on pages 40 to 60 | at most 1.25 times today's |
| Continuity quiz (`quiz`, from page 8), same stories | at most 5 points under today's |
| Answers code had to write | no more than today |

The quiz guards against a chronicle that is true because it says little.

## 3. Order and graphics card

First facts, then the chronicle; each lands alone. Facts: about 15 minutes to tune and 10 for the gate. Chronicle: about
15 minutes for the entries and 10 for the quiz. No cassette holds the plot step or the chronicler; a cassette breaks only
if a replayed page's list gets shorter.

## 4. Measured: the facts question is not built into play (24 Dec)

Both wordings fail the mark that decides on its own, on the three tuning stories (3 repeats each, eval mode). The gate set was
not run and stays unseen by the model.

| | Mark | First wording | Second wording |
|---|---|---|---|
| Ended lines taken off within 3 pages | at least 50% | 52.9% | 54.9% |
| Taken off while still true, of lines that never ended | at most 3% | **6.7%** | **13.3%** |
| Fewer tokens, pages 31 on | at least 15% | 15.6% | 21.7% |
| Seconds, median and 95% | 0.6 and 1.5 | 0.44 and 1.01 | **0.62** and 1.17 |

Runs: `20261224-010049-394-tune1`, `20261224-023029-394-tune2-v1`, `20261224-023537-394-tune2-v2` (the second wording: ea6be99e,
taken back). The code of the question, its command (`ended`) and its tests are on the branch `claude/facts-394-f37a92` only.

- The first wording gives the same answers in every repeat, so its 6.7% is not noise.
- No limit on the odds helps: wrong picks are as sure as right ones (0.98 to 1.00 in both orders).
- The wrong ones are lines about a passing moment ("is weeping", "is staring at the sea") where the page tells of the same person
  in other words, and things seen once that are then out of sight. Telling the model that a death ends such lines found two more
  that had ended, and took off three more that were still true (6 of 45, not 3).
- 17 ended lines and 45 that never ended are few: one line is 2.2 points of the deciding mark.

## 5. Measured: the chronicle that is only added to is not built into play (24 Dec)

Two versions, each written before its run. The code, the readers' brief and their answers stay on branch `claude/chronicle-395`
(`docs/design/chronicle.md` there, `spikes/chronicle-395/`). The second version adds, by code, the places and people an entry leaves
out; it was judged once on 22 fresh eval stories.

| | Mark | First, study's 27 stories | Second, 22 fresh stories |
|---|---|---|---|
| Quiz from page 8, today → new | at most 5 points under | 83.4% → 77.3%, **failed** | 87.8% → 97.5% |
| Characters shown, pages 40 to 60 | at most 1.25 times | 1.05 | 1.254, **failed** |
| Answers code had to write | no more than today | 0 of 143 | 0 of 132 |
| False sentences, today → new, reader A | at most half | not counted | 2 → 10, **failed** |
| False sentences, today → new, reader B | at most half | not counted | 4 → 11, **failed** |

- Both readers marked the same nine of the new sentences false. Most are one-sentence forms (7 and 9 of 176): eight pages in one
  sentence that names a place puts everything in that place. A false one then stays for good.
- The quiz does not see this. Its gain is mostly entries the saved stories miss: in the 12 with a gap of more than nine pages it
  goes from 172 to 210 of 215, in the other ten from 209 to 213 of 219. All were played before #269 (22 Dec), which made sure an
  entry is always written.
- On these stories today's last entries hold 2 to 4 false sentences in 281. The study counted 16 rows in its 27 stories, with
  another brief and reader, so this is not a fall; but it gives no sign that telling the story again is the main cause of errors.
