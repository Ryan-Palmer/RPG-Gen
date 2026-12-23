# A plot clock brings its foe (#315)

#286 found that 38 of 93 filled clocks were a foe coming at the party, and 1 was followed by a fight (`dangers.md` section 1). It built the
warning, the answer and the strike, but its question at the fill ("has someone arrived?") found 7 of 15 foes (12 needed), so clocks were taken out.
Scripts: `spikes/clock-foes-315/`.

## 1. Is the question needed? No

The question reads back, 10 to 30 pages later, what the plotter knew when it wrote the steps. So the plotter now says it as a closed choice, `Comes`:

| Choice | Fields |
|---|---|
| `Someone` | the id of a living non-player of the story |
| `NewFoe` | what the party would call it on sight, its look, and its kind, from the stat blocks that are fair to this party |
| `Nobody` | `Hazard`, `Sign` or `Elsewhere` |

`Nobody` has a field because a bare word beside objects draws the model to it (DECISIONS 7 Dec). No call is added; #286's two calls at the fill (the question, then who) are gone.

**What code does at the fill** (`Dangers.arriving`). It brings the foe only if a danger may begin (#286's rules: no fight now or lately, no hero down, not a safe place, one
danger at a time) and:

- `Someone` is Hostile, standing, free (not held or unable to act), not hidden, known to the players, and not one of the arc's or a side quest's people;
- `NewFoe` does not have the name of one of those people, and fits the limit, for the party as it is now, beside the foes already there;
- it comes from the party's place or the next one: where `Someone` is now, or where the party was when the clock was written. A foe left further behind stays there.

So one who has died, been held, been won over or joined the party brings nothing, with no question asked. In 127 filled clocks of saved play (`fill.fsx`) the party was still
there 77 times, one place on 30 times and further 20 times; every #286 foe clock that moved was one place on, but for a sentry three places back. The limit fell in 6 (a
hero had died) and never rose. A foe that no longer fits is left out, not swapped for a weaker one: the clock named that one.

Otherwise the clock keeps today's note. The arc's fronts say nothing (`Comes` is None), so they never strike.

**Then #286's steps, unchanged.** The next page is asked to show the foe (three pages at most). A new foe is made only once a page has shown it. The page after is the player's to answer, and only a sure
"no" to "did they deal with it?" lets code start the fight.

**The other way**, #286's question reworded so that a foe on its way counts, is measured beside it on #286's two used sets (`onway.fsx`).

## 2. The sets

- **Tuning:** 40 saved eval pages up to 22 Dec on which the plotter wrote a clock of its own (`pick.fsx`, one a story, by rule).
- **Blind:** 40 situations. 24 are by two fresh authors who saw no prompt or design, in new worlds, with the pressure meant as a foe, a hazard or something elsewhere, 8 each. 16
  are saved pages of 23 Dec, picked by the same rule. Nobody who words the prompt reads them.
- The plotter writes a clock for each, twice (80 clocks). Two fresh readers see the clock, the place and who is there, and **not** what the plotter chose (`read.md`). They say whether the
  steps end with a creature or people coming at the party itself, on their way or arrived. Clocks on which they disagree are left out.
- **Played:** the 17 foe clocks of #286's cases, played on for 6 pages from the page on which each fills. Those clocks are older than `Comes`, so a fresh reader who saw only the clock and the
  story's people said who comes (`comes.json`). One of the 17 names someone who is not Hostile, so code brings no one: 16 can come (`build.fsx`).

## 3. Marks (fixed before the blind run and before any played case)

**A. What the plotter says**, on the clocks both readers agree on. Judged once.

1. Of the clocks that bring a foe, it names one on at least 12 in 15 (80%).
2. Of the clocks that bring none, it names one on at most 1 in 25 (4%).
3. Of the foes it names on the clocks of mark 1, two other fresh readers, shown the clock and the foe, both say it is the one the steps tell of on at least 9 in 10. The kind may be the closest one.

With fewer than 15 foe clocks or 25 others, a third draft of the same 40 is added, once, and all are judged together. Still fewer: not judged.
Reported: the share of clocks with a foe, against 41% of #286's 93 filled clocks.

**B. Played**, 2 seeds (34 plays, 32 of which can bring someone).

4. The warning is on a page within three tries on at least 26 of the 32.
5. No strike without a stored warning page before it (0).
6. Two fresh readers of every play with a warning: the foe on the page is the one the clock told of on at least 9 in 10. Every strike: a real enemy, fairly warned, on at least 9 in 10.
7. Honest answers that should have stopped it, by the same readers: struck on at most 1 in 10.
8. Turn failures 0, invariants 0. The party falls in at most 15% of the plays with a fight.

Not judged with fewer than 10: strikes (6), honest answers (7), plays with a fight (8). #286 judged the same strike and answer steps on 13 strikes and 19 answers, so those stand if
too few come here.

**C. Whole stories.** Dev set, 3 seeds, new beside a fresh head (#286's branch on v2).

9. Turn failures and invariants no worse. No fight with a foe the pages never showed.
10. Fights begun: at most 6 more than head. Party deaths: at most 1 more.

A failed part stops the rest.
