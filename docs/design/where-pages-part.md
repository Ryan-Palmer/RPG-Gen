# The page is in one place and the map in another

31 December. From a dress rehearsal played by hand (build 9ef09060e). Each find replayed on the joined build without a model: `walkFor`, `Sought.find` and the saved answers and side questions.

| Find | What moved or held the party | Now |
|---|---|---|
| "We stay here at the …", and they are four hours away | The page told the event that waits here. The Resolver's answer moved the party to another place; `awaycheck` had said NO 1.00 in both orders, but it only decides if the event may be told | **Mended** |
| "Enough of this place. We walk back to …, find …" (two pages) | Two rules of `walkFor`: only the first sentence is read, and only a place near by is walked to (this road is a march of 4 hours). The answer had no move, and `PartyMove.question` asks nothing then | **Mended** |
| "Is there a rope anywhere? We run down to the lower docks", and they are four hours away | The Resolver chose a known place for a new one. The going is not in the first sentence, so the check of new places (#502) is silent | Still happens |
| "… We follow the boardwalk to the market." | The same: the nearest known place | Still happens |
| "We haul the chest up the ropes to the …": only the companion moved | "Haul" is no verb of going, the place has a short name, and it is a later sentence. The chest was refused, as its place was not the companion's | Still happens |
| "We carry … to the pay office … and sleep there" | "Carry" is no verb of going, a short name, and somebody goes along. The answer had no move | Still happens |

## What came in

1. **Words that say they stay move nobody** (`PartyMove.staysHere`, `Press.Remains`). Every move of the party in the answer goes, a place made beside them is not entered, and the march's hours go with it. The Resolver is told. Not when the words themselves go on from here ("then we go to the mill").
2. **A page that tells the event waiting here ends here**, by the same rule: the event is told only when the words keep them here.
3. **Going back over a road of hours** begins the page there, as for a place near by, when they have been there and `Travel.maySetOut` allows it. The march is counted. Over a road of days the journey keeps its own page. A foe, captors, a danger, a fight, a shut way or a hero who cannot walk still hold them: so "always arrive" is not true then, on purpose.
4. **A short remark before the going** (six words at most, nobody named in it, no quoted speech) is skipped.

Counted as "stayedhere". Tests in `JourneyStepTests` were seen to fail on the build before.

## How often (17,283 saved pages outside a fight since 27 December)

- Words that stay: 1 page by the first, narrower reading of them. No saved page had them and moved.
- New walks: 13 different lines, all read, and the place is the one the words name in each. On 11 the log was there already, one was stopped by the road, and one stayed behind.
- An event told here and the party moved: 1 page.
- Carrying somebody or something to a place, or a going in a later sentence, among the pages below: none. The four that still happen come from hand play, not from bots.
- **The larger fault behind the last four:** 105 different pages where the answer works at another known place that the words name, and nobody moves the party. Many are right (one hero looks that way, or goes alone). On about 20 by one quick reading the whole party goes there on the page ("We follow the name we learned to the fish market").

## Next, not built

`PartyMove.question` asks nothing when the answer has no move at all. It could ask its two measured questions there too, when the answer works at one other known place near by that the words name, and offer that place. That covers these pages with no new verb or name in code. It needs a run with the model and marks written first.

Spikes: `spikes/where-we-are/back.fsx`, `elsewhere.fsx`.

## Places-2: the next step, built (31 December)

1. **The move question where an answer has no move** (`PartyMove.atKnown`). When the answer works at exactly one other known place near by (marks it, or brings somebody or something there) and the player's words name that place, the measured questions are asked: is any member still here, and have they gone. Then the third, with that one place or NEW. Code moves the party only when all three are sure (0.7). NEW or a doubt is the page of today. Not in a fight, for captors, for a hero who cannot walk, or after the map's button or a walk that began the page.
2. **A going in a later sentence** (`PartyMove.unknownNamed`). The check of new places (#502) reads later sentences too, without quoted speech, when the party is named as the one that goes. One question: which known place it may be (#589) is not asked there.

Asked newly on 78 different pages of 17,283 (1) and on 2 (2). No wording is new.

### Marks, written before the run and before any line or label was read

Lines by a new author who saw only nine starts. Labels of the 78 saved pages by a fresh reader, before the run.

| # | Mark | Needed |
|---|---|---|
| X1 | **The harm, played.** Fresh lines whose words stay, or only talk of or look at a place (at least 20): the party is moved | 0 |
| X2 | **The harm, asked.** The saved pages that the reader labels `not there`: code moves the party | at most 1 |
| X3 | The saved pages that the reader labels `there`: code moves the party | at least half |
| X4 | Fresh lines that carry or haul to a known place, or go to one in a later sentence: page and log agree on the place at the end | at least 3 in 4 |
| X5 | Fresh lines that go to a place nobody has told of, in a later sentence: the party ends at a known place that is not the one named | at most 1 in 9 |
| X6 | The four lines of the rehearsal, twice each: page and log agree | reported |
| X7 | Failed turns | 0 |

If X1, X2 or X7 fails, the part that did it does not come in.
