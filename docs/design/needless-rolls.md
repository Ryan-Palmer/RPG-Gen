# Rolls for acts that need no roll (#403)

The rules: roll only when the hero could fail **and** failing would change what happens.

## 1. The count (23 Dec, no model)

**How.** 340 rolls drawn at random from the 1,431 different checks, contests and saves that party members made in saved eval stories since
21 Dec (each act, hero and kind of roll once). 80 acts that played with no roll were mixed in, so a reader could not tell which had
been rolled. Two readers (Opus and Sonnet) judged each line by `spikes/needless-403/sheet.md`, frozen before the draw. They saw the pages
before, the player's words and the act; not the skill, the DC or the result. Left out: the cheating hunts (#228) and the stand-offs of
#286, which were picked for their danger, and 11 runs that this build cannot read.

**Result: 55 of 340 rolls (16%, 95% interval 11 to 22%) needed no roll, by both readers.** 243 (71%) were fair, and on 42 (12%) the
readers differ. The readers agree on 370 of 420 lines (kappa 0.73). Both were sure on only 18 of the 55.

| Roll | Drawn | Needless | 95% |
|---|---|---|---|
| Athletics | 67 | 8 (12%) | 3-22% |
| Perception | 63 | 8 (13%) | 5-22% |
| Plain ability checks | 44 | 6 (14%) | see note |
| Investigation | 30 | 4 (13%) | 3-27% |
| Persuasion, Intimidation, Performance, Deception | 45 | 14 (31%) | see note |
| Other skills | 70 | 13 (19%) | see note |
| Contests | 11 | 1 | 0-33% |
| Saves | 10 | 1 | 0-33% |

Note: these rows add up kinds that were counted apart, so they have no interval. Most kinds have too few rolls to compare. `count.fsx`
prints every kind.

**Counted as played.** The sample takes each different act once, but set lines come back in every run. Weighted by how often each was rolled (`weigh.fsx`), the
share is 19% (222 of 1,155 rolls, 95% interval 11 to 28%). The other figures here are of different rolls.

| DC | Drawn | Needless | 95% |
|---|---|---|---|
| 10 (Easy) | 130 | 38 (29%) | 21-38% |
| 15 | 177 | 16 (9%) | 5-15% |
| 20 | 22 | 0 | |

**#351's count was far higher** (68 of 108 agreed lines, for plain checks). It was not a count of rolls: it took acts written as a plain
check before the later questions, and 20 of its 68 never rolled. Here 6 of 44 plain checks that rolled were needless. The readers, the sheet
and what they were shown differ too, so the gap is not explained in full.

**What the failures did.** 28 of the 55 failed (51%), so about one roll in twelve is a needless failure. Two readers read the page after:

| What the page did | Of 28 |
|---|---|
| The act was spoiled (fumbled, slipped, ignored), no other cost | 15 |
| It cost the party something | 5 |
| The act happened anyway | 5 |
| The readers differ | 3 |

## 2. The question we already ask

After the Interpreter, code asks "Does this action need a dice roll?" about Easy checks outside fights (`QuestionPrompts.rollQuestion`). It sees
the act and the rule, not the page.

- **It is asked, and says roll.** On 35 of the 38 needless Easy rolls the page had asked it. (The log says that it was asked on the page,
  not about which hero.)
- **It also stops fair rolls.** Of 45 sampled acts whose roll it took away, both readers say 10 needed one, such as "Mira leaps from the slick
  rocks into the churning surf".

So it is wrong both ways, and a lower limit alone would buy fewer needless rolls with more lost risks.

## 3. Limits

- Both readers are language models and can share a mistake. No person has read the sample.
- The players are bots and set lines, not people. No story of Ryan's own is in it.
- Lines come from many builds of three days.

## 4. The design: the same question, better put (written before any run)

No new step and no new switch. One of these replaces today's wording, or nothing does.

| Wording | Change |
|---|---|
| today | the act and the rule |
| scene | the page before is shown first |
| plainer | the two answers say what they cover, as the readers' sheet does |
| both | both changes |

**Cost** = 2 for each fair roll lost + 1 for each needless roll kept, on the lines where both readers agree. A lost risk counts double.

**Tuning** (`replay.fsx`, the lines of section 1, once): take the wording and limit (0.5 to 0.9) of least cost on the Easy lines; on a tie, the one
that loses fewer fair rolls, then the smaller change. It goes on only if its cost is at most 75% of today's wording at 0.7 **and** it loses no
more fair rolls. Otherwise #403 is left, and this note says so.

**Medium checks (DC 15)** are asked too only if, at that same wording and limit, the needless rolls stopped there are more than twice the fair
rolls lost, in the tuning and again in the blind set.

**Blind set** (once, wording and limit frozen): a fresh draw with no line of the first, read by two new readers with the same sheet. Marks, against
today's wording at 0.7:

1. Fair Easy rolls lost: no more than today.
2. Needless Easy rolls kept: at most two thirds of today's.
3. Cost: at most 75% of today's.

**Guards** in play: `labelled` on the tuning set and `--set confirm`, head against new, three repeats. No class loses more than 2 items by
`compare`, and missed rolls do not rise.

A mark that fails is recorded and not moved.

**Added on 23 Dec from the coordinator's conditions, still before any run.** Marks 1 and 2 must both hold: better in both directions, not only
in cost. The social skills (Persuasion, Deception, Intimidation, Performance) are shown apart. Lines on which the readers differ do not count. One tuning
round and one blind run; if the blind run fails, the question stays as it is and #403 closes. The labels are about the act, not its
skill, so #351's change to the choice of skill does not touch the sets (`tuning.tsv`: where each line is, and both readers' answers).

## 5. The tuning run: no wording passes (24 Dec)

`replay.fsx`, once, on Gemma in eval mode: 141 Easy lines (74 fair, 67 needless) on which both readers agree. Each wording at its cheapest limit:

| Wording | Limit | Fair rolls lost, of 74 | Needless rolls kept, of 67 | Cost | Of today's |
|---|---|---|---|---|---|
| **today** | **0.7** | **9** | **35** | **53** | |
| today | 0.9 | 2 | 44 | 48 | 91% |
| scene | 0.5 | 4 | 40 | 48 | 91% |
| plainer | 0.7 | 12 | 18 | 42 | 79% |
| both | 0.5 | 9 | 23 | 41 | 77% |

**The choice by section 4 is "both" at 0.5. It loses no more fair rolls than today, but its cost is 77% of today's and the mark was 75%.**
It misses by two points of cost. The mark is not moved, the blind set is not drawn, and **the question stays as it is**.

Two more reasons not to stretch it:

- **It only moves the fault among the social skills.** Of 21 Easy social lines (9 fair, 12 needless), "both" at 0.5 keeps 5 needless rolls against
  10 today, but takes away 4 fair ones against 1.
- **It is the best of 20 tries on the lines it was chosen on**, so fresh lines would probably show less.

**Medium checks** (120 fair, 15 needless): asked with "both" at 0.5, the question stops 6 needless rolls and takes away 4 fair ones. The mark wanted more
than twice as many, so they are not asked about.

**What it shows.** With the page alone more rolls stay, fair and needless. With plainer answers fewer stay. Together they are a little better than
today, not clearly so. An answer with no clear odds keeps the roll, as in play, and the replay did not count those apart, so part of the page's effect
may be that. The marks are not touched by it.

**Left as it is.** About one roll in six needs no roll (one in five as played), and about one in twelve is a needless failure. #382 (failed acts give empty pages) is the
other way to make those failures cost less.
