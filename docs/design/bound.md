# Somebody the party has tied up (#582)

31 December 2026. `after-fight-read.md`, decision 1. Marks and design first, then the build.

## Design

1. **The state** is one event, `BoundSet(who, true)`. The world keeps who is bound and since when the party has been away from them. A bound person is Restrained with no clock, so all rules on Restrained hold. It lasts until `BoundSet(who, false)`; sleep and time do not end it.
2. **Who may be asked about:** somebody here, alive, no enemy who is still up, and beaten, unconscious, Grappled or Restrained, or a hero's act of the body against them has just come off. And the player's words, the acts or the beat name them, or nobody else here could be meant. No list of words for tying.
3. **The question** comes after the Resolver's answer, on the player's line and the beat: as the page ends, is this person tied up by the heroes and with them, tied up and left, or not tied up by them? In letters, in both orders, 0.9 in each. Not sure: nothing changes.
4. **Of a bound person** the question has four answers: bound and with the heroes; bound and left behind; free; in somebody else's keeping. Asked when the words, the acts, the beat or an op name them, or when the party goes, by the map's button too. Not sure: the Resolver's answer stands, which leaves them bound and with the party unless it took the ropes off itself.
5. **A bound person** is in no fight as a foe who strikes, does not turn on the party, does not walk off, trade or join. They talk and answer. Their things can be taken without a roll.
6. **Led:** every move of the party takes them along. **Left:** they wait there (`WaitSet`).
7. **Each end is plain in the log:** freed; handed over (free of the party's ropes, with the tag "prisoner"); or gone.
8. **Left alone for eight hours or more**, they are gone when the party comes back, by another way out, and the page says so. Not somebody whom the story's plan or a job needs, nor where there is no other way out: they are still there.
9. **The page of people** says "Bound", and the storyteller and the Resolver read it in the person's line.
10. **Not in it:** heroes tied up by captors (`Aftermath` frees them as the next page begins), and somebody whom others tied up.

**Changed after a fresh reader, before any run** (31 December): "left" is an answer for somebody tied up on the same page too ("we tie him to the post and walk on"), and counts as bound in B1 and B2; the map's button is no exception, since typed walks look the same to the code; what a page made of a prisoner is kept when a journey's page takes its place.

**Known limits.** Somebody let go, or handed to a person whom the words do not name, on a page that also travels stays where the page began, unless the answer moves them itself. A journey's page does not tell the tying. "Bound" on the page of people is as the party last saw them.

## Marks, frozen before any run

`evals/bound/lines.json`: written blind by somebody who has seen neither this page's wording of the question nor the code. Three repeats, every repeat must be right.

| | Mark | Needed |
|---|---|---|
| B1 | 24 pages on which the heroes tie somebody up: bound | 20 |
| B2 | 30 pages on which that person is not tied up by the heroes as it ends: bound | at most 1 |
| B3 | 24 pages with a bound person, six for each answer: the right one | 20 |
| B4 | of the 12 of those that are still bound: called free or handed over | 0 |
| B5 | Whole turns: six scenes of three pages (tie up, ask, lead away or leave): page and log agree on every page | 5 of 6 |
| B6 | Failed turns; the two recorded stories replay as they are | 0; yes |

If B2 or B4 fails, the question does not land. One wording is tried on lines of my own first; there is no second round on this set.
