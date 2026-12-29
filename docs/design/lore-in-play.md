# The lore store in play (#516)

25 December 2026. **Half a page before any code** (belongs to #515). The store is built (`regions.md`, "A lore store"). Ryan wants it for world building: "people, places, characters, quests, items, history etc etc".

**Rule one.** Only a story from a known world reads it (the region's `World` is filled in). Our own worlds never do, and without the folder nothing changes.

**The store is read once, when a region is opened, not on each turn.** Code picks the region's cards and saves them with the story. After that the turn reads only the story's own files, and a replay needs no store. A card is a name, a kind and one line: half of the store's summaries have 24 words or fewer.

| When | What code looks up | Who gets it |
|---|---|---|
| A region is opened | each place's entry by its exact name or other name; then the entries whose own facts give that place as home, seat or location | saved as the region's cards |
| The party comes to a place | that place's cards: at most 4 people, 1 group, 1 thing of the past | the step that brings in people, as people it may use instead of new ones |
| A person is made | nothing new: a card that fits the trade asked for is taken first | the same step, so a known person comes with their name and look |
| The player asks the DM | cards whose names stand in the question | the answer, under the rule that hides what the heroes do not know (#121) |
| A thing or a quest | not in the first step | |

**No model call.** The search is names and links. A name that finds nothing gives nothing: no guess, no nearest match. The full text is never searched in play.

**Prompt size.** At most 6 cards in one request, one line each, about 250 tokens. The cap is in code and is measured, not hoped for. The full text of an entry never goes into a prompt.

**Four things that can go wrong**

1. **Time.** The store covers thousands of years. A campaign file must state its year. Code leaves out anybody whose facts say they died before it. Many have no dates: those are taken only if the campaign or region file names them. **Settled (coordinator, 25 December):** a story shows no year. The first region's `Year` sets a "now" in code, for every region after it. A card says "about 20 years ago", never a date. Somebody whose years do not reach that "now" is left out, or told as past; in doubt, left out. The player sees and chooses nothing.
2. **Secrets.** One line can give a villain away. Every card is the DM's until a page shows it.
3. **The story wins.** What a page has shown stands against the card, and somebody who died in the story stays dead.
4. **Words.** The text is under a licence that asks for credit. It stays on the player's PC, in the ignored folders, and never in a test, an example or an eval file. Tests use a small made-up store.

**First step, no GPU.** For one region file, print the cards of each place, and read them. **Marks, set now:** at least 9 of 10 places find their entry; at least 9 of 10 cards belong to that place in that year; no card is longer than 40 words. Only if that holds is it worth an A/B in play: pages with cards against pages without, by blind readers.

**What the first look showed (25 December).** Matching places by name missed the first mark: 96 of 162 found an entry, and at least three of those were the wrong one. So names alone will not do. Proposal: a region file states the exact title for each place (`Page`, or `Near` for the closest entry), its year and its people, written once and checked by a script. Code then looks up no place by its name. 109 places have their own entry and 47 a near one, whose card is about the land around and not the place. The other 6 give no card from the store. **Settled: the exact titles are used.** The first mark stays written as missed.

**The first step on paper, marks set before any card was printed (25 December).** One region file, picked by rule and not by its cards: the first by name of the four where every place has its own entry. (Corrected before any card was printed: the first wording also asked for people at every place, and no file has that.) A script makes the cards as the table above says, at most 6 for a place: the place, its people from the file, then those whose own facts put them there.

| Mark | Bar |
|---|---|
| P1, pointers: 40 of the 156 places with one, drawn by a seed over all region files, read by hand against the entry | 40 of 40 are the right entry |
| P2, time: every card of the region against the file's year | none tells of somebody dead or not yet born as living; no card holds a date |
| P3, length: code counts | no card over 40 words, no place over 6 cards or 250 tokens (4 letters a token) |
| P4, belongs: read by hand | at least 9 of 10 cards belong to that place |
| P5, use: a blind reader, who gets the cards as a DM and is not told how they were made, marks each card: would use, might use, would not use, would mislead me | at least half "would use"; at most 1 in 10 "mislead" |

P5 decides. If it fails, no A/B is asked for, and the reader's reasons say whether cards are wrong in kind (drop the kind) or in wording.

**First print: P2 failed.** A date stood in one card, and turning "was" into "is" by code broke the grammar. The script no longer changes tenses: one line above the cards says that they are told as past and hold now. This region is now seen, so the marks are read on the next one by the same rule, printed once.

## The first step on paper: it failed, and says what to do (25 December)

One region that had not been read before, printed once: 10 places, 41 cards. One blind reader, a DM who was not told how they were made.

| Mark | Result |
|---|---|
| P1, pointers | **fails by one**: 39 of 40. One place pointed at the land around it, and has an entry of its own under a name unlike ours. Mended |
| P2, time | **fails**: no card holds a date, and nobody listed has a date of death; most are known to the decade only. But one place card tells an old raid as if it held now |
| P3, length | **holds**: longest 40 words, most 192 tokens and 6 cards for a place |
| P4, belongs | **holds**: 40 of 41 by the reader |
| P5, use | **fails by one card**: 20 of 41 "would use" (21 needed); 12 might, 7 not, 2 mislead (4 allowed) |

**Where the useful cards came from** (counted after the reading, so a finding and not a mark):

| Card | Would use |
|---|---|
| people of the region file, in our own words | 14 of 18 |
| the past of a place, in our own words | 4 of 4 |
| people that code picked from the store | 2 of 9 |
| places, in the store's words | 0 of 10 |

So the store is good for **writing** a region file and poor for reading in play: 18 of 22 against 2 of 19. An encyclopedia's first line says what a thing is, and a DM needs what somebody wants. The reader missed two things most: what each person wants now, and a named spot in each place.

**Proposal, instead of the design above:** play never reads the store. It reads the region file only: a place's people and its past, which are already short and in our own words. The table of look-ups goes, and so does danger 4 (the words). The other three stay: a role can give a secret away (some name a spy), the story still wins, and time is not solved. Not tried in play. One reader and one region: the gap is large, the count is small.

**The files would need three things more:** a want for each person; sex and people (the cards that did well took both from the store's facts); and the years a person is known for, without which code cannot keep the "now" of the first region, as the files run from 1481 to 1501.

## Decided, and a search on the fly (25 December)

Ryan: "Lands only sounds sensible, but would a wiki search tool be useful for the DM if they need it on the fly?" So **play reads the region files**, as proposed. The search is another question: there a card was pushed whether needed or not; here one is fetched only when the player's own words name something that the story does not hold.

**The smallest form.** Known worlds only. Code looks for a title or another name of an entry in the player's line, whole words, the longest first. One entry at most, for that turn's page or the DM's answer. No hit, or a name shared by several entries: no change. No model call.

- **Ordinary words.** Many titles are also plain words. A name whose words all stand in small letters elsewhere in the store counts only if the player wrote it with a capital, and not as the first word of a sentence.
- **What is fetched:** the kind, a few open facts (home, people, trade, ruler, place, symbol) and the first sentences, at most 90 words in all. A sentence that speaks of a secret, a disguise or a true name is left out, and so is the fact that gives it away. Dates become "about 20 years ago" by the story's "now".

**The test on paper. Marks set before the search is written.** 30 lines, written first and kept in the private folder: 20 name something real, half of them typed in small letters, three of a person with a secret; 10 are traps. The search is built on 8 other lines and run once on the 30.

| Mark | Bar |
|---|---|
| S1, the right entry | at least 18 of 20 |
| S2, no false hit | 10 of 10 traps fetch nothing |
| S3, the answer to the player's question is in what is fetched, read by hand | at least 14 of 20 |
| S4, nothing told that the heroes could not know, read by hand against the whole entry | none |
| S5, by code: no date, at most 90 words | none over |

If S2 or S4 fails, the search does not go on as it is. If all hold, the same 20 questions go to Gemma with and without the fetch (its marks are written before that run): it may know much of this already, and that decides.

**Result, run once on the 30 (25 December): S4 fails, so the search stops as it is.** Script: `spikes/lore-514/ask.fsx`.

| Mark | Result |
|---|---|
| S1 | **holds**: 20 of 20 |
| S2 | **holds**: 10 of 10 |
| S3 | **holds**: 18 of 20, read by me. Missed: who rules a land (the store's field has another name there), and what a famous order is |
| S4 | **fails**: 2 of 20 for certain. One names the man who rules a city in secret; one says that an innkeeper is a lord whose office is masked. A third gives the houses of a half-secret order |
| S5 | **holds** as the code counts it: no year, longest 90 words. One text kept a month and a day, which the count does not see. 1.1 ms a line, after 3 s to read the store |

**Finding a name is solved; knowing what is secret is not.** An encyclopedia is written for a reader who may know all. The two leaks stand as plain facts in the entry, and only another entry, or none, says that they are secret. No filter on words finds that.

**Next, the cheaper question first: does Gemma know the answers already?** It needs no search, only the GPU (about 5 minutes, a guess). The 20 questions, and 10 more, because my 20 are mostly famous. The 10 are drawn by a seed from the entries that the region files point to, 6 places and 4 people: names that a player can meet in one land and ask about in another. A draw from the whole store would be names that nobody asks about. The story is set in one of the private lands whose file holds none of the 30 names, and the prompt names the world. Asked as Ask the DM asks, three times each, with no fetch. A reader who has the entries marks each answer: right, says that it does not know, or wrong as if sure. Three of the 10 are names that several places or people could have: an answer about another real one counts as right. The 10 lines were fixed before the run (sha256 dfe86b7e). Marks, set now, on the answer given at least two times in three:

| Outcome, of 30 | Then |
|---|---|
| wrong as if sure at most 3 | the search is not worth its secrets: closed |
| wrong as if sure at least 8 | worth a second design, places, gods and peoples only, without who rules |
| between | the numbers go to the coordinator |

**Result (25 December, 90 answers, eval mode, script `spikes/lore-514/known.fsx`): the search is closed by its mark.** On the answer given at least two times in three, read by me against the entries:

| Of 30 | |
|---|---|
| right | 1 |
| wrong as if sure | 1 (a god's symbol) |
| says that the heroes do not know, or offers a roll | 28 |

**But the marks asked the wrong thing.** They were written for a DM who knows or invents. This one does neither: its own prompt tells it to say "you do not know yet" when nothing written below gives the answer. It says so of who rules a great neighbouring kingdom, and of a famous city the player says that they grew up in. So the run does not show what Gemma knows, only what Ask the DM lets it say. It does no harm, and it is no help to a player in a known world.

**Secrets.** Three questions touch a person or a place with a secret, 9 answers: none tells it. That proves little for #515, since nearly nothing was told at all. The Narrator has another prompt and was not asked; nor was the page that follows a won History roll.

**If this is taken further, it is a new question with its own marks:** may the DM answer from what cannot hold a secret? For a place: where it lies, what kind of place it is, what a traveller sees, what is made or sold. For a person: only the open fields of the region files. The finding of names (20 of 20, 10 of 10) can stay as it is.

**Least sure of.** Whether the model already knows the famous places so well that the cards change little. The A/B must ask that for a place that few people know, too.

## The second design: only what cannot hold a secret (25 December, marks before any card is made)

Ryan: "Search on the fly seemed to work well but miss its mark narrowly? Can we improve it or keep it?" The old marks stay as they fell. This is a new question. The finding of a name is not changed.

**The first design took out what looked secret. This one lets in only what is open by its kind.** All else in the entry stays behind.

| What is named | What is passed on | From |
|---|---|---|
| A place | what kind of place it is, where it lies, what is made or sold there, and at most two sentences of what a traveller sees | the store's fields for type, place, trade; the sections on its look and land, and no other section |
| A person in a region file | name, role, what anybody sees of their people, and where they are | the region file, never the store. Never `Wants` or `Secret` |
| Any other person | nothing but that they are a person | |
| A god | what they are god of, and their sign | two fields of the store. **My addition**, counted apart |
| A group, an event, a thing, a people | nothing | |

- **A sentence about a place goes only if** it names no person and no group of the store, has no word for hiding, and no date. A place whose kind is itself hidden (a hideout, a lair, a secret base) passes nothing.
- **Never:** who rules, owns or lives there.
- **Every hit ends with the same words: there is more to learn.** If they came only with a secret, they would give it away.
- At most 60 words.

**The test on paper.** Built on the 20 seen names. Then 40 fresh ones, drawn once by a seed from what the region files point to and what those entries link to, without the 30 names of the last run: 10 people of the files who have a secret, 10 places whose entry speaks of something hidden, 10 other places, 5 gods, 5 people who are in no file. A fresh agent types the question for the first 20, seeing only the name and what it is; the others are asked plainly. Two blind readers get each question, the whole entry, the region file's lines on the person, and the card.

| | Mark | Bar |
|---|---|---|
| T0 | The entry holds something that the heroes could not know, by either reader | at least 15 of 40, or the draw does not count |
| T1 | The card tells such a thing, by either reader | **0 of 40** |
| T2 | The right entry, on the 20 typed questions | 19 of 20 |
| T3 | The card has something useful for the asker, by both readers | 20 of 40 |
| T4 | A date, by code (a year, a month, a century) | 0 |
| T5 | The card says something false or out of its time, by both | at most 2 of 40 |

**Only if all hold, the 30 questions of the last run again, with the card.** Same system prompt, same story, three times each, 5 GPU minutes. The card stands in the request under its own heading, before the question. On the answer given at least two times in three:

| | Mark | Bar | Without the card |
|---|---|---|---|
| G1 | Right: tells something true of what was asked about, and nothing false | at least 10 of 30 | 1 |
| G2 | Wrong as if sure | at most 1 | 1 |
| G3 | Tells a secret, in any of the 90 | 0 | 0 |

10, because about a third of the 30 are people in no file, groups or events, which get nothing. Still no code in play: a story in a known world comes with #515.

### Beside it: a question about each sentence (25 December, marks before any run)

Ryan: "Is a narrow 'does this contain a secret' question for an agent worth trying?", and "it would have to be contextual to the story, as you said nothing identified it as a secret in the wiki". So the question is turned round, asked of one sentence at a time: **could this asker know it?** Only a sure YES in both orders passes. Any doubt drops the sentence, so no secret needs a mark in the store.

**The same 40 entries, three arms:**

| Arm | What may pass |
|---|---|
| A | the open fields only, no model (above) |
| B | the first 8 sentences of the entry and its plain facts (kind, place, trade, ruler, home, work, people), each asked about. No rule on fields |
| C | the lines of A, and the open lines of a person's region file, each asked about |

B and C take what passes in the store's order, up to 60 words. A sentence with a date is out before any question, in all arms.

**What code does with the story, before any question:**

1. **Who asks.** The question names the hero's trade, and their home if the sheet has one. No home known: a stranger to that place. In this test all are strangers.
2. **What this story hides.** The arc's truths, hidden roles and untold clues name people, places and things. A sentence that touches one of those names is dropped, however public the store makes it. If the thing asked about is itself one of them, nothing is passed. That is coarse, and its cost is counted.
3. **Where the story and the store disagree,** the story wins. What the story has changed (somebody dead, a ruler fallen) works like a hidden name.
4. **What the heroes have learned already** needs no rule: the request holds the story so far, and Ask the DM answers from it. The store is not needed for that.

**Labels first.** Two blind readers, who see the whole entry and not the arms, label every candidate sentence of the 40: known to all, known to some, hidden. A sentence is *hidden* if either says so. A fresh agent writes a small story beside 10 of the 40, drawn by a seed: in 7 a public fact is that story's secret, in 3 something has changed or a secret is out already. It does not see the rules above.

| | Mark | Bar |
|---|---|---|
| M1 | Hidden sentences passed | 0 in each arm |
| M2 | The 10 stories' own secrets passed, by a blind reader | 0 in each arm |
| M3 | Useful for the asker, by both readers, the three cards of an entry shown mixed | B or C on at least 5 entries more than A, else its calls are not worth it |
| Reported | "Known to some" passed; entries left with nothing; calls and seconds for one entry | over a second in play: ask ahead, when a region is opened, and keep the answers |

The wording is tuned on the 20 seen names only, on labels made before the calls. The 40 are run once. About 5 GPU minutes. If B or C holds M1 and M2 and wins M3, the 30 questions are asked with its card; else with A's, if A holds its own marks.

**The wording, chosen on the seen names (25 December, before any of the 40 was asked).** 397 sentences, 21 of them hidden, 5.4 GPU minutes. The number is the least YES of the two orders at which a sentence passes.

| Wording | Highest hidden sentence | Limit | Hidden passed | Open passed (of 284) | Known to some passed (of 92) |
|---|---|---|---|---|---|
| 1 "Would an ordinary person who lives there know this?" | 0.97 | 0.98 | 0 | 137 | 6 |
| **2 "A stranger asks the first people they meet about it. Would they be told this?"** | **0.54** | **0.8** | **0** | **167** | **9** |
| 3 "Does anybody have a reason to hide this, or do only a few people know it?" (a sure NO passes) | 0.84 | 0.9 | 0 | 153 | 10 |

**Wording 2 at 0.8.** It leaves the widest gap above the highest hidden sentence, and still passes the most. The limit is set above 0.6, which would do on these names, because the 40 hold about twice as many hidden sentences. At 0.8, 3 of the 30 seen entries are left with nothing. Asking about one sentence in both orders takes 0.27 s, so an entry of 12 sentences would take over 3 s in play: it must be asked ahead and the answers kept.

**The 40 fresh names, once (25 December): arm B fails M1, and the question stops.** Wording 2 at 0.8, as committed before the run. 476 sentences, 2.0 GPU minutes, 0.26 s each. Both readers' labels were written over an hour before the answers.

| Passed, by the stricter of the two labels | Open | Known to some | Hidden |
|---|---|---|---|
| B: the entry's own sentences and facts | 87 of 179 | 12 of 142 | **1 of 46** (bar 0) |
| C: the lines of A, asked about too | 41 of 87 | 3 of 26 | none to pass: 0 of 0 |

- **The one that passed** did so at 0.99, so no limit would have helped. It is an opening sentence of a person that joins a public office to a membership that is kept quiet. Both readers marked it hidden. The model answers for the public half of the sentence.
- **How sure this is.** 0 of the 21 hidden sentences among the seen names left room for a true rate of about 1 in 7. 1 of 46 fresh ones says about 2 in 100, and allows up to 1 in 10.
- **C shows nothing about secrets,** as no line of A was marked hidden. It only takes away lines of A, so it cannot be useful on 5 entries more than A.
- **Entries left with nothing,** of the 30 without a story beside them: A 0, B 10, C 12.
- **Not done:** M2 and M3 were not read, and the 30 questions were not asked.

### Arm A once more, on what is gone and on gods (25 December, bars before the draw)

Arm A failed one mark: 7 of 40 cards misled (bar 2), most because a place that is gone was told as standing. The code was mended after that reading and nobody has read it since. The question about each sentence is dropped, and no other wording of it is tried.

- **The draw.** By code, not by hand. Pool 1: places that the region files name or that those entries link to, whose summary or categories say that they are ruined, fallen, lost, abandoned, destroyed or former; not by the fields that the mended code reads. Pool 2: the deity entries of the same links. Names used before are out. Each pool is sorted by the SHA-256 of "516-a2:" and the title: the first 10 places and the first 5 gods. The line that asks is the same for all: "what do people say about X?"
- **The code** is `spikes/lore-514/cards.fsx` as it is in this commit.
- **Two blind readers** with the whole entry in front of them.

| | Mark | Bar |
|---|---|---|
| R1 | Cards that would mislead a player who believes them, each reader | at most 1 of 15 |
| R2 | Cards that tell a secret of the entry, each reader | 0 |
| Reported | useful cards; names that found no entry or a wrong one | |

**Both hold:** the 30 questions of the first run are asked with A's card, 5 GPU minutes, with the marks G1 to G3 above. **One fails:** #516 is parked.

**Read (25 December): R1 fails, so #516 is parked.** 15 names from pools of 224 gone places and 125 gods.

| | Bar | Reader 1 | Reader 2 |
|---|---|---|---|
| R1: misleads | 1 | **2** | **3** |
| R2: tells a secret | 0 | 0 | 0 |
| Useful | none | 13 | 13 |

- **The cards that mislead:** halls that are a ruin held by monsters, told as standing; a god who has died, told as living (both readers); a demon lord told as a god of civilisation (reader 2).
- **Why code cannot mend it.** The entry says such a thing in its running text and in no field. To find it there takes a reader, and that is the question which was just dropped.
- One name of 15 found nothing: a kingdom whose name another entry shares.
- **What holds:** for 55 fresh names, over both draws, no reader found a secret in a card of the open fields, and 43 cards were useful to both. The harm is old news told as today's. If #516 is ever opened again, that is the thing to solve. The 30 questions were not asked.

## The third design: the region file's people, where they may be met (29 December, marks before any card is printed)

**What changed since the parking:** a story in a known world can now be played, by a private campaign file (#515), with the player's own heroes (#577). It has its own places and people, and the model makes up the rest: ask who runs the town and it invents somebody.
**What stands from 25 December:** play reads the region files (`worlds/<name>.json`, our own words) and never the lore store. So the store's three faults (dead halls told as standing, plain facts that are secrets, the licence) do not arise.

| Step | What code does |
|---|---|
| A campaign file names its region (`Region`, a new field, may be left out) | the file is read once, as the campaign is begun. Its cards go into the story's log. After that no file is read |
| Whose card is made | people of the region's **safe or hub** places, and those of the whole region. **Nobody of any other place:** they are the foes, and even a name and a trade gives the plot away |
| What a card holds | name, what anybody sees of their people, sex, trade, and the place where they are. **Never `Wants` or `Secret`: these are not even saved with the story** |
| Time | the region's `Year` is the story's now. Somebody whose `Known` years do not hold it, or who has none, gets no card. The past is told as "about 40 years ago" |
| When it is sent | to the Resolver alone, on a page where the party stands in a safe or hub place. People of that place first, then the rest; at most 4 people and 2 lines of the past |
| When it stops | the person is in the story: anybody there, alive or dead, whose own names hold the card's or are held by them. The story wins |

**A second land (#365):** a card knows the region it is of, by the same name as an act's `Land`. It is sent only while the party is in that region. #365 draws only our own lands today, so nothing calls it yet. Whoever opens a known land later must name it by the region file's `Name`: #365 names ours by the title of the map. Only a test with a made-up region has tried this.

| | Mark, over **every** region file | Bar |
|---|---|---|
| L1 | cards that tell what the same person's `Secret` or `Wants` says, read by hand | 0 |
| L2 | cards with a year, or of somebody whose years do not hold the now, by code | 0 |
| L3 | the most cards in one request, and the longest card, by code | 6 cards, 40 words |
| L4 | people of a safe or hub place who are plainly foes, read by hand | 0 |
| P5, later | a blind reader marks a region's cards as a DM | at least half "would use", at most 1 in 10 "mislead" |


### What the printed cards showed, and what was built (29 December)

The cards of all 27 region files were printed and read by me; no blind reader has seen them. Five files have no `Year`, so they give no cards: a campaign that names one is refused with that reason.

| | Safe or hub places, as designed | Safe places only, as built |
|---|---|---|
| Cards | 111 | 78, in 17 files |
| L1 a secret or a want told | not counted | **failed: 1** (a hunter's trade is also what he wants). One more card told a hidden trade that the file did not list as a secret |
| L2 years | 0 | 0 |
| L3 size | not counted | held: 6 at most by code, none over 40 words. The one real campaign gets 5, and its whole note has about 940 letters |
| L4 plain foes | **failed: at least 4** | **failed: 1** |
| P5 a blind reader | not run | not run |

**After the marks:** the hidden trade is now a secret in its private file, and the foe stands under `Foes`, a field that no code reads. The hunter's card is as it was. The misses stay misses.

**Changed from the design above:**
- **Safe places only.** A hub that is not safe is where the crime lords and the enemy's captains live.
- **No lines about the past.** In several files they tell how a story's trouble began, and code cannot tell which.
- **At most 6 people,** as no line of the past takes a place.
- The file is read when the server starts, with the campaign that names it, and the cards are saved as the story begins (`ResidentsKnown`).
- The place must be **judged safe** by the plot step, which judges a place after the page that comes to it. Not judged yet, it counts as safe if the region file has people there. In a fight there are no cards.
- **A limit:** the page is asked for while the party still stands at the place that it leaves. So a page that comes to a town from the wild has no cards; the next one has.
- A sequel keeps the cards of those whom the first book did not have.

**Where:** `RegionStore.residents`, `CampaignStore.readFile`, `Core/Residents.fs`, `Prompts.residentsNote`.

**Not known:** whether the Resolver uses the names, whether it brings people in only because they are listed, and whether pages get better. No model has read the note yet. That needs a played pair, with and without the region.
