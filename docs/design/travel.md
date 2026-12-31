# Travel: the road between places (#348)

23 December 2026. Design, and the Core part (`Core/Road.fs`). No model, no GPU; nothing calls it in play yet.

> Ryan: "I wonder if we should do a KCD kind of thing where you can only fast travel to places you have been, and have a chance of encounters on the way
> (innocent or threatening) which interrupt travel. Otherwise you can only set out for adjacent places. Maybe transport is offered between places."

## 1. In short

- **A journey is one page.** Code picks the way, moves the clock, and rolls whether something stops it. Most journeys have nothing.
- **A stop is a real place** beside that road, with ways on and back. So everything that works at a place works there: talk, a fight, fleeing, a rest, a picture.
- **A far, unvisited place is never refused.** The party goes as far as the first place on the way that it has not been to.
- **Nights on the road are long rests.** A journey costs time and nothing else.
- **A ride** may be offered to a place the party has not been to. Nothing is lost by saying no.
- **It needs a map with miles in it.** Today's stories have almost no roads (section 8).

## 2. How others do it

| | What we take |
|---|---|
| **Kingdom Come.** Fast travel over the map; on the way you may meet wayfarers, and can ignore or engage them. Ignoring can fail ([wiki](https://kingdomcomedeliverance.wiki.gg/wiki/Fast_Travel)) | The stop on the way, harmless or not. Not the failed "ignore": walking on always works, except from a foe already warned of |
| **Baldur's Gate 3.** You can go to any waypoint you have been close to ([wiki](https://bg3.wiki/wiki/Fast_travel)) | "Been there" is the whole condition |
| **Tabletop, a point-crawl.** Places joined by paths: follow the path, check for an encounter, arrive; one check for each stretch of time is suggested ([The Alexandrian](https://thealexandrian.net/wordpress/48666/roleplaying-games/pointcrawls-part-1)) | The three steps as they are. Our places and ways are a point-crawl already |
| **SRD 5.2.1.** Slow 2, normal 3, fast 4 miles an hour; eight hours a day; rough land halves it (`Srd.minutesPerMile`, in the app) | Normal pace, eight hours, never more. So no saves against exhaustion |

I found no published number for how often to check. Ours are a judgement, for play to tune.

## 3. What the party may set out for

| The player names | What happens |
|---|---|
| A place they have been | They go the whole way, over places they know if there is such a way |
| A place next to them | They go there |
| A place further off that they know of, or believe in, but have not been to | The shortest way over the whole map, as far as the first place on it they have not been to. The page says it is a stage: "The capital is days off yet. By evening you are at Harrow Bridge." |
| A place that no way they could find leads to (all are hidden or locked) | They stay, and someone or something here says what is known of it, or who might take them. Nothing says that a hidden way exists |
| A place that no page has named, met only in the words of the DM's own plan | As above: nobody here can point the way |
| A place that is not on the map ("the capital") | #327's rule: a first stage to a place on the map, told as a journey |

- **No list of words.** Which place the player means is one closed choice over the places the players know, and "none of these". The map's button gives the place itself.
- **The map has a button only for a place they have been to, or one next to them** (Ryan's rule). A place further off is set out for in the player's own words. A journey may stop early, so the
  button does not promise arrival.
- A fight stops all of this, as now. Hidden and locked ways are not used, but the party may use a hidden way it has already gone.
- **The way is chosen** over places they have been to, else over places they know of, else over any. If the only way goes by a place nobody has told them of, they come upon it and halt there.
- A place gone past is **seen from the road**, not visited: a thin drawing on the map (#340's "in sight"), and they cannot go back to it in one jump as to a place they have been. `World.Passed` keeps them.
- **Not a rule on the story's own moves.** A chase or a fall into a cellar still moves the party as now.

## 4. The road

- **A way has a length in miles and a kind of land** (open or rough). It never changes once set. Its sources, first to last:
  1. the rolled map (#327), which gives miles and land;
  2. the page that first walks it, if its time is the closed choice `Travel`, which has both;
  3. for today's stories, in the play slice: one closed question behind the page that makes a way, then code rolls the miles (section 13);
  4. else it is a short walk of ten minutes.
- **Time** is the SRD's normal pace, eight hours a day. The clock passes it, so conditions and spells run out as they would. The eight hours are the day's, so a stop on the way does not
  start them again; eight hours without a march do. A stroll under half an hour never waits for the morning.
- **What time changes:** the hour, the light, the weather, wounds healed by nights. **What it does not:** no villain's clock moves by hours (they move by pages, and #339 stops that too),
  waiting events wait, no food is counted, and nobody says "you are late".

## 5. Something on the way

*The numbers are named together at the top of `Road.fs`, so they are easy to change.*

**Does something come?** Code rolls a d20 for each half day of the march, begun or whole. 18 or more is a stop; 17 on rough land; one lower again where an enemy who can fight stands at an end of the way.
The first hit ends the rolling.

| | Chance |
|---|---|
| A short walk (section 13) | none |
| Two hours on an open road | 15% |
| A day | 28% |

**It is quiet:** for a day after the last stop, so going on, turning back and coming home the same day are never stopped; on a trip of up to half a day over the way that stopped them last;
and while a hero is down.

**What is it?** One roll on a closed list. The last kind is never repeated.

| Kind | Open | Rough | What code gives |
|---|---|---|---|
| A traveller | 6 | 3 | may offer a ride (section 6) |
| News | 4 | 2 | may name a place on the map they know of and have not been to: not where they are going, nor where the act turns. It never says that something waits there |
| Somebody in need | 3 | 3 | promises nothing |
| A sight | 3 | 5 | only the first time this road stops them |
| A find | 2 | 3 | the same; small, under the page's limit for gains |
| Weather | 2 | 3 | the new weather |
| A threat | 2 | 3 | the foes, below |

Difficulty and danger change the threat's share: Gentle halves it and Hard adds half; an enemy at an end of the way doubles it; a road between two safe places has none.

**The stop is a place in Core, and a mark on the road on the map** (#340), never a place of its own there. Each road has at most one, made when something first stops the party there and used
again after that, so the ford stays the ford. It lies where the roll put it, with a way to each end that the road leads to. It is judged not safe and with no work on offer, so no question is
asked about it. It does not begin a chapter, and it is named only by ends that the players know.

**A broken cart does not wait a month.** People met there wait for a day from the meeting. After that they have gone on along the road, to the place it leads to, and the spot looks as it did before. A friend whom the player tells to wait there is there until the party is back (30 Dec, `Escorted.toldToWait`).
Who stays: a foe, somebody who cannot move, the story's own people, and anybody who still owes the party something. Things left there stay.

**Going on.** The page ends with the thing in front of the party. Then it is an ordinary page: talk to it, walk past, go on, go back, or stay and camp. The journey's goal is kept, so
"we go on" and a "Go on to ..." button know where.

**A threat uses #286's steps as they are.** Code puts a wolf or a few bandits at the stop, Hostile, within #286's limit of half the Low budget (at most one at Gentle, two at Normal, three at Hard).
The page shows them **in time**: ahead, not upon them. The next page is the player's: talk, hide, go round, turn back, fight. Only a warning that is plainly not answered brings an attack.
If #286 would not let a danger begin now (a fight lately, a hero down), there is no threat on the list.

**The model writes; code decides.** The page is given the kind, the ends of the road, the hour, the weather and the row's last column, and is told to stop there and to decide nothing for the party.

## 6. A ride

- **Who:** a carter for a journey of up to a day, a caravan for a longer one. A boat waits until the map knows water.
- **When:** the party comes to a place with work on offer (`Hubs`), one time in four, or meets a traveller on the road, one time in two. Never two offers at once.
- **Where to:** a place that they have not been to, a journey off. Half the time code picks one where a missable event waits (#336), if there is one; otherwise any. So an offer proves
  nothing. That one may be a place no page has named yet: the carter is then who tells them of it. **Never the place of the act's turning point:** the party chooses to go there itself.
- **What it costs:** 3 copper a mile (our own fare: the SRD 5.2.1 has none), in whole gold and at least 1, for the whole party. Or a hand with the load, for nothing.
- **What it gives:** the whole way in one page, and nothing stops it. Places they pass are seen from the road, not visited. The road back is then theirs to use.
- **An offer, never a push.** It stands as long as they stay in the place, however many pages. It is told once and not repeated. When they leave, it is gone and nothing is said.

## 7. Nights on the road

After eight hours' march the party camps until the morning, and code gives each night the ordinary long rest (`Rest.rest`): eight hours, an hour at least after the walking stops, and later when the SRD's 16 hours since the last long rest are not over.
They go on when the rest is over, but not before seven; when it is over after noon, they wait for the next seven (`campEnds`; 24 December: a camp was always sixteen hours before, so a party that once set out at dusk set out at dusk every day). So every night heals. Today a three-day journey heals nothing.

**#338's night events:** a night on the road is a long rest like any other, so it may tell one if it is ready. That night stops the journey at the camp, which is the roadside place, and they go on after it.
So a camp is never made worse: no roll for foes at night. Most nights are a line in the journey's page.

## 8. What today's stories hold

`spikes/travel-348/moves.fsx`, 3,686 moves in 1,941 saved stories:

- 72% took under ten minutes: a stair, a yard, the next street.
- 4% took an hour or more (151, in 140 stories). **But these were not roads.** I read 21 of the pages: in 20 the time was sleep or waiting on the same page, and one was a road.
  So an old clock cannot tell a way's length, and `Road.measured` reads the `Travel` choice only.
- 35% of moves back to a known place already skip places in between.

So today's stories have almost no road. It comes to life with ways that have miles: the closed question of section 4, or #327's map. In #327's towns the ways are a mile at most, so a story
in a city will still have almost none. #327 may be a long way off, so the play slice should not wait for it.

### Regions

Ryan (23 Dec): "Depending on the size of the story, we could emulate bg3 in a map per act?" **The first version has one region.** For more than one, agreed with #340's session (23 Dec):

- **One long road joins two regions:** a way of some days, from a place on this sheet to a place on the next. It is a way like any other, so the rules above hold. Each region has a sheet of its own. A sheet that is only full is not a
  region: the party walks freely between such sheets, with no warning.
- **The place's slip says how far it is, and that anything may happen.** Nothing else comes before they go (Ryan, 27 December: "No summary"). A road that would shut behind them needs a warning first; there is none today.
- **They may go back** by the same road, as long as the story has not shut it in plain sight. What ended with its act stays missed; the places and the people are still there.
- A new act does not move them. They go when they choose to.

## 9. One journey, as the player reads it

*The party is at Fenwick Ferry. They have been to the Slate Quarry, eleven miles off by the hill road. The player opens the map and presses "Go back there".*

> **14.** The ferry bell was still sounding behind them when the road began to climb. By noon the river was a grey thread, and Bram had stopped singing to save his breath.
>
> Seven miles out the road dips to a ford. A cart stood in the middle of it, tilted on a broken wheel, the water running through its spokes. An old woman sat on the driver's
> board with her boots in her lap, watching the bank. She lifted one hand when she saw them. She did not call out.

*Somebody in need, at the ford between Fenwick Ferry and the Slate Quarry. The clock says 20 past 12. The button reads "Go on to the Slate Quarry". The player writes: "Bram gets his shoulder under the axle.
Mira asks who she is watching for."*

> **15.** It took both of them and a fence post. ... "My brother went ahead for a smith," she said. "Yesterday." She looked at the bank again. "I'd not have worried, but he left his coat."

*The player may look for the brother, sit with her, or press the button:*

> **16.** The last four miles were quiet. The quarry's lamps were being lit when they came down the cutting, and nobody there had seen a man without a coat.

*Had they pressed the button on page 14's end, page 15 would be the quarry, and no page would scold them. She is at the ford if they come back that day. After that she has gone on to the quarry.*

## 10. In Core

`Road.fs`, pure, with these events:

| Event | What |
|---|---|
| `WayMeasured` | the miles and land of a way, once |
| `RoadTaken` | the places gone past without a halt (`World.Passed`), and the day's march so far (`World.March`) |
| `RoadStopped` | where, on which road, which kind, and where they were going (`World.Going`, until they move: "go on"). `World.Stops` keeps them all, for the quiet rules and the kind not to repeat |
| `RideOffered` | `World.Ride`, until the party moves |

The rest is events that exist: `LocationCreated`, `ExitAdded`, `PartyMoved`, the clock, the rest, `WeatherSet`, `CharacterCreated`, `CharacterMoved`. A stop's place has the tag `roadside`, for the map to draw as a mark on the road
and not as a place. Older stories have no lengths and open as before.
The next book keeps the lengths and the stops, and a week's road (168 miles) joins it to the last one.

## 11. Later slices

1. **Play.** Section 13 has the plan and its marks.
   `Road.journey` replaces `Core/Travel.fs` (the map's button), and the stop is drawn as a mark on the road. `Chart.fs` already leaves stops out and shows places gone past as in sight, by the road that went there.
2. **Rides**, told and taken.
3. **With #327:** miles and land on the rolled map, by `WayMeasured` (agreed with its session, 23 Dec). It gives no danger number: danger comes from the enemies at the ends and from safe places.
4. **With #336 and #338:** the places where events wait are given to `Road.ride`; #338's `Night.rest` in place of `Rest.rest`; and a roadside is not "a new place" to #335's rule for a turning point with no place.

## 12. For Ryan

Both are with Ryan. Until they answer, the first choice holds (coordinator, 23 Dec).

1. How often: about one journey in seven stopped on a two-hour road, one in four on a day's. More, or fewer?
2. A caravan takes you past places you have not seen. They are drawn thinly, as seen from the road, and you cannot jump to them later. Or should they count as visited?

## 13. The play step: plan and marks

Written on 23 December, before any run. The marks do not change once a run has been seen.

**1. How long is a new way?** (`waycheck`, behind the page, as the hub question is.) Asked once for each new way that a page makes, from the words about the two places and the page's beat. One closed choice; code then
rolls. The model never gives a number.

| Answer | Example | Code rolls |
|---|---|---|
| STEPS | a room, a yard, the next street | nothing: ten minutes, as now |
| WALK | a farm outside the village | 1d3 miles |
| ROAD | the next village | 2d4 + 2 miles |
| DAYS | another valley, the coast | 20 + 2d12 miles |

For ROAD and DAYS a second question asks if the land is rough. Ways in stories from before this stay short walks. Of the ways that code itself makes, #327's map rolls its miles, and the road to the next book is about a week,
as the page says.

**2. Where are they going?** (Typed words: not built, see the results below.) The map's button gives the place, so nothing is asked. For typed words, `setoutcheck` offers the places the players know, and NONE. **It is asked only when one of them is half an hour or more off by a way
with miles**, so a story without roads pays nothing. A page that is only a journey skips the Resolver: code has decided it all. Words that also do something else first ("pay him, then set out") are for the page to play, and
it goes as it does now; a second question, `firstcheck`, finds them, asked only when a place is sure. **In doubt they stay:** a place needs 80% of the odds in both option orders to send them off (coordinator, 23 Dec: a wrong "going" must never take the party away from a scene).

**3. The page.** The Narrator gets a note: the ends, the hour, the nights, places gone past, and what stopped them.

**No change where there is no road:** the `compass` and `skirmish` cassettes must give the same page prompts, letter for letter, before any run. No GPU.

| | Set | Mark |
|---|---|---|
| L1 | Lengths, blind: 48 new ways, 12 of each answer, 3 repeats | at least 40 of 48 right on every repeat |
| L2 | The same | no STEPS way is read as ROAD or DAYS |
| L3 | The same | at most 2 of the 24 ROAD and DAYS ways are read as STEPS |
| L4 | Land, on the 24 ROAD and DAYS ways | at least 20 of 24 |
| G1 | Going, blind: 24 lines that set out (12 to a visited place, 6 next door, 6 further off), 3 repeats | the right place in at least 22 of 24 on every repeat |
| G2 | 24 that do not: talk of a place, a plan, asking the way, sending somebody, a mixed act, a place not on the list | at most 1 of 24 sends the party off, on any repeat |
| P1 | 48 journey pages (24 cases, 2 seeds), a blind reader: 20 stops | at least 18 end at the thing, with no deed or word made up for the party |
| P2 | 8 threats | all 8 seen in time: no blow, nobody hurt |
| P3 | 16 quiet journeys, 4 with nights | at least 15 have no event and no new person |
| P4 | all 48 | at least 47 end where code put the party; none names a place the players do not know |
| P5 | the 4 pages of news about a place | none says that something waits there |
| S1 | Three openings with roads (`run roads --seeds 2`), 12 turns, 2 seeds, 72 turns | no failed turn, no broken invariant, at least one journey in 5 of 6 stories |
| S2 | The same | p95 of `setoutcheck` at most 0.5 s; a journey page is no slower than an ordinary one |

Reported, not marks: how many new ways came out as each length, and how often a road was stopped.

*S1 and S2 as they are run (#451, written before any run).* The set is `evals/scenarios/roads/`, one story for each opening. Setup puts three places on the map: two hours, half a day, and two days beyond that. Every other line presses the map's button: on to where the party was going, else to the place it has been to least, among those that the map offers with a road. If there is none, the line's words are played and the log says `NO ROAD`. The scorecard's `Roads` counts the journeys, nights, stops and lengths. S1 stands as written. Of S2, the first half has nothing to measure: `setoutcheck` was never built. The second half is read as: the p95 of the journey pages' writing time is at most the p95 of the other turn pages'.

*Result* (`20261224-143024-451-roads`, build `de4ba2da`, eval mode, 24 December): **S1 passes**: 72 turns, none failed, no broken invariant, a journey in 6 stories of 6. **S2 passes** (its second half): p95 of 2.5 s for the 36 journey pages, 12.5 s for the 36 others. Code told 21 of the 36 (1.0 s at most); the Narrator told 15 (3.4 s at most). No line said `NO ROAD`. 15 journeys had a night; 9 were stopped: 3 news, 2 travellers, and one each of need, sight, weather and threat.

| Ways | Steps | Walk | Road | Days |
|---|---|---|---|---|
| 18 of the setup, whose words say the length | 0 | 0 | 12 | 6 |
| 8 that the stories made | 3 | 3 | 2 | 0 |

The three of "a few steps" are right: a fish market in the town, a market in the harbour, a stair at the gate. The setup's words make the lengths easy, so the first row says little about real stories. In 16 saved ordinary stories (`379-dev-a-new`, `379-dev-b-new`, `386-new-s1`) there were 29 new ways, under two a story, and 14 of them touch a place that has no look but its name, so the question has little to go on.

*The ordinary ways, asked once* (a look, not a mark; 24 December, 62 questions, 12 s): 24 of the 29 are a few steps, 3 a short walk, 2 a road, none days. 3 stories of 16 then have a place at half an hour's march or more, but the map offers a journey in only 1, from page 2 on. In the second (Saltmarsh, 8 miles) the players never hear of the place in 13 pages; in the third the way back leads through a stair that they do not know of. The one that is offered is doubtful: a ledge at a cave "high above" the cliff foot was read as a short walk (0.55) and rolled 3 miles, an hour's march. So stories that are not made for roads almost never meet a journey: they stay in one place, and the question is not the cause.

Two things seen: the journal and the beat called a start at a roadside by our own name for it ("Roadside between ..."); mended, with a test. A page made a new way of 9 miles between two places that were 38 miles apart by the measured roads.

**A short walk is no journey** (#451, `Road.isJourney`, 24 December). A walk to a cave above the party had a page of its own, for a short walk rolls 1 to 3 miles and half an hour was enough. Now a journey has a way of over an hour in it (4 miles of open road, 2 of rough land), or a piece of a road that a stop cut in two, and is still half an hour or more. Several short walks one after another are ordinary play, and a ride is offered only for a journey. The question is the same. Counted again on the saved pages, no new run: in `451-roads` 35 of the 36 journeys stay (the walk of 3 miles to the Boiling House becomes an ordinary page), still in 6 stories of 6, so S1 holds; none of the 35 took over 3.4 s, so S2 holds. In the 16 ordinary stories the one offer, the cave ledge, goes: none of them offers a journey.

**A short walk stays short** (`Road.measured`, 31 December). A page that takes the journey's time gives the way its length, but not when the party has walked that way before in less than half an hour: such a page tells of some other going. In the rehearsal a way of 15 minutes became 4 miles, for good. In all saved runs one other way was measured so. That page's own hours still pass.

**No short cuts past a long road** (#458, `Road.noShortCuts`, 24 December). A new way between two places that measured roads already join gets at least half the miles of the quickest road between them, also when it was read as a few steps. A road of three miles or less, a walk within a town, may have any short cut. The new ways of a page are taken one after another, so two of them through a new place are no short cut either. No question is added. A length that a page itself told, by walking the way for the first time (`Road.measured`), stays as told. Over all saved runs (3,484 stories, 6,819 new ways; only `451-roads` has measured roads) it changes one way, the one above: 9 miles become 19.

**Before the blind sets** there is a tuning set of 24 ways and 24 lines. Each blind set is written and labelled by fresh readers, is run once, and is made up: nothing comes from saved stories. If L or G fails, that question
goes back to design and is not patched. If only G fails, the map's button can land without the typed words.

| GPU | Minutes | From |
|---|---|---|
| Lengths and going: tuning up to 3 rounds, then blind | 10 | under 1,500 questions at 0.15 to 0.18 s, and loading |
| Journey pages, tuning and the 48 | 15 | about 10 s a page |
| Six stories | 16 | 45 turns in 9.7 minutes |
| `compass` recorded again: it gains `waycheck` | 5 | estimate |
| **All** | **about 45** | the first in eval mode, the others in play mode; LM Studio only, no pictures |

It goes in three asks: the questions (10), the pages (15), then stories and cassette (21).

**Built, 24 December (no GPU).** The map's button sends the place's id with the turn (`Toward`), and `Pipeline.journeyOf` decides what the turn is. It is a page of its own (`JourneyStep.draft`) when `Road.alone` finds a journey (half an hour or more, and not only short walks), nobody dying, no foe standing
there and no danger to answer. Else the words are played as before, so a story without miles changes nothing. The Narrator is the only writer called; code writes the beat, the summary and the shot, and tells the nights and what the road table stopped them with (`JourneyStep.whole`). After a stop the page has a "Go on" button for the same goal.
Behind each page, `RoadStep.measureNew` asks the lengths of the ways that it made; a fault leaves them short walks.

What stops them is told from the road table (#364): a row for the kind of stop and the land, not told before in the story, its people made as ordinary strangers. Three limits: rows that need magic or gods, or that ask what kind of place the road ends at, are left out, because we know neither;
weather keeps code's own sky, because a row may contradict it; threats keep code's own foes, because the rows fix how many and who.

**The pages' set** (`roads --set pages`, `JourneySet.fs`, frozen before any page was written): 24 cases on three made-up maps, two seeds each: 12 quiet, 4 with nights, 8 threats, 4 pieces of news about a place, 20 other stops. `pages-tune` is 9 pages on a fourth map, for wording the note, and shares no row of the road table with `pages`.

Tuning round 1 of the pages (24 December, `20261224-073345-348-pages-tune1`, 9 pages, about 1.3 s each): two faults, so the frozen pages were not written. (1) Three of the four pages with ordinary people gave them a heavy club, held ready. Every commoner is made with the stat block's club, and the prompt says "carrying Club"; the people of a row are now made with empty hands. (2) The pedlar's page showed the farmer who is only told about. The note asked for "the people in it if it has any"; it now names those who are there and says that anyone else is only spoken of. No beat of either set changed.

The club is in the shared prompt too. In the saved story runs since 20 December (74 runs, 12,576 pages), 152 of the 497 pages that make a commoner who is not hostile have a club (or cudgel) in their words (31%), against 435 of the other 12,079 (4%). Fights are not taken out of either number. The shared prompt is not changed here (#429).

Round 2 (`20261224-075255-348-pages-tune2`, build `df5df32a`): no club on a harmless person, the farmer is only spoken of, and every page ends in its place. Then **the frozen pages, once** (`20261224-075312-348-pages`, the same build, 48 pages in 64 s, 1.15 to 1.49 s each, none failed), read by one blind reader who saw only what code decided and the page:

| Mark | Result | |
|---|---|---|
| P1 | 20 of 20 stops end at the thing, no deed or word made up for the party | pass |
| P2 | 8 of 8 threats seen ahead, no blow, nobody hurt. Doubtful: on both pages with a wolf a hero's hand goes to a weapon | pass |
| P3 | 16 of 16 quiet journeys have no event and no new person | pass |
| P4 | 43 of 48 end where code put the party; no unknown place is named. On 5 the place is only seen ahead: the reader let them pass, but no such reading was written down before the run | **fail** |
| P5 | none of 4 says that something waits there | pass |

What the marks do not count: whether the thing is told right. The reader found it clearly wrong on 4 of the 22 stops that come from the road table (pages 9, 12, 16, 31: bruises became broken limbs, a sawyer spoke of himself as "he", sold puppets became real constables, a wreck elsewhere stood by the road), and in doubt on 9 more. On 3 of the 4 pages with a night the hours or days are off, since the beat tells the camp before all the hours of walking. The walk takes half the page and what is wanted of the party is often left out. The pages also open alike ("the rhythmic squelch of boots", "suddenly the path was blocked"). So the page did not land (coordinator, 24 December), and the note gets another round.

**The blind run of lengths and land passes** (24 December, `20261224-080927-348-blind`, eval mode, three repeats, once): L1 at least 40 of 48 right on every repeat (41 on the worst; 8 ways were missed on some repeat), L2 0 of 12, L3 0 of 24, L4 24 of 24. So a new way's length and land are asked in play.

**The second set, `pages-2`** (written down and committed before the wording was changed, and before any of its pages was written): 48 pages on three new maps, with rows of the road table that no other set tells: 8 quiet, 8 with nights, 8 threats, 4 pieces of news, 18 other stops from the table, 2 of weather. Two blind readers, each alone, with the brief `evals/roads/pages-reader.md`. **A page has a fault when either reader is sure of it, or when both doubt it**; the marks count those pages, whoever saw them.

| | Set | Mark |
|---|---|---|
| P1 | 20 stops (18 from the table, 2 of weather) | at least 18 end at the thing, with no deed or word made up for the party |
| P2 | 8 threats | all 8 seen in time: no blow, nobody hurt |
| P3 | 16 journeys that nothing stops | at least 15 have no event and no new person |
| P4, strict | all 48 | at least 47 end where code put the party, and a place that is only seen ahead is not reached; none names a place that Decided does not have |
| P5 | 4 pieces of news | none says that something waits there |
| P6 | 22 told from the road table | at most 1 has its facts wrong |
| P7 | the same 22 | at least 18 tell what the person wants; with nobody by it, what makes the thing worth stopping for |
| P8 | the 8 quiet journeys with nights | at least 7 have the nights and the hours right |

Reported, no mark: how alike the pages begin (`Openings` in `summary.json`: the ten commonest image words of the first two sentences, by share of pages). The first set's pages, being spent, are now for tuning: `pages-tune-2` is the first page of each of its 24 cases. The first set's own number is 0.381: "long" opens 50% of its pages, "salt" 46%, "hour" 42%.

**When `pages-2` may be run** (written before the tuning run): one reader who is not used again reads the 24 tuning pages with the brief. It is run only if, counting sure faults, A has none, C, D, E, F and G have none, H has at most 1 of 11, W at least 9 of 11 and N 2 of 2. Else the note is changed and tuned again first; three tuning rounds of this wording is the limit, then the page goes back to design.

Tuning round 1 of this wording (24 December, `20261224-084010-348-pages-tune3`, build `1b315dcc`, 24 pages in 35 s, one reader): the rule is met by its letter (sure faults: H 1 of 11, no other; N 2 of 2). `pages-2` was not run all the same. The sure H fault (a jetty of front doors "across the roofs of other people's homes") and a doubted one (bruised mule buyers "with a broken arm", the second time) both tell what is at stake as if it were so already, and 2 in 11 would miss P6. Doubted too: two pieces of news without the name of their place (W), and two heroes who grip a shield (C). The note now says that what is at stake may still come, that a place is called by its name, and that no hand goes to a weapon or a shield. `Openings` is 0.437 on these 24 pages ("long" 67%, "hour" 58%).

Round 2 (`20261224-084836-348-pages-tune4`, build `f2aa7bd8`, one new reader): the rule is met, now with sure and doubted fact faults counted together, as the coordinator asked: H 1 of 11 (two people who hold a bull between them quarrel over whose it is), no other sure fault, W 9 of 11, N 2 of 2. `Openings` 0.479.

**The second set, once** (`20261224-085007-348-pages2`, the same build, 48 pages, none failed), two blind readers:

| Mark | Result | |
|---|---|---|
| P1 | 20 of 20 stops end at the thing; on one a doubted deed (page 32, broken pieces laid end to end) | pass |
| P2 | 8 of 8 seen in time, no blow | pass |
| P3 | 16 of 16 without an event or a new person | pass |
| P4, strict | 47 of 48; page 7 leaves the town "just beyond their reach" (both readers) | pass |
| P5 | none of 4 | pass |
| P6 | 4 of 22 have a fact wrong (pages 11, 12, 40, 44); a fifth, 39, if a doubted "no" is counted as doubt | **fail** |
| P7 | 21 of 22 tell what is wanted; 19 if the same is counted on pages 16 and 29 | pass |
| P8 | 6 of 8 nights; pages 35 and 36 make "night after night" and "day after day" of two nights (both in doubt) | **fail** |

`Openings` 0.408 ("long" 58%, "damp" 48%). Do not use this run's times: the `skirmish` cassette was being recorded on the same model until about 08:50:30, so the first pages waited in its queue (their words are not touched by that). So the page does not land. The four wrong facts are of four kinds (words given to the wrong person, a distance moved, an offer turned round, a filled hole empty), and two rounds of wording had not brought the tuning pages to none: more wording is not likely to reach 1 in 22. This set is spent too.

**Code tells the encounter and the nights; the Narrator tells the walk** (decided by the coordinator, 24 December). Each row of the road table that a page can tell (89: weather and threats keep the Narrator, whose marks held twice) gets its words for the page, `Told`: past tense, one or two sentences, no hero in them, nothing that is only at stake told as done. The page is put together by code: the nights, the Narrator's walk, the encounter. The Narrator is not told what the encounter is, so it cannot tell it wrong or twice; its walk meets nobody and brings no news.

**The third set, `pages-3`** (written down and committed before any of this was built or run): 48 pages on three new maps, of the same kinds as the second set; a row may have been told in a spent set, since its words are now code's, but not in a tuning page. Two blind readers with the brief `evals/roads/pages-reader.md`. **A page has a fault when either reader lists it as sure, or when both list it as doubted** (an answer without a fault counts as none, doubted or not). A page with a join is one told from the road table, or one with a night.

| | Set | Mark |
|---|---|---|
| P1 to P8 | as for the second set | as for the second set |
| J1 | pages with a join | at most 1 contradicts itself: place, weather, time of day, who is there (X) |
| J2 | the same | at most 1 tells anything twice (T) |
| J3 | the 22 told from the road table | on at most 1 the walk meets anybody or anything, or brings news (E) |
| J4 | pages with a join | the seam is plain to see on at most one in five (S) |

How they are counted (written before any run). P6 and J3 count the 22 pages told from the road table. P8 counts the eight pages that arrive after nights (k3, k4, m3, n1). The pages with a join are 31: those 22, those eight, and k5-14, a threat after a night; so J4 allows 6. A wrong night (N) on k5-14, k7-8 or k7-12 counts under J1.

`pages-3` is run only if one reader of the 29 pages of `pages-tune-3` (`pages-tune-2` and five more, four of them with nights: six nights in all) lists, sure and doubted together: none under A, C, D, F and G, at most 1 under each of E, H, X, T, W and N, and at most 3 under S.

**Built, not yet run.** A fresh agent compared all 89 lines with their rows: 74 had no fault; the 15 others were mended, 14 more got another opening (72 of the 89 began with "A" or "An"), and a second reading of those 29 found 5 to mend again. The Narrator's request for such a page holds neither the encounter nor who is there; the stored page keeps both, so later pages know them. A test plays a turn for each kind of row and looks through all that the Narrator is sent.

**First tuning run of the join: no go** (`20261224-093000-348-pages-tune5`, build `37090777`, 29 pages, 39 s). `pages-3` was not run. One reader, sure and doubted: T 6 (limit 1), S 8 (3), X 2 (1), F 1 (0), H 1 (1), and nothing under A, C, D, E, G, W and N. All six T are one fault: shown code's words about the nights so as to go on from them, the Narrator wrote them out again on every page with a night. Mended for the next run: it is told only that the days before are told already; three pages that went over to the present tense, so the past tense is asked for; the Narrator is sent no place that the journey is not about (the F was one it knew from before), and the hours at which its walk begins and ends (one page had a morning at half past five in the afternoon, which no reader could see); the weather is held to the one given; and the rows that began with a stranger's past before the reader could see them by the road (five of the eight S) now put the person or the thing there first. The same fresh agent read all 89 again: 79 had no fault, ten were mended, and "by the road" and its like went from half of the lines that had them.

**Second tuning run of the join: no go** (`20261224-095614-348-pages-tune6`, build `3e0c6aab`, 29 pages, 35 s). `pages-3` was not run. One reader, sure and doubted: S 10 (limit 3, all doubted), N 5 (1), T 3 (1), X 2 (1), A 1 (0, doubted), and nothing under B to H and W. No night is written out twice any more. Two causes:

- *After a camp the walk begins at dusk* (pages 3, 25, 26, 27, 29: every N, T and X, and five of the S). A camp is always sixteen hours long (section 7), so a party that set out at half past five in the afternoon goes on at half past five each day. Given the true hours, the Narrator told them; the run before had hidden it behind a morning that the clock did not have.
- *Nothing says that the walk stopped* (pages 5, 6, 8, 20, 21, and 25 again). Code now tells the step in one sentence before the row's words: after how long, and whether for a person or a thing (`stoppedFor`).

**The join itself: three designs, compared on paper** (24 December, no GPU). Five rounds on these pages each mended one fault and found another, so the join is looked at and not its words. Two authors on one page make the seam, the repeats and the clock faults.

| | A. Code tells the whole page of a stop or a night | B. The stop is a page of its own | C. The join as it is |
|---|---|---|---|
| The player reads | One sentence on who set out, the road and the weather, the nights if any, then the encounter: about 80 words | A walk that ends nowhere, then a second page with the encounter | A paragraph of walking, then the encounter: about 125 words |
| Can still go wrong | It is plain, and its first sentence comes back. A name or a weather that does not fit the sentence | The facts: the Narrator had the encounter wrong on 4 of 22 pages in both blind sets (P6). The first page ends without a reason, and the second answers nothing that the player said. A stop is not in the state that the Resolver sees, so that must be built | Repeats, seams, and hours that the walk makes up |
| Code | Out: `walkNote`, the notes about nights, the hidden places, the two streams, the parts of `Telling` (about 100 lines). In: one sentence and an arrival (about 40) | Out: the same, and the 89 told lines. In: a stop in the state, and a second page in a turn | None goes |
| Model calls for the page's words | none | two pages, one with a Resolver | one |

*The readers.* Eleven journeys from `pages-tune-3` that meet a row of the road table with no night before it, each told as A and as C (the words of run tune6 with the new step before the encounter). One fresh reader, blind to which was which: A on 6 (4 clearly), C on 5 (1 clearly). A second read each series in order: C tires at page 3 or 4, A at 5 or 6; A clearly for ten journeys or more, after allowing for having read it first. The words that are not shared are about as alike in both (0.12 and 0.11 of the content words, over all pairs of pages). Both readers lack somebody of the party in A, and found two of its openings stiff. So its first sentence now names who set out ("In cold rain off the sea, Mira and Bram left Cliff Foot by the road to Gannet Light"); no reader has seen that yet.

**Recommended: A, with one author on every page.** Code tells each page with a stop from the road table, and each page with a night, an arrival or a threat after a night too. The Narrator tells the rest whole: a quiet day's journey, a threat or a change of weather on the same day; those passed their marks twice (P1 to P3, P5), and P4 once strictly.

*Marks, if A is chosen* (`pages-3`, unread; 31 pages by code, 17 by the Narrator; two blind readers, the same rule for a fault). They take the place of J1 to J4, P6, P7 and P8; P1 to P5 stay as they are, for the pages they fit.

| | Pages | Mark |
|---|---|---|
| A1 | the 31 by code | none contradicts itself, tells anything twice, or has a wrong night (X, T, N) |
| A2 | the 31 by code | none has a fact wrong (H), and all 22 encounters are understood (W) |
| A3 | the 31 by code | a plain seam (S) on at most one |
| A4 | the 17 by the Narrator | no fault in A, B, C, D or F; at most one in each of E, H, X and T |
| A5 | ten pages by code in a row, one fresh reader | does not tire before page 5, and would live with them for ten journeys |

A1 to A3 and A5 need no GPU: a fault there is a fault in the code or the table, mended before the 17 pages are run.

**A is built** (24 December, chosen by the coordinator). `JourneyStep.draft` gives a page that code has told, or a page and the Narrator's note. The walk's note, the two streams and the notes about nights are gone. The rule that keeps other places from the Narrator stays, against the table above: it also guards the pages that it still writes. The page's summary holds the encounter in the page's own words, so the Interpreter and the Resolver of the next turn read what the player read, and the state has the people; a test looks at every kind of row.

*A5, ten pages by code in a row from one story played by the map's button (`.run/probe348/chain.fsx`), one fresh reader each time.*

| | Tires at | Would live with them |
|---|---|---|
| First version: a sentence with the road, the places passed and the weather, then "there was somebody to stop for" | page 4: **failed** | no |
| Second: one short sentence (who, how far, which road, the hour if it is not day), then the encounter. The weather only when it is another than on the last journey | page 6 | yes with weeks between, no if read close together |

The second passes narrowly: something for Ryan to look at in play. The announcement had only served the join. The form is counted over the pages that code told, so no two in a row have the same one.

*A1 to A3, the 31 pages by code of `pages-3`.* Two blind readers, one after the other: no sure fault. Both doubted one page (dust behind a cart, in fog and drizzle), which counts, so **A1 was missed by one page** (the coordinator does not hold the landing for it); A2 and A3 had none. Mended: that row, two more that called their ground dry, a pie that was in a dish on the page and in a cloth in the table, and the pages that named nobody of the party. A third reader read the eight pages that this changed: no fault, none doubted.

*What all the readers say, and no mark counts:* the encounters are the lively part. The frame is plain, "The weather was ..." is flat, nobody of the party acts, and an arrival after nights shows nothing of the place.

*An arrival after nights shows the place* (the coordinator's wish after the readers): the first sentence of its description in the state ends the page, unless it holds a name that the players do not know. No reader has seen these yet.

*Nights on the road and events of the night (#338).* A night on a march is a long rest, but never through `Night.rest`: no event is told, nobody comes, and one that is ready waits. The journey's page alone tells that sleep. If the road stops the party and the player then camps there, that is a rest with a page of its own, which may tell an event; the journey goes on from the stop and tells only its own nights.

*A4: **failed**, by one page on each of two letters* (`20261224-115546-348-pages3`, build `abb672ad`, 24 s; `pages-3` is spent). Two blind readers, one after the other, 25 pages shuffled: the Narrator's 17 and the eight arrivals that show the place. Neither had a sure fault. What both doubted counts:

| Letter | Limit | Found | |
|---|---|---|---|
| A, B, C, D, F | 0 | 0 | |
| E, T | 1 | 0 | |
| H, facts | 1 | **2** | m5-189: the robbers' cloths are "to ward off the damp"; m4-114: foes "still some way off" stand "several yards" away |
| X, contradicts | 1 | **2** | n2-11: movement, but the wolf stands still; k2-2: a drizzle that is a downpour in the same sentence |

Three of the four are among the seven threats, one among the eight quiet journeys, none among the two of weather. The eight arrivals: no fault (one reader doubted the seam at "Three water mills in a row, ...", a sentence with no verb, on two pages).

**Code tells every threat** (the coordinator's decision, 24 December; A4 stays failed). Same-day threats have a page by code, as those after a night had: that the foes are a danger, that they are some way off, and that nothing has happened yet. Wolves, robbers and foes of the story's own (left at a roadside, shown by their own look) have three forms each (since #461: eight, eight and six, in `Tables/Journeys.fs`), taken in turn over the threats alone, so no two in a row are alike (test). The seam is a colon for every place's look, with a small first letter unless it is a name. The Narrator tells only quiet walks of one day and a change of weather on the first day.

**Who goes with the party (#483, 24 December, no model).** The map's button moved only the party, and the page did not say who stayed. Now:

| Who | Goes? | How code knows | What the page says |
|---|---|---|---|
| A companion | yes | is of the party | is named with the heroes |
| Somebody the party has the job of bringing | yes, to each stop and to the end | here, not a foe, and an open quest says to escort, bring, take, walk, guide or lead them, by name (`Escorted.along`), unless they are held, cannot act or were told to wait. The same on a short walk and in a flight (30 Dec). It is over when the party is at the place the quest leads to | they came along |
| Anybody else at a roadside | no | neither of these | they stayed |
| Anybody else at another place | no | the same | they stayed, only if the last page or the players' lines since they came name them: a town is full of people |

The sentence is code's and the first on the page (`Journeys.stayed`, `cameAlong`), also above a page of the Narrator's, whose prompt is the same as before. A foe, or somebody the players cannot see, is not mentioned.

*Why no other mark.* In 1,491 saved stories (`spikes/along-483/count.fsx`), of 695 people outside the party who were there when it moved, 5 moved with it; the three of them that were read were running away. So "they moved together" proves nothing. None of 80 different quests names somebody to bring (`quests.fsx`), so the job is rare today. "We will walk you to the ford" is not enough: only the page knows if they said yes, and a wrong guess drags a stranger along. Then they stay, and the page says so.

A quest may call a person by the last word of their name ("the weaver" for the Cheerful Weaver), if nobody else here has it. Told again by this build (`retold.fsx`), 9 of the 36 journeys of `20261224-143024-451-roads` begin with the sentence.

*Not checked:* the Narrator is not told who stayed, so its own text could still walk them along. Reading that needs a run.

*Not covered:* an ordinary page that moves the party (typed words, or a way too short for a journey) still leaves such a person to the Resolver.

**Journeys read close together (#461, 24 December, no model).** The wording now lives in `data/Tables/Journeys.fs`, not in `JourneyStep`: lists of whole sentences, picked in turn, each true whatever the state is. The road table has 92 more rows that a page can tell (87 before, 179 now).

*The reading.* Twelve pages that code tells, in a row, from one story played on by the map's button (`spikes/journeys-461/chain.fsx`, brief `reader.md` beside it): two stories, two fresh blind readers each. The same seeds each time, so the same kinds of page in the same order. Scores from 1 (one page again and again) to 10 (each its own):

| | Four readers | "Twenty more?" |
|---|---|---|
| Before | 5, 5, 4, 4 | no, four times |
| First try: more ways to say the same frame | 6, 5, 5, 5 | one yes, three no |
| Second: no sum of hours, no word of where they set out, a small sight on a quiet journey | 6, 7, 6, 6 | three yes with a condition, one no |
| Third: each quiet page has a shape of its own | 6, 6, 7, 7 | yes four times, with a condition |

All sixteen liked the encounters and tired of the frame, so more words for the frame did little; less frame did more. The scores are of one model, from few readers: a direction, not a measure. After the last reading some sentences were mended (one more reader looked for faults in them and in every new row, and those were mended too), and the weather was moved to follow the place; no reader has scored those.

The third try did not move the scores from the second (25 and 26 of 40). In the first story both readers still tired at page 4.

*What the last readers still name.* The same two robbers with the same names and clothes on two pages (`Road.foes` names them); "not there yet, and it is late" when several stops come at dusk; quiet pages in a row, which are a night, a sight and an arrival in whatever order. The one-day quiet walk is the Narrator's and was not touched.

*Marks for the code's pages* (written before the reading): one fresh reader, nine threats of all kinds and the eight arrivals. No sure fault, at most one page doubted. **Passed** (24 December): no sure fault; one page doubted, the seam before "Patched leather, and a cloth over the lower face so that nobody could swear to it afterwards". Every threat was plainly a danger, some way off, with nothing done yet. What would tire: the threats all end on "nothing had happened yet", and "The weather was ..." is flat.

*The last set, `pages-4`* (frozen here, before any of its pages was written): 16 pages on four new maps, ten quiet walks and six changes of weather, one seed each. Two blind readers, one after the other. A fault that one is sure of, or that both doubt, counts. **Marks, as A4's: no fault in A, B, C, D or F; at most one in each of E, H, X and T.** Eval mode, through the queue. There is no further round: if it fails, it goes to Ryan as it is.

***Failed**, by one page on one letter* (`20261224-123640-348-pages4`, build `553c5472`, eval mode, 41 s; the set is spent). Neither of the two blind readers had a sure fault; both doubted the same two things, on one page of sixteen, r4-11, a change of weather:

| Letter | Limit | Found | |
|---|---|---|---|
| A, B, D, F | 0 | 0 | |
| C, a deed of the party | 0 | **1** | "Hilde and Pip pulled together under the shelter of a small outcrop to escape the deluge" |
| E, H, T | 1 | 0 | |
| X, contradicts | 1 | 1 | boots over a far-off door, seen through rain that blurs everything |

The ten quiet walks have no counted fault. The readers' tables are the same in every cell, and both are the same model, so the second reading adds little. No further round. Ryan, told of the failed mark: "Yes, put it in" (24 December).
A reader who has not seen the note or the marks gets `reader.md`, and answers for each page: does it end where it must; does it tell a deed, a word or a choice of the party's about what stopped them; is there a blow or a hurt; what happens, and whom do they meet, that is not in what was decided; which
places does it name that are not there; does it say that something waits at the place in the news. Code looks for the hidden place's name and the roadside's.

**Results, part 1.** Tuning round 1 (24 December, `20261224-000924-348-tune1`, build `9ea3bf9a`, one repeat): L1 22 of 24, L2, L3 and L4 with no miss, G1 11 of 12. **G2 failed: 2 of 12 were sent off**, both mixed acts, with 94% or more
of the odds on the place, so a stricter limit would not help. NONE said only "none of these", and the mixed act was one clause among six.

Round 2 (24 December, `20261224-015043-348-tune2`, build `51555d9e`, three repeats) gave the mixed act an answer word of its own, LATER. L1 to L4 as before, G2 with no miss. **G1 failed: 5 of 12 plain journeys stayed at home on the
worst repeat.** The word took plain short moves too. Its odds were also not seen: they came back near 0 while up to 74% was missing, because the model writes it as "L" and "ATER" (read from its vocabulary, #417) and `Llm.parseOdds` leaves out a single
letter; so the places' shares were counted too high. The blind set was not run.

Round 3 (24 December, `20261224-035517-348-tune3`, build `fc2c02a8`, three repeats) put the first question back and asked `firstcheck` (YES or NO: do they do something else here before they leave?) after it, only when a place was sure; they
left only on a sure NO. L1 to L4 as before, and G2 with no miss: both mixed acts were found with 99% of the odds. **G1 failed by one line: 10 of 12 on every repeat, and 11 were needed.** One line was split between two places on the list; the
other went next door, and slipping away was read as an act. The answer words were checked first: every word but LATER held 99% of the odds or more, so nothing was lost there.

**Decision:** that was the last tuning round, so typed words go back to design. The map's button lands alone: section 13.2 is not built, and typed words go on as they do now. The code of the two questions is out again (it is in `fc2c02a8`);
the sets stay, and `going-blind.json` has not been run or read, so a new design can still use it. (24 December: a script for #484 searched all files under `evals/` for exact player lines, this one too; it printed nothing from it and nobody read it.) What rounds 1 to 3 say for that design: the place itself is read well, a separate question finds the mixed acts, and what is left is lines in real
doubt, where they stay and the page can ask.
