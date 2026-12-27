# Round pages run long with four heroes (#521)

## 1. The comparison (written 25 December, before any run)

The five four-hero fights of `evals/scenarios/rounds-4`, seeds 1 to 3, in eval mode, side by side:

- **before:** v2 `7420d773`, the last commit before #400. Its runner cannot stop when a fight ends, so that one eval-only change is patched in. The game's code is untouched.
- **now:** v2 `e137a9f7b`. Besides #400 it holds #507 (secrets) and #524 (a dead foe's name), which add nothing to a round page's request that I can see. If the two differ, #400 is the likely cause and not a proved one.

Each arm plays one seed after another, and starts no seed after 10 minutes. If a seed is missing in one arm, it is left out of both.

**What the saved pages say of chance** (19 four-hero pages of `20261225-112135-400-check4`): one page differs from the next by about 10 words (SD), one fight's average from another's by about 7. So with 15 fights an arm, chance alone moves the difference of the averages by about 2 to 3 words.

**The unit is the fight, not the page:** pages of one fight are alike. Words are averaged for each fight played, and the arms are compared inside the same scenario by shuffling the labels (`length.fsx`, fixed seed).

| I call it | When |
|---|---|
| **a real difference in length** | now is at least 6 words longer on average, and chance gives that in fewer than 1 shuffle in 20 |
| **#400 is the cause of the fault** | a real difference, and before has at least 80% of its pages in 90 to 160 words, and at least 20 points more than now |
| **#400 is a part of it** | a real difference, but before is under 80% too |
| **not #400** | the difference is under 6 words |
| **not settled** | 6 words or more, but chance could give it |

## 2. The result (25 December): not #400

Runs `20261225-145144-521-before-s1`, `-145924-521-before-s2`, `-145414-521-now-s1`, `-150108-521-now-s2`. **Two seeds, not three:** a seed took about 7.5 minutes with both arms side by side, so the time rule stopped both arms before the third. 15 minutes of GPU for each arm, side by side; about 10 were agreed.

| | Before #400 | Now |
|---|---|---|
| Round pages (10 fights each) | 39 | 39 |
| Median words; longest | 162; 202 | 163; 188 |
| Good length (90 to 160) | 18 (46%) | 14 (36%) |
| Words in the beat, average | 75 | **97** |

Now minus before: **2.0 words**, and chance gives as much in 29 of 100 shuffles. By the rule above that is "not #400". **The limit:** with 10 fights an arm chance moves the difference by about 3.6 words, more than I reckoned beforehand. A true 6 would have shown only about half the time, and up to about 8 cannot be ruled out. What does not hang on that: the build before #400 has the same fault, with 21 of its 39 pages too long.

**So v2 ran long with four heroes before #400 too.** Nobody had seen it, because no saved run before #400 had four.

## 3. Where the words go

| Beat words a page, now | Turns | Words |
|---|---|---|
| Blows that miss | 2.1 | 29 |
| Blows that hit | 2.2 | 28 |
| Tries (#400's lines) | 1.0 | 17 |
| Heroes who rolled nothing ("Tove stands firm") | 1.1 | 13 |
| Losses (#400's lines) and the rest | 0.4 | 10 |

The turns come from the log; the sentences are given to a fighter by name, so the word shares are rough (`where.fsx`).

- **A longer beat does not make a longer page.** #400 made the beat 22 words longer and the page stayed. So the way back does not work either: joining the misses, or shorter lines, would shorten the beat and hardly the page. The +0.26 page words for each beat word found on the first 19 pages is +0.15 on the new 39, and -0.03 on the 39 before #400.
- **The likely cause is what there is to tell.** Seven fighters act on these pages, three on a page with two heroes. The storyteller is asked for 90 to 160 words on every page. With two heroes it writes 149; with four it goes to the limit and a little past it. Each fighter then has about 23 words, against 49. This is read from the counts, not tried.

## 4. Is it a fault for the ear?

The storyteller's voice needs about 0.41 s a word (only five real recordings of whole pages could be matched, all of 140 to 160 words; `ear.fsx`).

| | Median | 9 in 10 are under | Longest |
|---|---|---|---|
| Ordinary pages (72) | 59 s | 63 s | 66 s |
| Round pages, two heroes (59) | 61 s | 64 s | 68 s |
| Round pages, four heroes, now (58, the last check's 19 with them) | **67 s** | **72 s** | **77 s** |

**No, not by its length.** The limit of 160 words is 66 s. The middle page passes it by a second, nine in ten by at most 6 s, the longest by 11 s. That is one or two sentences, on a page that tells more than twice as much. The band was set to "measure first" (`combat-rounds.md`, D6) and never decided for big fights. Whether a page that tells seven turns in a row is dull to hear is another question, and no count here answers it.

## 5. What I propose

**Leave the game as it is.** Two reasons: the overrun is seconds, and a shorter page for four heroes must drop something. In #400's last check something was already wrong or missing on 2 of 19 such pages, against 1 of 58 with two heroes.

**Report big fights apart.** `LengthOk` for round pages with six fighters or more gets a line of its own, so they no longer pull the mark for all round pages down. The band itself I would not move on my own word: I have seen the numbers. It is D6, and Ryan's to decide, best by listening to two of these pages.

**If a shorter page is wanted all the same: shape and marks.** Two changes, both only with six fighters or more:

1. The storyteller is asked for 90 to 140 words there. This is the lever that the counts point to; it is untried.
2. Heroes who rolled nothing share one short line by code ("Tove and Juno hold their guard"), and the Resolver writes none for them. The dice did nothing there, so nothing of #400 is lost. By itself it would save little.

The test needs no new fights: the storyteller alone writes the 39 pages of the "now" runs again, head and new, with the same dice. About 3 GPU minutes (78 pages at 2.3 s). Two blind readers.

| | Mark | Needed |
|---|---|---|
| 1 | Good length, 90 to 160 words, of 39 | at least 35 |
| 2 | **Harm:** pages where a blow, a try's result, a fall, a death, a surrender or a flight is missing or told wrongly, both readers | no more than head |
| 3 | **Harm:** a fighter who acted is not named, counted by code | no more than head |
| 4 | Under 90 words | 0 |

If mark 2 or 3 fails, the pages stay long: what the dice did comes first.
