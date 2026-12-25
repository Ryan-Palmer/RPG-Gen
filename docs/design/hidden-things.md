# What a place hides before the party comes (#501)

25 December 2026. Paper, offline counts and one short run (`spikes/hidden-501/`). Nothing is built.

**Status: step 1 failed two of its three marks on 25 December, so steps 2 to 4 did not run. Read section 8 first.** The paper test of section 9 is done too: `road-places.md`. Sections 1 to 6 are the plan as approved, and its "half of all looks" is too high.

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

## 8. The result: step 1 fails (25 December)

Gemma chose a row for 21 of the 24 places; the other three refused all six. The second of the two runs took 59 seconds, the six seen places included; the first was not timed. Two blind readers (`step1/answers.tsv`), both must agree, and a place with no row counts as failed.

| Mark | Needed | Reader 1 | Reader 2 | Both | |
|---|---|---|---|---|---|
| Belongs in this place and this story | 20 of 24 | 8 | 10 | **7** | **failed** |
| Plainly one person's | 20 | 21 | 21 | 21 | holds |
| **The find answers the look** | 20 | 5 | 6 | **5** | **failed** |
| *No mark:* would go and find out more, on these 21 | | 21 | 19 | 19 | |
| *No mark:* the same, the 24 rows read alone | | 24 | 23 | 23 | |

**The rows are good, and they are in the wrong place at the wrong moment.**

1. **A look is mostly about what the last page showed, not about the place.** "We look through what the goblins left behind", "searches the area around the dented tin cup", "scans the darkness for the Sallow Crew". Of 10 looks labelled "anything", 2 were answered.
   **This is my mistake:** the labels were made from the line alone, without the page before it, so section 1's "at most half" and section 7's "4 in 10" are too high.
2. **`Stir` is no answer to "is somebody there?"** 1 of 8. The player means the danger that the page has just shown, and gets a jackdaw.
3. **Townspeople do not fit a dungeon.** By my sorting, both readers accept 6 of 9 rows in a town or at a landing, and 1 of 12 under the ground or in the wild. "No handcart goes down worn mountain steps."
4. **Gemma cannot judge the fit.** It gave each of these 21 at least 0.9 in both orders, after I had made the question harder. The readers agree with it on 7.

**Limits.** The fresh lines are nearly all from bots, who react to the last page in the middle of a danger. #481's slow lines ask more openly, and Ryan may play like those. But step 1 was to show that a find answers a look, and it did not. Both readers are one model.
I knew the three sample worlds when I wrote the rows, and the rows still did not fit them.

**What this says about #500.** What answers a look has to come from the scene on the page: the goblins' leavings, the crate, the cup. A roll made before the party comes cannot know those. So #501 does not cure #500.

## 9. What I advise

- **Stop this design.** Do not add rows, mend the fit question or tune the looks. Two of its three supports are gone.
- **Keep the 24 rows for a place of their own.** Everybody who read them wanted to know more. They failed because code dropped them on somebody else's place. Where **code makes the place**, there is nothing to fit: a roadside on a journey (#348), or a place worth finding, one way off
  the party's path, as `set-pieces.md` section 15 and #272 both propose. The player comes across it, the page tells of it, and the six pieces with their closer looks are what is there to find. The looks are then about that place, because that is what the page has just shown.
- **The smallest test of that,** not asked for yet: 12 of the rows as a place by the road, each with its own name and one line, written by hand. Two blind readers, no GPU: would you stop, and does each piece answer a look round *there*? Only then a run.
- **For #499:** the rule that a find is a fact in the state is right without any of this, and can be built alone.
