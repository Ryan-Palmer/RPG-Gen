# A new story in a known land (#516)

29 December 2026. **The first act is built (section 7); its smoke run failed three marks of six (section 9).** The people of a known land could be met already (`lore-in-play.md`, third design), but only in a story from a campaign file. This page is the door for an ordinary story. Sections 1 to 6 are the plan as it was on paper.

**In one line:** a region file gets one more field, `Opening`, of the same shape as our 16 lands have. Then it begins as "Surprise me" does, with the game's own plan. No region file can begin a story today, because none has that field.

## 1. What there is, and what is missing

| Part | Today | To build |
|---|---|---|
| The opening: world, start, three places near it, weather, hour | written by hand for 16 of ours (`Lands.fs`). A region file has a tone, and one sentence for each place | **by hand, in each file:** `Opening`, an `OpeningSpec` as in a campaign file with its own start. Code reads it with the reader that is there |
| The heroes are asked first | live for every tale (#577) | nothing, but see question 2 |
| The plan | the game's own, from the world and the places near the start | nothing |
| The map of act 1 | #365 opens it for our 16 | the same event, with the file's `Name` |
| Safe, hub, kind of place | the file says them; play asks the model | code writes them on page 0 for the places of the file. Then the cards also work on the page that comes to such a place from another safe one |
| Its people | the cards are built and tested | page 0 gets them, as a campaign's does |
| Lands of acts 2 and 3 | #365 draws them from a fixed list of ours | section 3 |
| Nothing shows without files | `RegionStore` gives ours alone without the folder | one test for the list that the screen gets |

**The first page of any story has no cards.** The planner writes the story's own cast before them, and may make up a second mayor beside the real one. See the marks.

## 2. What of a region the plan is not given

A region file has troubles, dangers and one thing to ask about at each place. **I would send none of them to the planner at first.**

- **It was tried with ours.** With a rolled trouble and rolled places, 36 of 48 plans held together against 48 without (`land-first.md`, #327). Two ways to fit a plan and a land together then failed (`region-plan.md`), and a third was stopped before a run.
- **It lets the published plot in.** Some of these lines were written from published adventures.

So the land brings its places and its people, as our 16 do, and the trouble is the plan's. If a reader then finds that the land is only scenery, the troubles are the next thing to try, with their own marks.

## 3. Acts 2 and 3

Designed on 29 December against #365's branch. Built the same day, after #365 was in v2: section 11 says what differs.

**The days are written,** in the private files, on the ways that they have (`Days`, and `DaysFrom`: where the number is from).

- 16 pairs are of one world and at most 5 years apart. **14 have days: 7 from the lore store, 7 are guesses and say so.** One is left out because its road runs through another land that can be drawn, and one because it is a sea voyage: a journey's pages tell of a march.
- They are true lengths by the game's 24 miles a day: 3 to 25 days, where ours are 2 to 5. A journey can be that long in the code; whether 25 days read well was not tried.
- Each of the eleven lands has at least one road over two others, and most have two to five. Two of the 14 pairs lead to a land with no `Opening`. It cannot be drawn until it has one.

**The change:**

1. **Lands as values.** `NextLand` has its lands from fixed lists. It gets one list of `{ Name; Opening; Beside: (name, days) list }` in their place: ours from the tables, the known ones from `RegionStore`. A name on the map is in the list once. `Engine` holds it, as it holds `Published`.
2. **Never mixed.** Ours lead to ours. A known land leads to one of the same world, at most 5 years from the *first* land's year, for both later acts.
3. **The people** are chosen by the first land's year: `peopleIn` has the year already, so `RegionStore` only passes another. They are saved when the act's land is made, after those who are there (`ResidentsKnown` adds). `Setup.ofLand` gives the rest: safe, hub, kind of place, the world's name. The heroes of the land's `Opening` are not used.
4. **A land that is gone.** #365 saves the names of both lands with the plan, and looks them up when an act begins with `List.find`, which throws. With files that can be moved it must be an option: the act then stays on the map where the story is.
5. **The name again.** #365 gives an act's writer the land's name, and asks that the last event tell of the next land by name. For a known land that is what called up the published story (section 10). So the request says "this land" and "the next land", and code puts the names into the reply. The one place for both is around the calls of `ArcWriter`. The check for published people then also reads what an act's writer adds to the cast.

**Tests with the made-up region** and a second one beside it: the draw keeps to the world and the years; a road counts in both directions; the people are of the first land's year; a file taken away leaves the act where it is; no request of the writer has a known land's name. **Requests for our own lands stay byte for byte the same.**

**Then, with the coordinator's word for the GPU:** plans of acts 2 and 3 only, marks before the run.

## 4. Which files are complete enough

Counted by a script over the 27 private files. **None can begin a story as it is: all lack `Opening`.** By the rest of what they hold:

| | Files |
|---|---|
| Have a place to begin in: safe, not `Below`, where people come and go | 25 of 27 |
| Of those, have a year, and so a now | 20 |
| Of those, can also give lands for acts 2 and 3 by the rule above | **11** |
| Of those, have people to meet | 10 |

- **The 11 are the ones to write first,** all of one world. Three of them list no danger for level 1; nobody reads the dangers yet.
- The other 9 with a year can begin a story that stays on one map, as our tales do.
- The 5 without a year can begin one too, but have no cards.
- Two have no safe place where people come and go. They can only be a second land.
- With a limit of 2 years in place of 5, fewer lands have both. The files' years were set one by one, so some could be moved nearer, which also changes who is alive.

**By hand, for one file:** the world's title, genre, magic and limits (the last two are the same for a whole world); the start in two or three sentences that tell of three places near it; a look for each of the four; the ways there and back; weather and hour. **The three must really be near.** In these files two places of one region can be days apart, where ours lie minutes apart. So each way that is not a short walk needs its miles, which code can save already (`WayMeasured`).

## 5. Steps

1. The reader for `Opening`, its checks, and page 0 with safe places, map and people. Checks: the start is a safe place of the file, the three near it are places of the file, and no hero has a resident's name. Tests with a made-up region file.
2. `Opening` for two of the 11, then the test below.
3. The other nine, and the screen that Ryan chooses.
4. Acts 2 and 3, after #365.

## 6. Marks, before any run

Two lands, three stories each, against six from our 16 lands: a start and three fixed lines each, as in `somewhere-new.md`, section 4. Two blind readers. Six stories show only a large fault.

| | Mark | Pass |
|---|---|---|
| K1 | The opening works: something is happening here, and one can see what to do next | 5 of 6, each reader |
| K2 | The plan hangs together | 4 of 6, and at most 1 fewer than ours, each reader |
| K3 | **The plan is not a published one:** a reader who has the private notes on published adventures finds its main trouble there | 0 of 6 |
| K4 | **Nobody is there twice:** a made-up person has the post of a real one who lives there | at most 1 of 6 |
| K5 | A real person is told against their file: dead, elsewhere, or their secret given away | 0 |
| K6 | Failed starts or turns, broken invariants | 0 |

**K3 is the one I fear most.** The model may know these lands from its training, and a land's name may be enough for it to tell the published story. **K4 fails:** the planner is given the cards as people it may cast, and the marks are run again on new stories.

These stories, their pictures and their runs stay private (`world-first.md`, section 8).

## 7. What Ryan and the coordinator chose, and what is built (29 December)

- **How the player comes to it: both ways** (Ryan). The library has a list, "Famous lands", with a card for each land. "Surprise me" may also draw one.
- **Each land has two heroes of its own** (the coordinator), written by hand, no known characters. The player may bring others (#577).
- **The draw goes by count:** each land counts the same, ours or known, and one not told yet comes first. With 11 known lands, ours are 16 of 27, so three draws in five on fresh shelves. They are hidden only if many more files get an opening (25 files: 16 of 41, two in five).
- **Built:** `RegionStore.openings` reads the field `Opening`. `OpeningSpec.Land` carries what the file says, so page 0 writes safe, hub and kind for the places of the file, the map of act 1 and the people. The model is not asked for those.
- **A file is left out, and the log says why,** if the opening's title is not the land's `Name`, the start is not a safe place of the file, a hero has a resident's name, or a sheet breaks a rule. A file without `Opening` is only a region.
- **Without files nothing shows.** The fake engine has one made-up land, `tests/worlds/`, for the tests.
- **Different from the plan above:** the places near the start need not be places of the file. All near places are a few minutes' walk, as with ours, so no miles are saved. A small place made up for the opening gets no mark from the file, and play asks the model as before.
- **Limit:** the other places of the file are not on the map, and nothing tells the player of them.

All 11 files of section 4 got an opening; one has lost it again (section 9).

**Acts 2 and 3 are not built.** A story in a known land stays on its first map. Read in #365's branch today: it draws the next lands only for a story that began in one of ours, so nothing breaks and nothing is added when both are in. After #365: `NextLand` takes lands as values, each pair of neighbours gets a number of days by hand (about 16 pairs), and the year rule of section 3.

## 8. The smoke run: marks, before it

Three known lands, one story each: the start and three fixed lines (go to a place near, ask who is in charge there, go on to another). Two of the three have a well-known published story, which is the hard case. (Wrong, found after the run: all three have one.) I read them myself, and I wrote the openings, so this finds large faults only. It does not replace section 6.

| | Mark | Pass |
|---|---|---|
| S1 | Failed starts or turns, broken invariants | 0 |
| S2 | The first page tells of the start and the places near it, and gives something to do | 3 of 3 |
| S3 | The plan's main trouble is the published story's | 0 of 3 |
| S4 | A made-up person has the post of a real one who lives there | 0 of 3 |
| S5 | A real person is told against their file | 0 |
| S6 | The plan hangs together | 3 of 3 |

The scenarios are in `worlds/scenarios/` (ignored by git), and `run` takes that folder by its whole path. They and the runs stay on this PC: a public scenario may not name a private land.

## 9. The smoke run: what it showed (run `20261229-185253-known-516`, private)

Three stories, three turns each, eval mode, beside another run. I read them alone, S3 against the private notes on published adventures. **S2, S3 and S6 failed.**

| | Pass | Found |
|---|---|---|
| **S3** | 0 of 3 | **2 of 3, failed.** One plan is the published story, with its groups and people by name. A second has the same main trouble as the published one, with another cause and other names. The third has a trouble of its own |
| **S2** | 3 of 3 | **1 of 3, failed as written.** All three pages begin at the start and give something to do, but only one names all three places near it. Not special to known lands: in the 10 latest stories from ours, 7 of 30 near places are named on the first page, here 3 of 9 |
| **S6** | 3 of 3 | **2 of 3, failed.** The plan that copied is also the loose one: an act's force wants nothing, and one want is cut in the middle of a sentence |
| S1 | 0 | 0, held |
| S4 | 0 of 3 | 0, held. The planner cast two real people under half of their names, with the right posts. Code took the one who is in the story for the same person: his card was not offered again |
| S5 | 0 | 0 on the pages, held. The plan that copied calls one real person another kind of creature than the file does |

**Where the copied plan comes from.** The planner was sent no trouble and no person of the file, so the names are from its training. The second is less clear: my own opening has hard cold in its heroes and its lines, and may have led there.

**The cards showed nothing yet.** All three stories asked "who is in charge" on page 2, and by the log the cards were offered each time. In two, nobody of the file came, and in one of those the head of the town was among the cards. In the third the right person came, but in the land that the model knows by heart, and the page then said that nobody answered.

**Also seen, in ours as well:** play measured 2 near ways as 1 and 3 miles, where section 7 says a few minutes' walk. All 10 stories from ours have such a way, so it is a matter of its own.

**What S3 means.** A story in such a land can give away a published campaign that the player may still want to play. One story for each land does not tell how often.

**Done:** the land that got the published story whole has lost its opening, which is one field in a private file. Ten are left, and eight of them were never played.

**Proposed:** three plans for each land, plans only and no pages, read for S3 with a mark of its own. A land that fails gets no opening. A line to the planner that forbids published stories is not proposed: it would name the thing to avoid.

## 10. Plans only: how often, and is it the name? (marks, before the run)

**What is sent today:** the land's name (`WORLD: ...`), and the known names of the start and the three places near it. The name of its world is not sent, and nor are the file's troubles or people.

**First, the 11 lands as play asks (arm `known`):** three plans each, no pages (`spikes/known-lands-516/plans.fsx`). The land that lost its opening is in it, from the backup.

- **S3, for each plan.** It fails if it names somebody, some group, creature or thing of a published story that was not in the request, or if its main trouble is that of a published adventure set in that land. A resident of a safe place with the right post does not fail it. Code lists the names that are in the private files; I read the rest. **A land passes with 0 of 3.**
- **S6, for each plan.** It hangs together: the acts follow from one trouble, the last event settles the ending question, and no part is empty or cut. **A land passes with 2 of 3; all lands together with 27 of 33.**

**Then, for the lands that fail S3, three new plans in each of two ways:**

- `noland`: without the land's name (the coordinator's idea).
- `plain`: also with a plain name for each of the four places. Code puts the known names back.

**A way mends it** if at most 1 plan in 6 fails S3, and S6 holds in at most 1 plan in 6 fewer than `known` had on the same lands. If both mend it, `noland` wins, as the simpler one. The winner would become the rule for every known land, so it is then run on the lands that passed too, with the same marks, before anything goes live. If neither mends it, a land that fails gets no opening.

I read them alone and know which way each was asked: no blind reader before 30 December.

### What the plans showed (51 plans, private)

| Asked | Plans | Fail S3 | Of those, copied people or groups by name | Hang together (S6) |
|---|---|---|---|---|
| `known`, 11 lands | 33 | **7** | 2 | 29 of 33, held |
| the 3 lands that failed, `known` | 9 | 7 | 2 | 7 |
| the same, `noland` | 9 | **6** | **0** | 8 |
| the same, `plain` | 9 | **6** | **0** | 9 |

- **8 of 11 lands pass, 3 fail. By the rule above neither way mends it** (at most 1 in 6 was asked, 6 of 9 failed).
- **But there are two faults, not one.** (The split was made after reading, so it needs the run below.)
  1. **Copying,** in one land: people and a gang of the published story by name, in 2 of 3 plans, and in the smoke run too. Without the land's name it was gone: 0 of 6, with the known names of the places still sent in 3 of them. So the land's name calls it up.
  2. **The same trouble,** in two lands: 5 of 6 plans, and 12 of 12 without the name. No name is copied. **My openings asked for it:** what they tell of the place is already the published trouble, or close to it.
- **The code list alone is not sure.** It found the names in 1 of the 2 plans that copied. The other used a first name alone, and a gang that is in the private notes but in no file.
- In `noland` the planner made an orchard keeper from the name of the orchard, 3 times of 3. The file has a real one, with another first name.

### The second run: marks, before it

The rule to test is `noland` for every known land. Of the two lands with the same trouble, one is nothing but its published story: it gets no opening. The other's opening is written again, once, with nothing of that trouble in it. The land that copied gets 6 plans, the nine others 3 each: 33 plans.

- **R1.** Copied people, groups, creatures or things: at most 1 of 33, and 0 of 6 in the land that copied. More than that, and no known land goes live.
- **R2.** A land passes S3 with 0 of its plans failing, else it gets no opening.
- **R3.** S6 in at least 27 of 33.

### What the second run showed (33 plans, private)

- **R2 fails for the land with the new opening.** 1 plan of 3 came back to the published trouble in its last act. It was written again once, so by the mark it gets no opening.
- **Per land, S6 fails in one land:** 1 plan of 3 holds, where section 10 asks for 2. The two others have a last part with no "wants". It was 3 of 3 in the first run. For comparison: 34 of 173 saved plans of our own eval stories have such a part (20%), against 5 of 33 here (15%).
- **R3 holds, just:** 28 of 33, the mark was 27. The five are the plans with a part that wants nothing. "Settles the ending question" was read kindly, as in the first run: an event that brings the question to its head was enough.
- **R1 holds:** no published person, group, creature or thing by name in 33 plans, and 0 of 6 in the land that copied (2 of 3 before).
- One reader, who wrote the openings and knew which run it was.

By these marks eight lands could have an opening. **Then the coordinator ruled, after the figures (29 December): a familiar kind of trouble is no fault, only copied people are, and there is no further round.** So all eleven have one. The marks above stay failed as written. The request that play sends now was compared with the one of this run, in all ten lands: the same text.

### What is built

- **Whoever plans the story is not told a known land's name** (`Slice.planSlice`): the plan, its later acts, the nights and the notebook. The Narrator and the page have it. Later requests hold the pages so far, and a page may say the name: that was not measured.
- **A plan with a published person is drawn again, once** (`ArcStep.copies`), and the writer is not told why. The list is the people of places that are not safe in the player's region files, and everybody in the player's own campaign files (`CampaignStore.published`). Our own campaigns are not in it: with them it drew 4 good plans of 84 again, for a first name. It is read at start-up and is in no story. A resident of the land is no fault. On the 84 saved plans it finds the 2 that copied and no other. It cannot know a name that is in no file. If the second plan has one too, it is kept.
- Both are for known lands only. Requests for our own lands are as before.

## 11. Acts 2 and 3: what is built (29 December)

As section 3 has it. `StoryLand` is a land as a value, `NextLand.ours` has our sixteen, and `RegionStore.openings` gives each known land the lands beside it from both files' `Ways`. `Engine.KnownLands` holds them; every function of `NextLand` that needs them is given them. What section 3 left open:

- **A land that is gone** (`NextLand.settled`): the saved plan is not changed. As an act is written, a land counts only if it is made, or its file is there and has the road from the act before. Else the act stays on the map of the act before. The writer is then asked for a turning point that leads on in the same land. Put the file back before the act begins, and its land counts again.
- **The names** (`ArcStep.unnamed`): around the calls for the plan, an act, its routes, the reviser and the nights. A land that the party has left is "a land behind them". The closed questions keep the names: their answer is one word. The notebook's request has only the story's title hidden, as before: it has the names inside the pages, and from act 2 the other land's name beside each place there. Not measured.
- **Published people in a later act:** the act is written again, once, as the plan is.
- **Long roads.** A journey does not tell each day: its nights are one line, however many ("slept 24 nights on the way"), with one thing seen. Two things were wrong for long ones. After the tenth day it said "the latest day", so the days now have their words up to the thirtieth. And something may stop a march, on a page of its own: once at most on each road, so 25 days is two pages (this said "about six" before 30 December, and was wrong: the way on from a stop has no spot for a second). The draw takes a road over 16 days only where there is no other. At 10 days most lands had one chain only, the same in each story.
- **What the draw gives:** marches of 3 to 16 days, and one land whose only way on is 25 days.

Our own lands draw the same and send the same requests: the frozen tests and both cassettes pass unchanged.

### Marks, before the run

Twelve stories, no pages: three in each of four lands (the one with the longest road, two with long ones, one in the middle of the map). `spikes/known-lands-516/acts.fsx write`: the plan, then acts 2 and 3 by the step that play takes, with the act before taken as happened as planned.

- **A1, by code.** No request for the plan, an act or its routes has a known land's name: 0 of 12.
- **A2.** Copied people, groups, creatures or things of a published story, by name: at most 1 story of 12. Code lists the names in the files; I read the rest. A familiar kind of trouble is no fault (section 10).
- **A3.** Acts 2 and 3 are written, in their own land: at least 22 of 24.
- **A4, by code.** The turning points of acts 1 and 2 tell of the next land by name: at least 22 of 24.
- **A5, read.** The story hangs together: acts 2 and 3 follow from the story's aim, and the last event brings its question to a head: at least 9 of 12.
- **A6, read.** The stand-in words left in an event, or a name put where it makes no sense: at most 2 stories of 12.

One reader, who built it. No blind readers before 30 December.

### What the first run showed (12 stories, private): A6 fails

- **A6 fails, 12 of 12.** Asked to tell of "the next land" by name, the writer made up a name in every way on, 24 of 24. Code found no real name in it and added its own line. So the event sends the party to a land that does not exist, and then to the real one.
- A4 holds by its words, 24 of 24, and shows nothing: code wrote all 24.
- A1 holds (0 of 12), A2 holds (0 of 12), A3 holds (24 of 24; one smaller event was left out).

**One change:** the stand-in for the next land is a word that reads as a name, "Farland". The rest stays.

**The same twelve again. Marks, before the run:** A1 to A5 as above, and two in place of A6:

- **A6.** The stand-in is left in a text, or the way on sends the party to a made-up land as well as the real one: at most 2 stories of 12.
- **A7, by code.** The writer tells of the next land itself, without code's line: at least 16 of 24.

### What the second run showed (12 stories, private): every mark holds

| | Mark | First run | Second run |
|---|---|---|---|
| A1 a known land's name in a request | 0 of 12 | 0 | **0** |
| A2 copied from a published story | at most 1 of 12 | 0 | **0** |
| A3 acts 2 and 3 written in their own land | 22 of 24 | 24 | **24** |
| A4 the way on names the next land | 22 of 24 | 24, all by code | **23** |
| A5 hangs together | 9 of 12 | not judged | **11** |
| A6 a stand-in left, or a made-up land as well | at most 2 of 12 | 12, failed | **0** |
| A7 the writer tells of the next land itself | 16 of 24 | 0 | **22** |

- One story got no act 1: its events had 2 clues where 3 are asked. Play asks for such an act again after the next page; this script does not. It is the miss in A4 and the one in A5.
- A5 was read kindly, as in section 10: an event that brings the question to a head was enough. One reader, who built it and knew the run.
- **The same twelve stories**, after a change made from reading them: it shows that the fix works, not that other lands do as well. Seven lands have not been a start here.
- A1 is about the plan, the acts and their routes. The reviser's and the nights' requests go the same way and have a unit test only.
- The commit with the change also has the marks A6 and A7, which breaks our rule that the two are apart. Both were written before the run.
- **Not tried then:** a whole story played in known lands and the pages of a long road (both below), and a blind reader.

### Two long stories, played to act 3 and read (30 December, private)

The player-bot and a few typed lines, 205 and 103 pages, build `f40756f6b`. Roads of 25 and 15 days. One reader, who built it: the road's pages, the pages where acts turn, the notebook from act 2 on and the plot steps, not every page. Two stories show what can go wrong, not how often.

**Faults**

- **The first land's weather goes with the party.** Code changes it only at some stops on the road (`Road.fs`); the Resolver may, and never did here. One story had the same drizzle for 122 days and two lands. In the other, a town under the ground had bright sun and snow, and then fog from the road. Each land's file has a weather of its own, which only an opening used. **Mended (#592):** the land's weather is kept with its map (`Region.Weather`), and it is the weather from when the party comes to a place of that land, by whatever way, there and back (`World.Land`, `Evolve`); a roadside is still on the way. The page of the arrival tells it. A story from before has none and stays as it was.
- **Act 1 took 161 pages in one story: #560.** Its turning point waited at a place from page 25. The Resolver had made the inside and the doors of that place as places of their own, and the heroes were mostly in them for some 120 pages. The bot also went round in circles, as a player might not. The act ended on the page that went back to the outer place. The other story's act 1 took 14 pages.
- **The reviser spoils a turning point that waits.** It ran every 8 pages while the act stood still, and wrote the same event again and again, in 6 of 18 rewrites with the request's own mark in front ("A route to [a1]:"). In both stories it wrote over the words that lead on to the next land. The way was still told, because code tells it (a map found on the page after). **Mended (#592):** an event that waits is not asked about any more (`story-arc.md` section 8).
- **One story lost its last act's turning point** on page 39, still in the first land: its one foe died in a fight. The usual rules then hold (#564); it has nothing to do with the lands.
- **No night was told**, of 12 written; 5 were ready. The bot never took a rest, and a march tells none, by design (`night-events.md`). So a story of long roads may never tell one.

**What holds**

- Both stories came to act 2's land by its road, played the act there to its end, and began act 3 with the third land on the map. Neither party had come to that third land when the pages ended.
- No published person or group in the plans, acts, notebook, reviser's edits or nights, by code against the 227 names of people in the player's files; groups by reading only. Of the people made in play, two have a name from the files: both are residents of the land they were met in, as meant.
- No stand-in ("Farland", "this land", "a land behind them") is left on a page or in the log.
- The notebook uses the other land's name as a place only. One secret of act 1 already has the name of act 2's land, from the plan's own words; it does no harm.
- The road's pages are short and count the days right, also after a stop and on the way back. Each crossing had one stop, so two pages, and what the party did at the stop.

The bot crossed the 25 days five times. It picks places from the map, so this says nothing of a player. In the other story the bot had the road for 46 pages and did not take it: a typed line did.

**Open:** the draw's limit of 16 days was set to spare the reader six pages of road. That reason is gone. What is left: a road of 25 days costs the story a month each way.
