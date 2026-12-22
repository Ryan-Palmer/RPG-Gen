# Sequel books (#223)

21 Dec. Part of the story arc (#211, `story-arc.md` §6: "Starting a new book with the same world and party, gear and
powers carried over"). When a book has closed, the player may begin the next one. It is a new story of its own. The
first book is only read.

## 1. When

A book may be followed when it has closed (`StoryArc.closed`) and someone in the party is alive
(`Sequel.mayFollow`). One closed book may have more than one next book, as a story may have more than one fork.

## 2. What carries over

| Part | Carried |
|---|---|
| The living party | Whole: level, XP, class, spells, gear, coin, looks, description. Rested (§3). |
| A dead member | Not in the new party. The body stays where it lies, with what it held. |
| People, places, things | Yes, with attitudes, tags and ways. The dead stay dead and the destroyed stay destroyed. |
| Facts, lore, weather | Yes. |
| Quests | Open ones. Finished ones are in the first book's story. |
| Promises | Open ones. |
| Factions and links (#226) | Yes, with who takes each as true, unless an end is left out. A link from an arc's secret goes with the arc. |
| Places judged safe or not | Yes, so the safe-place question is not asked again. |
| The first book's story | One line of lore: the latest chronicle entry's whole story, then the later pages' summaries. |
| Portraits | Each person's latest look, as their first portrait in the new book. |
| Art style, difficulty | Yes (the header). |

**Not carried:** the arc; the DM's notebook (secrets, clues, agendas, clocks, the scene); a fight; set DCs; pages,
page pictures, audio and the cover.

**What the arc made and no page named** (`PlayersView.unrevealed`) is dropped, with every fact, line of lore, quest
or note that names it: it was the finished arc's secret. If something known depends on it (a known letter held by a
person nobody met), it is kept and tagged hidden. What a known person wears or wields is known with them. A person the arc made has the arc's secret role as their Concept
(#238). In the new book the Concept says only that the party knows them from the first book.

**Visited places start again.** Places, Chapters and the map count a visit in this book only. A hidden way the party
had used is no longer hidden, so no place they found is lost from the Places ribbon.

## 3. Between the books

The new book opens about a week later, at 08:00, where the first one ended. Everyone alive has full hit points, Hit
Dice and pools, and no condition, Exhaustion, Concentration or running feature. The long-rest clock starts there. A
week makes this fair: a long rest removes one level of Exhaustion.

## 4. How the log starts

Page 0's own events make the carried world from nothing: `StoryBegan`, `LocationCreated`, `CharacterCreated` (the
party first), `ItemCreated`, then quests, facts, lore, promises, judged places, the clock and the weather. These cases
copy whole records, so `Evolve.fold Evolve.empty setup` is the carried world, exactly. A property test checks this on
generated worlds. There is no new event and no new field on `World`. A snapshot event was turned down: the world is
never stored, and a snapshot would make its shape a log format.

The header gains `Follows` (the first book's id and this book's number). A missing field reads as None.

## 5. What the new arc is told

The arc is drafted before the opening, as for every story. Its request holds the carried world, and so the first book's
story, in the lore. Only a sequel's spine request has more lines at its end:

- the first book's throughline and ending question, as settled: write a new story and do not tell the old one again;
- who is dead;
- people and places of the first book may be cast again, by their exact names.

A person the arc puts in the opening who is already in the world is moved to where the story starts. The Narrator's
opening request gains one sentence: a new book about a party the reader knows, a week later. Every other request is
unchanged, so the cassettes replay.

If the spine fails, the arc is asked for after the next turn page (story-arc.md §6) without the extra lines. The lore
still tells it the first book's story.

## 6. Where the player begins it

- The closed book's last page: "Begin the next book", beside the fork and the tear-out.
- The library: the same button under a closed volume. A sequel stands after the book it follows.

`POST /api/stories/<id>/sequel` streams the opening as `POST /api/stories` does. It answers 409 when the book cannot be
followed.

## 7. Needs a live check

The model calls on a carried world: the spine (is it a new story, does it use known people?) and the opening page.
