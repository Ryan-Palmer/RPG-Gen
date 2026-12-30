# An epilogue: what became of the people the party met (#581, 30 December)

**Stopped on 30 December: Ryan wants the game itself to work well first. Built on branch `claude/epilogue-581-e12c2b`, not on v2.** The four test projects pass and the cassettes replay. Not done: no epilogue was ever written by Gemma, so section 2 has no result; the browser spec was never run; no fresh review; no gate.

A book closes on its last page (`last-page.md`). One page more, some months later, tells what became of the people the party met. No ending is written beforehand: code picks the people and what is so, and the page is written from that.

## 1. What it does

- **The reader asks for it.** Under a closed book's last page stands a button, "Some months later", beside "Begin the next book". It sends those words as a turn; every other word is refused, as before. Tearing the page out offers it again. There is no page
  without a press, so nobody waits for one they do not want.
- **Code picks at most three people** (`Core/Epilogue.fs`): with a name, known to the players, able to talk, outside the party and no foe. At most one is dead, and at least one is alive to speak.
- **One fact each, from typed parts of the log,** the weightiest first: a job done for them; a job left undone, or their death; a reward they promised and paid, or a time in the party; that they became a friend; a reward still owed; else only that they are alive.
  Somebody of whom the log has only that must be named by two pages' summaries or more; anybody else, by one. (The last rule came after the commit of the marks and before any page was played: it changed the pick in 1 of the 47 books below.)
- With it go the last three summaries that name them. These are the book's own list of contents, so the players have them.
- **Who is there:** the first one's home if it is safe and the party has been there, else the safe place where the party was last. Whoever is elsewhere sends word. The dead are told of.
- **The Narrator writes it** in one call. Code writes the first line, the summary and the shot. The picture, the voices and the notebook's mark follow as for every page; the plot step asks nothing after it.
- **The log** gets four months, the party's move, the first one's move, and `EpilogueTold`.
- **The next book** begins a week after the last page, as before, and does not read the epilogue (`Sequel.ofBook`).

No epilogue: nobody is worth telling of, or every hero is dead.

**Counted on saved stories (no model):** 47 different ones from 24 December on, cut after the last act that ended (`spikes/epilogue-581/count.fsx`). With the typed facts alone 6 of the 47 had anybody to tell of: jobs, promises and changed minds are rare. With those who are only
alive and were on two pages, 34 have: 18 one person, 10 two, 6 three.

## 2. The first test

**Books.** Few have ended, so an act's end stands for the book's, as in #569: the acts after the last one that ended are cut off, that act's question becomes the story's, and today's build plays the last page from the words the story had next. A last page that does not close the
book (a fight begins) leaves it out, and the next in line comes in.

**Split** by the order of a hash of run and scenario, of the books with somebody to tell of: the first 6 are for tuning the words, the next 12 are unseen and played once.

**Readers.** Two fresh ones check facts. Each gets all 12 epilogues, with the whole book as the players read it, what code picked, and what the plan hides. A third, fresh one gets the last three pages of each book twice, with and without the epilogue, in an order that is mixed, and says which ends the story better.

*A false fact* is a claim about the time of the book that the book contradicts, or that it does not hold: a deed, a debt, a promise, a meeting, a death or a bond that no page has. What somebody did in the months since is not one, unless it goes against the book (a dead person sings, a lost ring is
worn). A small addition to a scene that is on a page (the rain, a look) is counted apart.

| | Question | Mark, by each reading |
|---|---|---|
| 1 | Pages with a false fact | at most 1 of 12. **More stops it** |
| 2 | Pages where a dead person speaks or is there | 0 |
| 3 | Pages that tell what the plan hides and the players were not told | at most 1 |
| 4 | Pages that begin something: a danger, a task, a riddle | at most 1 |
| 5 | Pages that leave out one of the picked people, or bring in somebody new with a name | at most 1 |
| 6 | Ends the story better with it than without (third reader) | at least 8 of 12 |

A miss of mark 1 or 2 stops it. A miss of 3 to 6 is reported first, and the coordinator decides. The pictures and the voices are not tried by this.

## 3. What it does not do

- It never tells how the story *ought* to have ended, and gives no verdict on the player.
- Only a person's promise to the party is in the log. What the party promised is not, unless it was a job.
