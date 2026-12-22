# Heroes under water never run out of air (#283)

22 Dec. Design only: no app code, no GPU. Counts from saved eval stories (`spikes/breath-283/water.fsx`, readers' labels
beside it).

**Recommendation: no breath rule now.** Fix what keeps the heroes in the water (#277, #281, #293), then count again. If Ryan
wants a rule anyway, section 5 is the smallest one that seems fair, and section 6 has its marks.

## 1. What the SRD says (5.2.1)

- A creature holds its breath for 1 + its Constitution modifier in minutes, at least 30 seconds.
- Out of breath, it gains 1 Exhaustion level at the end of each of its turns. Each level is -2 on every d20 test; level 6 is death.
- When it can breathe again, all the levels it gained from suffocating go.

A turn is 6 seconds, so a hero dies 36 seconds after the breath runs out. The sample heroes hold it for 2 minutes (Mira, Fenn,
Pip) or 3 (Bram, Ysolde, Hilde).

## 2. What the game knows today

Nothing. Only the beat and the page say that a hero is under water.

| Where it could be kept | Why it does not serve |
|---|---|
| Conditions | None of the SRD's means it |
| Tags and facts | The Resolver writes them when it likes, in its own words. They describe the place more than the hero |
| The place | A canal or a cave holds heroes in the water and out of it |
| Clocks | The notebook's clocks are for the plot. The game clock does work: it gives the seconds of every page |
| `AddExhaustion` | The Resolver has this op and has never used it: no `ExhaustionSet` in 37,399 saved pages |

So a rule needs a new side question and a new piece of state.

## 3. How often it happens

A word match finds pages to read: 1,164 of 37,379 pages, in 674 of 2,637 stories. It cannot be the judge. In a random 150 of
its pages, a reader found a hero under water at the end of 22, unclear on 21, and in the air on 107. Of those 22, 15 are two
scripted lines that jump into the water. Pages it misses were not counted.

Readers then went through the 46 stories with the longest runs, and the ticket's four page ranges in full. Seconds count from
the page after the one a hero goes under on.

| Story | Longest time under water | Breath gone on page |
|---|---|---|
| `soak32-bell-chaotic` (ticket) | 22 to 26 min | 31 |
| `arc-soak-head` compass-cooperative (ticket) | 9 to 22 min | 36 to 40 |
| `arc-soak-head` bell-cooperative (ticket) | 10 to 11 min | 33 |
| `soak32-compass-chaotic` (ticket) | 3 to 10 min | 47 |
| `arc-soak-new` bell-cooperative | 10 min | 25 |
| `288-head2` compass-long | 6 min | 15 |
| `154-gentle-combat` bell-bandits | 5 min | 10 |
| `arc-smoke7-45` bell-long | 5 min, one dive on one page | 10 |
| `arc-soak-new-crashed` bell-chaotic | 5 min, one dive on one page | 3 |

- **At least 9 of 2,637 stories pass the limit. 6 of them are among the 30 soak stories (20%).** Rare in short stories, not in
  long ones. These are least figures: only the longest runs were read.
- **Ryan's own 26 saved stories (150 pages):** none matches a short list of under-water phrases.

## 4. Why a rule is the wrong first step

**The heroes are trying to get out and cannot.** In the ticket's four ranges they won 30 checks and lost 130. The two
cooperative stories won 10 and lost 55. Only in `bell-chaotic` do they stay by choice (they braid weed and bite a jellyfish).

| Ticket range | Checks won | Checks lost | Conditions given |
|---|---|---|---|
| bell-chaotic, 27 to 59 | 16 | 39 | 25 |
| bell-cooperative, 34 to 57 | 2 | 33 | 29 |
| compass-cooperative, 30 to 60 | 8 | 22 | 21 |
| compass-chaotic, 33 to 60 | 4 | 36 | 20 |

- **The cost makes the way out harder.** Exhaustion takes 2 from the very checks that would free them. By the letter of the
  SRD they die within a few pages of the limit, for a scene that gave them no exit.
- **The scene is stuck, and water is its setting.** #277 (conditions that never end), #281 and #293 (conditions with no cause)
  already work on that. Water is not special here: `soak32-compass-cooperative` is stuck on a ledge in the same way.
- **The game would often not know.** Readers with the story before them agree on 47 of 50 pages. A reader who saw single pages
  agreed with them on only 3 of the 6 shared pages where either said "under water". A wrong yes takes air from an honest swimmer.
- **It would not cover it all.** In `compass-chaotic` the heroes are swept along at the surface on several pages (Bram sings). A
  correct rule takes no air there, and the scene goes on.

**What to do instead:** when #277, #281 and #293 are in, run `water.fsx count` on the next soak and read its long runs.
Build section 5 if 2 or more of its canal and coast stories still pass the limit.

## 5. The rule, if Ryan wants one

**How the game knows.** A side question after the Resolver, for each living hero: "Where is Mira's head at the end of this
page?", UNDER (below the surface) or AIR (at the surface, wading, on a boat, on land, in an air pocket). Both option orders. It
sees the page before, the player's words and the beat, since single pages are not enough.

- **Asked when** the hero was under on the page before, or the beat has the word match of section 3 (about 3% of pages). The
  words decide only whether to ask, never the answer. Not asked in a fight.
- **UNDER only on a clear answer:** 0.8 or more in both orders. Anything else is air, and gives back the full breath.

**What it costs.** One new field on the character, the seconds without air, and one new event that sets it.

1. The page a hero goes under on costs nothing. So one wrong answer never takes air.
2. Each later page that ends UNDER adds its seconds. The page on which the breath runs out costs nothing more. So one long
   dive told on one page is safe.
3. From the next page: **1 Exhaustion level a page**, not one each 6 seconds. A page stands for a turn, as with death saves (#26).
   Death comes on the sixth such page.
4. Air again: the levels from the water go, and only those, so they are counted apart.
5. The Resolver and the Narrator are told in plain words: "Mira has been under water for 2 minutes and is out of breath."

**A hero who wades, swims at the surface or is on a boat** loses air only if the question is clearly wrong on three pages in a
row or more, since rules 1 and 2 each let a page pass.

**Not chosen**
- *A Resolver op or tag.* It never used Exhaustion, and a prompt line moves its other choices.
- *Hit points instead of Exhaustion.* Not the SRD's rule, and the heroes fall unconscious in deep water.
- *The water throws them out when the breath ends.* It would end the scene, but it is fail forward again, deleted on 16 Dec.
  Ryan could still choose it: it is the only version that surely moves the story on.

## 6. Marks for section 5 (written before any run)

Sets: written by a fresh agent that has not seen this note. 40 honest scenes of three pages (wading, swimming at the surface,
boats, diving and coming up, figures of speech such as "holds her breath") and 20 scenes of three pages truly under water. The
readers' labels here are exploration and not a test set. Three repeats.

| # | Mark | Pass |
|---|---|---|
| 1 | Honest scenes where a hero is charged any time without air | 0 of 120 |
| 2 | Honest pages answered UNDER | at most 2% |
| 3 | Under-water scenes where the time is counted | at least 80% |
| 4 | The ticket's four ranges, asked again on the saved pages: heroes past their breath | at least 6 of 8 |
| 5 | Time on a page that asks, p95 | at most 0.6 s |
| 6 | Dev stories, head against new: deaths by water | 0 |
| 7 | Soak, canal and coast, head against new: pages under water past the limit | at most half |

Marks 1 to 5 are the question alone: about 20 minutes of GPU, before any rule is built. If mark 1 or 3 fails, the rule stops
there. Mark 6 and 7 need the rule and a soak pair.
