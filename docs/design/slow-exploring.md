# Exploring slowly leads to nothing (#511)

25 December 2026. Counts only: no model was run and nothing is built. Scripts, sheets and answers: `spikes/slow-511/`.

## 1. Where it is lost

3,432 pages of 486 saved stories since 23 December on which the player searches, looks, follows a way or comes to a new place. Two blind readers read a sample of 225 different lines; both call 123 of them exploring. Two others judged what was there before the page, and
what came of 54 finds. The sample is weighted back to all different lines. **Of 100 exploring lines:**

| | Lines | Who can cure it |
|---|---|---|
| **1. Every roll failed, and the page gives nothing definite** | **24** | the dice |
| – nothing was written down for it either | 15 | |
| – it was there and the roll hid it | 8 | |
| **2. A find that ought to lead on, and nothing comes of it in 4 or 5 pages** | **about 18** | the notebook |
| 3. No roll was needed, or one was won, and the page is still thin | 11 | tried in #500 and #303 |
| – it was there (6); nothing was written down (5) | | |
| The readers differ | 8 | |
| Comes to something, as far as they could see | about 39 | |

- **The dice decide what a page gives,** as #500 found: a won look gives something definite on 31 of 35 pages, a lost one on 7 of 33. An empty place does not: with every roll won, 18 definite answers had something written down and 18 had nothing.
- **Coming to a new place is not where it goes wrong:** 11 of 17 give something definite. Nor are looks without a roll.
- **New: looks fail half the time.** Of 2,565 looks that were rolled, 51% were won. The Interpreter sets more than half at DC 15, which our heroes (+2 or +3) win 40% of the time. No look was won on 34% of the pages with one.
- **New: a find is loose or tied.** Of 452 won looks that made a thing, 296 found no clue of the notebook. By the readers, 22 of 28 tied finds led on, and 8 of 20 loose ones. The gap is not in the find: when the player went back to a loose one, it led on 6 times in 8.
  When they did not, the story brought it back on 2 of 12 (tied: 5 of 8). A silk scarf with blood on it, a glowing trail, a locket: never heard of again.

## 2. What is taken already

| Design | What it has | So not here |
|---|---|---|
| `exploring.md` (#500) | A better note, a plain answer on a failed look, a sentence for the winner: all failed | No new words for a failed look, nor for row 3 |
| `hidden-things.md`, `road-places.md` (#501) | Things rolled before the party comes: they do not answer the look or fit the place | No tables. Cure B starts from what the page itself has shown |
| `finds-kept.md` (#499) | Finds are stored nine times in ten | Storing is not the fault. Leading on is |
| `missing-place.md` (#484), clue-facts (#486), earned-told (#507) | Places of an opening; clues whose holder is lost; an earned truth that is asked for | Each keeps its own. #507 bears on B: see the risks |

## 3. Cure A: what sharp eyes see without a roll

**The rule we left out.** The SRD gives everybody a Passive Perception: 10 and their bonus, 5 less at Disadvantage. `rules-cuts.md` lists it as a cut. **When a look is rolled outside a fight and fails, code compares the DC with the passive score of every hero there who can act. If one
reaches it, that hero notices it,** and the writers read "Mira notices it: SUCCESS". No prompt text changes, no call is added.

- It turns about half of the lost pages (394 of 721; 12 of the 28 thin ones read). Row 1 falls from 24 lines to about 15. DC 10 is then always met, DC 15 only by a hero with +5.
- **#382 stays:** a look that nobody's score reaches fails as now, with no clue. But fewer looks fail, so clues come faster (found on 34% of won looks, 15% of lost ones).
- **Two house rules, for Ryan:** the SRD means this for what one notices *without* looking, and only for Perception. We would use it as the least that a look gives, and for Investigation too. With Perception alone, and the roller's own score, it turns 154 of 721.

## 4. Cure B: a loose find gets a story of its own

**After a page where a won look made a thing and found no clue, code asks the plotter for one secret about that thing,** if no other such secret is open. Today a secret is written only when none is open, and about anything.

- **Code sets the places of its clues,** and drops a draft that does otherwise: the first on the thing (a closer look), the second with a living person the party can meet, or wherever the party is. So somebody knows of it, or misses it.
- No clock and no danger. A party that does not care loses nothing, and the main story's own secret stays open beside it.
- Cost: one call behind the page on about one page in seven with a look. The player does not wait.

## 5. Tests, with marks set now

| Step | Marks (both of two new blind readers) | GPU |
|---|---|---|
| **A.** 40 saved lost looks, not read by anyone, that the rule turns; head and new, same dice | Gives something definite: 30 of 40, and 15 more than head. Told as another hero's find: at most 2. Against an earlier page: at most 1 more than head. Every look that the rule does not turn sends the same request as head, byte for byte | 10 min |
| **B1.** The secrets alone, for 30 saved loose finds; at most two wordings, on others | About this find, and fits what was told: 24 of 30. Against a page: at most 1. "I would want to know": 20 of 30 | 5 min |
| **B2.** 24 other loose finds, played four pages on, head and new, with the saved next lines, none of which goes back to the find | Something new comes of it: at least 7 more than head, and twice the error. Feels forced on the party: at most 2 more than head. The main secret's clues found: no more than 3 fewer | 25 min |

- **Stops:** if A fails, A ends. If B1 fails, B2 is not run. A and B do not depend on each other. **I ask for A and B1 now: 15 minutes.** (7 s a page, measured in #500.)
- **A is nearly sure to pass,** since won looks give something 31 times in 35. It is there to catch harm. B2 is open: I expect 4 of 24 today and about 12 with the change. It can show 7 or more, not less.
- **What Ryan would feel** ("would play on", 2.25) needs whole stories: six slow ones, head against new, 35 minutes, and only a large change would show. I would ask for it after both pass, for both together.

## 6. Risks and limits

- **B may end where #507 begins:** only 22 of 104 earned secrets were told by a page. The two clues lead on by themselves, but the last answer may stay untold until #507 is solved.
- **More things that come back** can crowd a story. One loose secret at a time is the brake.
- The players are bots and set lines that mostly do not go back to what they found. A person like Ryan may go back more often, and then B gives less than this says.
- The readers are models. "About 18" is 17 of the 48 finds that ought to lead on, applied to all, so it is rough: 11 to 25 by chance alone. "Nothing comes of it" was read four or five pages on, not to the end.
- After A, about 15 lines in 100 still fail and stay empty. The next lever there is how often a look is set at DC 15, which is the Interpreter's choice; I did not judge whether those looks were hard.
