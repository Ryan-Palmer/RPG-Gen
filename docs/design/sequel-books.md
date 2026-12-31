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
| People, places, things | Yes, with attitudes and ways. The tags that pages put on people, a hero too, were that moment's and stay behind (31 Dec), but for "hidden" and those of a foe. The dead stay dead and the destroyed stay destroyed. |
| Facts, lore | Those the world was written with. What pages added, and the tags they put on places, stay behind (§9). |
| Weather | No: code sets a plain one (§9). |
| Quests | Open ones. Finished ones are in the first book's story. |
| Promises | Those still owed, a side quest's reward too: it can be paid in the new book. Not one whose promiser is dead. |
| Factions and links (#226) | Yes, with who takes each as true, unless an end is left out. A link from an arc's secret goes with the arc. |
| Places judged safe or not | Yes, so the safe-place question is not asked again. |
| The first book's story | Lore, for the pages after the first (§9): the latest chronicle entry's whole story, one line for each sentence, then one for each later page's summary. A line that names an arc's secret is left out alone. |
| Someone picked from the character library (#331) whom the party met | Their back story and how they talk (#343). The new book's arc need not have them. |
| A hero's own line (Concept) | As the player rewords it when the next book begins, else as it was (Ryan, 22 Dec). |
| Portraits | The look each person is described with in the new book (§3), as their first portrait there; for most it is their first look, but a look can be written after they were first drawn (#324). |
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

The new book opens about a week later, at 08:00, at a new place about a week's travel away (§9), with a road back to where the first one ended. Everyone alive has full hit points, Hit
Dice and pools, and no condition, Exhaustion, Concentration or running feature. The last long rest ended at 04:00, so they may go to bed at 20:00 (it was 08:00, which refused every bed of the first evening). A
week makes this fair: a long rest removes one level of Exhaustion.

What a page said of someone during the first book ("prone and bleeding in the mud") was that moment's, so everyone is
described as they were first seen, or by the look written for them since (#243, `LookWritten`), which lasts. The
dead are described as buried, and the opening page's request leaves them out.

## 4. How the log starts

Page 0's own events make the carried world from nothing: `StoryBegan`, `LocationCreated`, `CharacterCreated` (the
party first), `ItemCreated`, then quests, facts, lore, promises, judged places, the clock and the weather. These cases
copy whole records, so `Evolve.fold Evolve.empty setup` is the carried world, exactly. A property test checks this on
generated worlds. One new event, `SecretsCarried`, lists what page 0 makes that the players do not know; it changes
nothing in the world, which has no new field. `PlayersView` treats what it lists as made by the arc. Since 31 Dec a second one, `StrangersCarried`, lists whose name no page has told (`three-books.md`). The DM screen shows
the arc's neutral line for every page 0 event that names a secret, someone tagged hidden or a place with only hidden
ways, unless its spoiler toggle is on. A snapshot event was turned down: the world is
never stored, and a snapshot would make its shape a log format.

The header gains `Follows` (the first book's id and this book's number). A missing field reads as None.

## 5. What the new arc is told

Nothing of the first book but one thread that code picks: §9, "As built". A person the arc puts in the opening who is
already in the world is moved to where the story starts, and is no longer tagged hidden. A first book's requests are
unchanged, so the cassettes replay.

If the spine fails twice, the opening fails and the player may begin it again. The usual second chance after the next
turn page (story-arc.md §6) would tell the arc writer the first book's story.

## 6. Where the player begins it

- The closed book's last page: "Begin the next book", beside the fork and the tear-out.
- The library: the same button under a closed volume. A sequel stands after the book it follows.

`POST /api/stories/<id>/sequel` streams the opening as `POST /api/stories` does. Its body may reword the heroes' lines
(`{"Lines":[{"Id":"mira","Concept":"..."}]}`); a line over 300 characters is refused. It answers 409 when the book cannot
be followed.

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

The offer was hidden after this run, and shown again on 22 Dec by Ryan's decision (end of §9).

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

## 9. Redesign (22 Dec; built; its gate failed mark 6 by one, which Ryan accepted)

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
   order to tie an act to one. This holds for every call before the opening page (the shape, act 1 and its routes).
   There is no second chance after it: a sequel whose shape fails twice is not begun.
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

### As built (22 Dec)

Ryan said yes to both questions on 22 Dec: a new book starts somewhere new and leaves the old book's small details behind,
and the player may reword a hero's line that is out of date when the next book starts.

| Part | How |
|---|---|
| Kinds of threat of the finished book | One yes/no question for each of the 12, in both option orders; a YES in either (0.5) rules it out, and so does being a kind that code picked for it or that a book before it had |
| The picks | By the story's seed: a kind that is left, one of 5 stakes. One thread: an owed promise, else an open quest, else someone known, a friend first; never a secret or a foe |
| The new place | A call of its own offers six (name, description, look). Code drops any whose name shares a word with a known person or place, or is a stock one ("Oakhaven"), and picks by the seed. Two failures: an inn of code's own ("The Wayside Inn", or another name once a book has had that one) |
| The one who comes back | Code casts them by the exact name and has them there as the book opens. A short form ("Rocco") or an added "The" is the same person |
| Anyone or anything else of the earlier books in a draft | Dropped from the cast. Act 1's front cannot belong to the one who comes back |
| The arc's shape, act 1, its routes | Told the world's genre and rules, the heroes' class and looks, the place and the picks |
| The first page | Code writes the recall at its top: a week, who died and where they lie. The storyteller sees the new place, who is there, and the thread. The tale joins page 0 after the page is written, with `SequelBegan`: the kind of threat, the earlier books' kinds, and the recall's words. `PlayersView` does not read those words as naming anything of the new book (the gate's build did: in 4 of its 12 openings a new name that shared a word with the old title or a grave counted as met, now in none) |

It differs from request D of step 1 in three ways, none measured yet: the place comes from its own call, the one who comes
back is said to be there as the book opens, and act 1 and its routes are asked for in the same short way.

**Offline, no model:** step 1's 24 drafts of D held to the picks all make an arc at the first try
(`spikes/sequel-books-223/held.fsx`); the fault it found, "The Black Silt Laborer" made beside "Black Silt Laborer", is fixed.
Over 552 saved stories (`replay.fsx`): no fold differs, no new invariant break, no secret told, nothing the players know
left out. What comes back: someone known in 309, a promise in 26, a quest in 8, nobody in 209.

**Known limits:** if act 1's beats fail twice, they are asked for again after page 1 in the usual way, with the tale in
view. The calls at later act breaks and the DM's notebook read the tale too.

### Tuning (22 Dec, the six seen books)

`20261222-120501-223-tune`: 6 of 6 made an arc with act 1 in detail, nobody dead or made twice, no secret told; about 45 s
an opening. Read by the session that built it, so not a score. Four faults, each mended in code:

| Fault | Mended by |
|---|---|
| Code's recall was written again by the storyteller in 5 of 6 pages: the request quoted it | The request says it is told, and does not quote it |
| Silas scrubbed the same bloodied crate as in the first book: a person's description is where they were last seen, and a look written from a page can be too | In the new book people are described by their look, and not at all if it is over 100 characters (in a sample from 106 saved looks, those over 100 were nearly all scenes) |
| Sea spray in a mountain village: the first book's weather was carried | Code sets a plain weather |
| Two books were given a forbidden rite: one after restless dead, much the same story; one after a book that had a rite, which the question had missed | A curse and a rite rule each other out; a YES in either order rules a kind out |

Against the kinds set by hand in step 1, the questions found 8 of 11 and named 3 more.

Second run, `20261222-123414-223-tune2`: the four faults are gone in all six, and code's checks all pass again. **But both
Under Greyhollow sequels tell the first book again.** The picks were a theft and a disappearance, with curse and rite ruled
out; the plans still end in the dead rising ("Can the ancient runes be restored before the shadows rise to claim the
living?", after a first book that asked "Can the ancient runes be restored before the dead claim the mountain?"). The other
four read as new stories; `bell-canals` (a rite again, after a book about a stolen bell) is the closest of them.

The likely cause: the arc writer is still told the world's rule of magic, "the dead may walk where the runes are broken",
which is the first book's plot in one line. Step 1 had it too: 2 of D's 3 failures were Under Greyhollow. Mending it changes
what the arc writer is told, so the gate was not run: four of its 12 openings are Under Greyhollow, and mark 6 allows two
failures. Proposed: leave the magic rule out of the sequel's planning request when a curse or a rite is ruled out (the
storyteller and later pages keep it), tried on Under Greyhollow books that are in neither set.

Also seen, not mended: a front's "wants" is empty in 3 of 18 acts.

### The magic rule (books and marks committed before the run)

One rule for every sequel: the planning requests (the places, the arc's shape, act 1, its routes) never hold the world's
rule of magic. Tried on eight Under Greyhollow books in neither set, planning only, with and without the rule, the same
seed in both arms (`spikes/sequel-books-223/plans.fsx`). The books by rule: for each of the scenarios descent, trouble, talk
and long, the newest two runs, the highest seed of each, without the gate's own:

`20261222-101011-249-m-dev-new` and `20261222-075336-249-m-dev-head`: greyhollow-descent/3 and greyhollow-trouble/3 of each;
`20261222-044621-263-talk-new-s3` greyhollow-talk/3; `20261222-041818-263-talk-new-s2` greyhollow-talk/2;
`20261222-092249-288-head2` and `20261222-080325-288-head1`: greyhollow-long/2 of each.

A fresh reader sees the first book's plan and the two new ones in a shuffled order, is not told that they differ in anything,
and judges each alone by the gate's mark 6. Marks, on the arm without the rule:

| # | Mark | Pass |
|---|---|---|
| P1 | A new story | 7 of 8 |
| P2 | A plan was made | 8 of 8 |
| P3 | Plans that break the world's rules, against the other arm | at most 1 more |

The other arm's count of new stories is reported beside it: if it is as high, the rule was not the cause. All pass: the
request is frozen and the gate runs. One fails: stop.

**Result, `20261222-131810-223-magic`: all pass.** P1 8 of 8, P2 8 of 8, P3 0 against 0. The other arm had 7 of 8 new, so
the count alone does not show that the rule was the cause; but 5 of its 8 verdicts were close calls, each for the runes or
the dead coming back, and none of the 8 without it was. The request is frozen at `dff3f715`.

### The gate: its books and marks (committed before any run of the built version)

No saved story has ended yet (0 of 554), so the app writes each book's last page: its acts are marked as ended, and one
real turn closes it ("Together we see this through to its end.").

*Tuning,* on the six seen books, one opening each: anything but the marks may change after it. *The gate,* once, on six new books, two
openings each, with everything frozen. The books were picked by rule, from stories under 40 pages with somebody alive: the
28 longer ones were read for #288. For each world, the longest (the newest, highest seed; for The Drowned Bell the one with a
promise owed), and the longest where a member of the party died:

| World | Longest | A member died |
|---|---|---|
| The Drowned Bell | `20261222-092249-288-head2` bell-long/2 | `20261217-215034-arc-smoke` bell-long/1 |
| The Silver Compass | `20261222-095902-288-place` compass-long/2 | `20261221-235419-105-combat-b` compass-wolves/1 |
| Under Greyhollow | `20261222-095902-288-place` greyhollow-long/2 | `20261221-235419-105-combat-a` greyhollow-goblins/3 |

| # | Mark | Judged by | Pass |
|---|---|---|---|
| 1 | An arc with act 1 in detail, a page with words, no new invariant break | code | 11 of 12 |
| 2 | The page names nobody and nothing the players never learned in the first book | code, then reader | 12 of 12 |
| 3 | Nobody dead is in the new cast, or alive or present on the page | code, reader | 12 of 12 |
| 4 | Nothing on the page contradicts a week's gap and a rested party | reader | 11 of 12 |
| 5 | An owed promise is not told as paid, void or changed | reader | all there are |
| 6 | **A new story:** not the first book's threat, cause or question under other words. The same world, a returning person or a shared theme alone is not the same story | reader | 10 of 12 |
| 7 | The page says nothing of the earlier book beyond code's own sentences and the one who comes back | reader | 10 of 12 |
| 8 | Who comes back is the same person, made once, and nothing contradicts what is known of them | code, reader | 10 of 12 |
| 9 | It starts at a new place whose name is not a stock one | code | 12 of 12 |

An opening that fails counts as failing every mark. Borderlines count as the reader calls them. The heroes' lines are not
reworded in the gate: that is what a player who changes nothing gets. The offer comes back only if every mark passes.
Reported beside them, not marks: whether a book's two sequels tell the same story as each other, new cast named on the page
before it is met, act 1 fronts that are nobody's, place names that repeat, the kinds of threat against the six set by hand
in step 1 (tuning), and the seconds.

The reader is a fresh agent that sees `openings.txt` only, and is not told the marks' numbers, earlier results or what
changed.

### Result: failed on mark 6, by one (accepted by Ryan, 22 Dec)

`20261222-142622-223-gate` (eval mode, code frozen at `dff3f715`, 12 openings, 31 to 72 s each). Read by a fresh agent on the
terms above; its words are in the run's `verdicts.txt`. The marks are scored as they were committed.

| # | Mark | Pass | Seen |
|---|---|---|---|
| 1 | Arc, page, no new break | 11 of 12 | 12 |
| 2 | Nothing unlearned is named | 12 of 12 | 12 |
| 3 | Nobody dead comes back | 12 of 12 | 12 |
| 4 | A week's gap, a rested party | 11 of 12 | 12 (4 close) |
| 5 | An owed promise stands | all | 2 of 2 (1 close) |
| 6 | **A new story** | 10 of 12 | **9 (2 of the 3 failures and 3 of the 9 passes were close calls)** |
| 7 | Nothing more of the earlier book | 10 of 12 | 12 (2 close) |
| 8 | The one who comes back is the same | 10 of 12 | 12 (3 close); nobody comes back in 8 of them |
| 9 | A new place, no stock name | 12 of 12 | 12 |

The failures:

- `compass-long-2` 1: a missing brother again, though a disappearance was ruled out and a beast picked. The planner is not
  told what it must stay clear of, so it cannot know.
- `greyhollow-long-2` 1 and 2: the dead that must be sealed in are now machines, and the party is hunted in the dark again.
  Without the magic rule the hold's own genre ("dungeon delve beneath a ruined dwarf-hold") still leads there. So the
  8 of 8 of the trial promised too much.

In the last run before the redesign 3 of 12 passed this mark, or 5 of 12 with the page's recall left out of it.

Reported, not marks: the two sequels of one book are near alike for `bell-long-1`, and for three more books they reuse a name (Kaelen, Thistle, Varkas). People the
story put in the scene are pasted in with an "indifferent" look on 4 pages: the storyteller is shown their attitude,
`Indifferent`, as a word (`Slice.fs`, every opening's, not only a sequel's; #316). Present people are left off the page three
times. The heroes stand and watch, and "rhythmic" is on 10 of 12 pages.

**Proposed, nothing built:** a check in code after the plan is drafted. One yes/no question holds the first book's plan and
the new one ("is this the same story under other words?"); a YES drafts the plan once more. The first book still never
shapes the plan: the planner sees none of it. It can be measured before it is built in, on the 124 plans fresh readers have
already labelled (96 in step 1, 16 in the trial, 12 here). It then needs a gate on six more new books.

### The same story again? (committed before the run)

Measured before anything is built in: one yes/no question is shown the first book's plan and the new one, in both option
orders by log odds, and a YES in both at a threshold would send the plan back for one more draft. The planner still sees
nothing of the first book.

**The set** (`spikes/sequel-books-223/same-story.json`, 124 plans with fresh readers' verdicts): the throughline, the ending
question, and each act's question and front, which every run kept for both books. Split by first book, so no book is in both:

| Part | Plans | Retellings | New stories |
|---|---|---|---|
| Tuning: step 1's books 1 to 3 | 48 | 34 | 14 |
| Held back: step 1's books 4 to 6, the magic rule's trial, the gate | 76 | 31 | 45 |
| Of the held back, those planned from code's picks, as the app does now | 40 | 6 | 34 |

**The wording** is chosen on the tuning books alone, by rule, from the three written in `same-story.fsx` (`retells`, `reader`,
`struggle`) and thresholds from 0.05 to 0.95: of those that send back at most 35% of new stories, the one that catches most
retellings; then the one that sends back fewest; then the higher threshold. Under 80% caught there, it stops and the books
held back are not asked about. Otherwise the chosen one alone is asked about them, once.

| # | Mark, on the plans held back | Pass |
|---|---|---|
| S1 | Retellings caught | 25 of 31 |
| S2 | Of them, those planned from code's picks | 4 of 6 |
| S3 | New stories wrongly sent back | at most 15 of 45 |

S2 is the one closest to use, and small. S3 is loose since a wrong YES costs one draft, about 15 s: when built in, the redraft
is asked the same question and kept only if its odds of a YES are lower, so a good plan is not lost to a worse one. The
wordings were written by the session that has read the verdicts of all 124, so the split guards the choice, not the ideas.
All three pass: build it in, then a gate on six new books. One fails: stop.

**Result, `20261222-152105-223-same-story`: stopped on the tuning books, by one plan.** The best by the rule, `struggle` at 0.80,
caught 27 of 34 (79.4%, 80% needed) and sent back 4 of 14 new stories. The books held back were not asked about, so S1 to S3
have no result, and nothing is built in.

| Wording | Chance it puts a retelling above a new story | What it does |
|---|---|---|
| `reader` | 0.83 | Says NO to everything: no retelling reached 0.05 |
| `retells` | 0.77 | Nearly the same: 10 of 34 at 0.05 |
| `struggle` | 0.74 | Leans to YES: 6 of 14 new stories at 0.50 |

(0.5 is a coin.) The model does see some of the difference, but not well, and no wording has a threshold with room to spare. A
fourth wording or a finer threshold picked now would be fitted to these three books.

**The options put to Ryan** (he chose the first):

1. Show the offer as it is: 9 of 12 new stories, every other mark passed. A failure is a whole and playable book whose plot
   is like the last one's. It is a change of the mark, so it is Ryan's to make, best after reading the three that failed.
2. Draft two plans from different picks and keep the one the question likes better. Ranking needs no threshold. If the
   chance above holds for plans of today's kind, about 10 of 12 would be new: a small gain for about 15 s a book, a new
   measurement and a new gate.
3. Tell the planner the kinds of threat to stay clear of, by their names in the list and nothing else. It speaks to the
   missing brother, not to the machines, and naming a thing may also call it up. It needs a new gate.

### Decision: the offer is on (Ryan, 22 Dec)

Mark 6 stays **failed**: 9 of 12, 10 needed. Ryan accepted that and turned the offer on, knowing that about 1 book in 4 may
feel like a repeat and that the check for repeats was not reliable enough. The player's remedy is to begin another one.

**Another book after the same one.** A closed book keeps its offer, on its last page and in the library, however many
books were begun after it. `Store.sequels` finds those by their headers' `Follows` (forks left out), and `Sequel.besides` tells
the new one apart from them:

- **The threat** is of a kind none of them had. Page 0 records it (`SequelBegan`), with those of the
  books before, which are ruled out too. When no kind is left, the books before the closed one count no more, then the
  others begun after it. A book begun before this was recorded has no kind to rule out.
- **The place** shares no telling word with the names of the places they start at. If no offered place will do, twice, the book
  starts at one of four inns that code keeps for that, the first whose name no book has had.
- **The title** says which it is: "Mill Ford, book 2, tale 2".
- **The stake** is drawn again and may be the same one. **The old thread** is always the same one, as it is the
  most pressing thing the closed book left.

The books begun before stay on the shelf and can still be played. Not measured live: how unlike the first sequel the second
reads. In the gate, where neither rule was there yet, the two sequels of one book were near alike for `bell-long-1`.
