# The page meets someone and the state does not know them (#415)

Status: counted again on 31 December, when a hand-played evening met it; a line for the Resolver was tried and deleted ("Counted again"). Parked on 24 December: it was rare in play and no harm was found, so no design, marks or sets were made then. Reopen it if a real story loses somebody the player goes back to, or
wants to trade with or be given something by.

## The 43 answers of #323

Read by the session that filed the ticket. `resolver-people` asks for a new person on every line, so its rate is not the rate in play.

| What the beat does | Answers |
|---|---|
| Somebody new is there and answers, and nobody is made: **the fault** | 19 |
| It says that nobody is there | 12 |
| It uses somebody already there (Old Tam becomes the crab catcher) | 10 |
| The person is a stray dog | 2 |

## Saved stories

`spikes/nobody-made-415/talks.fsx` over the runs since 20 December: 10,668 different turn pages off a round, 2,453 with a word of talk ("asks", "tells", "shouts"...), from 322
different lines. On 180 of them somebody was made. Of the 2,187 where nobody was made and no act was refused, a blind reader read 286 (`reader.md`): at most 3 for each line, and 40
of those that name somebody there. The counts are weighted back.

| The party speaks to | Pages, about |
|---|---|
| One person who is on the page and **not in the world** | 67 (20 read, 17 lines, 14 stories): 0.6% of all turn pages |
| One person the world holds in another place, whom the page brings along (`elsewhere.fsx`) | 22 (13 read) |
| Only a voice or a sound | 44 (8 read) |
| A crowd: fishwives, officers, onlookers. Making nobody is right here | 215 (26 read) |

## What it costs later

The same reader followed 53 of them (all 41 single people and voices, 12 crowds) over the next three pages (`reader-later.md`). It did not know the purpose.

- **Nobody came back changed, was denied, or was made a second time beside themselves: 0 of 53.** 31 came back as the same person, 2 were put in the state then, 20 did not come back (6 of the 53 have no page after).
- Of the 20 who are not in the world, 15 came back: the pages before them carry them.
- Seen from the other end: of the 86 talk pages with a refused act, none was refused because the person spoken to is not in the state.

## Limits

One reader. The counts rest on few lines: the runs play the same scripts again and again, and a script does not go back to a person it did not expect. Only three pages were followed. Trade and
gifts with such a person were not looked for. Talk with none of the words of talk is not counted.

## Counted again, 31 December (#582)

An evening played by hand, by a session and not by Ryan, met it: a market woman and an innkeeper were spoken to, and neither was in the world. The innkeeper was spoken to on three of its 68 pages.

**The count** (`spikes/spoken-to/count.fsx`, no model): 87,772 turn pages, all saved runs and that evening. It takes lines outside a fight that put words to one person by a trade or a role (the last word of our trade table, or `PlayersView.isRole`), when nobody here fits that word before the page. That is 754 pages (0.9%), with 402 different answers, 187 of them to three scripted lines. The other 215:

| What the page then does | Pages |
|---|---|
| **Tells of the person, and nobody in the log fits** | 101 |
| Somebody elsewhere fits the word | 62 |
| Does not tell of them | 44 |
| Makes them, or somebody who fits comes | 8 |

- Some of the 101 are here under another word ("the stranger" is the Hooded Figure). I read the lines, and did not mark each one.
- Some are missed. Of the evening's four pages it finds two: "walks over to the nearest fishwife and asks if..." has the person before the asking, and one line was all in quotation marks. "Barkeep" is in neither list. A few things are caught: a cave, a cloak, a crab.
- The player goes back to such a person in at least eight stories: two fishmongers (one on eight pages), a barkeep, a sailor, a guard, a gang's leader, a boy pulled from the water, and the innkeeper.

**What goes wrong.** The person stays the same from page to page, as before. What fails is what needs a record:

- They have no words of their own. The innkeeper was asked the price twice and the page never says it: "He spoke his price".
- A thing cannot be handed to them. A ring for the gang's leader was refused, while the page told that he held it.
- They can keep no shop and give no job, since both need a person in the world. This follows from the rules; I did not count it.
- The innkeeper was paid twice, but that is another fault: the answer took the same three gold from the same hero two times, and no rule looks for that. On the saved runs it is on no page.
- Met again as a stranger: not seen. A person who fits was made within six pages after 18 lines. Those lines are nearly all scripted, and none is a single person the player had gone back to.

**No mend by code is sure.** The best rule I found makes the person when the player speaks to them again in the same place (`second.fsx`). It fires on 230 different pages. Of these, 94 are one scripted line about "the guard", who is often another guard than before, or a clerk who is here. Many of the others are somebody here under another word: the man, the stranger, the figure, the leader. Kept to places where nobody else is, it misses the innkeeper. Code also has no look to give them.

### Proposed, not built

One line for the Resolver, only on the pages counted above (the 754): *Nobody here is recorded as "the innkeeper". If they are somebody recorded under another word, use that id. If they are somebody new and answer, create them.*

It is not the question about the beat that failed for #383, nor the closed choice on every line that failed for #323. It adds a fact that code has, before the answer is written, on fewer than one page in a hundred. It may still fail as they did.

Marks, set before anything is built. Head and new are asked the same lines, three times each. The saved lines above have been read, so they are for tuning only. The gate uses new lines from a writer who has not seen this page, marked by a reader first:

1. **Somebody new who answers** (30 lines): made on two thirds or more, and on at least a fifth more than head.
2. **Here under another word** (20 lines), or known but elsewhere (10): nobody made a second time, on any.
3. **Crowds, and "the woods" or "the cave"** (20): nobody made, on any.
4. **Eight whole turns, going back to the person**: they answer in their own words on six or more, and a price that is asked is said.

If mark 2 or 3 fails, it is deleted.

### Tried and deleted (31 December)

The line was built, asked once for each line of a new set, head and new side by side (`20261231-104818-415-spoken-head`, `20261231-105456-415-spoken-new`), and **deleted: marks 1 and 2 fail**.

| Mark | Lines | Somebody made: head | new | Asked for |
|---|---|---|---|---|
| **1. Somebody new: fails** | 29 | 0 | 3 | 20 or more |
| **2. Known but elsewhere: fails** | 9 | 1 | 4 | 0 |
| 2. Here under another word | 19 | 0 | 0 | 0 |
| 3. A crowd or a thing | 15 | 0 | 0 | 0 |

- One repeat, not three: two marks were missed by so much that more repeats could not save it. Mark 4 was not run, and its scenes are gone.
- The line was given on 15 of the 29, since six trades are in no table of ours and in eight lines no word of talk stands before the person. Where it was given, 3 of 15 were made. So the rule that finds the person is not what fails: the model does not follow the line.
- Of the four made while the person was elsewhere, three had the line and one had not. Three were a second Toll Keeper by that very name.
- **What the answers do instead**: on most of the 29 lines somebody on record answers in place of the one asked. Old Tam answers for the woodcutter, the shepherd and the hermit. On a few the page says that nobody of the kind is there. That is head too, so it is the fault as it stands. These places have one or two people on record; a busier place may do otherwise.

The code is in the history at `63dd96de0`. The set stays, and has been read: `resolver-spoken.json`, 72 lines by a blind writer, marked by a second reader before the run. That is the third wording to fail here, after #323 and #383. Do not try a fourth line in the Resolver's request.

## What else touches it

- **#327**, if it is built, puts people with names in every place from page 0, so fewer talks need somebody new. It does not make a person the player speaks to who is not one of them.
- **A question about the beat was tried for #383** ("is there somebody alive near who is not in the list?") and failed: it found 9 of 20 and gave 2 false alarms of 20 (`story-bugs.md` section 4).
- **A closed choice before the beat** (#323) made fewer people, not more (`fair-mix.md` section 9).
