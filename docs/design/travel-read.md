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

**Two mends change words that the model reads, and neither is measured:** the refusal (read by the Resolver, only on a refused bed) and what is in a person's bag (read by every writer, only when somebody holds a filled one). Both recorded stories of the tests replay unchanged.

A fresh reader of the mends found that the early bed was granted in the morning too, after a camp made at noon, and would have cost the whole day: now only from 18:00 to 05:00. It also found that the hour's rest was lost where the night was refused, and that a party told "only minutes pass" could not wait for dusk; both are put right. Left as they are, all very rare: a visitor goes along when the same page sleeps and then travels on, and one whom the answer itself led away is sent home later.

## Not mended, worst for a player first

1. **A lost look may still give a clue.** Since 23 December a clue counts as found on 204 of 2,356 pages where every look failed, and several earn a secret. Many are a sound that the page mentions. #382 accepted a clue that slips out, but had seen it on 1 page of 16. To decide: leave it, or let a lost look record none.
2. **By the map's button, a thing found on arrival may lie in the place they left**, and is made a second time when picked up (3 of 819 presses that arrived; one is certain). An answer without a move has the button's move put last, after what it made "here" (`PartyMove.goTo`: `Option.defaultValue ops.Length`). Putting it first mends that page, but a payment or promise made on leaving would then be refused. Not mended here: `PartyMove` belongs to the sessions on typed walks and copies of places.
3. **Nobody outside the party heals by sleep.** Somebody the party brings home at 1 hit point has 1 hit point a week later, and one blow kills them. A foe who fled is as weak when they come back. To decide: a wounded person may be what a story is about, so a night must not heal everybody. Healing only those whom an open quest takes along would be safe.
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

## Not read to the end

- Locks after they are opened, on a way as well as a chest: saved play hardly has them.
- Coming back to the land of an earlier act.
- A fight that the answer begins on a page with a rest: the heroes would have the whole night's healing already.
- What a picture of a camp shows, when the clock already stands at 06:00.
