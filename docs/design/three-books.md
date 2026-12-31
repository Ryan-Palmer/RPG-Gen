# Three books in a row

31 Dec 2026, #582. No evening has gone through three books. This record says what crosses from book to book, checked by
code: no model and no GPU. The rules are in `sequel-books.md`.

## How it was checked

1. **Saved stories.** `spikes/three-books/scan.fsx` closes every saved eval story by code (5,586; blind sets and the mechanics
   sheet are left out), makes book 2 and, with nothing played in it, book 3. It compares every field of the world. 14 have no
   next book, because the whole party is dead. One evening that really ended (a copy) was carried to book 2 and read.
2. **Made-up books with events in book 2.** `SequelTests` in Core: a page of play in each book.
3. **The server.** `SequelTests` in Server begins two next books with the fake engine: header, files, People page, first page.

Not checked: a first page that Gemma writes for a third book. Code's sentence at its top and what its writer is sent were read.

## What crosses

"Tells it" is the first page of the new book. Its writer is told nothing of the earlier books but one thing that comes back
(`sequel-books.md` §9), and code writes the week, the dead and the freed above it. So "silent" is as designed.

| What | Should | Does | First page |
|---|---|---|---|
| Gold, each hero's purse | Stays | Yes | Silent |
| Level, XP, abilities, spells known | Stay | Yes | Silent |
| Wounds, Hit Dice, spell slots | Rested | Yes | Right: "rested" |
| Conditions, spells that are on, Concentration, death saves | Gone; Armour Class without them | Yes | Silent |
| Things the heroes hold, worn or packed | Stay | Yes | Silent |
| A thing that belongs to a job or was lent | Stays with who has it | Yes. Nothing in the world marks a thing as lent, so only the quest's words tell of it | Silent |
| A promise, also half paid in book 1 and again in book 2 | The rest is owed, and the parts paid are known | Yes | Told when it is the thing that comes back |
| **A job's pay that is still owed** | Is a debt, and no pay of the next book's jobs | **Mended.** While it, or any older debt of theirs, was open, their next job made no promise of its pay | As above |
| An open quest | Goes on | Yes | Told when it comes back |
| An open job | Its quest goes on as an ordinary one | Yes; code no longer pays for it (list, 2) | As above |
| Done and failed quests, jobs on offer | Stay behind | Yes | Silent |
| A companion with the party, an animal too | Comes along, and may leave | Yes | Named with the party |
| **A companion who waits** | Waits on, two books long, and is who they were | **Mended.** In book 3 they were only "someone who joined the party" | Silent (list, 1) |
| A dead hero or companion, and what they held | Lies where they fell, with their things | Yes, also in book 3 | Told once, by the book after the one they died in |
| A prisoner | Free after a week | Yes | Told, by name or by look |
| **Somebody whose name no page has told** | Is called by their look until a page tells it | **Mended.** Book 2 showed the name on the People page (97 of the saved stories have such a person) | Right, unless they are the one who comes back with a debt (list, 6) |
| Feelings, factions and who knows of what | Stay | Yes | Silent |
| A no to joining, a paid robber, who sells nothing | Forgotten after a week | Yes (list, 4) | Silent |
| Shops | Stay; the till has at least a new shop's coin, the stock is not refilled | Yes | Silent |
| Secrets that no page told | Stay secret, or are left out when nothing needs them | Yes, in book 3 too | Right |
| **Somebody the party never met, kept for a known thing** | "From" the book that made them | **Mended.** Book 3 said that they were from book 2 (184 stories) | Not shown |
| Places, ways, lands, the road back | Stay; two weeks' roads by book 3 | Yes | Silent |
| Clock | About a week later, 08:00, last rest over at 04:00 | Yes | "A week had gone by" |
| Weather | New and plain | Yes | Right |
| The tale of the earlier books | Each book's, oldest first, under its own title | Yes. **Mended:** code's notes to the storyteller were left in a chronicle that the model wrote | Not told, by design |
| "Previously" | This book's pages only | Yes | None on a first page |
| Portraits and voices | Stay, also when book 2 drew none | Yes, in all saved stories | Shown |
| Title, art style, difficulty, length | "book 2", "book 3"; the rest stays | Yes | Right |

## What was mended

Each has a test that failed first.

1. **A stranger stays a stranger.** A new event on page 0, `StrangersCarried`, lists whose name the players do not know, and which
   of those names they have read without knowing whose it is ("Find Silas" reads as it did). Somebody who was made out of
   sight in book 1 is on the list too, and somebody known by name alone keeps it until the party stands before them. A next book begun before today has no such event and shows the names, as before.
2. **Who a waiting companion is** goes on to book 3.
3. **Somebody never met** keeps the title of their own book.
4. **Whoever still owes for the last book pays for a job of this one.** Where they are not there as the job ends, code makes
   their promise. It made none while they owed anything from the book before: the old pay had the new job's number, or the
   debt was read as the new job's pay agreed in words.
5. **Code's notes** are left out of the whole tale, sentence by sentence.
6. **Who comes back is somebody the party knows.** With no debt and no open quest code picks a person "whom the party has met",
   and in 92 stories that was one whose name no page had told, or who was made out of sight.

One fault in the scan is not of the crossing: one story of 8 December has an item id that today's check refuses, in book 1 too.

## Matters of taste, decided on 31 December

1. **A companion who waits is not named on the first page.** Decided: yes, name them, with the next recording; **not built yet**.
   The line, the last of code's own at the top of the page (`Sequel.recall`), after those on the dead and on the freed:

   > {name} still waited at {place}.

   `{name}` is everybody in `World.Waiting` who waits at that place, joined with "and"; `{place}` is the place's name; one sentence
   for each place. So: "A week had gone by since the events of "Mill Ford". Old Tam and Nib still waited at Far Mill."
2. **The pay of a job that is still open.** In its own book code pays the sum agreed. In the next book the quest's note still says
   "The pay is 5 gold", but the storyteller must give it. Decided: leave it, until a played story loses a pay this way.
3. **The same matter comes back in every book** while it is open: an unpaid promise first, else the first open quest. Decided: once,
   then another. **Built**: page 0 keeps who or which quest has come back (`CameBack`). What has not come back goes first: a debt, a
   quest, somebody known. When all have, the one longest ago returns. A book begun before this knows of none.
4. **A no is forgotten after a week.** Somebody who refused to join may be asked again, and robbers who were paid may ask again.
   Decided: leave it.
5. **Shelves are not refilled** in a week, though the till is. Decided: leave it.
6. **Somebody without a name who owes the party** may be the one who comes back. The storyteller of the first page is given the
   name, so the page is likely to say it. Decided: leave it; the page that names them is how the players learn it.
