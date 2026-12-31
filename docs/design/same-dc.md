# The same act keeps its difficulty

**Not built (31 December): the rule failed one of its two marks twice.** The code and its tests are on `claude/same-dc-rule`.

31 December. The fifth evening played by hand, find 3: a climb at DC 15 was DC 20 on the next page, and a dig at one spot was DC 15, then DC 20
when the party took the whole afternoon. The roll, and that a failed look gives no clue, are Ryan's decisions and stay.

## 1. Why the sticky DCs did not hold it

`sticky-dcs.md` keeps a difficulty for a check that is tied to a thing, a way or the place. The question that ties says "when in doubt, none", and
on that evening 62 of the plan's checks were tied to nothing. An untied check stores nothing, so the next try gets a new pick.

## 2. The rule that was tried (`Retried.settle`)

No check is harder than the same act was here before. Code only, no question and no prompt.

- **The same act:** tried and lost at the same place, in the last 12 pages, since the place last changed; the same skill, or its near one (Perception and
  Investigation, Athletics and Strength, Acrobatics and Dexterity); and at least two words and half of the shorter act's words are shared.
- **Never harder, but it may be easier:** a better way or more time can lower it, and a wrong match costs one step on a roll.
- **Not against people** (Persuasion, Deception, Intimidation, Performance, Insight, Animal Handling, Stealth, Sleight of Hand, Medicine): theirs is
  new each time (Ryan, 11 December). Not saves, not fights, not a check on a DC that stands.
- It is set after the question whether a roll is needed, so an act kept at Easy still rolls.

## 3. Marks (written before the draw)

80 pairs for two blind readers (`spikes/same-dc/sheet.md`, sheet 1): 60 of those that the rule makes easier on saved pages, drawn at random, and 20 at one
place with the same skill that it leaves alone, mixed in. On the lines where the readers agree:

1. SAME on at least 80% of the 60.
2. HARDER on at most 10% of the 60.

**Added before anybody read a line:** 40 more pairs that a looser likeness would ease too (three words and two fifths of the shorter act's), mixed in. The rule takes the
looser likeness only if these 40 pass marks 1 and 2 by themselves.

If 1 or 2 fails, the likeness is made stricter once and read again on a new draw; if that fails, nothing is built.

Sheet 2 has 120 rolled acts for the same readers, 40 looks, 40 asked of people, 40 climbs and other work of the body. It is a count, with no mark: how many were
rolled above 10 where both readers say Easy or no roll.

## 4. The first reading: mark 2 failed

Two readers (Opus and Sonnet), 120 pairs, on the lines where they agree:

| | SAME | HARDER |
|---|---|---|
| the rule (60) | 50 of 55 (91%) | **9 of 48 (19%); 10% was the mark** |
| the looser likeness (40) | 29 of 38 (76%) | 6 of 31 (19%) |
| left alone (20) | 3 of 18 | 5 of 13 |

The looser likeness fails both marks and is out. With it goes the evening's own dig (15, then 20 with the whole afternoon): its two lines share three words of seven.

Of the nine, two are acts that had been **won** before, so nobody tries them again, and four are work on or before people: a wounded man who grows
worse, a hand that palms a thing while the guard now looks. So the rule is made stricter once, as section 3 allows: **only a try that was lost counts, and
Sleight of Hand and Medicine are left out** as the other skills against people are. The likeness stays.

**The second draw, written before it is made:** 60 new pairs that no reader has seen and 20 left alone, two new readers, the same sheet and the same two marks. If one fails, nothing is built.

## 5. The second reading: mark 2 failed again

| | SAME | HARDER |
|---|---|---|
| the stricter rule (60) | 57 of 57 (100%) | **8 of 52 (15%); 10% was the mark** |
| left alone (20) | 2 of 17 | 1 of 14 |

So the rule finds the same act without fail, and about one time in seven the page has made it harder in the meantime: the calf is at the cliff's edge now, the
men have gone, the light goes. The two readers differ on 8 of the 60; one alone saw a reason on 8, the other on 16. By section 3 **nothing is built**. The answers are in
`spikes/same-dc/draw-1.tsv` and `draw-2.tsv`.

**What the rule would do:** of 26,413 different rolls on saved pages it changes 179 (0.7%), nearly all by one step. Of the evening's four finds it mends one, the climb on page 75.
The dig needs the looser likeness, which failed. The trick with the bell was at two places by the log, and the first climb had no roll at all.

**What it would cost if it were taken as it is:** about 27 of the 179 would be one step too easy.

## 6. The counts

Rolled checks on pages saved since 20 December, 4,326 stories, repeats of one line left out unless it says otherwise.

**Tried again.** 2,672 times a hero did an act like one of the last twelve pages (half the words shared, the same place, the same or a near skill). 880 (33%) had
another difficulty: 540 harder, 340 easier. Without the acts against people, whose difficulty is new each time by Ryan's decision: 2,104, of which 437 are harder,
228 of them after a lost try. This likeness is a script's, a little wider than the rule's.

**Why the sticky DCs do not hold them:** 51,513 of 70,764 rolled checks (73%, repeats counted) are tied to nothing.

**How hard** (27,489 different rolls):

| | 10 | 15 | 20 |
|---|---|---|---|
| Perception | 40% | 56% | 4% |
| Investigation | 45% | 52% | 3% |
| Persuasion | 50% | 47% | 3% |
| Insight | 52% | 47% | 1% |
| Athletics | 38% | 55% | 7% |

**What two blind readers would have set** (120 rolls, sheet 2; no mark):

| | Rolled above 10 | Of these, both readers say Easy or no roll | Rolled at 10, both say more | Both say no roll at all |
|---|---|---|---|---|
| looks (40) | 27 | **10** | 2 | 1 |
| asked of people (40) | 22 | 7 | 3 | 5 |
| climbs and work of the body (40) | 21 | 6 | 5 | 10 |

So one in three of the harder rolls is Easy for both readers. For looks and people the plan errs toward too hard; for the body it errs both ways.

**To meet anybody at all in a town.** 139 pages where the words look for or ask "somebody", "anyone", "a local" had a roll, and on 31 (22%) every roll was lost. They are nine
different lines, most of them set lines of our own test stories, so this says little about people who play. **To read a wall of notices:** about a dozen different rolls in 27,489.
Page 42 was Medium, and whether an act needs a roll is asked of Easy checks only. Asking it of Medium ones was measured in #403 (`needless-rolls.md`): it stopped 6 needless
rolls and took 4 fair ones, and failed. No sure rule in code was found: it would be a list of words for a few lines.

## 7. What could come next (a proposal)

The place to mend looks is the plan's own pick, not a rule after it: one line in its prompt on what makes a look Easy (a thing in plain sight, time to search, nobody hiding it)
and Medium (hidden, dark, in haste). It needs marks before the run and a fresh set of looks that both readers call Easy or Medium. The labelled sets are the guard.
The same line could say that more time never makes a search harder, which is the evening's dig.
