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
| Plain ability checks | 45 | 6 (13%) | see note |
| Investigation | 30 | 4 (13%) | 3-27% |
| Persuasion, Intimidation, Performance, Deception | 45 | 14 (31%) | see note |
| Other skills | 69 | 13 (19%) | see note |
| Contests | 11 | 1 | 0-33% |
| Saves | 10 | 1 | 0-33% |

Note: these rows add up kinds that were counted apart, so they have no interval. Most kinds have too few rolls to compare. `count.fsx`
prints every kind.

| DC | Drawn | Needless | 95% |
|---|---|---|---|
| 10 (Easy) | 130 | 38 (29%) | 21-38% |
| 15 | 177 | 16 (9%) | 5-15% |
| 20 | 22 | 0 | |

**#351's count was far higher** (68 of 108 agreed lines, for plain checks). It was not a count of rolls: it took acts written as a plain
check before the later questions, and 20 of its 68 never rolled. Here 6 of 45 plain checks that rolled were needless. The readers, the sheet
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
