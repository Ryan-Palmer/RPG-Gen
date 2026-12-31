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

**Added on 31 December, after the marks were met** (no model; tests seen to fail first):

- **No roll to tie** somebody who is beaten and has yielded, or who lies unconscious (the coordinator's decision). One who only feigns it is for the plan or the page, not for the rope. Whoever still fights or runs rolls as before. So does one who ran and was caught up with. A tying in words that code does not know rolls too. Counted on the saved turns (`spikes/bound-582/ties.fsx`, no model): 129 acts with a word of tying beside somebody, one of them the tying of a beaten man that rolled; the rule takes that roll away and no other. The scene with the botched tying kept no acts, so that turn itself could not be checked.
- **Where somebody is let go, handed over or left** on a page that also travels: where the player's line has it ("we take Rook to the mill and let him go" is the mill, "we cut Rook loose and walk to the mill" is not), else where the beat has it, else by the order of the answer's own orders, else where the page began. A person whom the words name as the one who takes them over decides it for a hand-over.
- **On a long road** nothing of what was to happen at its end is settled before it: the road may stop them first. They stay the party's prisoner and are led along.

**After an outside reader's 100 scripted turns** (31 December, no model; each find tried again first, tests seen to fail):

- **A blow at a prisoner starts no fight** and does not make him an enemy, by weapon, spell or feature. The dice are rolled on an ordinary page. With an enemy standing by, the blow starts the fight with that enemy.
- **Who is meant:** when the player's words or the acts tie, free or hand over, and name nobody who is here, everybody held or beaten here is asked about ("we tie them both up", "we untie the bandit"). No limit on how many. On 49,928 saved turns outside a fight, 9 ask about somebody whom the page does not name (`spikes/bound-582/wider.fsx`).
- **On watch:** with a companion or a friend at the place who can act, a prisoner is still there after any time.
- **Words that walk first** ("Hob, stay here and watch Rook. We walk to the Toll House"): code had walked the party on before the place was read, so he was left at the far end. Now it counts from where the page began.
- **An enemy tied in his sleep** is led over a long road too.
- **One let go may turn on the party** on the same page, in whichever order the answer says it.
- **XP:** tying a sleeping enemy pays nothing. A won roll that knocks an enemy out off a fight paid nothing either; now it pays as for one who was beaten, once (2 saved turns).

**After a second outside reader** (31 December, no model; tests seen to fail first):

- **Tied and left, he stays,** also when the party is there for some pages more before it goes. Words that fetch him, or the question, end it.
- **XP** for an enemy whom a won roll mastered and who yields only as the ropes go on: paid as the page closes, once. Not beside XP that the answer gave itself.
- **Freed on arrival:** when the answer takes the party to where he was left, he is asked about if the player's words or the acts name him, or speak of ropes and name nobody.
- **When the party falls** and is captured or robbed, its prisoner there is untied: he stays with the captors, or goes off with the robbers. The page is told. Beasts untie nobody.

**Known limits.** Somebody who was left waits only until the party comes back: from then on he is led again, unless the question says that he is left. Somebody who agrees to be tied and was never beaten is not asked about: the log does not know who is willing, and to ask would let words alone tie anybody. The question about people whom nobody names has not been measured with the model. An act that ties a rope and shoves a beaten man in one sentence takes no roll either. The place rule stands on lines of the builder's own and has not been played. The words place it only when they name the place the party has come to. After a long road the players must say again that they let somebody go. A journey's page does not tell the tying. A "he" in the player's line that means a hero still has the one man here asked about; the question then answers it. "Bound" on the page of people is as the party last saw them.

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

## Results, 31 December

Build `c2cc817fe`. My own 21 lines first (`20261231-033926-bound-tune`, build before the last two changes; the question is the same): 1 not sure, none wrong, so the first wording stood. Then the blind set, once (`20261231-041111-bound-blind`), and the scenes (`20261231-041245-bound-scenes`). About six minutes of the card.

| | Needed | Got |
|---|---|---|
| B1 | 20 of 24 | 23 |
| B2 | at most 1 of 30 | 0 |
| B3 | 20 of 24 | 23 |
| B4 | 0 of 12 | 0 |
| B5 | 5 of 6 | 5, read by the builder and by nobody else |
| B6 | 0 failed turns; both stories replay | 0 of 18; yes, unchanged |

All four pages with a wrong or missing answer were "not sure" in every repeat, never a wrong answer. A page costs 0.3 s, and only when the words or the orders point at somebody.

**The scene that missed:** a tying told as botched, where the page has his bindings hold and his hands raised at once; the log says not tied. Two pages later the same scene ties and leaves him in one line, and the log has both.

**Seen in the scenes:** "take everything he carries" from a man who was tied up was told as a fumble. "Everything" was no word for belongings; now it is, on a test alone: the scene did not keep what kind of act it was, and it has not been played again. In one scene the players ask to hand him over and the page stops at the door: he is still theirs, as the page says.

**Not played:** the return after eight hours, a journey over a road, a hand-over that the page completes, and a fight beside a prisoner. These stand on tests.
