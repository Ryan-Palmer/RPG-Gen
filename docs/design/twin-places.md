# A second place with a known place's name (#626)

31 December. No model was used. Built.

**In short:** pages made a second Fish Market beside the first. #368 stopped most of it in December. Today's rules still let through 24 of the 222 saved ones, and 2% of the new places in play since 28 December. Code now knows the place again, and the party goes to the one there is.

## The count

`spikes/twin-places/replay.fsx`: each saved answer's own orders through `Decide` again, in the world before the page. 54,575 different turn pages, 5,363 places made.

| | Twins |
|---|---|
| As saved, with copies of the same page | 477 (counted for #502) |
| As saved, each page once | 222 |
| The same answers, under the rules of this morning | 24 |
| In play since 28 December (5,979 pages, 257 new places) | 7, one of them right |
| The same answers, under this rule | 1, and that one is right |

- **All 24 were two or three ways off.** #368 looked only at the place itself and right next door.
- **I read all 24.** 23 are the same place again; mostly the answer copied the known one's description. One is a pay office in another land, and is its own.
- **What it cost:** on 7 of the 24 the party went in at once, and on 3 more later. People stood at the known one on 6 of the 23.
- On 7 other pages code's own signs ("tracks ran off toward the Fish Market") had joined the two places just before, so no twin was made.

## The rule (`Decide.placeNamed`)

A new place with a known place's name (but for "the") is that place when one of these is true:

1. It is the joint, or right beside it, or told in the very same words (#368, as before).
2. **It is two ways from the joint, in the same land.**
3. **It is farther off in the same land, and both descriptions begin with the same six words.**
4. **It is farther off in the same land, and nothing is told of it yet but its name** (a place that the plan put there).

The party then goes to the known one, unless a way there is shut. No new way is made where one can walk already. The walk is a move like any other: a measured way takes its time, and a road of days is a journey (`Decide.goesTo`).

**What each part does, on the 23:** rule 2 alone, which looks only at the ways, stops 20. Rules 3 and 4, which look at the words, stop the other three, and the one twin in the player's own stories. All four are three ways off; the party went into three of them.

## Truly another place

- **By the land:** each land may have its pay office. This is the only kind of true second place that the saved stories hold. I looked for others among all places that no answer had asked for (`pairs.fsx`): two pay offices again, and else only old twins that a story had begun with.
- **By the ways:** the Common Room of an inn is behind that inn, so it is three ways from the inn across the street. #368's test for this stands.
- **Where it can be wrong:** the party stands on a square, and an answer makes a "Cellar" from there that belongs to a second house. The first house's cellar is two ways off, so it is taken for that one. So too for two inns wall to wall, each with a Common Room. No saved story has either.

## What this does not show

The replay has saved answers, not new play. It does not see a twin under another name ("the digging store" for "the shed with the shovels"); the question of #502 is for those. Twins that a saved story has already stay.
