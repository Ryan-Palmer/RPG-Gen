# A bug read of travel, camp and searching (30 December)

Travel, camps, the night, searching and what waits at a place, read as a slow player would press them. No model was used. Three readers read the code (one of them this session), and one of them read the saved pages. A script pressed the map's button at random on 89 saved stories: 511 journeys, 94 stops on the road, 699 short walks (`spikes/read-travel/roads.fsx`, 40 seconds). In all of them the map and the button agreed, no journey ended short, and no place that the party had been to was out of reach afterwards.

## Mended

Each has a test that failed before the mend.

| What a player met | Cause | Mend |
|---|---|---|
| After a late night, "we go up and sleep until morning" the next evening was told as a whole night, and nobody was healed | a long rest may start 16 hours after the last one ended, and the bed was refused though only an hour or two was missing | an evening's bed (from 18:00) up to six hours early is taken: its eight hours begin as soon as they may, as in a camp on the road (`Rest.restedAt`) |
| A second bed straight after waking was told as ten hours of sleep, with no healing (both saved refusals) | the Resolver read only that the party "cannot take another long rest yet" | it is told that nobody falls asleep and that no rest is taken however long they lie there (`Mechanics`). They may still wait for the evening |
| "We go back to the inn and sleep": somebody comes in the night, the page has them at the bed, and the next page has nobody there | the dice come before the answer moves the party, so the visitor was put where the party had stood, and was then sent home | they go to the bed with the party (`Night.follow`), and home once the party has gone on |
| "We eat and rest an hour, then bed down for the night" could give the hour alone | one page has one rest, and the first won | the night wins, unless it is refused (`Mechanics.settleRest`) |
| A thing that a page showed in somebody's bag was not in what the storytellers read | a person's line named what they hold, not what is in it | the line names what is in it, with its id (`Slice.npcLine`) |

How often, by the saved pages (repeated runs of one page counted once). Of 599 long rests, 120 on the road, two more were refused as too soon: both the same line, a second bed straight after waking. The bed after a late night was traced in code and never seen. Three nights had an event and one brought a visitor, on no page that also moved the party; but 177 of the 479 long rests off the road did move it, so the two will meet. One rest page of 1,253 has an hour's rest and a night. A bag held by a person: about 44 of 59,500 pages.

**Three mends change words that the model reads, and none is measured:** a night's page may now have the fact that a hurt friend, escort or prisoner "recovers some strength"; the refusal (read by the Resolver, only on a refused bed) and what is in a person's bag (read by every writer, only when somebody holds a filled one). Both recorded stories of the tests replay unchanged.

A fresh reader of the mends found that the early bed was granted in the morning too, after a camp made at noon, and would have cost the whole day: now only from 18:00 to 05:00. It also found that the hour's rest was lost where the night was refused, and that a party told "only minutes pass" could not wait for dusk; both are put right. Left as they are, all very rare: a visitor goes along when the same page sleeps and then travels on, and one whom the answer itself led away is sent home later.

## Not mended, worst for a player first

1. **A lost look may still give a clue. Not built; the count is with the coordinator, whose decision it is.** The first count (204 of 2,356 pages since 23 December) held many builds from before #382, and stories played on from pages of older builds. Counted since 24 December at 13:00, 138 of 2,190 such pages have a clue, 83 of them on the 24th. All 39 since 27 December were read, with the page before each (`spikes/read-travel/lost-clues.fsx`). 15 are pages first written by builds before #382. Of the other 24: 16 only name again what the page before had shown, 6 have another source or do not hold the clue at all (an event, a person's behaviour), and 2 give something new (a thudding that grows by the wall, bruises on a throat). By the numbers that the script prints: named again 2, 3, 5, 9, 15, 16, 18, 21, 25, 26, 27, 29, 32, 35, 36, 38; another source or not there 6, 14, 17, 20, 22, 39; new 10, 24. One reader (this session) judged them. The record is made after the reader has the page, so to refuse it takes nothing back: the notebook would offer again what the reader has read. Until it is decided, all stays as #382 has it.
2. **By the map's button, a thing found on arrival may lie in the place they left**, and is made a second time when picked up (3 of 819 presses that arrived; one is certain). An answer without a move has the button's move put last, after what it made "here" (`PartyMove.goTo`: `Option.defaultValue ops.Length`). To mend once `claude/walk-and-act-574` is joined; that branch leaves `goTo` as it is, and pages whose typed words begin with the walk are right there already. The order its session suggests, not tested: first the ops that name a person at the place left (a payment or promise on leaving), then the move, then the rest; a thing made and handed over on leaving keeps both its ops on the same side.
3. **Nobody outside the party healed by sleep.** Mended after the coordinator's decision: a long rest heals whoever is with the party through it (`Road.sleepBeside`): somebody it escorts, a friend, a prisoner. They wake on their feet. Not a bystander, a foe who gave way or holds the party prisoner, a free enemy, the dead, whoever came during the page or was hurt on it. It goes by where the page ends, for "we go back to the inn and sleep" is rolled where they stood. In a camp on the road, only whoever travels along (`Road.takenAlong`). An hour's rest heals none of them. So a wounded friend beside whom the party sleeps is well in the morning, though a story may be about that wound; one whom the page wounds again is not. Of 610 pages with a long rest, 1 had a wounded friend there.
4. **A ride is written and never offered.** `Road.ride` and `Road.board` have tests, and no code of play calls them (`travel.md`, section 6). To decide: finish it or take it out.
5. **A party that sets out at 22:00 walks until morning.** The camp comes after eight hours on the road, whatever the hour: 62 of 511 random journeys set out between 20:00 and 05:00. To decide: camp first when it is dark.
6. **A thing or a body left at a stop on the road has no button back**, for a stop is no place on the map (`road-places.md`). Whether typed words get there was not traced to the end.
7. **A gift is lost when its giver runs off in the same answer** (2 saved pages). A test holds that somebody who left took their things along, so this was a choice.
8. **A treasure that a hero has already may be found again** by the same name (6 to 10 of 1,955 things made for heroes, most from before 26 December). A mend could take away a real second one.
9. **The weather may "change" to what it is**: "cold rain off the sea" to "heavy rain", as only the very same words are left out.
10. The list of other known places does not say who there is dead. No harm was seen.

## Traced and found right

- The hours of rests by day, in the evening, after midnight and before dawn; a night broken off, taken up again or walked away from; companions, animals, and the fallen on a rest; conditions, Concentration and features over a night.
- Events that wait at a place: after a flight, a danger or a journey; when they leave at once and come back; two at one place, one a page.
- Clues on the dead, on the absent, on things carried off or destroyed, and those out of reach for six pages. Secrets earned and untold.
- A second look at the same place after a lost one is won (#500), and a difficulty stays with its thing. People met on the road go on after 34 hours, but not foes, the fallen, the story's own people or whoever owes the party something.
- Shut ways open once and stay open. Things left behind stay, in a container and at a roadside too, and are named on return.

## Read afterwards (the last four)

- **Locks.** A way is shut only by a campaign file (`WayShut`); no answer of the model can lock one, for a tag goes on a place, a person or a thing. It opens once, from both ends, when the party stands at one of them and what it waited for has come, or can never come; not in a fight. A picked chest is open once something is taken out on the page of the won roll (#584). Left: a lock picked on a page that takes nothing out stays "locked" if the answer forgets to say so, and is rolled for again.
- **An earlier act's land.** While the party is there, the clues of the act that is on rest, and jobs are offered instead; back in the act's land all go on. A stop on the road between two lands belongs to the one it leaves, until the new land is reached. The land's own weather comes back. The note on a first page in a land is given once. Nothing to mend.
- **A fight begun on a rest page.** The heroes have the whole night's healing by then, as after a night that something breaks off. On none of 610 pages with a long rest did a fight begin.
- **Pictures of a camp.** The light is that of the clock when the page ends: dawn after a night, night when something woke them. The shots say the same. Nothing to mend.
