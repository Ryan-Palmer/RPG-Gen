# Made again (#425) and arriving again (#493): counted once more

27 Dec, no GPU. Scripts and readers' briefs: `spikes/known-already-425/`. Earlier records: `made-twice.md`, `arrives-again.md`.
**Leave both parked. They do not share #537's root: the names already match. What is missing is what the words mean, and code cannot read that.**

## The count, on runs since 24 December

Pages copied from older runs are left out. Two blind readers judged every case.

| | Of | Found |
|---|---|---|
| **#425** beings made that are already in the story | 324 beings made, on 8,806 pages | **16**, about 1 page in 550. 2 were fought beside their double |
| The same name or look, but a real other one | the same | 18, and 3 unclear |
| **#493** somebody who stands there arrives again: ordinary pages | 135 read, of 842 | **1** |
| The first page of a fight | 45 read, of 109 | **3**, and 1 on which the readers differ |
| Later pages of a fight | 30 read, of 207 | 0 |

For #493 the runs are those whose build shows the storyteller the last page (#393, 25 Dec). That change has nearly cured it. One of the 3 comes from #493's own test run.
#537 landed today: one story in the count was played after it. Its rule would have changed none of the 16.

## The cause

**#425.** The storyteller asks for a new being, and code lets it through on purpose, because kinds and roles may repeat. #537 was a name that failed to match by a "the". Here 14 of the 16 have exactly the same name.
But so have 12 of the 18 real others: a second scavenger, another skeleton guard, one man of a band that is kept as one person. **The same name is right 14 times and wrong 12 times.**

**#493.** On the first page of a fight the storyteller still does not see the page before. Shown it, it copied from it. Told the fact instead, it did not listen. Both were tried on 25 December.

## Could code decide #425?

I tried seven things that code can see: the name, the place, the stat block, the look, the pages between, whether the first one stood with the party, and words such as "second". I tried them alone and up to four together.

| Rule | Of the 16 doubles | Of the 18 real others |
|---|---|---|
| The same name | 14 | 12 stopped wrongly |
| The same name and stat block | 11 | 8 |
| ... and the first one stood with the party | **5** | **0** |
| ... and no word for a second one | 3 | 0 |

- The third line looks clean, but it is the best of 98 tries on the same 37 cases. It is also wrong on a saved page that was left out as a copy: "a second skeleton is closing in" (a stand-off of 22 December) has the same name and block, and the first one stood there.
- With the word list that page is right again, and 3 doubles in 8,806 pages are left. That is the parked rule of `made-twice.md` in short, and it acts as rarely as that one did.

**What needs a judgement:** all the rest. The readers agreed on 31 of 37, so one closed question, "is this the one who is already here?", could work. It would be asked about 27 times in 8,806 pages. I do not propose it: 16 doubles are too few to tune and test it on, and each wrong "yes" takes a real foe out of the story.

## What would reopen them

- **#425:** a double that is fought, in Ryan's own play; or 40 fresh cases of the same name, enough to set and test the closed question.
- **#493:** a way to show the last page that cannot be copied, as PROGRESS says. The place to look is the first page of a fight only.

## Limits

- 41 of the 207 runs cannot be read by this build. The players are bots.
- A double under another name *and* another look is not found, as the rusted armour that #425 was filed for. `made-twice.md` found about 4 such in 9,334 pages by reading.
- 5 of the 18 real others come from one story.
- #493's sample holds at most two pages from one story and one kind, drawn by a hash, and only people whom the page before named. A third of the later fight pages, those that do not name them, were not read.
