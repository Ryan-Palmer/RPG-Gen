# Where is the party, asked of the finished page (#435, #391, #410, #336, #335)

24 December, on paper: no model asked, nothing built. **Advice: do not build it.** Reading the page is not the hard part: two readers agree on where the party is on 131 of 136 pages. But "the state's place is wrong" is three faults, and putting the state right mends only the smallest of them.

## 1. What the pages show

Two sets of moves, each read by two blind readers as the move page ends and as the next page ends. The first is #336's (0ff5dd6b), nearly all with lines written before the story began. The second is new: every saved move in stories by the player-bot, which reads the page before it writes (`spikes/state-place-435/`, 45 moves, 20 stories).

| | Scripted (136) | Player-bot (45) |
|---|---|---|
| At the state's place as the move page ends | 71 | 24 |
| On the way | 35 | 1 |
| Somewhere else, or never left | 12 | 11 |
| Split | 7 | 8 |
| Unclear, or the readers differ on the word | 11 | 1 |
| **A page later, state unchanged: not there** | **29 of 118 (25%)** | **14 of 36 (39%)** |

I expected the bot to do better, because a scripted line cannot answer the page. It does worse. Half its stories are the wild kinds of player, but the 24-turn stories alone give 7 of 22.

1. **On the way: the state is early, not wrong.** Of 34 such scripted moves, 23 are there a page later with nothing done. Putting the state back would break those 23. (The next page is written with the state's place in its prompt, so the state pulls the words after it.)
2. **Somewhere else, or never left: the state is wrong.** This is the only kind the idea can mend. It lasts a page on 8 scripted moves and 5 of the bot's.
   - 5 of the 8 are one line, "We hire a gondola to the customs house". The story has no customs house, so the Resolver sends the party to a place it does have. Since 23 December that happened on 9 of 17 uses of the line, and on none of the 9 was the customs house a known place.
   - So the page's answer "elsewhere" does not tell code where. Code would have to make the place, with one more call.
3. **Split: neither place is right.** It is over half of what lasts with the bot: 7 of 12 moves that are wrong on both pages. The player writes "Mira does this while Bram does that", and the page lets them part. Our rule is that the party never splits, so the state has no true answer to store.

## 2. What is near this, and why it failed

| Tried | Result |
|---|---|
| #391: who has gone, from the beat; the state corrected | 90% right in all, but 5 of 34 true moves lost (15%); mark 7% |
| #384: moves the state missed, from the same answers | 1 of 9 found |
| #435: a line telling the Storyteller they are on the way | failed 3 of 5 marks |
| #435: did they all go, from the beat; an event held | held for nothing on 35 of 130; mark 20 |
| **#336: is the party at this place, from the finished page** | **yes on 2 of 6 pages where they were not; no on 3 of 21 where they were** |

The last one is this idea with two answers in place of four. 27 pages is little, but both misses were kind 2: the party among customs officers, the state at another place.

## 3. What a wrong answer costs

Today a wrong place costs an event told to a party that is not there. A true move undone costs more: the state and the next prompt go back to a place the player has left, and the player has to walk there again.

- **Scripted:** a perfect question mends 8 of the 29. It asks about 65 true moves, so at the best loss measured so far (about 12%) it breaks about 8.
- **Player-bot:** it mends 5 of the 14 and breaks about 2 of 18.
- **With no mistake at all**, 21 of 118 (18%) and 9 of 36 (25%) are still not there a page later. #336's bar for a party that left was 0. **So a corrected state does not open the way for #288.**
- **The same answer could hold the event instead**, on every answer but "at the new place". A perfect reader would then never tell one early. But that is #336's question of section 2 again, which said yes on 2 of 6, and a party that stays split would wait on: 7 of the bot's 36.

## 4. How the four answers would be stored

| Answer | Stored |
|---|---|
| At the new place | nothing: the state is right |
| On the way | nothing moves; one mark on the world, "not there yet", which holds an event and ends with the next page |
| Still at the old place | a new event that puts back the party and those who went with it. Not a second `PartyMoved`: the map, the road and the chapters would count a journey that never was |
| Split | **not stored.** The state has one place for the party. To store it truthfully is to let the party split, in the fight, the map, the picture and the shops |

The two readers also needed a fifth answer, "somewhere else": 12 scripted moves and 4 of the bot's. The four offered words have no home for it.

## 5. Pages, marks and odds, if it is wanted all the same

- **Unspent pages: none that fit.** The two gate files are spent, and every player-bot move is now read (42 of the 45 were in a labelled set already). New ones need new stories.
- **Marks:** of true moves, at most 3% undone; of moves where nobody left, at least 70% put back; a page later, at most 10% not there (25% and 39% today). At least 60 moves by a player who reads the page.
- **GPU:** `run long --seeds 2` is 144 pages, about 30 minutes at 12 s a page. The saved long stories do not say how many moves that gives; I would plan for two such runs, then 3 minutes for the question.
- **Odds:** the first two marks about 1 in 5. The third next to none: section 3 puts even a perfect question at 18 to 25%.

## 6. What I would do instead

1. **Ask Ryan about the split.** With a player who reads, it is the largest lasting part. Either the page keeps the two together (the Storyteller says so when a line sends one of them off, and the player loses that act), or the party may split and the state holds two places. Both are his to choose; we have been patching between them.
2. **Do not hang #288 on the place.** Let the event's own page bring them there: it opens with both heroes arriving, then tells the event. That is true for a party on the way, and it brings a split party together, which is our rule. It is wrong only for kind 2: 8 of 118 and 5 of 36 a page after the move. It has not been tried, and #336's session knows best whether its call can carry it. Its own mark would be that readers find no contradiction with the page before.
3. **The place the story does not have** (the gondola) is a fault of its own, with one plain cause, and deserves its own ticket.

**Limits.** 45 bot moves are few, and 29 of them were in #391's tuning set. The readers saw page B while they judged page A. All stories come from three openings.
