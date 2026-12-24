# World first: make the world, then weave the story through it (#327)

23 December 2026. Design, offline counts and one run (section 9); nothing is built in the app. The idea is Ryan's: places and
terrain first, then people with pasts, then items, and only then a story woven around them, "a fractal of detail, from
macro to micro".

## 1. In short

- **The sameness is real, and the names are not from our scenarios.** "Vane" is in the cast of 43% of 644 saved plans, over
  three worlds. None of the three worlds names him.
- **Code should roll the parts, and the model should put them into words.** What we leave to the model comes back the same. The
  evidence that rolled parts give new *plots* is only a hint so far (section 3), so it is tested first.
- **Recommendation: two steps.**
  1. **A short roll** in today's one call: the threat, the stake, whose plan it is, and six people with names, pronouns and
     trades. No extra wait and little code. It can fix the names and #323 on its own.
  2. **The layers,** Ryan's idea in full: places, people, things and the ties between them, made before the story. It must beat step 1.
- **Wait at the start:** about 18 s today; the same with step 1; about 24 s with step 2, by estimate. If #288 removes the beats,
  step 2 takes about 16 s.
- **First experiment (run 1, 23 December): the short roll makes different stories, but it did not pass.** Plans that are the same story fell from 63% to 1%, and both
  readers would rather play them. But fewer hang together: 36 of 48, against 43 today; 42 was the mark. One round of tuning (24 December) gave
  37 of 48, but on another LM Studio engine than the plans it was judged beside, so it is no evidence. The short roll stops: the roll with places took its place, as it left the story with few places to visit.
- **The roll with places (24 December) fails too** (section 14). One new design was put on paper (section 15), and a check that it needed failed its test (section 16). **#327 stops there, on 24 December.** What stays: the tables with their settings, #365's region, and the finding that today's plans of one world are nearly all one story.
- **Also proposed:** a character library in local files (section 8). It is worth building whatever the experiment says.

## 2. How alike the plans are

Counted by `spikes/world-first-327/plans.fsx` and `sameness.fsx`. The saved runs hold 738 distinct plans; 644 are first books of our
three sample worlds. The rest are sequels, one brief, and 51 replays with no world in the file.

**The measure for names.** Take two plans at random. How often do they share a name word that the plan was not given? A word
that plans often write in lower case ("captain") is no name. "Captain" itself slips through, as plans nearly always write it
with a capital; so the people column for The Drowned Bell is a little high.

| World | Plans | Two plans share a person's name word | A place's name word | Most common |
|---|---|---|---|---|
| The Drowned Bell | 245 | 91% (76 to 100) | 51% (30 to 76) | Vane 95%, Silas 27%, "Gilded" 71% |
| The Silver Compass | 233 | 36% (23 to 52) | 6% (2 to 12) | Silas 39%, Kaelen 34%, Elias 19%, Vane 18% |
| Under Greyhollow | 166 | 9% (3 to 18) | 95% (86 to 100) | "Hall" 90%, "Deep" 69% |
| Two plans of different worlds | | 12% | 4% | |

In brackets is the noise: the range that holds 95% of random groups of 24 plans. So a test with 24 plans can see a fall from 91%
to 40%, but not one from 36% to 25%.

- **Not from the scenario:** Vane, Silas, Kaelen, "Gilded". The words a plan was given are left out of every count.
- **From the scenario:** Saint Orla's Steps, the Customs House and the Fish Market are in most Bell plans, because the start place
  names them. They are the same world, so that is right.
- **Naming people in a brief helps, but not enough.** With the players' own people in the cast, Vane still came into 6 of 17 plans
  (`20261222-023828-222-arcs`).

**The plots.** I read 48 plans, 16 a world (one reader, not blind). Nearly all of a world's plans are one story:

| World | The one story |
|---|---|
| The Drowned Bell | The stolen bell uncovers a conspiracy that uses relics against the city |
| The Silver Compass | A search for a missing man, or a debt, leads to smugglers with old charms and a tide |
| Under Greyhollow | Restore the runes before the dead take the mountain |

**Part of this we ask for.** The spine's request says "Tie at least one act to a party member's concept". Ysolde's concept is
"sent to recover a stolen chapel bell". The magic line of Greyhollow says that the dead walk where runes are broken. So the goal comes from the
world, and it should stay. What should change is who is behind it, why, where, and who else is in the way.

**Men.** 967 of 1,566 people have no word that tells. Of the 577 with words for one sex only, 512 are men (89%). This is a word count of
name, role and wants, so it is rough. It agrees with #323.

### A measure that is hard to game

| Part | How | How it could be gamed | What stops that |
|---|---|---|---|
| Plot | A fresh reader sorts one world's plans into groups that are the same story: the same threat, cause or question under other words. The score is the share of pairs that land together; its noise is in section 9. **Every invented name is masked** ("Person 1", "Place 2") | New names on the old story | The mask |
| Names | The table above | Random syllables: once code picks names it is nearly free | It is a check that the roll works, never proof of a better story |
| People | Share of women, men and others, and of trades that repeat | The same: code sets it | The same |
| Sense | A fresh reader: does the plan hang together, and does it suit this world? | A dull, safe plan | It is always read beside the plot measure |

**A word count cannot stand in for the reader.** On #223's 124 pairs with readers' verdicts, shared plot words rank a retold story
above a new one 76% of the time, where a coin gives 50% (`judged.fsx`). The three wordings of a model question tried in #223 had 74 to 83%.

**The reader is noisy too.** In #223's step 1 the winning request had 21 of 24, but 14 if every close call went the other way. So
two readers judge.

## 3. Where variety comes from

**What #223's picks did** (`20261222-065418-223-step1`: six finished books, 24 plans each):

| | Today's request | With code's picks |
|---|---|---|
| Plans that are not their own first book again, by a fresh reader | 6 of 24 | **21 of 24** |
| Shared plot words, two plans of one world | 13.7% | 7.2% |
| Two plans of one world share a person's name word | 56% | 76% |
| Two plans of one world share a place's name word | 51% | 73% |
| Vane; Silas; a place called Oakhaven | 17%; 46%; 0 | 46%; 54%; 33% |

**This is a hint, not proof:**

- It asked whether a sequel repeats its *first book*, not whether two plans of one world are alike. The shared plot words come nearer to our
  question, and they fell by half.
- It changed three things at once: a short request, the picks and a new place. #223 says that it cannot tell which of them did it.
- When it was built, the gate gave 9 new stories of 12, and 10 were needed. Ryan accepted that.
- **The names did not get better, and may have got worse.** There are 8 plans a world, so the rise may be noise. Nobody rolled the names.

**The roll.** Seeded by the story, so a fork and a replay get the same world. Tables of kinds, never of finished sentences about our samples:

| Table | Examples |
|---|---|
| Kinds of place, with terrain, safe, hub and the trades found there | ferry landing, bathhouse, quarry, mushroom farm |
| One odd thing about a place | two families share it and do not speak |
| Want | to be forgiven by *someone*; to keep *a place* from being sold |
| Secret | took *a thing* and hid it at *a place*; is paid to watch *someone* |
| Nature of a thing | a ledger with a page cut out; a map with one false road |
| Threat and stake | `Sequel.threats` and `Sequel.stakes`, as they are |

Wants and secrets **point at other rolled parts**. That is what makes it a world and not a list: a secret joins a person, a thing and
a place.

**Does it make sense?** I rolled three worlds with small sample tables (`roll.fsx`) and read them. One person from seed 2:

> Alro (she), gnome innkeeper at the inn. Wants to be rid of Elra without harm. Secret: caused the trouble at the quarry.

- **Good:** most people make a small story at once, and the ties cross.
- **Bad:** a lighthouse in pine hills, a beehive wood on a shingle shore and an underground lake in a gorge (3 of 18 places); two places in the open where
  "nobody will use the back door"; two of three rolled parents of another people than their child. So terrain and the odd thing must belong to the
  kind of place, and a parent needs a rule.
- **Too few rows, and the sameness only moves.** With these tables two worlds share 4 of 6 places, 5 of 7 wants and 6 of 7 secrets. To share
  fewer than one, a world needs about 40 kinds of place and 50 each of wants and secrets that suit it. Over all the tags that is **well over 100 rows of places**.
  This is the largest cost of the layers, and it is work by hand.

**To suit the player's world,** each row carries tags (city, coast, farm, mountain, underground, wild). One closed question at the
start picks the tags that this world has, and one of about eight sound families for names. Code then rolls only from rows that fit. The
world's own limits ("no gods", "the dead stay dead") are in the wording call too.

### Names

- **People: code makes the whole name.** Two parts from a sound family. One family of 35 by 38 parts gives 1,330 names, and two
  worlds of 7 people then share one 3.6% of the time (`names.fsx`), against 9 to 91% today. Samples: Quilsten, Hadwen, Jorla, Tamfred. Some are poor
  (Issten), so a person should strike out bad parts once.
- **Places: the model writes the name** from the kind, the terrain and the odd thing. Code refuses a word used in the player's
  last 20 books, or a stock one (Oakhaven, Gilded). #223 already does this for one place (`Sequel.unheard`). After two refusals code
  names it after a person: "Hadwen's Quarry".
- A name the player or the brief gave is never touched.

## 4. The layers

| Layer | Code rolls | The model writes | It may see | Calls | Time |
|---|---|---|---|---|---|
| 0. Fit | nothing | closed: the world's tags, the sound family | the world, the brief | 1 small | about 1 s |
| 1. Places | 6 beside the start for act 1: kind, terrain, odd thing, safe, hub, ways between them | name, one line each | layer 0 | | |
| 2. People | 7: name, pronouns, people, age, trade, home, want, secret | one line of past each | the places | 1 for layers 1 to 3 | about 5 s |
| 3. Things | 3: nature, type, worth, where | name, one line of history each | places and people | | |
| 4. Ties | all of them: they are the wants and secrets | nothing | | 0 | 0 |
| 5. Story | threat, stake, whose plan it is | the spine, as today but with no cast to write | everything above | 1, as today | about 4 s |
| 6. Events | | #288's event writer | the world's ids | #288 | #288 |

**Why one call for layers 1 to 3?** The order Ryan asked for is in the roll: code rolls places, then people who live in them, then
things they hold. Each rolled layer already knows the one before. So the wording needs no call for each layer. If the readers find
the parts do not fit each other, splitting the call is the first thing to try, at about 3 s a call.

**How many places?** #288 needs 9 to 12 in a book that can hold an event, and more that hold none. So code rolls about 14 at the start,
as kinds, with the ways between them. The start's neighbours, act 1's critical place, the place where the party believes it is and the next nearest (6 to 7 in all) are put into words before page 0. The other 8 are
worded in one call behind page 0, since the map shows a name as soon as the party is next to it. From then on the map is fixed. A place that a book cannot end without has two ways to it. (The sample roll leaves some places with one.)

**The measured start** (`start.fsx`, page 0 of saved stories):

| | Play mode, 16 starts | Eval mode, 328 starts |
|---|---|---|
| Before the first page, all | 18.4 s (95%: 26.8) | 30.7 s (51.6) |
| Of it, the plan: usually 4 writer calls and their checks | 17.5 s | 28.9 s |
| One writer call | 3.9 s | 7.2 s |
| The page's own words | 0.9 s | 1.6 s |

**With this:** about 6 s more, so **about 24 s**. This is an estimate from the size of the answers; run 2 measures it. Two
things take time off it:

- #288 removes beats and routes. They are two of today's calls, about 8 s. The start is then about 16 s, before what its events cost.
- Layers 0 to 4 do not need the heroes. They can run while the player makes their party. That is a later step.

## 5. The fractal: big first, small when near

| Fixed before page 0 | Filled in when the party first comes near |
|---|---|
| Each place: kind, name, one line, safe, hub, ways between places | Its rooms (2 to 4), its look, what it smells and sounds like |
| Each person: name, pronouns, people, age, trade, home, want, secret | Their look (the look step does this now, #243) and one habit |
| Each thing: name, type, worth, where it is | Its look |
| The ties, the threat, whose plan it is | Two more locals and one small find, rolled from the same tables |

- **A secret has a field of its own** (from #444, 24 December). What a person hides is an optional field on the person, never "hides that ..." in
  Concept. The storyteller's slice shows the Concept of everybody the arc did not make, and 8 of 380 pages held such a secret (`spikes/told-secrets/count.fsx`).
  The storyteller never sees the field; the Resolver does. Old stories have none: missing reads as None. It is built with the layer that rolls secrets,
  with its own small check. The roll of section 14 rolls no secrets, so it does not need the field.
- **Near** means one way from the party. It runs after a page, behind the picture, as the chronicle does. So there is no wait.
- **The seed is the story's and the place's.** What is in the mill does not depend on when the party gets there.
- **Late detail may add. It never changes, moves or removes what is fixed.** Code checks this: the late call has no way to name a
  fixed part but as a thing to join to.
- The late call sees its own place, those who live there, and one line for each neighbour. It does not see the plan. So it cannot give it
  away, and a slow explorer finds more world and not more plot.
- Places nobody goes to cost nothing after page 0.

**Contradictions that remain:** the page may still invent a mill that is not ours. #288 counted look-alikes at 43 of 891 visits. The
`Within` link (section 6) covers a room; a second mill in the same town is not covered.

## 6. Fit with what exists

**One data shape, agreed with #288** (`player-paced.md` section 9):

- The world is **real from page 0**: `LocationCreated`, `CharacterCreated`, `ItemCreated`, links. A sequel's page 0 does this now.
  No new record type for a world.
- An event of #288 names a location id and entity ids. #327 writes no events, clocks, beats or acts.
- One new kind of link, `Within` (a place in a place), for rooms made later. Whoever builds first adds it.
- Late detail never touches what an event names, never moves a person or thing away from the event's place, and never says
  that an event exists.

| Feature | How it fits |
|---|---|
| The player's premise and brief (#222) | First, always. The brief's people and places are put in before the roll, which only fills the seats left. With a main quest from the player no threat is rolled |
| Cast and links (#226) | Rolled ties become link records where a kind exists (`Serves`, `ParentOf`, `HostileTo`). The rest are kept as a kind with the ids it names ("hid", the thing, the place) beside the words, so code can read them |
| Companions (#224) | Nothing new: a rolled person can be asked to join. A want and a secret give them something to be asked about |
| Side jobs (#272) | They will no longer be drafted plots. A job is a reason to go somewhere and meet somebody, made of the world's own things: bring this to X, fetch that from Y, get into place Z and learn of event K. So wants, secrets and places with a history are worth more than before. Code reads a job from a **want** (its kind and ids) with no model call. A **secret** is never offered as a job; it may be the twist, or what is found out. A job never moves or uses up a person or thing that an event names. #272 writes the design |
| Trade screen (#328) | Proposed there on 23 December, and it fits: a rolled thing gets its price from code (`Item.Worth`; treasure keeps its own worth), at most half the page limit. A trader's rolled thing is for sale only if code marks it so, never one that a secret or an event names. A trade in the table may name a kind of shop |
| Set pieces (#275) | Unchanged: an event may hold one |
| The Places map (#37) | The whole map is fixed; it starts under a shroud. See below |
| Sequels (#223) | The same roll makes the new place's region. `Sequel.Picks` stays for threat, stake and thread |
| What the players may know | People, things and far places are hidden until a page names them; a place also shows by the shroud's rule. Page 0 lists it in `SecretsCarried`, as a sequel does. The only code that takes that event to mean "a sequel" is the DM screen's, which would hide the names as we want; its line "secrets of the earlier book" needs other words |

**The layers need #288 first.** Today's arc offers only cast that is *not* in the world yet (`StoryArc.due`), and a turning point waits until every
person it needs is with the party (`StoryArc.nextTurn`). With everybody real from page 0, at homes of their own, today's story would be harder to
reach, which is the wrong way for an explorer. #288's first step (its option D) lifts that wait.

### The map and its shroud

Ryan, 23 December: the map "should start off shrouded apart from the places adjoining where you are, then become uncovered as you explore. It could be
fixed ahead of time though". Growing past its edge "risks becoming unfocussed regarding the arc".

**One rule in code.** A place is on the map when one of these is true:

1. The party has been there, or a way that they can see leads to it from a place they have been.
2. A page has named it, as today. This covers places that people tell them about.
3. It is where the party **believes** it needs to go (#288 keeps the belief). It has its name and a goal mark from the act's first page.

A hidden way uncovers nothing until it is found, as now (`PlayersView.unfound`).

**A place not yet visited shows its name and no more:** not its description, and not where else its roads go. Else the map would give away the next ring. A road
is drawn when the party has stood at one end of it. Only the believed place gets a mark. The map never hints that any other place holds an event.

```
 page 1                              after going to the Quarry

  . . . . . . . . . . . . . .        . . . . . . . . . . . . . .
  . . . . . . .  (!) . . . .         . . . . . . .  (!) . . . .
  . . . . . .  Bell Tower  .         . . . . . .  Bell Tower  .
  . . . . . . . . . . . . . .        . . . . . . . . . . . . . .
  .  o Quarry . . . . . . . .        .  @ Quarry - - o Kiln . . .
  .   \ . . . . . . . . . . .        .   \ . . . . . . . . . . .
  .    @ Ferry - - o Inn . . .       .    * Ferry - - o Inn . . .
  . . . . . . . . . . . . . .        . . . . . . . . . . . . . .

  @ here   * visited   o seen, not visited   (!) where they think they must go   . shroud
```

The Kiln has a road on to the Bell Tower. The players see it when they reach the Kiln.

**The mark is a belief, and it may be wrong.** Ryan, 23 December: "We might know what we think we are doing and where we think we need to go, but it might not be
that way once we discover it." So:

- The believed place is a real place on the map. When it is not the true one, **something there leads on:** #288's lead event, each of whose outcomes tells the true belief. It is built from a
  person or a thing there whose secret points to the true place.
  The rolled ties are made of just this ("hid *a thing* at *a place*"). Code checks that such a tie exists, and makes one if not. An empty place would be a trick on the player.
- **Nothing that the players can see tells the two cases apart.** The server sends the mark, and never whether it is true. The true place shows like any other: by being next to the party, or
  by being named. The journal, Ask the DM and the suggestions are given the belief only. Places get their names before the story is written, so a name cannot tell either. The DM screen shows
  the truth only behind its spoiler toggle.
- **The mark moves when a page tells the party better,** never before. #288 owns the belief, how it is stored and when it changes; the map only draws it.
- They may come upon the true place first, by exploring or on the way to the mark. It works there and then: the page shows its threshold, the player chooses to go in, and the belief catches up.

**"We go to the Bell Tower" always works,** though the way is not uncovered. Code takes the shortest way over the whole map, in miles. The page takes them to the first place on it
that they have not visited, and passes quickly through those they have. It works for any place that the map shows. So the goal can always be reached, and the way there is explored.

The journal also says which way the path to the believed place starts (#288).

**Agreed with #288** (`player-paced.md` section 5):

- An act has a belief (a goal and a place), which may be right, partly right or wrong. When it is wrong, the believed place holds a lead event, and an outcome moves the mark.
  So an act needs two places from this map, the believed and the true one, each with two ways and no missable event waiting. The belief is a record of its own (`Goal`, `Place`),
  apart from the critical event, and the players' view reads only that.
- For acts 2 and 3, #288 picks the critical place from this map when the act begins. So **every place that could be picked has two ways to it,** and one of them at least
  uses no hidden way. The ways are rolled to that rule.
- The pick of the true place is never a place where a missable event still waits, and one that the party has not visited is preferred.
- If only the short roll is built, there is no fixed map, and #288 makes the place itself.

**Off the map.** Within a region it never grows (a long story may have more regions: see below). Code gives the model one closed choice, and the page tells the result as something found, never as a refusal:

| The player | What happens | The page |
|---|---|---|
| Looks for something near ("is there a hut in these woods?") | A small place `Within` this one: a hut, a cave, a shrine. It has no event of the arc. The trades, wants and finds of the tables may fill it | The hut, and who or what is in it |
| Sets off with no goal ("we walk north until dark") | They arrive at a place on the map: the nearest not visited, else the nearest | A real journey, then a place they know of or a new one seen from an odd side: "By dusk the track drops to a quarry" |
| Sets off for a place beyond the map ("to the capital") | The first leg is a place on the map, as above. Someone there can say how far the rest is | The same. **The capital is what the next book is for:** a sequel already starts about a week's travel away (#223) |

The limit: a player who says "north" three times will see that the land comes round. That is the price of a book that ends. The choice is asked only when the
words name no place on the map, and it has not been tested.

A small place is listed on the card of the place it is in, and is not drawn on the map. So the map stays readable, and 14 dots are its most (more only with the brief's own places).

**The ways have a length (#348, travel).** Code rolls two facts for each way and logs them once, after the places are made (`WayMeasured`):

- **Miles**, a whole number: mostly 2 to 12, and a few of 15 to 25, which is a day. Inside a town the ways are 1 mile or less: a walk, on which nothing happens.
  From #347 (24 December): 3 miles or less is a short walk with no journey page; 4 or more gets one. So a few rolled ways are walks, which is fine.
- **Land**, Open or Rough. It follows from the terrain of the two places; Rough when either is rough. Rough doubles the time.
- No danger is rolled for a way. #348 reads it from its ends: whether they are judged safe, and whether a hostile creature lives there. The roll judges each place safe or not, and hub or
  not. It has no foes yet; an unsafe place could be given one from a table.
- The map's layout comes from the ways and not from the miles, so a long road may be drawn short. If the map gives a length, it is in words, and only for a road that is drawn.

**A long story: a region for each act.** Ryan, 23 December: "Depending on the size of the story, we could emulate bg3 in a map per act?" This is the way past the size
limit. #340's trial of the layout is clean up to 14 places and bad at 30. The first version stays at one region.

- Each region is a roll of its own, of about 14 places, with its own map and shroud. A story of one region is the same thing done once, so it needs no other code path.
- The next region may be rolled only when its act is near, from what the story has become: who lives, who is owed, what the party believes. The threat and
  whose plan it is stay as they were. People of the first region may turn up in it.
- It is made behind a page, before the party can leave, so there is no wait. The guess is 6 s, as for the first one.
- #288 would then pick the act's true and believed places from the new region, not from the first map.
- **Open:** can the party go back? In an explorer's story it should be able to, unless the story has closed the way in plain sight. Then events that wait in the old
  region go on waiting. #288 has not been asked.

**What the Places ribbon needs** (`panels.ts`, `StoryView.fs`; about 60 to 80 lines, by reading the code):

- **Fixed positions.** Today the browser lays the map out in rings round where the party *is*, so it all moves at each step. With a shroud, a place must stay where it
  was first seen. Code lays out the whole map once, round the start.
- **The server sends only what is uncovered,** each with its position. The browser must never hold the names under the shroud, or a look at the page's data shows them.
  The browser's own ring layout (`rings`, about 20 lines) then goes.
- **The rule in one function in Core,** used by the map, by Ask the DM and by the suggestions, which read the same list of places today. The Resolver goes on seeing the whole map.
- **The drawing:** a paper-coloured fog with soft holes round what is uncovered; the goal mark; the description left off a card until the place is visited.
- Stories made before this have no fixed map. They get the same rule and layout over the places they have, so there is no switch.

**A cost:** the Resolver's view lists every other place and who is there. Six more places are roughly 300 tokens a page, and the
Resolver may bring in a far person too soon. If it does, the view should list only the places near the party.

### Items cannot be a cheat

- **Code sets the type, the worth and where it is. The model writes a name and one line of history.** It is never asked for a type, a price or a power.
- The type is plain gear, an SRD weapon or armour by its key, or treasure with a worth from the table.
- A treasure is worth at most half of what one page may give at the party's level (`PageLimit`: 100 gp at levels 1 to 4). So the page
  that hands it over is not refused, and it is no fortune.
- **`PageLimit` counts coin and treasure only, so plate armour would slip past it.** The table for a rolled weapon or shield therefore holds only plain ones, by a
  fixed list of SRD keys: nothing heavier than a chain shirt.
- No item has an effect beyond its SRD line. Core has no magic items now, and this adds none.
- **The risk is the line of history:** "a blade that killed a god" invites "I use its power". The no-magic question and the legality question stand
  against that today, but were not tested with such a line. Before play: a few lines of that kind in the exploit set.

### What it replaces

About **260 lines** exist only because the cast is words until a page makes it real: casting and binding by name (`Arc.fs`, about 150) and
making entries one by one (`ArcStep.fs`, about 110). The three arc files are 3,239 lines.

- They can go only when the **later acts' new cast** and side quests are made real at once too. Until then most of them stay.
- Old stories must still replay, so the event cases stay.
- New code, by guess: about 100 lines for the short roll; for the layers about 400 more of tables and 350 of roll, call, schema and checks. **So the layers
  add more than they remove.** The saving is in #288.

## 7. People's variety (#323)

- Code rolls the pronouns with the name: she 4, he 4, they 1. **The shares are Ryan's.**
- The roll does not look at the trade, so a smith is as likely to be a woman as an innkeeper.
- The pronouns go where #311 puts them. Someone the player described keeps what was said.
- People, age and trade are rolled too. Most are human (6 of 14 in the sample table) unless the world says otherwise.
- **People the page invents in play** are the other half of #323, and this does not fix them. A later step: the page's note holds two or three
  spare people (name, pronouns, trade) to use when it needs someone new.

## 8. A character library, and famous faces

Ryan's ideas: a library where the player designs, saves and loads characters, who may then turn up in any world; and known D&D characters
in it, such as Volo, Drizzt, Elminster, Minsc and Boo, great mentors, and the companions of Baldur's Gate 3 (Lae'zel, Astarion, Gale,
Shadowheart, Karlach).

**One library does both.** It is one JSON file for each character, in a local folder that git ignores, beside the stories.

| Part | What |
|---|---|
| Who gets in | Made in a form; saved from a story ("keep this person"), hero or not; or put in the folder as a file |
| What it holds | What the new-story form sends for a hero now (`Creation.PcChoice`: name, class, abilities, looks). For someone met in the world also pronouns, one line on who they are, how they talk, and the tags of worlds they suit |
| Use as a hero | Load into the new-story form. The class rules check it, as for any hero |
| Use as a person in the world | "Put them in this story" (certain), or "they may turn up" (rolled) |

**How one turns up**

- **Rolled: at most one in a book, and not in every book.** Code rolls whether, who, and as what: a mentor, a guide, a rival, a customer, someone in
  trouble. They take one of the seats for people, at a hub, and can be missed like any other.
- **Only if they suit the world:** the tags, then one closed yes-or-no question with the world's limits. A NO means that they stay away. They are never changed to fit. Someone
  the player puts in by hand is not asked about.
- **The story never hangs on them.** They own no front and the ending does not need them, so they may be ignored, robbed or killed.
- **The file is a master copy.** A story takes a copy at page 0. What happens to them there stays there.
- **They may be asked to join** by the rules of #224, at the party's level. The look and pronouns are fixed, so that pictures and pages agree.
- **No cheat:** level, gear and coin come from the rules for a new character, never from the file.
- How well Gemma knows any of the famous ones, or keeps their way of talking, is not tested.

**The famous names stay out of the repo.** They belong to Wizards of the Coast. What was read on 23 December (not legal advice):

- The free rules licence does not cover them: the SRD's page leaves the Forgotten Realms out.
- The Fan Content Policy allows free, unofficial work with characters, **but not in other games, free or not**. This app may well be one.
- So the repo gets the feature and none of these files. Ryan's folder can be filled with them once, locally. Stories, pictures and eval runs with them are not
  published either.

It needs nothing from the roll or the layers: "load a hero" and "put them in this story" work without them. So it has a ticket of its own, #330 (Ryan said yes on 23 December).

## 9. The smallest experiment

A spike (`.fsx`) that calls the real client. No app code changes. Two runs; the second happens only if the first passes.

| Arm | What | Calls |
|---|---|---|
| H | Today's spine | 1 |
| S | The short roll, put into today's spine request: threat, stake, whose plan it is, six people (name, pronouns, trade). No places, wants or secrets | 1 |
| L | The layers: fit, the wording call, then the spine over that world | 3 |

**The same in every arm:** the line that ties an act to a party member's concept, and all of the rest of today's request. Where a concept holds a quest (the
stolen bell), the rolled threat is told as what stands in its way, and never replaces it.

**Worlds:** six, all **without a main quest from the player**. A quest makes a world's plans one story on purpose, so such worlds could not show a fall. They are the three samples
and three new ones by a fresh author. The brief is tested apart: 6 plans of S from the typed briefs, for mark 3 only.
**Plans:** 8 of each world in each arm. Worlds, tables, prompts and seeds are committed before the run.

**Readers:** two fresh ones, no GPU, not told that there are arms.

- *Task 1:* a world's 16 plans, shuffled, invented names masked: sort them into groups that are the same story under other words.
- *Task 2:* each plan alone, with its world: does it hang together? Does it suit the world and the party? A plan passes if both readers pass it.
- *Task 3:* 48 pairs, one of each arm: which would you rather play?

**Run 1: S against H**

| # | Mark | Pass |
|---|---|---|
| 1 | Pairs of plans of one world that are the same story (mean of the readers) | S at least 20 points below H |
| 2 | Hangs together | at least 42 of 48 in S, and at most 3 fewer than H |
| 3 | Suits the world and the party; with a brief, keeps what the player asked for | at least 44 of 48, and 6 of 6 |
| 4 | Rather play S than H | at least 31 of 48 for each reader (a coin does that 3% of the time) |
| 5 | The rolled people are in the plan under their exact names | at least 42 of 48 |
| 6 | Two plans of one world share a person's name word | at most 10% in S |

How they are counted (`marks1.fsx`, fixed before the run): mark 1 is the share for each world, then the mean of the six. In mark 5 the owner of the plan is
in the cast and every person in the cast is one that code rolled. Each arm has the app's one retry; where both tries fail there is no plan, which fails marks 2 to 5
and is left out of marks 1 and 6. With a brief, the threat, the stake and the owner are not rolled, since the player's quest has set them.

The first line that fits is what happens:

1. Mark 1 fails: **stop.** A roll does not make new stories. Names and pronouns may still be rolled for their own sake (marks 5 and 6).
2. Mark 2, 3, 5 or 6 fails: one round of tuning on other worlds, then once more on new ones. A second failure stops it.
3. Only mark 4 fails: the plans are different but not better. Ryan reads ten pairs and decides.
4. All pass: build S. Then run 2.

**How strong is mark 1?** By simulation (`power.fsx`; a world's usual story is told by 85% of H's plans, and a reader is wrong 1 time in 10): with 8 plans a world,
no change at all passes 6% of the time, a true fall of 31 points passes 82%, and one of 43 points 98%. A small gain of 17 points passes only 41%. So the run finds a
large effect and can miss a small one. With 4 plans a world it would be too weak.

**Run 1, result** (`20261223-185618-327-run1`; eval mode; 102 plans, all usable; 26 minutes, not 15)

| # | Mark | H | S | Pass at | |
|---|---|---|---|---|---|
| 1 | Same story, mean of the readers | 63% | 1% | 20 points lower | **met** (62 points) |
| 2 | Hangs together, both readers | 43 of 48 | 36 of 48 | 42, and 3 fewer than H at most | **not met** |
| 3 | Suits | 46 of 48 | 47 of 48 | 44 | **met** |
| 3 | Keeps what was asked | | 6 of 6 | 6 | **met** |
| 4 | Rather play S (reader 1, reader 2) | | 36, 35 of 48 | 31 | **met** |
| 5 | Exact names | | 46 of 48 | 42 | **met** |
| 6 | Shares a person's name word | 50% | 1.8% | 10% | **met** |

So line 2 of the list holds. A plan took 16.2 s against 15.2 s in this run.

**Why do 12 of S's plans not hang together?** Read by hand and counted after the run, so this is a clue and not a proof:

- **Each act gets a villain of its own.** The roll settles the owner of act 1's danger only. The model then hands acts 2 and 3 to other people on the list, and each brings a
  trouble that has nothing to do with the first: a trapper's debts, an apothecary's false relic, a map maker's plan. Where three people own the three acts, 6 of S's 11 plans fail;
  with one or two, 6 of 37. In H three owners do no such harm (2 of 15), since the model made those people for the story.
- **The list is copied whole.** The request says "each one the story needs", and nearly all six are put in every plan. 57% of S's named people are in no act; 11% of H's.
  This is as common in the plans that passed, so it is untidy but not the cause.

**What this result does not say.** Both readers are the same model. They agreed on 92 of 96 plans and 47 of 48 pairs, so count them as little more than one reader. The rolled trades are in
the text, so a reader could tell that one kind of plan is different, though not told of arms. Eight plans of a world got eight different threats on purpose: the 1% is what the table does while its rows last.

**The tuning round and the final test** (approved by the coordinator on 23 December; written before either run)

*The change:* one fact in the roll, no new rule for the model. The rolled owner owns the front of **all three acts**. The second person on the list helps them or
stands in their way; code draws which. Threats, stakes, names, pronouns and trades are those of run 1. With a brief nothing changes, as no owner is rolled there.

*Tuning* (`run1.fsx tune`): S alone on run 1's six worlds, 48 plans, about 13 minutes. They are judged beside run 1's own H plans and briefs, so all the marks can be counted. The same marks must be met.
If one is not, the short roll stops there: that is the second failure.

*Final* (`run1.fsx final`): H and S on six new worlds by a fresh author (`worlds2.json`), and S on the briefs, 102 plans, about 26 minutes. The same marks. If one fails, the short roll stops.

*Readers:* two fresh ones with run 1's instructions; the marks are counted from them. Since run 1's two agreed too much, a **third, of another model,** reads three of the six worlds in each round (24 plans of each
arm). It is reported and does not count. If it turns the order of the arms round on mark 2 or 4, that is said beside the result, and Ryan reads those pairs.

*Also reported, not marks:* how often the model keeps the owner in all three acts, and ten pairs read as a slow explorer would: are the rolled plans more fun, or only more different?

**Tuning, result: mark 2 is not met again** (`20261224-002334-327-tune`, 24 December; eval mode; 48 plans, all usable; judged beside run 1's H)

| # | Mark | H | S, run 1 | S, tuned | Pass at | |
|---|---|---|---|---|---|---|
| 1 | Same story | 62% | 1% | 2% | 20 points lower | **met** |
| 2 | Hangs together, both readers | 40 of 48 | 36 | 37 | 42, and 3 fewer than H at most | **not met** (the first half) |
| 3 | Suits | 45 of 48 | 47 | 44 | 44 | **met**, with none to spare |
| 3 | Keeps what was asked (run 1's plans, judged again) | | 6 of 6 | 6 of 6 | 6 | **met** |
| 4 | Rather play S (reader 1, reader 2) | | 36, 35 | 33, 32 | 31 | **met**, just |
| 5 | Exact names | | 46 | 47 | 42 | **met** |
| 6 | Shares a person's name word | 50% | 1.8% | 1.8% | 10% | **met** |

By the rule written before the run, the short roll stops here as it is, and the final test is not run.

- **The change did nothing that can be measured.** 36 to 37 is noise: H's plans are the very same ones as in run 1, and new readers moved them from 43 to 40.
- **The cause given after run 1 was wrong.** One owner for all acts does not help. Of tuned plans with one owner in all, 6 of 25 fail; with three, 1 of 6. The model kept the rolled owner in all three acts in only 18 of 48
  plans, but those 18 fail as often as the rest (3 of 18; one act kept, 2 of 12).
- **H does not reach 42 with these readers either** (40). So the fixed number asks more than today's method gives. That was seen only after the run, so the mark is not changed here.
- One doubt: LM Studio's runtime was 2.89.0 for H and 2.90.0 for the tuned S.
  So this second failure is no evidence either way (coordinator's rule, 24 December). The first stands: run 1 made both arms on 2.89.0.

- **The third reader, of another model,** read three of the worlds (the first, third and fifth) and turns nothing round: rather S in 17 of 24 pairs (the first two: 19 and 19). On hanging together it sees no gap at all: 21 of 24 in both arms (the first two: 18 and 20 for S, 20 and 20 for H).

**What the failed plans look like.** In 5 of S's 11 the rolled *stake* is named and then never used: a child in the ending question who is in no act, a mother and child in a story of licences, a bond between two people nobody meets. H's 8 fail in
another way: a vague threat for each act. This too was read after the run, and the last such reading was wrong.

**The rolled people push the places out.** A plan of H names 2.1 places besides the start; a plan of S 0.5, and 26 of 48 name none. In run 1 it was the same (0.7). S has 6 people for H's 1.9. No mark looked at this.

**Ten pairs read as a slow explorer would** (every fifth pair; by the author of this note, who knew which was which, so an opinion only). I would rather play the rolled plan in 7 of 10.

- *More fun, not only different:* somebody is behind the trouble, and it is an odd somebody with a reason. A cook lets a fungus spread, to have a reason to hoard the food. A shepherd wants the dead to mind his flock. A clock maker baits a beast with clockwork, and a trapper
  breaks his machines. One can talk to these people, take a side, or be wrong about them. H's trouble is mostly a rot, a tide or a shadow.
- *Less fun:* there is nowhere to go. Two of H's three wins are for their places: a flooded cellar and a counting house, a tavern and a town. The third just holds together better. And many of the six rolled people do nothing: a fletcher who wants to sell arrows.
- So for this player the rolled plans are better in people and worse in places. The full world gives places by its own roll; the short roll alone takes them away.

**Run 2: L against S** (never run; section 14 takes its place) (S's plans are used again if its request has not changed). The tables of the layers are written before it, not before run 1.

- Marks 2, 3, 5 and 6 for L, as above. Mark 1: L at most 10 points *above* S.
- Mark 4: rather play L than S, at least 31 of 48 for each reader.
- Time: 8 starts of L in play mode, middle one at most 14 s to the end of the spine.
- All pass: build the layers. Any fails: keep S. #288's events then use places made when they are drafted, as that note already allows.

**GPU:** run 1 about 15 minutes, run 2 about 15 to 20 with the timed starts. Estimates, from 7 s a spine in eval mode.

**What it cannot show:** whether a page uses the world well, whether detail made later is any good, or whether Ryan likes it more. It reads plans, not play. If places are worth
having for exploring alone, run 2 cannot see that. Then it is Ryan's call after playing #288.

## 10. The order of work

1. Run 1: done, mark 2 not met (its tuning crossed a change of engine and is no evidence). The short roll stops. The roll with places (section 14): run on 24 December, it fails too, and so do names alone. Section 15 stays on paper: its check failed (section 16), and the rolled plan stops.
2. The character library, at any time.
3. #288's first step (option D). It needs nothing from here, and the layers need it.
4. The tables, then run 2. If it passes: the layers, real on page 0, with `Within`.
5. Detail when near. Things in people's hands.
6. Delete the binding, when later acts and side quests are real at once too.

## 11. What Ryan must decide

1. **Run the first experiment?** About 15 GPU minutes. The names, trades and three new worlds are written first.
2. **The full world:** may it wait until the short roll is proven? It needs well over 100 hand-written rows, and #288's first step.
3. **The wait,** if the layers come: is about 24 s before page 1 all right, until #288 brings it down?
4. **She, he and they:** 4, 4 and 1 of 9?
5. **The character library:** approved, #330. Still open: how often may someone from it turn up unasked, one book in four?
6. ~~**The map**~~ Answered on 23 December: fixed ahead of time, under a shroud (section 6). It needs the full world (choice 2). The shroud's rule and the steady layout can be built
   without it, over the places that a story has.

## 12. What I am least sure of

- That a plan written over rolled parts is better, and not only different. A model that writes its own villain may write a tighter plot.
- That rolled wants are more than decoration. If the spine ignores them, the world is a list of strangers.
- That sameness in our samples is sameness for Ryan. We play three worlds hundreds of times; Ryan plays each world once. Two plans of
  different worlds share a person's name word 12% of the time. The plots of different worlds were not compared.
- The times in section 4 for the new calls.

## 13. Read against by a fresh agent

One fresh agent read the draft and reran the scripts; the tables held. It changed the note in these ways: the experiment (half its worlds
had a set quest, 4 plans a world were too few, and one build rule could not be scored); the cheap rival, now tried first; #223's result, now
called a hint; plate armour and the page limit; the need for #288 first; and the true size of the tables. It did not check the 260 lines or the words for men.

## 14. The roll with places

24 December. The short roll stops (section 9). This is the first of Ryan's layers with real tables (#364), written before any run. It is a spike (`run2.fsx`): no app code changes.

**Why the short roll lost its places.** The app's plan holds at most 8 cast entries (`Schema.arcSpine`). Six rolled people were copied whole, so about one entry was left for a place. That fits the counts; it was found by reading the code after the runs.

### What is rolled

| | From | How many |
|---|---|---|
| Places, each with something to see and to ask about | #364's places that suit the world's settings | 7 of the region's 14: the start's neighbours and the next nearest |
| People, one at each of the first five places | names of one sound for each world; pronouns 4 she, 4 he, 1 they; a trade of that place | 5 |
| The trouble, and what drives the one behind it | #364's threats; the model picks the one of three that suits the world | 1 |

No stake is rolled, and since the smoke run no small wants either (below). The stake: in 5 of the 11 tuned plans that failed, the rolled stake was named and never used.

One call puts it into the world's words (each place's own name, two sentences, the trade) and picks the trouble. Then today's plan is asked for over it: each act's turning point is at one of these places, and the cast takes
only what the story needs. The world's settings (coast, farm ...) are labelled by hand here (`settings.fsx`). In the app that is one closed question, which is **not tested by this run**.

**Seven and not fourteen**, since fewer rows of the table come back: two plans of one world share 0.6 to 1.4 of 7 places by simulation (`overlap.fsx`, all 12 worlds), and 2.5 to 5.6 of 14.

**The limits of the test.** It is one region for the whole book. With a map for each act (#365) the later acts' places are rolled later, and that is not tested. Nor are the ways between places, which no plan reads.

### The region's type, agreed with #365

`RegionOpened of Region`, with `Region = { Name: string; Places: Set<LocationId> }`. #365 builds it (branch `claude/map-acts-365`, not in v2 yet); #327 writes it.

- **Where it starts:** the place the party arrives at. **What leads on:** the roll picks it when the next region opens and the long road is made: a place near a clear edge of its sheet. Neither is stored.
- **No number:** a region's number is its place in `World.Regions`.
- **Which places adjoin:** their exits; miles and land from `WayMeasured`. The long road is an ordinary way with miles.
- **Kind of place:** `KindJudged(place, kind)`, as with `PlaceJudged` and `HubJudged` (in v2 after #349). Land stays on the ways, as `Terrain`.
- **Spots:** the roll writes them in `MapDrawn`, on the first sheet number not in use, without the roads (the map bends those). A spot is good when its room is within the frame and touches no kept room and no other place's room (`Layout.room`, `frame`, `kept`, `touch`). At least one place goes near an edge with nothing between, for the road that leads on.
- **Order of writing:** the places, their ways and miles, the spots, `RegionOpened` last. The first region is written too, at page 0. All of it is on one page: places written a page earlier are drawn on the old map for good. So the 7 places worded behind the first page are made, with their spots, at page 0 too; only their words come later.
- **Its name** comes from the call that words the places. The spike asks for it already; no plan reads it.
- **Not before the merge:** the map hides what nobody has seen (built on `claude/map-acts-365` from `bba09d85`, not in v2 yet). No hidden spots are written in play until it is in v2. *It is in v2 since 24 December (`491947e3`); this branch takes it when something is built.* From the map session: a new place needs an id that the story does not have; `KindJudged` may be written for a hidden place.

### The run

| Arm | What | Calls |
|---|---|---|
| H | today's plan | 1 |
| P | the roll with places | 2 |
| N | today's plan with five names and their pronouns on offer, and nothing else rolled | 1 |

N asks if names and pronouns can go into the app alone. Runs 1 and 2 cannot say: names were always sent with a threat and an owner, their list pushed the places out, and pronouns were not saved, so nobody has counted them.

- **Smoke first:** P and N once on each of run 1's six worlds (12 plans). Read for plain faults only; one repair is allowed, and it is written here. To look for: wants that need a neighbour or family who lives elsewhere, wants copied into the cast and never used, a trade that does not fit the pronoun, and pronouns counted right by the scorer. The time of the run is given again from the smoke's seconds.
- **What the smoke run showed (24 December, `20261224-035845-327-places-smoke`):** 12 of 12 plans; P 16.4 s, of it 4.2 for the words, N 11.5. Names exact but for one N plan, which joined two of its names. **The repair:** each person came with a small want from #364's wants. Plans copied them into the cast and mostly did nothing with them (in 3 of 6: a jam pan, a blue shell, a statue), as with the stake of the short roll. They are out of the plan's request; a want belongs in play, when the party meets the person (#272's jobs).
  *Left as it is:* some place lines are mood rather than a thing to see ("it smells of kerosene and loneliness"), which mark 7a will count; one P plan made two places of its own; and one N plan calls a band a Person, which mark 5 counts as a wrong name, though N may name its own bands.
- **The run:** 8 plans in each arm on each of the six worlds of `worlds2.json`, which no run has used, and P on the six typed briefs: 150 plans. It is run once. No tuning on these worlds after it.
- **Readers:** two fresh ones with run 1's words, on H and P mixed and masked. New for them: every place of both arms in one shuffled list, each with "is there a reason to go there: something to see, to find out, to do, or somebody to meet? yes or no".
  Two others read H and N for "hangs together" alone. A reader of another model reads three of the worlds; reported, not counted.

### The marks

| # | Mark | Pass |
|---|---|---|
| 1 | Same story, mean of the readers | P at least 20 points below H |
| 2 | Hangs together, both readers | P at most 3 plans fewer than H, same run |
| 3 | Suits the world and party, both readers; keeps what a brief asked | P at most 3 plans fewer than H; 6 of 6 |
| 4 | Rather play P than H | at least 31 of 48 for each reader |
| 5 | Rolled people under their exact names, with the one behind the trouble; and with their pronouns | at least 42 of 48 plans; at least 95% of the people |
| 6 | Two plans of one world share a person's name word | at most 10% |
| 7a | Places with a reason to go there, both readers | at least 5 a plan |
| 7b | Places besides the start that the story itself uses | no fewer than H's mean (2.1 in run 1) |

**Where the 3 comes from.** The same 48 plans of H were read twice, by two pairs of readers. 5 of the 48 verdicts changed (4 down, 1 up). Noise of that size moves the gap between two arms by about 2.2 plans (one standard deviation), so 3 is
about what readers alone do in 9 runs of 10. The plans themselves vary too. With both counted by simulation: an arm just as good as H fails mark 2 in 15% of runs; one that is truly 5 plans worse passes in 37%, 7 worse in 18%, 10 worse in 7%. So the mark finds a large loss, not a small one.
*Said openly:* the tuned short roll was exactly 3 below H and would have met this mark. It failed the old one, and stays failed.

**7a is the easy one.** The call that words a place is asked for something odd about it, so 7a can hardly fail; it is a check on the tables and the wording. 7b, the places that the story uses, is the mark that the short roll failed.

**Order of reading.** A reader gets the list of places only after their answers on the plans are saved, since the style of P's places could give its plans away.

**N on its own:** mark 5 (names 42 of 48, pronouns 95%), mark 6, hangs together at most 3 plans fewer than H, and at most 0.3 places a plan fewer than H.

### What happens then

1. Mark 1 or 7 fails: **stop.** The roll does not do what it is for.
2. Mark 2, 3, 5 or 6 fails: P is not built as it is. No second try on these worlds.
3. Only mark 4 fails: Ryan reads ten pairs and decides.
4. All pass: the region goes into Core with #365's type, and the settings question gets its own small test.
5. N by itself: all its marks pass, and names with pronouns go in alone, for #323's arc half. One fails: they do not.

**Time:** eval mode, in the normal queue. A plan took 12 s in the last run and 15 s in run 1; the new call is guessed at 8 to 10 s. Smoke 4 to 5 minutes; the run 40 to 50. *From the smoke's seconds:* about 35, in four jobs of 8 to 10.

### The result (24 December, `20261224-183022-327-places-gate`)

150 of 150 plans, all four parts on LM Studio's engine 2.90.0. **P fails marks 2, 3, 4 and 5: it is not built as it is, and there is no second try on these six worlds. N fails two of its marks: names do not go in alone.** Nothing of P or N goes in.

| # | Mark | H | P | Pass at | |
|---|---|---|---|---|---|
| 1 | Same story, both readers alike | 96% | 0% | 20 points lower | met |
| 2 | Hangs together, both readers | 48 | 36 | 45 | **failed** |
| 3 | Suits; keeps what a brief asked | 48 | 42; 6 of 6 | 45; 6 of 6 | **failed**; met |
| 4 | Rather play P than H | | 26 and 29 of 48 | 31 each | **failed** |
| 5 | Exact names; pronouns | | 31 of 48; 107 of 107 | 42; 95% | **failed**; met |
| 6 | Shared name word | 38% | 0.6% | 10% | met |
| 7a | Places with a reason to go, a plan | 0.7 (59% of its places) | 5.9 (84%) | 5 | met |
| 7b | Places the story uses, a plan | 1.2 | 3.0 | H's | met |

**N:** exact names 38 of 48 (42 needed: **failed**); 0.31 places a plan fewer than H (44 against 59 in 48 plans; 0.3 allowed: **failed**); pronouns 101 of 101, shared words 2.4%, hangs together 43 against H's 44: met.

- **Mark 1 needs care.** The spike deals each world its threats without repeats, so its 8 plans never had the same trouble. The 0% shows that the plan follows the roll. It does not show how often two rolls in play would be alike.
- **A fault in mark 5, for the next set:** a band listed as a person ("The Azure Syndicate") counts as a wrong name, though N may name its own bands. That is 9 of N's 10 misses; the tenth is a misspelt name. Of P's 17, 4 have a truly invented person (Lani, Kaelen twice, Elder Bramble); most of the rest list a band or somebody known by their work ("Paymaster"). P was told to name nobody else but a nameless crowd or creature. The mark stays as it fell.
- H's plans were read twice again: all 48 hang together beside P's, 44 beside N's. A reader is stricter or milder by what stands beside a plan, so a count is only good beside its own H.
- The reader of another model (three worlds; not counted): hangs together H 24, P 14 of 24; suits 24 and 20; rather P in 10 of 24.

## 15. The last act: one new design, on paper

24 December. Only the table (change 2) was done. **The check below failed its test (section 16), so the rest was not built or run, and the rolled plan stops.**

### What the roll costs the players

| | H | P |
|---|---|---|
| Stories that come apart | 0 of 48 | 12 |
| Stories that do not suit the world or party | 0 | 6 |
| Places with no reason to go there | 41% of 1.2 a plan | 16% of 7 |
| Time to make a plan, eval mode | 12.8 s | 18.2 s |

- **Places are not the cost.** P has more of them and better ones. The dull ones give only a smell or a mood.
- **Does not suit:** the readers named the setting in 3 (tidal sands in orchard country; a border river, and a farrier with grain carts, on small islands) and the tone in 3 (prisoners in chains in a cosy tea valley). A trouble in the table does not say where it can happen, as a place does.
  The model may pick one of three, but it took the first in 30 of 48 plans (16 by chance).
- **Rather play:** their reasons were general: "a coherent stock plan against a fresher, looser one". Where P's plan hangs together and suits, they chose it in 23 and 27 of 31 pairs; elsewhere in 3 and 2 of 17. So mark 4 should follow marks 2 and 3.

### Does the last act cause it?

`lastact.fsx`, committed before its count: is whoever is behind the last danger already there in act 1? Code gives each plan its class before it looks up the arm. I had read P's 12 failed plans first, so this run cannot confirm its own lead; the older runs are the fairer test.

| Plans that fail to hang together | Last danger known from act 1 | From act 2, new, or nobody's |
|---|---|---|
| P, this run | 2 of 27 | **10 of 21** |
| Short roll, run 1 and tuning | 12 of 63 | 11 of 33 |
| H, this run | 0 of 31 | 0 of 17 |
| H, run 1 | 2 of 11 | 3 of 37 |

- **For:** strong in P, weaker but the same way in the short roll. In P the model's stock ending (something eats the light, the song or the dye) comes after a story of ducks or tolls.
- **Against:** H brings in a new last danger as often or more, and hangs together. Its stock ending fits its stock story. So "known from act 1" is not enough to explain it, and may be only a sign of a good plan.

### The smallest change

**1. The last act is a second short call, with closed choices (not built).** The first call writes acts 1 and 2 as today, and no ending question. The second gets that plan and writes act 3 and the ending question:

- **Owner:** one of the people or creatures known from act 1. Code makes the list. It was never empty in P's 48 plans: one name in 23, two or three in 25.
- **Needs:** only entries already in the cast; first a place that acts 1 and 2 leave free, if there is one (40 of 48).
- **No cast list,** so nobody new can come in. The request shows what the owner wants, and says that act 3 is the last step of it.

It cannot stop a nameless darkness in the *words* of act 3. A line in today's one call would be smaller, but it asks in prose for what a schema can enforce.

**2. A trouble says where it can happen (done, 24 December).** Every row has settings, from the set that places have, and a need `Harsh` for a trouble that a gentle world would not hold (`docs/design/roll-tables.md`). Nothing in play reads them yet.
Twelve rows are new, for Under and Wild. A gentle world of one setting keeps 13 (City, Under, Wild) to 33 (Farm).

- **It should mend mark 3.** 5 of the 6 plans that did not suit had a trouble that the labels now refuse (4 of 6 by the blind reader's alone). In 18 of the 48 plans none of the three troubles on offer suited the world, so the model had no good choice.
- **Whether it helps mark 2 is not known.** By the labels in the table, 18 of 21 plans with a suitable trouble hang together, and 18 of 27 without. But I knew the failed plans when I labelled. By the blind reader's labels alone there is nothing: 19 of 26, and 17 of 22 (`suits.fsx`).

### How play would not tell one trouble twice

The run dealt each plan of a world other troubles, so its 0% says nothing of this. By chance alone two books in a gentle world of one setting share their trouble in 3% to 8%. The rule for play, by code:

- Each row gets a fixed id that is never renamed, as the road's rows have, and page 0 stores the id of the trouble told.
- A new story's three are dealt from the rows that suit, less those told in the player's saved stories, in any world.
- If fewer than three are left, those told longest ago come back. In the thinnest worlds that is after 11 books.

A new run would deal by this same rule, plan after plan. In the thin worlds it cannot deal 24 different ones any more, and mark 1 is then hardly more than a check that plans follow the roll.

### The run, if it is approved

H, and E (P with both changes): 8 plans each on six **new** worlds by a fresh author, labelled before the run, and E on the six typed briefs (the same as in every run). 102 plans, once. Smoke: E once on each of run 1's six worlds, one repair. Readers as in section 14, without N.

| # | Mark | Pass |
|---|---|---|
| 1 | Same story | E at least 20 points below H |
| 2 | Hangs together, both readers | at most 3 fewer than H |
| 3 | Suits, both readers; keeps what a brief asked | at most 3 fewer than H; 6 of 6 |
| 4 | Rather play E than H | at least 31 of 48 for each reader |
| 5 | Rolled names exact, no other person invented; pronouns | at least 42 of 48 plans; 95% |
| 6 | Two plans of a world share a person's name word | at most 10% |
| 7 | Places the story uses besides the start | no fewer than H |

- **Mark 5 is easier than before, said openly.** A blind reader sorts the unrolled people into "a person's own name" and "a band, or what somebody is"; only the first counts. By my own reading P would have passed it, with about 43. Mark 7a is met and goes.
- **GPU:** smoke 3 minutes, run 30, in four jobs. E is guessed at 22 s a plan: 4 more than P, 9 more than H. Also about half a million reader tokens.

**The odds.** All marks must pass. With the last act alone I guessed one in four. Now that the table is mended I guess one in three:

- *Mark 2:* 39 to 44 of 48 expected, 41 to 45 needed. This is the weak one.
- *Mark 3:* likely to pass now. *Mark 4:* about 33 for the stricter reader, against 31, if marks 2 and 3 hold.

**What could raise them: a check on the finished plan, tested first on plans we have.** One closed question to Gemma: does the last act settle the trouble that the first act began? On NO, the last act is written once more. The question adds perhaps 1 s to the start, and a rewrite about 4 (guesses).

- *The test:* the 144 saved plans of the two rolls, each asked in both orders, about 5 GPU minutes. The readers said "does not hang together" of 35. The question's words are committed before the test and stay as they are. *Pass:* it finds at least 18 of the 35 and wrongly stops at most 11 of the other 109.
  48 of the plans were made on engine 2.89.0; that is no matter here, as Gemma judges them all on 2.90.0.
- *What a pass would show:* that Gemma can see a broken plan. Not that E gains much: the closed owner already takes away most of what the check would find. Of the 35, only 14 had a last danger known from act 1, 2 of them in P. So I give no new figure.
- *My advice:* pass, then the run with the check in E. Fail, then stop here: 33 minutes for one chance in three is a poor buy.

A larger run would only make the answer surer, and easier marks would only hide the fault.

**All pass:** region, roll and last act go into Core. **Any fails:** the rolled plan stops, with no third design.

## 16. Does Gemma see a broken plan?

24 December, written before any call. The coordinator approved the 5-minute test of section 15. No plan is made.

- **The plans:** the 144 rolled plans that have readers' verdicts: 48 each of run 1, its tuning and the roll with places. The typed briefs are out, as nobody judged whether they hang together.
- **The verdict:** a plan is *sound* if both counted readers said that it hangs together, else *broken*, as in mark 2. A second reading changed 5 of 48 such verdicts, so no check can agree with all of them.
- **The question:** Gemma gets what the readers got, the plan as `marks2.fsx` prints it, but with its names. YES or NO, both in `Engine/AnswerWords.fs`, asked in both orders. The score is the mean share of NO. Two wordings are tried.
- **The split, by world:** the three sample worlds (compass, bell, greyhollow: 48 plans, 15 broken) choose the wording and the threshold, by a rule in `check-score.fsx`. The other nine worlds (96 plans, 20 broken) are the test. They are scored once, with the chosen wording only.

| # | Mark, on the 96 | Pass |
|---|---|---|
| 1 | Broken plans that it finds | at least 10 of 20 |
| 2 | Sound plans that it sends back for nothing | at most 7 of 76 |

Both must pass. **Pass:** the check joins the design, and the coordinator decides on the 33 minutes. **Fail:** #327 stops.

### The result (`20261224-200558-327-check`, 98 seconds, engine 2.90.0)

**Both marks fail. #327 stops.**

| # | Mark, on the 96 | Result | Pass | |
|---|---|---|---|---|
| 1 | Broken plans found | 8 of 20 | 10 | **failed** |
| 2 | Sound plans sent back | 9 of 76 | 7 | **failed** |

- **Gemma says YES to nearly every plan.** On the tuning part, at a threshold of 0.5, the first wording finds none of 15 broken plans and the second finds 1. The rule had to choose the lowest threshold it could, 0.05, with the first wording.
- There is a weak signal: it sends back 40% of the broken plans and 12% of the sound ones. In the roll with places it finds 7 of 12, and in the short roll 1 of 8. That was seen after the run, so it is no reason to try again on these plans.
- For other tickets: a yes-or-no question on whether a whole plan holds together is not one to build on with this model. The readers saw what it did not.
