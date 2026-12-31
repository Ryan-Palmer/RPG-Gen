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

Spikes: `spikes/where-we-are/back.fsx`, `elsewhere.fsx`.

## Places-2: two next steps, one in and one out (31 December)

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

### Result (07:00 to 07:12, 45 fresh lines and 8 rehearsal plays; 78 saved pages asked)

| # | Result |
|---|---|
| X1 | **0 of 27**, met |
| X2 | **0 of 37**, met (and 0 of the 14 that the reader called unclear) |
| X3 | **6 of 27, failed** (needed 14) |
| X4 | **about 5 of 9, failed** (needed 7). Read by the author of the code, not by a fresh reader. Two have the party still on the way, one is at the place with the log behind, one is unclear |
| X5 | 1 of 9, met: a line that the check did not speak on |
| X6 | "To the pay office": 1 of 2, by the Resolver's own move. "Up to the Sluice": 2 of 2 (in one of them a lost roll kept them). "The market": one play went to the pier-house again, the other had not gone yet. "The lower docks": the same wrong place in 1 of 2 |
| X7 | 0, met |

**1 is out.** It harms nobody, but it mends 6 pages of 17,283. On 13 of the 27 the model is sure (0.88 and more) that somebody is still here, on pages where the reader has them at the other place, mostly its door, wall or edge. A lower threshold cannot mend that. What was run is in `3e52c6ce2`.

**2 is in.** On fresh lines it spoke 4 times. Three made the place and went there; on the fourth a guard stopped them, and the place was made for later. It spoke on two saved lines ("the sound of the dragging object", "the center of the space"), and both were answered SAME: the page of today.

**Still not read, and left:** "take him to", "so we go to" inside a sentence, "Mira joins him and we head for". The rehearsal's two lines are not mended: "the boardwalk" is no way that the reader of goings knows, and "the lower docks" had been told of on an earlier page, so #502 takes them for known though the map has no such place. That last one is a fault of its own: a place told of and on no map is asked about by nobody.

## Up the stairs, and then the blow (31 December, a second evening played by hand)

"Now up the stairs, all three of us! Hobb goes first and hits the nearest bandit": nobody moved, and the blow had "no bandit here", as the plan is made where the page begins. A walk that begins the page (#574) mends that, but three things held it: the rule reads only names of places; "Now" stood before the going; and a dead bandit lay here, so the words could mean somebody to take along.

- **`PartyMove.byStairs`:** "up the stairs", "down the stone steps", "upstairs" stand for the one way from here that is a stair in that direction by its own words. The line is then read by `walkFor`, unchanged, with all that holds a walk. No walk when no way fits or two do, when the words say where the stairs go ("up the stairs to the gallery"), or for a climb, a creep or one hero.
- "Now", "then" and "so" before a going are skipped.
- One of the dead here holds no walk, unless the words are of a body.

**How often:** 98 different lines of 37,725 saved pages name stairs. Most stand on the stair already and go on down it, where no place is known yet. The mend changes none of those pages. It is for hand play.

**The move question of places-2 would not have mended it:** that one is asked after the plan, and the blow is lost in the plan.

**Not mended:** "Hobb charges up the stairs … and cuts down whoever is up there". The page before had told "we storm inside" with no move, so the log had them outside, where there is no stair. One hero's charge also moves nobody by this rule. And a stair that nobody has climbed yet is no way in the log ("Then we go up to them").
