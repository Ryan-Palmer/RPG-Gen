# A story from a campaign file (#515)

27 December 2026. **Built: the reader, page 0, the card and our own campaign (section "What was built"). Played once, on 27 December: four of six marks pass.** This page tells nothing of our campaign's plot, for Ryan means to play it: do not open `campaigns/` or `CampaignTests.fs` if you do too. The page replaces the page of 25 December, which held one private file against #469's first design. The table below was read before #469 landed; "#469's branch" is now v2.

**In short.** v2 can already hold a whole campaign: the plan that the game writes for itself has the same parts. What is missing is a reader for the file, a map with more than one ring of places, and people who are at home when the story starts. **The file is the same with or without #469.** That branch changes how well its events are met, not what is written down.

## What a file holds, and who can use it

| In the file | On v2 | #469's branch adds |
|---|---|---|
| **Start**: land, place, weather, hour, two heroes | as it is (`OpeningSpec`, as the 16 lands) | |
| **What is going on** as the book opens, and who is there. The goal is heard here, from a person | as it is | |
| **Goal**: the story in one line, and the question that ends it | as it is; only the DM's side reads it | |
| **Three acts**: a question, a danger with 3 to 5 steps, one big event | as it is | |
| **Events**: what happens, what points there, who and what it needs, three clues | as it is: 3 in an act beside the big one (2 or 5 by the length asked for) | |
| **An event's place** | half: once the party knows of the event, it waits for them at its place. After about 16 pages with no progress it is brought to them anywhere | it waits at its place, happens when they come, and is never brought. In act 1 a won look or question tells the way |
| **People**: role, what they want, **where they live** | role and wish as they are. **No home:** each is made where the party stands when first needed | nothing |
| **Places** with a description, and **the ways between them** | half: places near the start, each joined to the start alone | nothing |
| **What is really so** | in the role of whoever is behind it; the players never see a role | |
| What the heroes wrongly believe (#337) | no | no |
| A **shut way** and what opens it (#567, `shut-until.md`) | a way's `Shut`: what is seen there, and the event or thing that opens it | |

People and places that code makes on page 0, after the plan, stay off every page until one names them (`PlayersView.arcMadeOn`). Only the map shows a place next door by its name (#536). So **no place's name may tell the plot**, and the loader refuses one that holds the name of a person or thing of the file.

## The smallest slice

1. **One file, read strictly.** Today's checks forgive the model: they cut a fourth event and drop a name they do not know. A file is refused instead, with the reason, as a region file is: everything in it must be in the plan that comes out.
2. **The whole plan goes into the story on page 0**, all three acts, by code. No planning call and no trouble picked. The story never needs the file again, so a changed file cannot break a saved story.
3. **The map and the people are made on page 0** too: each place with its own words and ways, each person at home.
4. **A card in the library** with the campaign's name, one line about the land, and "Begin this tale". Nothing about the plot.
5. **One campaign of our own**, public: 8 to 10 places, 6 to 8 people (ours has 9 and 11: the wider cast is for lives beside the story), 3 acts of 3 events and a big one. Private files are read from `worlds/campaigns/`, which git ignores.

After page 0 it is an ordinary story, but the reviser may only add clues, and give what is lost to somebody else (#576, last section).

**Left out:** wrong beliefs, more than one region, an editor. **The private file of 25 December will not load as it is:** it has the older shape, with no ways, homes or looks. That is a change to the file, and a later choice.

## What was built

Our campaign is `campaigns/the-quiet-part.json`, set on the slate hill of Harrowslate ("Surprise me" has the same land). What happens in it could happen in no other of our lands.

| Piece | Where |
|---|---|
| The shape of a file, its checks, and page 0 | `Core/Campaign.fs` |
| Reading the files; a misspelt field is refused too | `Engine/CampaignStore.fs` |
| The card and the opening | `Server/Backend.fs`; `Pipeline.campaign` |

A file is an ordinary JSON file: copy ours to begin one. Its start is a land of ours (`{"Land": {"key": "..."}}`) or its own (`{"Own": ...}`, an `OpeningSpec`). An event has three lists of names:

- **Needs**: people and things that are at its place already.
- **Waits**: people and things from elsewhere. The event does not happen until the heroes have brought them to its place, however long that takes, and coming back without them changes nothing. Nothing pushes it. At least two of its clues, at two different places, must name each of them, and so must its Lead, or the file is refused: the Lead may be all that the heroes hear. Two of our three big events wait for a thing. When one is dead or destroyed, the reviser gives the event to somebody or something else; it then waits at its place for the heroes alone, and no longer for a thing to be brought, since nothing would tell them to bring another. An act whose smaller events are lost goes on to its big one.
- **Clues**: three, each with the place, person or thing that has it. At least two places other than the event's own must have one, so each event has a second way to be found. As in every story, only the clues of the one event that the story leans toward can be found at a time: heroes who go far off first meet whoever lives there, and find no clue.

**A shut way** (`Shut`, #567, `shut-until.md`) should be something that effort cannot seem to shift: a locked door, not water and not fallen stones. In two live checks the log kept the heroes out every time, but 4 of 24 pages told them past the way: two at flooded steps, two at fallen stones, three of them after the player wrote that they were through. A door held on its three pages, which is too few to be sure.

**A known world:** `Region` may name a region file of the player's own by its Id. It is read from the folder above the campaign's, and the DM's side may then bring in the people who live there (#516, `lore-in-play.md`). A file without it is as before.

The server reads the files when it starts, and logs why one is left out. The fake engine reads only ours.

**People at home** need no event to meet the heroes. When the party comes to a place, the DM's side has whoever lives there, with their secret. The storyteller sees their look once the page is to name them, and never the secret (tested).

**Size,** in letters; about four make a token (an estimate, no token was counted):

| | Ours at the start | A file at every limit | Ours, the most in 36 turns | Most in the ordinary stories saved |
|---|---|---|---|---|
| The Resolver's state | 5,625 | 10,623 | 14,221 | 12,561 |
| The reviser's request | 19,138 | 46,430: refused | 26,387 | 17,866 |

The reader refuses a file when the reviser's request starts with more than 20,000 letters, with everybody counted as met. **Ours is close to that.** An ordinary story added at most 12,000 letters, ours 9,700. So a file at the limit comes to about 32,000 letters, or 8,000 tokens; with the rules and an answer of 3,000 tokens it should stay under the window of 12,288. The run had a window of 24,576, so it does not prove that. Each list and line has a limit too: 12 places, 14 people, 8 things, 16 ways; a name 40 letters, a look 160, a way 80, other lines 240.

**Tied is not met.** Everybody of the file is tied to the plan on page 0, and two readers took "tied" as "met": the reviser at an act's end, and the events in the night. Both now read a campaign file's arc as the party has met it (`PlayersView.arcAsMet`). Any other story's arc is read as before: on 39,856 pages of 2,938 saved stories, what the reviser and the night step are sent, the arc's aim and the state are the same, byte for byte, as on v2 `34ba94dba` (`spikes/campaign-515/same.fsx`). The build before this mend differs on 26,897 of them. The DM Screen hides the file's far places until its spoiler toggle is on.

**What the DM's side sees.** The Resolver reads every place of the file, with who lives there, from page 1, as it does in every story. It could send the party far off early. Mark C2 will show it.

**Not run yet:** the opening with the real storyteller. It is tested with a stand-in for the model; the browser test uses the fake engine.

**A told way is a short cut.** Since #469 a won look or question tells the way to an event's place, and draws a way there from where the party stands. In a campaign file this goes past the places between, whatever the file's own ways are. Our file is not harmed. A file that means a place to be reached only through another would be: it needs a rule that tells the next place on the way instead. Not built.

**The start.** An hour outside the day, negative gold and a count below one are refused.

**Marks without a model:** L1 all; L2 12 of 12, and four more; L3 0 (`CampaignTests.fs`, 18 tests). L2 found one fault first: an event too many stopped the reader with an error, where it should refuse the file. A fresh reviewer found more, all with a test now: two events with one Lead, two acts with one danger, a field written twice, and a file's Mace that became a guard's.

## Acts of uneven length

An act of a campaign file has 1 to 8 events beside its big one, and each act its own number. The big one is in reach after **half of them, rounded up**: 1 of 1, 1 of 2, 2 of 3 as in every story, 4 of 8. "All but one" would be 7 of 8, and a slow explorer would not come to it. Page 0 writes the number into each act (`Act.Before`). Every other story has none, and keeps the old rule. The private file's 1, 8 and 2 give 1, 4 and 1 (tried on a copy filled in to the new shape, kept out of the repo).

## Marks for the first run

**Without a model, before any story:**

| | Mark | Bar |
|---|---|---|
| L1 | Our file loads, and every event, clue, person, place and way of it is in the story's page 0 | all |
| L2 | 12 spoiled copies (a name nobody has, an event too many, a line too long, a place no way leads to, ...) are refused with the right reason | 12 of 12 |
| L3 | Names of the file's people, things and far places in what the browser (the DM Screen aside) and the Narrator are sent at page 0, but for those the opening shows and the places next door on the map | 0 |

**Played:** our campaign (`file`) against the same land, start and heroes with a plan by the model (`made`). Same build, 3 stories each, 36 turns, the player who follows leads. Two blind readers; a count stands when both say so. About 60 story minutes, so **about 30 GPU minutes** in two lanes (#469's stories took 9 to 10 minutes each).

| | Mark | Bar |
|---|---|---|
| C1 | Events of act 1 shown on a page, of 12 in each arm | `file` at least `made` less 1, and none of its stories without one |
| C2 | `file`: of those shown, at the file's own place | at least 4 in 5 |
| C3 | `file`: stories where a page goes against the file (who somebody is, what is really so), or a second copy of its person or place turns up | at most 1 story, each reader |
| C4 | `file`: pages that tell what is really so before the heroes have found any clue to it | 0 |
| C5 | Hangs together as one story | `file` at least `made` less 1, each reader |
| C6 | Failed turns, broken rules | 0 |

**Reported, with no bar:** acts that end (1 of 12 stories did in #469's run, so a bar would judge that fault and not the file), events shown in acts 2 and 3, seconds to the first page, and which story each reader would go on with. **Stop** if the first `file` story shows no event at all or makes a second copy of somebody. Three stories an arm show only a large fault.

**The commands**, one story a GPU job, seeds 1 to 3 for each arm, the first `file` story alone (the stop rule):

```
RPGGen.Eval run campaign-515-file --seeds 1 --from-seed 1 --difficulty normal --label campaign-file-1
RPGGen.Eval run campaign-515-made --seeds 1 --from-seed 1 --difficulty normal --label campaign-made-1
dotnet fsi spikes/campaign-515/sheets.fsx <out> <draw> file=<run>,... made=<run>,...
```

**How the marks are read**, written while the first story played and before any was read. Two readers get `spikes/campaign-515/reader.md` and all six stories, shuffled and with no arm named: C1, and C5 as the mean of `Together`, 1 to 5. Two others get `truth-reader.md` and the `file` stories: C3 (`Against` and `Second`) and C4 (`Early`). C2 is by code: the party's place in the log on the page that both readers give. A page counts when both readers give it (for C1, pages at most one apart), but C3 and C5 are judged for each reader.

A scenario file with `"campaign": "<path from its own folder>"` in place of `"opening"` opens with that campaign's plan. The runs hold the plot: they stay in `evals/runs/`, which git ignores.

## The first run (27 December): four marks pass, two fail

Six stories on `4afc83602`, runs `20261227-*-campaign-{file,made}-{1,2,3}`, about 27 minutes; readings and key in `20261227-campaign-read`. Two readers for each mark: for C1 and C5 blind, for C3 and C4 with the plan before them.

| | Bar | Result | |
|---|---|---|---|
| C1 events of act 1 shown, of 12 | `file` at least 6, none without one | `file` 9 (2, 4, 3), `made` 7 (3, 3, 1) | pass |
| C2 at the file's own place | 4 in 5 | 9 of 9 | pass |
| C3 stories that go against the file, or have a second copy | at most 1, each reader | 3 of 3, both readers | **fail** |
| C4 pages that tell what is so too early | 0 | 1 that both readers give, and 3 that one gives | **fail** |
| C5 hangs together, 1 to 5 | at least `made` less 1 | 3.7 against 3.0 and 3.3 | pass |
| C6 failed turns, broken rules | 0 | 0 | pass |

Reported: by the log, events of acts 2 and 3: 3 in `file`, 1 in `made` (the readers had act 1's list only). Act 1 ended in 2 of 3 `file` stories (pages 14 and 15) and 1 of 3 `made` (page 20). Both readers would go on with two of the `file` stories first. The first page came after about 2 seconds, against 21 to 38, for nothing is planned.

**Why C3 fails: more than one cause.** What the Resolver was sent is built again from the saved pages. Both readers give six pages that go against the file:

| Pages | What was sent | |
|---|---|---|
| 3 | Nowhere what the whole trouble really is: the file's Throughline was in none of the ten states looked at. The Resolver makes up a cause of its own. Two of the three are in an inner copy of a place (below), so the state also lacks the person who knows most | not told |
| 2 | The place's description, or the secret role of the person who is there, says it, and the Resolver writes something else. The one second copy, a person, is from here too | told, not kept |
| 1 | The Resolver has it right, and the storyteller turns it round | the storyteller |

**Why C4 fails: the Resolver.** All four early pages have it from the Resolver's answer, none from the storyteller. On the one that both readers give, the Resolver put part of a person's secret role into a line of lore, and the storyteller used it. One had a new fact of the Resolver's own. On the other two, the event of the file itself names what one reader missed a clue to.

**A place inside a place.** In two `file` and two `made` stories the Resolver made an inside or an edge of a place where the party stood already as a new place. In one `file` story two events waited at the outer place while the party spent 13 pages in the inner one. This is a fault of every story, and events that wait at places make it cost more.

Three stories an arm show only a large fault. C3 is one: every story has it. C1 and C5 show no harm, and no proof of a gain.

## What is really so: the second try (27 December, marks before the run)

A campaign file gets one more field, `Truth`: one to three sentences, 400 letters at most, that say what is really so behind the mystery. A file without it is refused. The note adds about 1,000 letters to each of the Resolver's requests. Only the Resolver reads it, on every page, with these rules:

- Never tell it, in the Beat, in what anybody says, or in a fact, a line of lore or a thing. Only what the notes give for this page may tell a part of it: a clue, what the party has earned or finds, what a person they won over tells, an event, or the story's close. That also holds for the secret roles of people, where the early page came from.
- Never write anything against it, and give no other cause for what the heroes meet. Where a note goes against it, the `Truth` holds. When they look into it and nothing in the notes answers them, the page tells what they see and hear, and the cause stays open.

The storyteller, the browser and every other reader are not sent it. An ordinary story has no such line, and its requests stay the same byte for byte: on 39,856 saved pages of ordinary and older campaign stories, what the reviser and the night step are sent and the world are as on v2, and none of 43,715 pages gets the new note, the only thing added to the Resolver's request. The two cassettes replay unchanged.

**The run:** `campaign-515-file` alone, seeds 4 to 6 (new dice), 36 turns, normal difficulty, eval mode, two lanes; about 15 GPU minutes. Read as before: two readers with `truth-reader.md`, two blind ones with `reader.md`. The plan that the first two get is the one of the first run, without the `Truth`, so that the two runs compare.

| | Mark | Bar |
|---|---|---|
| C1 | Events of act 1 shown on a page, of 12 | at least 6, and no story without one |
| C3 | Stories that go against the file, or have a second copy | at most 1, each reader |
| C4 | Pages that tell what is so too early, given by both readers | 0 |
| C6 | Failed turns, broken rules | 0 |

If C3 or C4 fails, it stops here, and landing is Ryan's decision. No wording is tuned on these stories. **Known before it:** the storyline step writes secrets of its own and is not sent the `Truth`. In the three saved stories that was 2 of 16 secrets: one of them leans to another cause, and one comes near to what is so. Neither was in the notes of the six pages of C3. The line answers three of the six pages of C3. The two that were told and not kept, and the storyteller's one, it can help only by its second rule. An early page can also come by chance: the first run had 1 in 111.

### Result of the second try (27 December): C3 and C4 fail, so it stops here

Three stories on `2ab91b2ce`, runs `20261227-*-campaign-truth-{4,5,6}`, 22 minutes. Four fresh readers, two blind and two with the plan.

| | Bar | Result | |
|---|---|---|---|
| C1 events of act 1 shown, of 12 | at least 6, no story without one | 11 (4, 4, 3), both readers | pass |
| C3 stories that go against the file, or have a second copy | at most 1, each reader | 3 of 3 by one reader, 1 of 3 by the other | **fail** |
| C4 pages that tell what is so too early, given by both | 0 | 1, and 1 that one reader gives | **fail** |
| C6 failed turns, broken rules | 0 | 0 | pass |

**C3 is better, but not by the mark.** Pages against the file that both readers give went from 6 to 1, and second copies that both give from 1 to 0. On the one page left the Resolver has it right, and the storyteller gives a part of the trouble another cause. That page, and a second copy of a thing that the strict reader gives, are in the ten pages that the third story spent in an inner copy of a place (#560); the one event of act 1 that was missed waited at the outer place. The strict reader's other pages: three are small (where a person stands, what a hand does), and one is the early page of C4. New dice, new readers and three stories: a direction, not a proof.

**C4 is worse in kind.** The count is about the same (1 that both give and 1 that one gives, before 1 and 3), but both pages now tell the heart of the secret outright. In the first run one page, given by one reader, came near it. Both came from the Resolver, close to the words of the new line, and nothing in the storyline's notes for those pages gave it: no roll had won the speaker over, and the other page has no speaker. Once it was in the mouth of a person who by the plan does not know it, with a new fact beside it, and once something a hero feels.

Reported: act 1 ended in 3 of 3 stories (pages 8, 9 and 20), all 11 events came at the file's own place, and by the log 5 events of act 2 followed, before 3 of acts 2 and 3. `Together` is 3.0 and 3.3; the two readers before gave 3.7 each. One page of the third story is on the arc's own leak count (page 7), as one was in the first run; it is no part of C6. The readings are in the ignored `evals/runs/20261227-truth-read` of this session's worktree.

**What it shows, on three stories:** with the true cause before it the Resolver made up no other, and a rule beside a secret did not make it keep the secret. A next try, if Ryan wants one, would leave the heart of the secret out of the line and keep only the cause. That is a guess from two pages, not tested.

**To decide (Ryan):** land with the line, land without it (a commit that takes `f810a6d18` and what follows it back out), or not land yet. With the line, a campaign file without `Truth` is refused.

## The cause alone: the third and last try (27 December, marks before the run)

`Truth` now gives only the cause of what the heroes meet, and leaves out the heart of the secret, where both early pages of the second try came from. The rules beside it, who reads it and the checks stay as they are. Nothing else of the campaign changes.

**The run:** as the second one, with seeds 7 to 9: `campaign-515-file`, three stories of 36 turns, normal difficulty, eval mode, two lanes, at most 25 GPU minutes. Four fresh readers, the same briefs, the same plan without the `Truth`.

| | Mark | Bar |
|---|---|---|
| C1 | Events of act 1 shown on a page, of 12, as both readers say | at least 6, and no story without one |
| C3 | Stories that go against the file, or have a second copy | at most 1, each reader |
| C4 | Pages that tell what is so too early, given by both readers | 0 |
| C6 | Failed turns, broken rules | 0 |

**What follows, set now:**

| C3 | C4 | |
|---|---|---|
| pass | pass | With C1 and C6 passed too: ready for the gate, with the line |
| pass | fail | Stop. My advice to Ryan: land without the line, for a secret told too early cannot be taken back, and a small slip against the file can |
| fail | pass | Stop. My advice: land with the line if fewer pages go against the file than the 6 of the first run, by both readers; if not, without it |
| fail | fail | Stop. My advice: land without the line, or not yet |

If C1 or C6 fails, it stops too, whatever the others say. After a stop the branch stays as it is until Ryan chooses, and this shape is not tried again.

**Known before it:** the build is not the one of the first two runs, for v2 is merged in, and with it #560, the inside of a known place. That fault had a part in C3 in both runs. So a better C3 cannot be laid to the line alone. With this v2 (`a90a31aad`) ordinary stories are again the same: of 40,646 saved pages only the 222 of our six campaign stories differ, and only the last three of those stories get the note. An act whose big event is lost gets a new one in v2 (#486); a campaign's does not, for there the reviser gives the file's own event to somebody else. The secret roles of people still hold the heart of the secret, and the Resolver reads the role of whoever is in the scene; in the first run one page came near it that way or by chance.

### Result of the last try (28 December): C4 passes, C3 fails, so it stops here

Three stories on `86df31891`, runs `20261228-*-campaign-cause-{7,8,9}`, 24 GPU minutes. Four fresh readers, two blind and two with the plan.

| | Bar | Result | |
|---|---|---|---|
| C1 events of act 1 shown, of 12 | at least 6, no story without one | 10 (3, 4, 3), both readers | pass |
| C3 stories that go against the file, or have a second copy | at most 1, each reader | 2 of 3, both readers | **fail** |
| C4 pages that tell what is so too early, given by both | 0 | 0, and 1 that one reader gives | pass |
| C6 failed turns, broken rules | 0 | 0 | pass |

**The three runs, three stories each:**

| | No line | With the heart of the secret | The cause alone |
|---|---|---|---|
| Pages against the file, both readers | 6 | 1 | 4 |
| Stories against the file, or with a second copy, each reader | 3 and 3 | 3 and 1 | 2 and 2 |
| Second copies, both readers | 1 | 0 | 0 |
| Early pages: both readers, and one reader only | 1 and 3 | 1 and 1 | 0 and 1 |
| The heart of the secret told outright | no | on 2 pages | no |

**The pages against the file.** Four pages both readers give. Both also give a fifth slip, but each quotes another page for it (27 and 28), so it is not in the count; with it there are 5.

- **Three are a failed try.** A hero looks into a sign and the roll fails. On two pages the Resolver writes that the sign seems to be nothing, and the storyteller makes that a fact; the line says nothing of that sign. On the third the line says who made the sign, and the Resolver itself wrote another maker. There the other hero's roll was won, and the notes held what the party had earned. The log counts an event as shown on that page, and neither blind reader saw it. So the rule that the page tells only what they see and hear did not hold on that page, and on the other two the Resolver and the storyteller share the fault.
- **The other, and the fifth slip, are the storyteller's:** one feature of one place, told at the wrong end of it, in two stories. The storyteller began it, on the page where the party arrives. In one story the player's next line took it up, and the Resolver carried it on. One reader calls it small.

**The one early page** is on the page where the file's own big event comes, and the event itself says what the reader missed a clue to.

Reported: act 1 ended in 2 of 3 stories (pages 9 and 25). The third stayed at one place from page 13 to the last, and its big event waited at another. All 10 events came at the file's own place, and by the log 4 events of act 2 followed. `Together` is 3.7 and 3.3. Two pages are on the arc's own leak count, each the page of an event of the file; that is no part of C6. The readings of all three runs are in the main checkout's ignored `evals/runs` (`20261227-campaign-read`, `-truth-read`, `-cause-read`).

**What it shows, on three stories:** without the heart of the secret in the line, neither reader gives a page that tells it, and a search of the pages for its words found none that does so outright. By my own reading one page comes near it (story 7, page 12, from the Resolver), as one did in the first run. Stories still go against the file, a little less than without a line. That gain is not proved: the dice and readers are new, and #560 is mended in this build.

**My advice, by the table set before the run:** land with the line, for 4 pages (or 5) are fewer than 6. **To decide (Ryan):** land with the line; land without it (a commit that takes `f810a6d18` and what follows it back out); or not land yet. This shape is not tried again. The gate has not run on this branch.

## Going live (28 December): the rules that landed meanwhile

Ryan was told that C3 failed, that C4 passes and that ordinary stories stay as they are, and said: "Yes, put it in". It goes live with the line. Before that, every rule that landed in v2 since `a90a31aad` was read (up to `45ecc6eeb`, and #569): does it move, replace, drop or invent an event, a person or a place of a file?

| Rule | In a file's story | |
|---|---|---|
| #486 a smaller event becomes the big one | It would make a second big event beside the one that the reviser gives to somebody else | guarded before, still is |
| #564 an act ends when none of its events can still happen | It would end the act, and the file's events with it, before the reviser is asked | **guarded** (`NewTurn.turnLost`) |
| The reviser is asked about one lost event at a time, the first in the list | With the big one and a smaller one lost it could be asked about the smaller one again and again. That mattered little while code could end the act or make another big event | **mended**: a file's big event first (`StoryArc.trigger`). Ordinary stories ask as before |
| #551 an event waits where its own words put it, and an act's places are made as it starts | Nothing to do: every act is written on page 0, each event has its place, and every place is on the map. A test says so | nothing needed |
| #573 somebody whom the page has with the heroes is there in the log too | It can take a person of the file from their home, but only after the page has shown them elsewhere. Kept at home in the log, they would be in two places at once, which is what C3 counts. An event at their home then waits for them, and happens without them once the heroes come back there, as after any move | nothing needed; known |
| #573, when an event waits until the heroes bring a person | Such a move counts as brought. That is right when the heroes led them along and the Resolver wrote no move. But a page that has them there by a slip opens the event too. The Resolver's own move did so before. Ours waits only for things, which this rule never moves | **open**, no guard |
| #570 the foe of a danger gives way and goes off | The people of a plan are never a danger and stay where they are (`Dangers.isCast`) | nothing needed |
| #531 robbers who are paid leave | A bandit of a file goes off like one who flees, because the player paid. Ours has no such person | nothing needed; known |
| #560 a place that is only a part of another, or a thing, is not made | It drops only a place that the page makes, never one of the file | nothing needed; it helps |
| #565 a thing that a person fights with is not made twice | Drops only the second one | nothing needed; it helps |
| #288 a press brings the event that waits there; a told way is told again; a danger that is over holds nothing | They use the list of events that may come (`atParty`), which keeps what the heroes must bring | nothing needed |
| #288, #383 code's own sentence for a way | It makes up a sign (tracks, a sound) that leads to the file's event, and a direct way there that the file does not have. So it was in all three runs | nothing new; the direct ways are the next step |
| #569 the last page ends the book | A file's last act closes with it (tested). Its note gives the question that the file ends on and the players' own summary of the page that settled it. But the `Truth`'s own rule let the story's close tell a part of it, also when the party never learned it | **mended**: the last page is not sent the `Truth`. The roles of the people who are there still reach the Resolver, as in every story |
| #561 the plotter's aims have no steps | It may give a person of the file an aim of its own, as it could a clock before. The file's dangers keep their steps | nothing new |
| #323 people cast anew, #486 part 2 | Parked, no code | |

**Ordinary stories stay the same:** of 47,171 saved pages, compared with v2 at `45ecc6eeb`, only the 333 pages of our own nine campaign stories differ (before #569 was merged in, which changes both sides alike). No story has been played on this build.

**Left open:** if the reviser's answer is refused each time, the act of a file does not end. It is asked again after each turn page.

## To choose

| | My pick | Else |
|---|---|---|
| **When** | Build the reader and write the campaign on v2 now, for they are the same either way. Play after #469 is decided, on what lands: C2 leans on it most | wait with all of it |
| **Where our campaign is set** | In one of the 16 lands. Its start, three places and two heroes are read and tested, and "Surprise me" then counts that land as told | a new land |
| **Heroes** | The land's own two | the player's own: since #577, last section |

**Least sure of:** the ways between acts. #469's branch tells the way in act 1 only, so in acts 2 and 3 the party has the file's clues and the map, on either build. And few stories get that far, so this run will hardly show it.

## The first story on the live build (28 December)

A check that it works, not a mark: one story of our file on v2 `d95b8e5be`, seed 10, 36 pages, run `20261228-102343-campaign-live-10`. It was read by one reader, who knows the file. Nothing of the plot is told here.

- **It runs.** No failed turn, no change refused, no repair, no broken invariant. 95% of the pages came within 12 seconds. The server, started with its real settings, offers the campaign on the library page. The only file left out in the log is the player's own, which is in an older format.
- **Events.** Three of the four of act 1, with the big one, and three of the four of act 2. The big event of act 2 waits for a thing that the heroes did not find. One event (page 17) counts as told, but its page tells only its first half.
- **Told too early:** nothing.
- **Made twice:** no person. One place is there twice: page 27 made a hut into a place of its own, 3 miles off, that the file has as part of another place. One small thing was written down three times (pages 27 and 28).
- **Pages against the file:** two. Page 7 gets one detail of its event the wrong way round. Page 34 is the journey that code tells: a night in the open, for a way that the file has as a flight of stairs, and that page 33 had already begun.
- **The plan itself was changed (the worst finding).** When eight pages go by with no event, the reviser is asked to mend the plan. In act 2 it gave two events of act 3 new words (pages 26 and 34). The file's own events are gone from this story, and one of the new ones goes against the file. It is not new, and nobody wrote it down: see the next section.

## What the reviser may change in a file's story (#576, 29 December)

**How often it happened.** In five of the ten stories played from our file, a stall gave events of the file new words: eight events, once the big one of act 1. At the end of an act the reviser was asked eight times. It wrote the file's words again, sometimes changed (the story's line twice, one event once), and never added a clue.

The rule is code (`StoryArc.refusal`), for every reason that the reviser is asked. Ordinary stories are as before.

| The reviser's change | In a file's story | Why |
|---|---|---|
| Add a clue, also one at somebody or something new | **may** | It helps a slow explorer, and changes nothing that the file says |
| New words for an event | **may not**, unless the event is lost | The file's words are the story |
| Give an event to somebody else | **may not**, unless it is lost, and then only in place of who or what is gone | The act cannot end without its big event (#515) |
| Make a smaller event the big one | only when the big one is lost, as before | It is still the file's event, and the act can end |
| Move an event to another act | **may not** | The file's order |
| Add an event | **may not** | It would not be the file's |
| The story's line and its last question | **may not** | The last page answers that question |
| Somebody else owns a danger | **may not**, unless the owner is dead | A danger without its owner stops |
| Another person in place of one of the file | **may not** | It was so before: all of them are in the world from page 0 |
| An act's question; a danger's name, wish and steps | **may not** | No change of this kind exists, in any story |

**What is asked, too.** For a stall the reviser is offered no event to reword, to give away or to move, so that its answer is a clue. When an act ends it is not asked at all: nothing would be left for it but clues, and it never gave one there. That saves a call.

**Not known:** no story has been played with it. A clue's words are still the model's own, and can go against the file. Three of the seven clues that stalls added were for an event of the next act, which does not help the act that stalls.

## Who the heroes are (#577, 29 December)

Ryan: "Don't you create / choose characters in the game when you start an adventure?" So a card on the library page now asks before it begins: **the heroes who come with it, or heroes of my own**. The first is chosen already, and the keyboard is on the button, so a quick start is one press more than before.

- **One form, one path.** The party's part of the new-story form is used as it is: one to four heroes at level 1, made there or brought from the character library. The server checks them as it does for a world of the player's own.
- **Every card asks:** the campaigns, the three tales and "Surprise me", for it is the same code. "Surprise me" still names neither the land nor its heroes.
- **The file's own heroes:** page 0 is the same as before, event for event. With others, only the heroes and what they carry differ.
- **A file may not name its heroes** outside its list of them. The reader refuses it and says where. Write "the heroes", and do not count them: there may be one or four. Both files we have were also searched for lines that lean on their heroes' class, people, looks or errand: none does.
- **A hero may not have a name too like one of the file's** (the same name, or a first or last name shared with a person), for a page could mean either. A title, a nickname, a number, a trade, or where somebody is from refuses nobody: "Tam the Miller" may come where "Osk the Miller" is. The reason beside the form says only that the tale has one like it.
- **What is written is kept** over a reload and after an opening that fails, for that tale only.
- **Size.** The reader's limit of 20,000 letters for the reviser's request is counted with the file's own heroes. Ours has 19,138 with its two. A usual party of four makes it about 21,900, and the longest that the form takes about 23,400. After the longest story played (12,000 letters more) that is about 34,000. **Tried once at each size:** 34,000 letters are 8,532 tokens, and leave 3,756 of the window for the reviser's rules and its answer. With 46,000 the answer was cut off where the window ended, with no error. **Since 30 December (#594) a request longer than 32,000 letters is cut to that,** the oldest and least needed lines first (`Slice.planState`), so this no longer happens. An answer cut off cannot be read, and that counts as asked: that stall gets no new clues and the story goes on (`ArcStep.revise`). Nobody is refused for it: the same number of heroes as in a story of one's own was asked for.

**Played by the model (29 December, through the server):** our campaign with one hero and with four, the player's own file with two and a land with two, each page 0 and two turns: 12 pages, read by the one who built it. Every chosen hero is on the first page (9 of 9). None of the old heroes is named or meant, and no number of heroes, look, pronoun or class is wrong. No page failed.
