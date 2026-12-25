# Where is the party, asked of the finished page (#435, #391, #410, #336, #335)

**25 December: read with `page-place.md`.** This page counts only pages where the state moved the party. In whole stories most of the disagreement is on pages where it did not.

24 December, on paper: no model asked, nothing built. **Advice: do not build it.** "The state's place is wrong" is three faults. On the way: the state is early, and mostly comes true by itself. Split: there is no true place to store. Somewhere else, or never left: the only kind that can be put right, and the smallest. With no mistake at all, about 1 party in 4 is still not where the state says a page later. How well Gemma would give the four answers is not measured; the advice does not rest on it.

You are right that the page is the thing to read, not the beat. Two readers agree on the page 131 times in 136, and the beat misleads: on 12 of 71 pages where the party is there, the beat had nobody leave, and on 29 of 35 on the way, it had all of them gone.

## 1. What the pages show

Two sets of moves, each read by two blind readers as the move page ends and as the next page ends. The first is #336's (0ff5dd6b), nearly all with lines written before the story began. The second is new: the saved moves since 21 December in stories by the player-bot, which reads the page before it writes (`spikes/state-place-435/`, 45 moves, 20 stories).

| | Scripted (136) | Player-bot (45) |
|---|---|---|
| At the state's place as the move page ends | 71 | 24 |
| On the way | 35 | 1 |
| Somewhere else, or never left | 12 | 11 |
| Split | 7 | 8 |
| Unclear, or the readers differ on the word | 11 | 1 |
| **A page later, state unchanged: not there** | **29 of 118 (25%)** | **14 of 36 (39%)** |

I expected the bot to do better, because a scripted line cannot answer the page. It does no better. Some of its stories are the wild kinds of player, but the 24-turn stories alone give 7 of 22.

1. **On the way: the state is early, not wrong.** Of 34 such scripted moves, 23 are there a page later with nothing done. So "on the way" must never move the state back. (The next page is written with the state's place in its prompt, so the state pulls the words after it.)
2. **Somewhere else, or never left: the state is wrong.** This is the only kind the idea can mend. It lasts a page on 8 scripted moves and 5 of the bot's.
   - 5 of the 8 are one line, "We hire a gondola to the customs house". The story has no customs house, so the Resolver sends the party to a place it does have. Since 23 December that happened on 9 of 17 uses of the line, and on none of the 9 was the customs house a known place.
   - So the page's answer "elsewhere" does not tell code where. Code would have to make the place, with one more call.
3. **Split: neither place is right.** It is over half of what lasts with the bot: 7 of 12 moves that are wrong on both pages. The player writes "Mira does this while Bram does that", and the page lets them part. Our rule is that the party never splits, so the state has no true answer to store.

## 2. What is near this, and why it failed

| Tried | Result | Why |
|---|---|---|
| #391: who has gone, from the beat; the state corrected | 90% right in all, but 5 of 34 true moves lost (15%); mark 7% | at least partly the beat, which can stop before they arrive |
| #384: moves the state missed, from the same answers | 1 of 9 found | 3 of 9 at its best wording; the cause was not studied |
| #435: a line telling the Storyteller they are on the way | failed 3 of 5 marks | the Resolver had already said "there" |
| #435: did they all go, from the beat; an event held | held for nothing on 35 of 130; mark 20 | on 14 of the 35 they were on the road: the beat again |
| **#336: is the party at this place, from the finished page** | **yes on 2 of 6 pages where they were not; no on 3 of 21 where they were** | both misses are kind 2: among customs officers, the state elsewhere |

The last one is this idea with two answers in place of four. It is 27 pages, nearly one scenario family, so it proves little either way.

## 3. What a wrong answer costs

Today a wrong place costs an event told to a party that is not there. A true move undone costs more: the state and the next prompt go back to a place the player has left, and the player has to walk there again.

- **Scripted:** putting the party back mends at most 3 of the 29: the other 5 of kind 2 are the gondola, at neither place. It also asks about 65 true moves. At the best loss measured so far (12%, from the beat) it breaks about 8.
- **Player-bot:** it mends at most 3 of the 14 and breaks about 2 of 20.
- **With no mistake at all**, 26 of 118 (22%) and 11 of 36 (31%) are still not there a page later. #336's bar for a party that left was 0. **So a corrected state does not open the way for #288.**
- **The same answer could hold the event instead**, on every answer but "at the new place". A perfect reader would then never tell one early. This is the better use of the idea and is not refuted here. But it is #336's question of section 2 with more words, and a party that stays split would wait on: 7 of the bot's 36.

## 4. How the four answers would be stored

| Answer | Stored |
|---|---|
| At the new place | nothing: the state is right |
| On the way | nothing moves; one mark on the world, "not there yet", which holds an event and ends with the next page |
| Still at the old place | a new event that puts back the party and those who went with it. Not a second `PartyMoved`: the map, the road and the chapters would count a journey that never was. It must also give back what the move cleared (the ride, the road's goal, what was paid here) and decide about things the page's later ops put at the new place |
| Split | **not stored.** The state has one place for the party. To store it truthfully is to let the party split, in the fight, the map, the picture and the shops |

The two readers also needed a fifth answer, "somewhere else": 12 scripted moves and 4 of the bot's. The four offered words have no home for it.

## 5. Pages, marks and odds, if it is wanted all the same

- **Unspent pages: enough.** The two gate files are spent, but 181 moves now have two readers' marks on the finished page, and no model has been asked about them on it: a tuning set. For the gate, runs before 21 December hold about 189 more player-bot moves with a next page (`spikes/state-place-435/unread.cjs`; none in a labelled set), from older builds and the same three openings. `who-blind.json` is unasked too, but holds beats without pages.
- **Marks, on at least 60 of those, two blind readers:** of true moves, at most 3% undone; of moves where nobody left, at least 70% put back; a page later, at most 10% not there (25% and 39% today). For the hold: an event told to a party that is not there, 0; held when they are there, at most 1 in 5.
- **GPU:** about 5 minutes for tuning and 3 for the gate, eval mode. No new stories. Play mode for the time is extra.
- **Odds, my guess:** putting the state back, the first two marks 1 in 5, the third next to none (22 to 31% is the best a perfect question can do). The hold, about 1 in 6: its bar is 0.

## 6. What I would do instead

1. **Ask Ryan about the split.** With a player who reads, it is the largest lasting part. Either the page keeps the two together (the Storyteller says so when a line sends one of them off, and the player loses that act), or the party may split and the state holds two places. Both are his to choose; we have been patching between them.
2. **Decide what #288 can bear.** No design here reaches "never told to a party that is not there". If 0 is the true bar, #336 waits for the split to be settled. If not, one more shape is open: the event's page **opens** by bringing both heroes there, where the failed call added its paragraph at the **end** of a page and trusted the place. That is true for a party on the way and joins a split one. It is still wrong for kind 2, which is what the call's five failures were.
3. **The place the story does not have** (the gondola) is a fault of its own, with one plain cause, and deserves its own ticket.

**Limits.** 45 bot moves are few, and 29 of them were in #391's tuning set. The readers saw page B while they judged page A. All stories come from three openings.
