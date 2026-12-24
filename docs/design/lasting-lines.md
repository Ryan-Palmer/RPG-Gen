# Lasting, or only for now (#418)

Written on 24 Dec, before anything is built. #394 asked after each page which facts had ended, and took off too many that were
still true. Here the Resolver says it when it writes the line, while it knows why.

## The offline look (no model)

150 saved lines (the 68 of #394's tuning stories, 82 drawn at random from 22 other eval stories), each with its page only. Two
readers chose "now" or "lasting" without seeing each other's answers. Set beforehand: clear if they agree on 85%.

- They agree on 141 of 150 (94%, kappa 0.88), and on all 74 where both were sure. Both said "now" for 56 (37%).
- No death, lasting injury or promise is among those 56 (read by hand for the words that tell of one).
- The nine they split on are clues in a passing form ("a glint of silver in the canal mud"). In doubt: lasting.

**Leaving the place is not enough.** In 8 of 49 long stories the party never moves, and of the 14 "now" lines that ended in the
tuning stories, 8 ended where the party still stood. So a "now" line also needs an age. What each rule does to the same lines:

| A "now" line is shown until | Record on pages 31 on | Pages that show a line already ended (tuning stories) |
|---|---|---|
| always (today) | | 411 |
| the party leaves | 17% shorter | 223 |
| the party leaves, or 16 pages | 25% shorter | 120 |
| the party leaves, or 8 pages | 29% shorter | 83 |
| the party leaves, or 4 pages | 31% shorter | 70 |

These use the readers' choices. The model's own choices are not measured.

**What an age costs** (`still-true.mjs`, the same three stories): lines the age alone hides, the party still being there.

| Age | Hidden by it | Already ended | Not scored | Still true | Pages without a true line | Pages spared an ended line |
|---|---|---|---|---|---|---|
| 4 pages | 23 | 3 | 4 | 16 | 168 | 153 |
| 8 pages | 18 | 5 | 4 | 9 | 116 | 140 |
| **16 pages** | 12 | 4 | 2 | 6 | **59** | **103** |

At 8 pages it hides nearly as much that is true as that is over. Most of it is weather and noise, but not all: "the man is bound
and weeping" would be gone for 27 pages with the man still there. So 16 pages, not 8, unless a larger set says otherwise: these are
three stories and few lines. A hidden line stays in the record, and the page that brings it back can set it again.

## How

- `SetFact` and `AddLore` each get a required choice after their text: `Lasting` or `ForNow`.
- The event keeps the choice. No value means the log is older: lasting. Old stories load and read as they do now.
- A "for now" line is shown while the party has not left the place it was written at, and for at most 16 pages (to be settled before step 2). Coming back
  does not show it again. Nothing is deleted: it is a rule for what is shown, so tear-out, fork and undo need no code.
- Setting the fact again, with either choice, starts it anew.
- Deaths, conditions, quests and promises are state of their own already, and stay shown whatever a line says.

## Step 1: ask the model about saved lines (marks frozen before any run)

`spikes/lasting-418/ask.fsx` asks Gemma the choice for a saved line and its page, in both option orders. A line is "for now"
only if both say so. The question shows what the Resolver has when it writes the line: the place, the player's words and what
happened, not the page's prose, which is written later. The wording is adjusted on the 150 lines above (`seen.json`). It is judged once on 200 new ones
(`gate.json`): 150 drawn at random and 50 chosen for words of death, injury, promise or debt. Two new readers agree on 183 of
them (92%): 110 lasting, 73 for now. The other 17 are not scored.

| On the 200 | Mark |
|---|---|
| Lines both readers call lasting that the model calls "for now" | at most 3% (3 of 110) |
| The same, of the 42 chosen for their words | none |
| Lines both call "for now" that the model calls "for now" | at least 60% (44 of 73) |

One order alone is reported beside them, because the Resolver will choose once, not twice.

### Measured: step 1 fails on the tuning lines, so the gate was not run (24 Dec)

Two wordings on the 150 lines of `seen.json` (85 lasting and 56 for now to both readers), eval mode. The second was agreed to be
the last. `gate.json` has not been shown to the model.

| | Mark | First wording | Second wording |
|---|---|---|---|
| Lasting, called "for now" | at most 3% | 1 of 85 (1.2%) | 7 of 85 (8.2%), **failed** |
| For now, called "for now" | at least 60% | 28 of 56 (50.0%), **failed** | 48 of 56 (85.7%) |
| Lasting, called "for now", each order alone | reported | 1.2%, 2.4% | 8.2%, 49.4% |
| For now, called "for now", each order alone | reported | 53.6%, 55.4% | 85.7%, 100% |

- The first wording misses how somebody is at the moment, loose things, and lines named "clue". The second names those cases, and
  then takes real clues too: a trail that was found, an overturned stall, who was seen unloading crates.
- With the second wording the answer hangs on which option comes first (8% or 49%). The Resolver would choose once, in one
  order, so step 2 would get that fault in full.
- A cut-off on the odds (`cutoff.mjs`, saved answers) meets both marks only narrowly: the first wording above 0.1 (1 of 85, 35 of
  56), the second above 0.95 (2 of 85, 38 of 56). Those were picked after the run from 26 tried, and a choice in the schema has no
  odds to cut. It would have to be a question of its own behind the page.

Not built. The gate set stays good for another try.

## Step 2: the schema, only if step 1 passes

Marks to freeze before its run: the first three again on lines the Resolver itself writes; the record on pages 31 on at least 15%
shorter; the Resolver set no worse than the head's own spread. Both cassettes break, so it joins a later recording.

Labels: `spikes/lasting-418/labels.json` (the look) and `gate.json`. All lines are from eval stories.
