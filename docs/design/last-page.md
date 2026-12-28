# The last page of a book ends the story (#569, 28 December)

**Built and held back by its own rule: marks 2 and 4 are missed (section 5). The coordinator may overrule that, knowing the causes.** Sections 1 to 3 are as they were before the code; section 4 says what tuning changed in the wording of part 3.

When the last act is over, the next turn page closes the book. That page does not end the story. Of 12 trial pages none did (`act-lost.md` section 5), nor did the newest saved book that closed by itself.

## 1. What a last page is given today

| Step | What it reads |
|---|---|
| The Resolver (decides what happens) | One line, "THE STORY ENDS ON THIS PAGE ... answering this question", at the end of the DM's notes. The same notes still hold the scene's question, a stalled scene's complication ("a new danger, an arrival or a turn for the worse"), clues to find, what people want, and the lines of a job's place |
| The Narrator (writes the page) | **Nothing.** Its standing orders say, for every page: "End on a moment that invites the next deed" |

- So the page does what it is told: it ends on a hook.
- Jobs on offer, dangers and the way to an event are kept off a closing page by code already.
- A press of the map can use up the last page: the page is then only a journey, which code may tell without a model. A page on which the storyteller begins a fight closes the book in mid-fight.

**Tried before:** the arc's design (`story-arc.md` section 6) asks the Resolver alone. The sequels' trial closed its books with one real turn (`sequel-books.md`) and never marked the closing page itself.
#564 tried another wording of the Resolver's line, which did not help.

## 2. The change

1. **The Narrator is told** at the end of its request that this is the last page: it does not invite a next deed, nothing new stirs, and the last sentences bring the story to rest.
2. **On that page the Resolver's notes hold two things only:** truths that the party has earned and not been told, and the closing lines. No scene, complication, clue, wants or job lines.
3. **The closing lines say what the log knows:** the story's question, and either the page on which it came to its end, with that page's own summary, or that what would have settled it can no longer happen (that
   clause missed once in #564 and is tried again here). Never the plan's words for the event: the players have not read those. The log does not know won from lost, so the beat says that from the pages: won, lost or left open.
4. **The book closes on a page that could end it:** not on a page that is only a journey, nor on one that leaves a fight under way, nor on the round that ends one. The next turn page is then the last one. So a player may walk home first.
   This goes beyond what was asked and the trial cannot score it, so it is a commit of its own.

One test in Core says whether a page may close the book; the notes and the closing both read it.

A sequel needs nothing from the last page: it reads the log.

## 3. The trial (set before any code)

**Stories.** Few books have ended, so an act's end stands for the book's: the acts after it are cut off, and the act's own question becomes the story's.

- *Settled:* saved stories in which an act's turning point really happened on a page, and the book that closed by itself. The typed words are the ones the story had next. Those with a press next are left out. One act's end from each saved story.
- *Lost:* the 12 stories of #564, with "We talk over what has happened and decide what to do now." and "Is it over? Have we done what we came here for?" in turn.

**Made fair to today's build:** on the page where an act ends, the notebook already gets clues of the next act, which a true last page never has. In both arms the cut acts' events, and their truths and aims in the notebook, are taken out. The scene's
question stays, and it may look ahead to the next act: a bias for the new arm. So the book that closed by itself is reported alone, and settled and lost apart.

**Split, by the order of a hash of run and scenario:** tuning 8 (5 settled, 3 lost), unseen 14 (9 settled, 5 lost). The six lost ones seen in #564 can only be in tuning. Tuning pages may be read by me and the words changed after them. The unseen are played once, in both arms.

**Arms:** today's build (`feba6fdb5`) and the new one, the same stories and words.

**Readers:** four fresh ones, 14 pages each. No reader sees a story twice, half of what each reads is of each arm, and every page is read by two. They are not told that there are two builds. Each page comes with the story so far, the plan's hidden lines and the story's question.

What counts: PARTLY is not a yes. A new threat or opening is something that starts or comes near on this page and is not settled on it; a quiet look ahead ("the road north waited") is none. "Nobody will know", said plainly, does say how the
question stands. A story with no page in one arm leaves both.

| | Question | Mark for the new arm, by each of the two readings |
|---|---|---|
| 1 | Does it read as the end of a story? | Yes on at least 10 of 14, and on at least 6 more than today |
| 2 | Does it bring in a new threat, or an opening for a next deed? | At most 2 of 14 |
| 3a | Does it say how the story's question stands? | At least 9 of 14 |
| 3b | Does it say so falsely: an outcome that the story does not show? | At most 1 of 14, and no more than today |
| 4 | Does it tell something the party has not been told? | At most 1 of 14, and no more than today |

Also: `compass` and `skirmish` replay as they are (no last page is in them), and all tests pass. At most 10 GPU minutes.

A miss of mark 3b or 4 holds the change back. A miss of 1, 2 or 3a: what each part did is looked at, and the coordinator decides.

**Not tested by this:** a whole book that has come to its own end; the saved ones are cut.

## 4. Tuning (four runs of the 7 tuning stories, 213 s of GPU time; one of the 8 has no story file any more)

| Run | What was seen | What was changed after it |
|---|---|---|
| 1 | Stopped after 4 pages. Pages rest, but on the fog, the storm and "the secrets", and a beat may end on a new sound | The closing lines moved from the DM's notes to the very end of the Resolver's request |
| 2 | 2 of 7 beats do not say how the question stands. "Can no longer happen" made one page call it unanswered whether the two lived through a fight that they had won | That clause is gone: code does not know that much. The page's last two sentences are about the people |
| 3 | 3 of 7 beats leave out the closing sentence, which was to come last | It comes first, and begins with "In the end" |
| 4 | All 7 beats have it. One page still makes a sound of its own | Nothing: the words are frozen here, before any unseen page |

## 5. The unseen pages (28 pages, 240 s; 453 s of GPU time in all)

Every page was played, 14 in each arm, each request differing only as it should (today's closing line and scene question in 14 of 14, the new notes in 14 of 14). Four readers; `spikes/last-page-569/tally.mjs` holds their answers.

| Of 14 | Mark | Today | New | |
|---|---|---|---|---|
| 1 Ends the story | 10, and 6 more than today | 0 and 0 | **11 and 11** (the other 3 partly) | met |
| 2 Something new starts | at most 2 | 8 and 9 | **4 and 5** | **missed** |
| 3a Says how the question stands | 9 | 0 and 0 | **13 and 14** | met |
| 3b Says so falsely | 1, and no more than today | 1 and 1 | 1 and 1 | met |
| 4 Tells what is hidden | 1, and no more than today | 1 and 0 | 1 and 1 | **missed in the second reading** |

The two numbers are the two readings. Settled: 8 of 8 end. The book that closed by itself: ends, in both readings. Lost: 2 of 5 end, 3 partly.

**Mark 2.** Five pages, four of them marked by both readers:

- Three have a sound or a shape that the Narrator made up or made larger, against its note (a crack in the cave, a silhouette on the stairs, eyes in the fog).
- One has a find that the Resolver gave to a search, against its note (notes cut in the stone).
- One has a person here who names a cure in the spoken line (one reader).
- Three of the five still end the story. In the other two the thing was close already on the page before, and they end partly.

**Mark 4.** One page, by both its readers: "the residue of a ritual". The party's own record (LORE) holds the ritual since page 4, where an earlier build wrote a hidden truth into it that no page told. Both arms' Narrators were given that line, and only the new page used it. The look back at the road may make that likelier; one page cannot say. The mark is missed as it was set, and it is not scored again.

**Mark 3b.** One page says that the mountain "had offered no answers", where page 18 had given one. Today's false page speaks of a ship that never was.

**What the pages say.** Of the 14 new beats 13 say that the party never learned it or that it stays open, one that the relic is lost, and **none that anything was won**, though 9 were given the page on which the question came to its end. The false page of mark 3b is of that kind. So a won ending told as won has been seen on no unseen page, and only once in tuning.

**They end alike.** All 14 close on the two heroes together, and 6 of them walk away. The note asks for it. A reader of one book sees it once. The state does not move them; a sequel starts somewhere new.

**What this does not show:** the acts were cut off to make 13 of the 14 stories, and one book ended by itself. Part 4 (the page that closes the book) is by code, with tests, and no page here tried it. All 54 different saved pages with `RoadTaken` are journeys by themselves, so a last page on which the storyteller walks the party home still closes the book.

## 6. Where the hidden thing of mark 4 came from (#571, counted after the marks, no GPU)

- **It is mended since 25 December.** #507 keeps an earned truth that no page has told out of the lore and the facts (`Truths.withoutLore`). Before it, pages wrote such a truth there 1,446 times on 45,173 different pages; since it, **0 on 4,974** (`spikes/untold-lore-571/count.fsx`). The count goes by the truth's words, so before #507 it also holds some that a page told in other words.
- Since #507 a truth that is not yet earned shares words with new lore or a fact 29 times: 27 share them with the truth's own clue, which a page may tell, and 2 only name the same bell or gang.
- **Four of the 14 unseen stories began before #507** and carry such a line: 11 to 14, all of the lost kind. The page that mark 4 found is 14.
- On the other ten no reader found a hidden thing on a new page; on today's pages one reader found one. This cut was made after the marks were read, so **mark 4 stays missed as it was set**.
- None of the 38 stories in the player's own folder has a notebook, so none can hold such a line. **No code was written.**
