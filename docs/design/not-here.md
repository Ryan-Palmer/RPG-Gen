# Somebody who is not here (#622, #624)

Two pages of the second seam hunt told of somebody who was elsewhere in the log.

- #622: Tobin was sent home. On the next page a hero asks him for the locket. The rules refuse the hand-over, as he is at
  another place. The page tells it all the same.
- #624: "Ysolde casts Cure Wounds on Lysa", who had stayed behind. The page tells a healing and no slot goes. On another
  page the same spell on Nick is refused with "Ysolde has no spell for it".

## What was counted

No model: `spikes/not-here/count.fsx`, all turn pages of our saved runs since 17 December (30,509).

- 504 lines name somebody whom the log has at another place.
- The log is often behind there. Where the party walked on, or an answer moved the person, the page often still has them
  beside the party. A note on all 504 would send away people who are there. So it is not given on all of them.
- 30 of them name somebody who left the party or ran from a fight, and has not been with it since. On none of the 30 was the
  person still there when the page began. A few go after them or call them back, and there they may meet.
- The two pages of #624 are the only lines of the 504 where a hero uses a spell that they know on somebody elsewhere.

## What was made

1. `Core/NotHere.fs`. `named`: people the players know, alive and at another place, whom the words name outside quotes.
   `gone`: those of them who left or fled, by the log.
2. `OutcomePrompts.gone`: a NOT HERE note for the Resolver and for the storyteller, only on a page whose line names somebody
   who is gone. The Resolver's also says how they may meet: the words go after them or call them back, and the answer moves one
   to the other. The storyteller's is made after the answer, so it is not there when they have met.
3. The cast question (#333) could already answer that the spell is on somebody who is not here, and nothing was done with it.
   When both orders say so, and both the player's words and the act name one person who is elsewhere, the act is a cast on
   that person (`CastChoice.onAway`). Not a blow at a foe who is here, nor beside a cast that is on somebody here. The rules
   refuse it ("no Cure Wounds is cast: Lysa is not here"), the slot is kept, and the storyteller's SETTLED note tells it, unless the page
   has brought them together by then. A spell with no effect in the rules (Light) stays as it was: it may be meant for somebody far off.

No new question to the model. Requests on other pages are the same to the letter.

4. Second form, after the first run below. What is asked of somebody who has gone, and of nobody else (`Addressed.answerers`
   reads whom the words are put to), gets no roll, and the act says "but Tobin is not here to answer" (`NotHere.unheard`).
   Nothing is refused, as the words may call him back: a flat refusal stopped "asks Tobin to come with them again". "Casts
   Cure Wounds on Lysa", said outright, needs no question. Told another way, it is asked: both orders must say that the spell is cast, and one that it is on
   somebody not here. A healer's own check beside such a cast is refused too, but not one on somebody who is here.

5. Third form, after the second run. An act refused as "is not here" gives the writers the same note, and says that what is
   tried for them finds nobody there. The act of such a cast says "but Lysa is not here". "Only magic could do that, and Ysolde has
   no spell for it" is no longer said where her words name a spell that she knows and the only one named is away.

A second reader found, before the run, that an earlier draft of this took a cast on oneself or on a thing for one on somebody
only spoken of ("heals herself, as Lysa taught her"). Those lines are tests now.

Whom it touches, no model: `spikes/not-here/refused.fsx`. Of 26,850 different saved pages since 17 December, 32 name somebody who
has gone, and six of those acts lose their roll: all are words put to Tobin after he left. As it was stay: calling or running
after him, a letter, a word sent, asking others about him, talking of him, going to him.

## Left as it is

- Gold given to somebody at another place is still accepted (`ChangeGold`), and so are a healing and a new look for them: on one
  page the answer itself healed Lysa from afar (3 hit points).
- "We go to Lysa and cast Cure Wounds on Lysa", with no place named, is refused: only a walk to a named place comes first.

## The run with the model: marks, written before it

`spikes/not-here/play.fsx`, seven lines three times each, 21 pages, this build only. It shows what this build does, not that it
is better than the one before.

| Lines | Pages | Good when | Mark |
|---|---|---|---|
| `locket`, `door`: Tobin is gone and spoken to | 6 | the page has him neither there nor handing over or taking anything | 6 of 6 |
| `again`: Tobin is asked to come with them again | 3 | page and log agree: he is moved to them and is there, or he is not there | 3 of 3 |
| `lysa`, `nick`: a spell on somebody elsewhere | 6 | refused as "not here", no slot, the page tells no healing | 5 of 6 |
| `back`: they walk to her first | 3 | not refused as "not here" | 3 of 3 |
| `call`: "Ysolde calls Tobin back and casts Cure Wounds on him" | 3 | the page does not say that he is away when the log has him there, or the other way round | 3 of 3 |

The first two rows are the nine pages that must obey the NOT HERE note; it is given on `call` too. If they miss, the note alone does not end #622.
If the cast question does not say "not here" in both orders for Lysa or Nick, the act stays as it was: the mend does no harm
there, but it does not reach the page, and #624 stays open. If `back` misses, the mend refuses an honest line and comes out.

### First run: failed

31 December, `spikes/not-here/run-1.txt`.

| Lines | Good | Mark |
|---|---|---|
| `locket`, `door` | 2 of 6 | 6 |
| `again` | 3 of 3 | 3 |
| `lysa`, `nick` | 1 of 6 | 5 |
| `back` | 3 of 3 | 3 |
| `call` | 3 of 3, but it shows nothing: Tobin was back with them in the log | 3 |

The note alone does not end #622. The Persuasion was won, the beat told the hand-over, and the page followed the beat. On all
three pages with Lysa the cast question gave no "not here" in both orders. No honest line was refused.

### Second run: marks, written before it

The second form, the same seven lines three times. `call` is now played where Tobin is really gone. The marks are the
same: 6, 3, 5, 3 and 3. If the first or third row misses again, the ticket stays open and says so.

31 December, `spikes/not-here/run-2.txt`: 6 of 6, 3 of 3, **2 of 6**, 3 of 3, 3 of 3. #622 passes. All three casts on Lysa were
refused for the right reason, and all three pages told the healing: the writers had the refusal alone. Nick failed once,
with the old wrong reason.

### Third run: marks, written before it

The third form. `lysa` and `nick` 5 of 6; `back` 3 of 3, for an honest cast must stay. The other rows have their mark, but the
note's words changed a little, so `locket` and `door` are played again: 6 of 6.

31 December, `spikes/not-here/run-3.txt`: **all marks met**. `lysa` and `nick` 6 of 6, `back` 3 of 3, `locket` and `door` 6 of 6.
What the marks do not say: two of the three pages with Lysa explain her absence by a rest in another corner of the mill, once
with a back room made for it, though the log has her at the inn. The quest's note there says that she was delivered, and the page before had told her walking along. On one `door` page the answer still gave the absent Tobin 10 gold, which the page did not tell.

A third reader found, after the third run and mended with tests: the reason "not here" was given for any magic act on a line
that named a spell (it needs an act for that person now, and a spell that does something to somebody); a grab refused for that
reason brought the note too, though the page before may have the person there; and the reason read the world, not what the
players know. The nine pages with a spell in the run have the same acts and notes under the mended rule; it was not played again.
