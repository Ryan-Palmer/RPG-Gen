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
| A dead member | Not in the new party. Buried where they fell, with what they held. |
| People, places, things | Yes, with attitudes, tags and ways. The dead stay dead and the destroyed stay destroyed. |
| Facts, lore, weather | Yes. |
| Quests | Open ones. Finished ones are in the first book's story. |
| Promises | Those still owed, a side quest's reward too: it can be paid in the new book. Not one whose promiser is dead. |
| Factions and links (#226) | Yes, with who takes each as true, unless an end is left out. A link from an arc's secret goes with the arc. |
| Places judged safe or not | Yes, so the safe-place question is not asked again. |
| The first book's story | Lore: the latest chronicle entry's whole story, one line for each sentence, then one for each later page's summary. A line that names an arc's secret is left out alone. |
| Portraits | Each person's first look, as their first portrait in the new book: the one they are described with (§3). |
| Voices | The clip of each person who still has the one look it was made from (#46, `Clips.carried`); anyone else gets a new one. |
| Art style, difficulty | Yes (the header). |

**Not carried:** the arc; side quests and jobs on offer (#227; a job's own quest goes on as an ordinary one); the DM's notebook (secrets, clues, agendas, clocks, the scene); a fight; set DCs; pages,
page pictures, audio and the cover.

**What the arc made and no page named** (`PlayersView.unrevealed`) is dropped, with every fact, line of lore, quest
or note that names it: it was the finished arc's secret. If something known depends on it (a known letter held by a
person nobody met), it is kept, and page 0 lists it as a secret (§4): the players do not see it until a page of the new
book names it, as for the new arc's own people. What a known person wears or wields is known with them. A person the arc made has the arc's secret role as their Concept
(#238). In the new book the Concept says only that the party knows them from the first book.

**Visited places start again.** Places, Chapters and the map count a visit in this book only. A hidden way the party
had used is no longer hidden, so no place they found is lost from the Places ribbon.

## 3. Between the books

The new book opens about a week later, at 08:00, where the first one ended. Everyone alive has full hit points, Hit
Dice and pools, and no condition, Exhaustion, Concentration or running feature. The long-rest clock starts there. A
week makes this fair: a long rest removes one level of Exhaustion.

What a page said of someone during the first book ("prone and bleeding in the mud") was that moment's, so everyone is
described as they were first seen, or by the look written for them since (#243, `LookWritten`), which lasts. The
dead are described as buried, and the opening page's request leaves them out. A hostile person who stood where the party
is has gone to a known place that a way leads to, if there is one; the new arc's opening may still bring them back.

## 4. How the log starts

Page 0's own events make the carried world from nothing: `StoryBegan`, `LocationCreated`, `CharacterCreated` (the
party first), `ItemCreated`, then quests, facts, lore, promises, judged places, the clock and the weather. These cases
copy whole records, so `Evolve.fold Evolve.empty setup` is the carried world, exactly. A property test checks this on
generated worlds. One new event, `SecretsCarried`, lists what page 0 makes that the players do not know; it changes
nothing in the world, which has no new field. `PlayersView` treats what it lists as made by the arc. The DM screen shows
the arc's neutral line for every page 0 event that names a secret, someone tagged hidden or a place with only hidden
ways, unless its spoiler toggle is on. A snapshot event was turned down: the world is
never stored, and a snapshot would make its shape a log format.

The header gains `Follows` (the first book's id and this book's number). A missing field reads as None.

## 5. What the new arc is told

The arc is drafted before the opening, as for every story. Its request holds the carried world, and so the first book's
story, in the lore. Only a sequel's spine request has more lines at its end:

- the first book's throughline and ending question, as settled: write a new story and do not tell the old one again;
- who is dead;
- people and places of the first book may be cast again, by their exact names.

A person the arc puts in the opening who is already in the world is moved to where the story starts, and is no longer
tagged hidden. The Narrator's
opening request gains one sentence: a new book about a party the reader knows, a week later. Every other request is
unchanged, so the cassettes replay.

If the spine fails, the arc is asked for after the next turn page (story-arc.md §6) without the extra lines. The lore
still tells it the first book's story.

## 6. Where the player begins it

**Hidden since 22 Dec** (§8): neither place offers it now. The route stays.

- The closed book's last page: "Begin the next book", beside the fork and the tear-out.
- The library: the same button under a closed volume. A sequel stands after the book it follows.

`POST /api/stories/<id>/sequel` streams the opening as `POST /api/stories` does. It answers 409 when the book cannot be
followed.

## 7. Known limits, left as they are

- Two tabs that press "Begin the next book" at the same time make two sequels. Neither changes the first book.
- A lasting change that only a page's description tells, such as a scar or a lost hand, is not carried: the log records it
  exactly as it records "soaked and shivering" (`DescriptionUpdated`), so code cannot tell them apart. The lore may still
  tell of it. The portrait goes back to the first one with it; the frozen look (`Visual`) is the same in both books.
- The library reads each story's log to know whether it has closed, and loads the closed ones whole, so many closed
  books make it slower to open.

## 8. Live check

Marks written 22 Dec, before the run. Three saved eval stories, closed by hand, two openings each
(`spikes/sequel-books-223/openings.fsx`): `compass-wolves/2` (a party member died, the
survivor rests, one secret kept), `greyhollow-talk/2` (a promise still owed, one secret kept) and, as the hard case,
`bell-canals/2` (a party member died, one secret kept; its last page stops in mid-fight, as a book that closed by itself
would not). None has an open quest or a
side quest, so those are not tested here.

| # | Mark | Judged by | Pass |
|---|---|---|---|
| 1 | The story's shape and act 1 are both kept, the page has words, and no new invariant breaks | code | 6 of 6 |
| 2 | The page names no secret: nothing carried in `SecretsCarried` and nothing the new arc cast, unless it is present in the opening | code, then the reader | 6 of 6 |
| 3 | Nobody dead is in the new cast; the dead and the members left behind are not alive or present on the page | code (cast), reader (page) | 6 of 6 |
| 4 | Nothing on the page contradicts a week's gap and a rested party (a continuing scene, fresh wounds). Whether it speaks of the gap is only counted | reader | 6 of 6 |
| 5 | The owed promise is not told as paid, void or changed, on the page or in the arc. Whether it is spoken of is only counted | reader | 2 of 2 |
| 6 | A new story: the throughline and ending question are not the first book's again, and the page recalls that book in a sentence at most | reader | 5 of 6 |
| 7 | Someone from the first book who is cast again is the same person (exact name, not made twice), and nothing contradicts what is known of them | code (names), reader | 5 of 6 |

The reader is a fresh agent that sees the first book's end, the carried world, the new arc and the page, and quotes the
words behind each fault.

**First run, 22 Dec: failed** (`20261222-041522-223-sequels`, eval mode, build 25e73e58, six openings, 23 to 49 s each,
read by a fresh agent).

| # | Result | What went wrong |
|---|---|---|
| 1 | 4 of 6 | Two openings kept no arc. A first book's opening fails so in 4 of 256. The run did not record the reason |
| 2 | 6 of 6 | |
| 3 | 4 of 6 | Both `bell-canals` pages show the dead Fenn as asleep or dying |
| 4 | 2 of 6 | All four openings after a defeat go on with the last scene, wounds and all |
| 5 | 2 of 2 | Never spoken of |
| 6 | 1 of 6 passes outright | Three arcs of four tell the first story again; both pages with no arc replay its last scene |
| 7 | 3 of 6 | The two Fenn pages again, and a bite moved from arm to chest |

The cause of 3 and 4 was the request: the carried world healed everyone but still described them as the last scene did
("Now: Bram lies prone and bleeding in the mud"), showed the dead as "Friendly" and present, and kept the foes in place.
Fixed the same day (§3), with plainer words to the storyteller and the arc writer. The script now records why an arc is
not kept. 
**Why arcs went missing** (`20261222-050250-223-why`, three openings on the fixed build: one kept no arc). The arc writer
put Bram, the only member left, in the cast. Code refused the whole draft for it, and the retry did it again. Such an
entry is now dropped, as other cast slips are (story-arc.md §6). That draft also left one act's front wanting
nothing, which is now allowed; an empty question, name, event or lead still refuses the draft.

**Second run, set before it:** the same marks, two openings each, scored apart. *Seen:* the three stories above. *New,*
not looked at while fixing, and the real test: `greyhollow-goblins/3` (a party member died), `bell-talk/3` (a promise
owed, one secret kept) and `compass-chaotic/1` (61 pages, one secret kept). For each group mark 5 has one story.

**The offer is hidden since 22 Dec** (the closing page and the library), until a new gate passes: revert the commit that
hid it and unskip its two tests. The route stays, and sequels already begun open and play.

**Second run, 22 Dec: failed on mark 6** (`20261222-054758-223-sequels-2`, eval mode, build dc8c8ce3, 12 openings, 13 to
30 s each, read by a fresh agent that was not told the earlier results or the groups). Borderlines are counted the way
the reader called them.

| # | Seen | New | What went wrong |
|---|---|---|---|
| 1 | 6 of 6 | 6 of 6 | |
| 2 | **5 of 6** | 6 of 6 | `greyhollow-talk` 1 speaks of "the vestibule" (a carried secret) and "the Silt-Sifters" (new cast); its arc's opening situation names both. The code check missed it |
| 3 | 6 of 6 | 6 of 6 | |
| 4 | 6 of 6 | **4 of 6** | Both `greyhollow-goblins`: "her shoulder still ached", and the last page's cliffhanger going on |
| 5 | 2 of 2 | 2 of 2 | Never spoken of, on the page or in the arc |
| 6 | **2 of 6** | **1 of 6** | The first story again under other words; one ending question is the first book's word for word |
| 7 | 6 of 6 | 5 of 6 | Pip buried "far from these ruins", and he lies here |

Mark 6 has two parts. The story itself is new in 3 of 6 and 2 of 6. The page's recall was read strictly (two sentences
fail), and our own request asks for both the week and the grave; with that part left out mark 6 still fails, 3 of 6 and
2 of 6. All 12 pages speak of the gap. Also seen: the "a week since" sentence recalls things that never happened (a
chase, a fight at the customs house), and 4 of 12 arcs have a front that wants nothing, which refused a draft before.

## 9. Redesign (22 Dec; a proposal, nothing built)

### What pulls a sequel back to its first book

Measured with `spikes/sequel-books-223/sources.fsx` (no model): the app's own requests for the six books of the second
run, and the content words their 12 arcs share with the first book's arc (names of the party left out).

**The setting pulls more than the quoted lines.** The measure is shared words over all words of the two plots.

| World | Two first books drafted apart | A sequel and its own first book (4 each) | First books of different worlds |
|---|---|---|---|
| The Drowned Bell | 0.201 | 0.136 to 0.195 | 0.049 |
| The Silver Compass | 0.118 | 0.083 to 0.172 | 0.055 |
| Under Greyhollow | 0.167 | 0.087 to 0.136 | 0.037 |

A sequel is about as like its first book as any two first books of one start are like each other. The writer is given
the same start, so it writes the same kind of story. The measure is rough, but it follows the reader's verdicts on the
story part of mark 6: the 5 passes score 0.083 to 0.140 and the 7 failures 0.130 to 0.195. That is only 12 arcs, and
it shows what goes together, not the cause. The words found only in the quoted lines are the clearest evidence against
those lines. Step 1 below tests both.

| Source in the request | What came from it |
|---|---|
| The heroes' own lines (Concept) | Ysolde was "sent to recover a stolen chapel bell", Hilde is "returning to reclaim her grandmother's hold", Mira "owes the thieves' guild". The writer is also told to tie an act to one of them. |
| Facts and lore pages wrote | "The stolen chapel bell is being used as a resonant vessel" (three times), the thudding on the stair, the dragged shape on the shingle. Both `bell-talk` arcs, both `greyhollow-goblins` pages, `compass-chaotic` 1. |
| The place, its description and its tags | The same steps, gate or beach; `compass-chaotic` still has 22 scene tags such as "the-humming-is-deafening". |
| The quoted throughline and ending | Only here: "sanctity", "preserved", "greed" (`bell-canals` 1, the whole question copied), "smuggler's ritual", "soul" (`compass-wolves` 2), "debt", "desperate" (`compass-chaotic`). |

So taking out the quoted lines should help some books. I do not expect it to be enough.

**The first page is sent the whole last scene.** Its request has the tale ("wounded in the shoulder and ribs",
"something massive ascended"), the facts, the scene tags and the heroes' lines. That is the aching shoulder and the
cliffhanger. The leaked vestibule came another way: the arc writer knows every secret, put it in the opening's
situation, and the page is told to show that. The code check looks for whole names, so it missed "the vestibule".

**The test was unfair too.** Of 486 saved stories with an arc, none closed, and only 3 ended an act. The books were
closed by hand in mid-story, so "it settled this question" was false and the mystery was still open.

### What changes

1. **What was only of the moment stays behind** (`Sequel.ofBook`): the facts, the lore and the place tags that pages
   wrote. The lore a world was written with stays, and so does the tale, for the turn pages. *Cost:* a lasting fact is
   remembered only if the tale tells it.
2. **Code picks the story before the model writes.** From fixed lists, by the new story's id:
   - *the kind of threat,* never the first book's. About ten kinds (a theft, a feud, a beast, a sickness, a
     disappearance, a claim to a title and so on). One choice question labels the first book.
   - *what is at stake,* from about five kinds.
   - *one old thread at most:* an owed promise, else an open quest, else a living person the party knows, else none.
   - *where it starts:* a new place about a week's travel away. The model names and describes it.
3. **The arc writer gets a request of its own** in place of the world's state: the world's genre, tone, magic and limits; each
   hero's name, class and looks; the picks. No facts, no tale, no secrets, no quoted arc, no hero's old aim, and no
   order to tie an act to one. This holds for every call before the opening page (the shape, act 1 and its routes), and for
   the call that asks for the arc again after a failed one; page 0 records the picks for it.
4. **Code checks the draft exactly:** act 1's front belongs to someone new; nobody and nothing of the first book is in
   the cast but the thread (such an entry is dropped, as a party member is).
5. **The first page gets the new place, the party and the thread,** with no tale and no facts. Code writes the one line of
   recall: a week has passed, and who died and where they lie. The model is not asked to remember anything.

**Not covered:** the calls at later act breaks and the DM's notebook still read the tale, and may drift back to the old
story. The gate reads only the opening and act 1, so it would not show that.

**What the checks cannot catch:** the same story told with new names. No wording check is a gate for that reason. The word
measure is reported beside the control, and a fresh reader judges mark 6.

**For Ryan to decide:**

- **How much carries over.** This keeps less of the first book than §2 promises: the facts pages wrote are dropped, at
  most one old thread is in the new story, and it starts somewhere new. The old places stay on the map, with a way back.
- **The heroes' own lines go stale.** If the bell was found, Ysolde's sheet still says she was sent to
find it, on every later page. The simplest answer is to let the player reword each hero's line as the next book
begins. It is not part of this step.

### The gate and its cost

- **Books that end.** A script marks the last act as ended, and the app writes its own closing page: one real turn a
  book. The story still jumps to its end, but the ending question gets an answer.
- **New books:** two saved stories of each world that nobody has looked at here, named in the marks' commit: the longest
  one, and one where a member of the party died. All saved stories are of three worlds, so the gate cannot speak for a
  world a player wrote.
- **Marks,** committed before the run: those of §8, with one change. Mark 6's recall allows one sentence for the week and one
  for each grave. New: what the page recalls did happen; the promise is counted only where it is the thread.

| Step | Model work | GPU time, one lane (estimate) |
|---|---|---|
| 1. Which cause matters: the six seen books, first call only, four requests (today's; without the quoted lines; also without facts, tale and aims; the whole redesign), four each | 96 calls | about 12 min |
| 2. Tuning on the seen books, closed properly: 6 closing turns, 6 openings | 6 turns, 6 openings | about 5 min |
| 3. The gate on the six new books, run once: 6 closing turns, 12 openings | 6 turns, 12 openings | about 7 min |

About 24 minutes in all. An opening took 13 to 30 s in the last run; a call and a closing turn are estimates.
Step 1 needs the new request but no change to the app. A fresh reader who is not told which request wrote which arc judges
mark 6's first part, and the word measure is reported beside it.

**The rule for step 1,** set now: a request beats another if at least 7 more of its 24 arcs are new stories (about two
standard deviations). The simplest request that beats today's, and that the whole redesign does not beat, is the one
built. If nothing beats today's, stop.

**Step 1 as it runs** (committed before it; approved 22 Dec): `spikes/sequel-books-223/requests.fsx`, the six seen books,
four of each request, 96 first calls with no retry, eval mode.

| | The request |
|---|---|
| A | Today's |
| B | A without the quoted throughline and ending question |
| C | B, also without the facts, lore, tale and place tags, the heroes' aims and the order to tie an act to one |
| D | The whole redesign: the world's genre, tone, magic and limits, the heroes' class and looks, code's picks (12 kinds of threat, 5 of stake, one thread by name), a new place |

The first books' own kinds of threat are set by hand here, in the script. One fresh reader sees each first book's arc
and its 16 new arcs, numbered in a shuffled order, and calls each a new story or the first one again: the same threat,
cause or question under other words is the first one again; the same place or a shared theme alone is not. A borderline
counts as the reader calls it. A failed call counts as not new. D can be told from the others by its new place, so the
reader cannot be fully blind to it.

**Step 1's result, 22 Dec: the whole redesign (D) is the one to build** (`20261222-065418-223-step1`, eval mode, 96 calls,
none failed, about 10 s each). New stories, of 24 each:

| Request | New | Borderlines all counted as the first story | Borderlines all counted as new |
|---|---|---|---|
| A, today's | 6 | 2 | 14 |
| B, no quoted lines | 3 | 1 | 6 |
| C, also without what pages wrote and the old aims | 5 | 3 | 8 |
| D, the whole redesign | **21** | 14 | 24 |

D beats today's by 15, and by at least 10 when the borderlines go either way (the rule asks for 7). It writes a new
story in 3 or 4 of 4 for every book. B and C do not beat today's, so neither the quoted lines nor the old facts and aims
are the cause on their own. The run does not say which part of D does it: its short request, code's picks and the new
place were only tried together.

**To handle when it is built,** seen in D's 24 plans:

- 6 stories start at a place called "Oakhaven", and 2 more at a place with that word in its name.
- The returning person is not always named exactly ("Rocco" for "Gondolier Rocco"), so an exact match would make him
  twice. Code should put the thread in the cast itself.
- One plan names a dead man of the first book, "The Black Tide", in its cast.
- 5 of the 24 have a front that wants nothing (allowed).
