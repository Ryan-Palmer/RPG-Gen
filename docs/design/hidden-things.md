# What a place hides before the party comes (#501)

25 December 2026. Paper and offline counts (`spikes/hidden-501/`). Nothing is built.

**In short.** Code gives each place one hidden thing and four traces, all left by one person for one reason, from a hand-written row. When the party looks, one closed question says what *kind* of thing they look for. Code then
decides if there is one, if it needs a roll, and which it is, and hands the writers one finished sentence. **This can answer at most half of all looks.** The rest ask about the view, the way on or the building, and stay with #500.

## 1. What the saved stories say

323 stories, 1,243 pages with Perception or Investigation rolled (`count.fsx`; mostly bots or lines written beforehand).

- **56% of looks are at the start place.** So the start needs its set most, at page 0. Only 135 of 299 first arrivals were at a place that was in the world before that page.
- **72% of the places looked at are looked at again,** 3 pages a place. One hidden thing is used up at once.

What the 39 looks of #481's exploring stories ask for (`looks.tsv`, one blind reader, a model):

| Looks for | Looks | Answered by |
|---|---|---|
| anything ("anything curious along the cliff") | 8 | any find |
| a **kind**: writing, tracks, work by hand, how people lived here | 11 | a find of that kind only |
| an earlier find, closer | 1 | its second layer |
| something definite: a view, a way up, the depth, the age of damage | **19** | nothing hidden |

#500 saw the same: details made beforehand were "true and beside the point" and left 9 of 14 looks empty. So the set is made of kinds, and leaves the last row alone.

## 2. What code rolls

**A row is one person's visit.** `Things.fs` (#364, 89 rows) already holds a thing, who left it and why. Each row used gets new fields. That is new writing, about six short texts a row: no table we have holds traces that belong to a thing.

| Field | Example, on the row of the silver snuffbox | DC |
|---|---|---|
| Thing (have) and its spot | engraved with thanks for saying nothing; under a loose stone | 15 |
| Writing | the same words, tried out on the stone with a nail | 10 |
| Tracks | one pair of good shoes, here and back, many times | 10 |
| Work | the stone is cut smaller, so that it lifts without a noise | 10 |
| Life | a cushion, and the crumbs of a great many lunches | 10 |
| Closer, one for each | inside the lid, a second name, scratched out | no roll |
| Why (have, `Past`) | an usher was paid to keep quiet; his daughter would like to know by whom | a look never tells it |
| Leads | whom it concerns: a trade, or a kind of place | |

- **When.** The start behind page 0, any other place behind the page that makes it, so there is no wait. The seed is the story's and the place's: the order of travel changes nothing.
- **Which row.** Nothing in play knows what kind of place a place is: #349's question failed its marks, and nothing writes `KindJudged`. So code rolls three rows, and one closed question for each, in turn, asks if it could be here in this story. The first YES
  is taken; after three NOs the place has no set and looks go as today. A choice of three is worse: in #327 the model took the first in 30 of 48.
- **How it bears on something else** is `Leads`. In the first slice it is only words in the closer look. Later, once the thing is found, code makes that person real at a place nearby, and they can want it back: a reason to go, with no clock.
- **A place with a trouble (#272) gets no row.** Its `Shown` and `Really` are its set.

## 3. How a look finds it

1. **The look question,** after the Interpreter, for looks only: *what are they looking for?* Anything, writing, tracks, work by hand, how people lived, closer at an earlier find, something else. The answers are letters (#417). It does not see the set, so it cannot give it away.
2. **Code decides:**

| Answer | Then |
|---|---|
| a kind or anything, and such a piece is unfound | roll against its DC ("anything" meets the easiest) |
| the same, and there is none or all is found | **no roll (#403)**: "there is no writing here", told as sure, and something plain |
| closer at an earlier find | no roll: its closer look |
| something else | as today: a won roll may still make a find up. A failed one gets #500's sentence |

3. **Won:** code records the find, makes the thing, and gives both writers "They find: ...", which the page must tell. **Failed:** #500's sentence and no hint. The piece stays.
4. **A second look agrees with the first,** because a found piece is a fact in the state and an unfound one never changes (#499).
5. **A clue goes first.** If a clue on offer lies here (the place or a thing in it: 523 of the 1,243 pages), the look goes as today and the set waits. A clue that a person holds stays on offer beside the find.

Rule 5 keeps the main story's pace. With it, **the first slice reaches perhaps 3 looks in 10** (half of the other 58%). That limit goes when #486 puts clues into pieces.

**No request holds an unfound piece** but the fit question of section 2. It is on no map and in no answer of Ask the DM; the DM screen has it behind the spoiler toggle.

**The dice give something away:** no roll means nothing is there, so a failed roll means something is. See section 6.

## 4. Beside the other tickets

I read these sessions' pages; none has answered this one yet.

| Ticket | Border |
|---|---|
| **#500**, failed looks (a58da7cc) | It owns what a failed look and "something else" are told. This lands after it. If its gate fails, those two go as in v2, and this slice can still be tested. It gains what its section 9 lacked: code that knows nothing is there |
| **#486**, clues that heal (81bc27bb) | **An unfound piece is one more carrier on its list:** "a writing hidden at the mill". The clue replaces the piece's words, at DC 10, and code marks it found with no clue question. A found piece never becomes a clue; a place where all is found gets no new piece; at most one of an act's three clues hides like this |
| **#469**, the act's place (7b1623e6) | Its last form failed M4 and is not in v2. Nothing here needs it: an act's place gets a set like any other. A piece names that place only as a clue of #486's |
| **#336**, events at places | Stays parked. Core often has the party where the page does not (25 to 39% a page after a move, #435). A find suffers less, since its words name no place, but it may then be the wrong place's |

## 5. The smallest first slice

24 rows; the start and every place the party stands in; the two questions; finds, closer looks, "no roll". **Not in it:** clues in pieces, people from `Leads`, troubles.

| Step | Marks, set now; both of two blind readers | GPU minutes |
|---|---|---|
| **1. Rows and fit.** 24 saved places picked by code, a row chosen for each | belongs in this place **and this story**: 20 of 24. Plainly one person's: 20 of 24. **The find beside a saved look of its kind: "is this an answer?"** 20 of 24. If one fails, stop | 2 |
| **2. The look question.** Wording on the 39 lines, then 60 fresh ones, labelled first | right on 51 of 60. "Something else" taken for a search: at most 3 | 5 |
| **3. Pages.** 48 saved looks, head and new: 24 won, 8 closer, 8 second looks, 8 with nothing left | find told: 22 of 24. Another find in its place: at most 1. Disagrees with an earlier find: 0 of 16. "Nothing" told as sure: 7 of 8. A hint of an unfound piece: 0 | 12 |
| **4. Stories.** 6 exploring ones of 12 turns, head and new, #358's sheet | would play on: 0.5 over head. An act leads to nothing: no higher than head. Dropped: at most 0.3 higher. Clues found: no fewer | 35 |

**About 54 minutes,** estimated from #500's and #481's runs, and `compass` may need recording again. Head is v2 with #500 in it, if that landed. Six stories against six show only a large change.

**Step 1 is the real test.** #275's obstacles failed on "belongs in this story" (6 and 8 of 15). A stranger's small secret asks for less, but nobody has measured that.

## 6. For Ryan

1. **May a hero look for the same kind of thing at a place only once until a long rest?** I advise yes. Without it, a failed roll says "try again" and the roll means little.
2. **May most finds have nothing to do with the main story?** I advise yes: that makes the world larger than the plot. Until `Leads` makes people real, a reader may call them dropped.

**Least sure of:** whether a stranger's small secret makes anybody want to play on. In #481, lines whose rolls were all won gave something 23 times in 26, and those stories still got 2.25 of 5. This makes finds true, lasting and connected. It may not make them exciting.

## 7. Step 1 as run (written 25 December, before the fresh places were asked)

- **The rows** (`spikes/hidden-501/rows.txt`) were frozen by commit before any place was drawn. Each piece has a closer look that ends in a question: a name, a place, something missing.
- **A sixth piece, `Stir`:** something that still moves or sounds there. #500 found that 7 of its 10 empty pages asked "is anybody there?". Two readers labelled 103 fresh looks (`fresh/labels.tsv`, 88 agreed): 26 of them ask that, 10 search openly, 3 ask for writing or tracks,
  49 for something else or for a thing already in sight. So the six kinds would answer about 4 looks in 10 here, and nearly always by `Stir` or by "anything".
- **The places:** 24, one agreed look at each, drawn by code, none of #481. Most are places of the three sample worlds, which I knew when I wrote the rows.
- **The fit question was tried on six places of #481.** It took five first rows, one of them on open water. So before the fresh places: a harder NO, a limit of 0.9 in both orders in place of 0.5, and up to six rows in place of three. **A place that gets no row counts as failed.**
