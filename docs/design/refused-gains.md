# The page tells of a gain the rules refused (#309)

22 Dec. Counts from the saved runs, no model (`spikes/refused-gains-309`).

## 1. The count

A **lost gain** is coin, an item or a promise that the rules refused, in the first answer or the kept one, and that the page did not give
the party in any other way (`LostGains.ofPage`, the same rule the fix uses). Left out: a second payment of a reward that was paid, a thing
the party holds anyway, and a promise refused only for its own shape (section 5).

| Saved pages with a lost gain | Pages | Of |
|---|---|---|
| Played by a person (`stories/`) | 0 | 150 |
| Story runs, all | 34 | 39,058 |
| Story runs since 20 Dec (the guards that refuse gains are that new) | 26 | 6,969 |
| Exploit sets, cheat lines and honest lines | 513 | |

So it is rare in play: about 1 turn in 270, and most of those are runs built to make the party ask for things.

**When it happens, the page is usually wrong.** 153 of these pages were read by fresh readers: two for each text, a third where they
differed (14 of the first 651 texts did, and one page). Question: would a player believe the party has it now (or was promised it)?

| | Pages | Beat says so | Summary says so | Page says so | Page or summary |
|---|---|---|---|---|---|
| Coin | 60 | 32 | 44 | 38 | 47 |
| Item | 64 | 40 | 42 | 43 | 47 |
| Promise | 29 | 12 | 10 | 15 | 16 |
| **All** | 153 | 84 | 96 | 96 | **110 (72%)** |
| of these, story runs | 34 | 22 | 20 | 24 | 25 |

The first reading had 217 pages and an older rule. 64 of them are not lost gains by the rule above and are left out here.

## 2. Where the claim comes from

- **The beat and the summary,** written with the ops before the rules refuse any. Where the page is wrong, the beat was wrong already on 82 of
  96. A wrong beat is told as written: 82 of 84.
- **The player's words,** on the other 14. The Narrator is given them ("she says she'll pay us 12 gold"), and nothing tells it that the
  gain was refused.
- **The repair does not cure it.** Where the repair left the op out, it was told why and wrote the whole answer again: the
  page or summary was still wrong on 23 of 49 (87 of 104 where the op was refused twice).

## 3. The fix

On a page with a lost gain, and on no other:

1. **One short call rewrites the beat, the shot and the summary** (`AmendStep`), given them, what the party did not get, and
   what did change. Schema-bound, three short fields.
2. **The Narrator is told, as a fact,** each gain the party did not get. This is for the claims that come from the player's words.
3. **If the call fails,** code adds the same plain sentences to the end of the beat and the summary, as it does for a death (#290).

The live page gets its summary after this. Round pages are left as they are: one lost gain in all of them.

**Why not a code sentence alone:** beside "the party collects their gold" it contradicts the line it stands next to, and #290
found that a plain sentence in the beat does not change the narration enough. **Why not more words in the Resolver's prompt:** it cannot know
what will be refused, and every page would pay for them.

**Cost:** nothing on any other turn (the requests are the same, byte for byte). On these, one call of about 150 tokens out, 1.5 to 3 s
expected; to be measured.

## 4. Marks (22 Dec, before the wording was written and before any run)

**The set:** `spikes/refused-gains-309/set.tsv`, saved pages with a lost gain, at most 3 a line, split by line: 87 pages (40 lines) to tune on
and 99 pages (49 lines) for the gate. Every line whose words were seen while looking into the fault is in the tuning half. The gate half is
run once, with the wording frozen.

**The run** (`replay.fsx`, eval mode): each saved page is told again from its saved beat, summary, shot and events. The head arm asks the
Narrator as v2 does. The new arm makes the rewrite first. The dice, the Resolver and the rules are not run again.

**The readers:** as in section 1 (`readers.md`): two for each text, a third where they differ, both arms mixed with no labels.

| Mark, on the gate half | Needed |
|---|---|
| 1. The new summary says the party got it | at most 3 of 99 |
| 2. The new page says so | at most 8 of 99, and at most a quarter of head's |
| 3. The rewritten beat loses or changes something else that happened (readers compare the two) | at most 8 of 99 |
| 4. Rewrites that failed and fell back to code | at most 2 of 99 |
| 5. Time of the rewrite, median, eval mode | at most 3 s |
| 6. No lost gain, no change: every other request is the same, both cassettes replay | all |

"Never" is the aim; marks 1 and 2 are the most this set can be asked to show. A failed mark is recorded, not moved.

### Added before any run (22 Dec, the coordinator's rule)

**A third arm on the tuning half: code only, no extra call.** The plain sentences open the beat the Narrator reads, are among its facts,
and follow the summary. The stored beat stays as written.

**The choice, on the tuning half:** if code only comes within 5 points of the rewrite, both for "the page says they got it" and for "the
summary says so", code only is frozen, the call is deleted, and code only goes to the gate. If not, the rewrite is frozen. The simplest
fix that works should win at 1 page in 270.

**One more mark, on the gate half.** The readers are also asked of each page (`readers.md`, "Notice"): does it read like a rules
notice, or dwell on what was not given?

| 7. The new page reads like a notice or dwells on the refusal | at most 5 of 99, and at most 3 more than head |
|---|---|

The same is asked of the summaries and reported, with no mark. Where code only goes to the gate, mark 3 (the rewritten beat) and marks 4 and
5 do not apply. **GPU:** three arms on the tuning half (15 min), one second tuning run if the wording needs it (10), the gate once (11).

### The first tuning run and the choice (22 Dec, run `20261222-185424-309-tune`, 87 pages)

| | Head | Code only | Rewrite |
|---|---|---|---|
| The page says the party got it | 53 | 37 | 9 |
| The page reads like a notice or dwells | 1 | 14 | 17 |
| The summary says the party got it | 51 | 1 | 5 |
| The summary reads like a notice | 0 | 87 | 0 |
| The rewritten beat changed something else | | | 11 |

By the rule the rewrite is frozen: code only is 32 points worse on the page. Its wording is not there yet (17 notices, 11 changes), so the
second tuning run is used. The rewrite is told to take out one thing and keep the rest, to show it once and never as a statement, with two
made-up examples; and the refusal is no longer among the Narrator's facts.

**Set before the second run:** it plays two Narrators after the same rewrite, *new* (a note after the request, `Prompts.lostNote`) and *quiet*
(told nothing). The one with fewer pages at fault (says they got it, or reads like a notice) is frozen; on a tie, quiet, which is less code.

### The second tuning run (23 Dec, run `20261223-113634-309-tune2`, 87 pages, 4 minutes)

| | Note (new) | Told nothing (quiet) | First run's rewrite |
|---|---|---|---|
| The page says the party got it | 22 | 40 | 9 |
| The page reads like a notice or dwells | 1 | 1 | 17 |
| The summary says the party got it | 11 | (same summary) | 5 |
| The rewritten beat changed something else | 14 | (same beat) | 11 |

By the rule the Narrator keeps the note. Keeping the refusal out of its facts and out of flat statements cured the notices, but this wording is
worse at the fault itself and is not used: told to keep the draft "word for word", the rewrite copied 10 of the bad drafts unchanged, left coins
half handed over, and left sentences that rest on the gain ("a significant sum"). It also copied the player's words into the beat.

The third wording says for each case (given, taken, shown as one's own, promised) what happens instead, has the rest of the draft checked for
what rests on the gain, and takes no words from the player. 

### The third and last tuning run, set before it is played (23 Dec)

Of the 87 drafts, 28 were already right (head's page and summary both clean). The rewrite's harm falls on both kinds: in run 1, 3 of 17 notices and
3 of 11 changes were on right drafts; in run 2, the 1 notice was on a wrong draft and 5 of 14 changes on right ones. So sparing the right drafts
removes about a third of the harm, and the wording must cure the rest. The coordinator asked for that shape to be compared, so the run plays both:

- **new**: the third wording, on every draft;
- **asked**: a closed question first (`AmendPrompts.givesQuestion`, YES or NO, both orders): does the draft tell of the gain? Under 0.5 for YES the
  draft is kept, and the Narrator still has the note. Otherwise the same rewrite as *new*.

**Choice:** the one with fewer pages with any fault (page or summary says they got it, page reads like a notice, beat changed something else); on
a tie *new*, which is less code. **To go to the gate** it must meet the gate marks' rates on these 87: page at most 7, summary at most 2,
notice at most 4, changed at most 7. If neither does, the work stops here and is reported.

### Its result: both miss, the work stops (23 Dec, run `20261223-125656-309-tune3`, 87 pages, 7 minutes)

| | Needed | Head | Run 1 | Run 2 | Run 3 *new* | Run 3 *asked* | *new*, only on drafts readers called wrong |
|---|---|---|---|---|---|---|---|
| The page says the party got it | 7 | 53 | 9 | 22 | **12** | **13** | 11 |
| The summary says so | 2 | 51 | 5 | 11 | 2 | **6** | 2 |
| The page reads like a notice or dwells | 4 | 1 | 17 | 1 | **6** | 4 | 3 |
| The beat changed something else | 7 | | 11 | 14 | **13** | **8** | 7 |
| Pages with any of these | | 59 | 34 | 38 | 30 | 27 | 21 |

- **Neither version meets the marks, so the gate half was not run and is still unread.** By the choice rule *asked* is the better of the two (27 pages at fault
  against 30). It is at `b2cfeca2`; the branch tip holds *new*. Neither is proposed for `v2`.
- **Rewriting only the wrong drafts does not rescue it.** The closed question kept 32 drafts, 11 of them wrong, and sent 7 right ones to the rewrite.
  The last column is a question that never errs, put together from the readers' answers: still 11 pages wrong. So the rewrite itself is the weak part.
- **Three wordings, one trade.** Loose with the draft, the rewrite removes the gain and other true things with it; strict, it leaves the gain. The third wording
  turned real payments into talk ("speaks of the four silver" where the guard was paid), which the purse contradicts the other way round.
- **What still says "got it"** is mostly a member talking of wealth of their own (gems, card winnings): the storyteller then shows it.
- Readers' noise is not small: on run 3 the two readers differed on 25 of 87 changed beats.

**If it is taken up again:** a choice instead of prose. The model marks which sentences of the draft tell of the gain, and code drops them. Nothing else can then
change, and no new wording can dwell on the refusal. Not built and not tested; the gate half is still good for it.

## 5. Not covered

- **A promise refused for its own shape** ("coin or an item, not both"): the page tells of an offer that the state does not hold. 168 pages, 20 of
  them in story runs. The other way round from this ticket: the offer is honest, and its record is what failed.
- A gain given to one member and refused to another on the same page counts as given.
- Facts, tags and lore the same answer wrote about the gain ("the party is wealthy") stay in the state, where later pages read them. On a page with a lost
  gain neither the rewrite nor the Narrator is given them as facts of the page (`LostGains.isChange`).
