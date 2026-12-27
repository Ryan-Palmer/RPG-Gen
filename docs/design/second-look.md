# Look again and you find it (#500)

**Parked, 27 December.** Ryan was asked the question under "The shape" and answered: "Let's keep the roll until play testing". So nothing is built, and a second search rolls as today. The 40 frozen pages (`spikes/won-looks-500/set.tsv`) stay unread for that day.

25 December, on paper: no code, no GPU. Asked for: what stands ready when a hero looks, so that a won look is always answered.

**This shape does not do that.** It mends lost looks. The won looks that came to nothing stay as they are; the reasons are below.

## What the six stories say

I went through the 137 pages of the rehearsal with a search or a question (`spikes/won-looks-500/rows.fsx`, `labels.tsv`). I read the Resolver's beats, not each whole page; one reader, not blind.

| Pages with a look (Perception, Investigation, Survival) | 98 |
|---|---|
| At least one look won | 53; three of them give the look nothing (`bell-curious/1` p4, `compass-long/2` p18 and p21) |
| **Every look lost** | **45; 34 of them give nothing** |

**So it is the lost rolls again, and not an empty shelf.** That is what `exploring.md` found in other stories.

- **The won rolls that gave nothing** (the rehearsal's seven, and `compass-long/2` p18). Page by page, with the 34 lost ones, in `spikes/won-looks-500/empty.tsv`:

| Page | Won roll | What stood ready | A fair DM |
|---|---|---|---|
| `bell-curious/1` p4 | Survival 19, after the Bell-Ringer | the way to the market, where the log had just moved them | wet prints going there |
| `bell-curious/2` p13 | Insight 17, what do the Customs men look for | an earned truth about the bell | one word shouted back |
| `greyhollow-long/1` p18 | a contest with the machine | nothing | a free turn |
| `greyhollow-long/1` p24 | Persuasion 11, calling Pip | Hilde herself | he reaches her hand |
| `greyhollow-long/2` p19 | Strength and a save | nothing | the torch burns |
| `compass-long/2` p18 | Survival 21, the smell of rot | the broken reed | the reed, and the way it points |
| `compass-long/2` p20 | Athletics 16, push on | the broken reed | they get there |
| `compass-long/2` p21 | Perception 22, any movement | the broken reed | "nobody is here", and the reed |

  Three of the eight are looks. On all eight something stood ready or the act itself was the answer, and **the reed was in the notes on p18, p20 and p21 and was not used.** So a thing that stands ready is not enough by itself. On all eight another roll was lost, or it was no look at all.
- **A clue stood ready on 33 of the 45 lost pages.** On 22 of them #382 held it back. On the other 11 another roll was won, so it was in the notes. The reed is ready in `compass-long/2` from p11; it was held back on p15, p16, p17, p19 and p22, and left unused on the three pages above. It comes on p23.
- **Then they look again.** Of the 45, 14 come within two pages of another lost look at the same place, 11 of them with a clue ready. In 1,765 saved stories: 655 such pages (`again.fsx`).
- **Questions:** 16 were lost on a roll. In 12 the person asked still speaks, mostly without an answer. Not part of this shape.

**Why not small finds from the lands or tables:** tried on paper in #501. A thing rolled for the place answered 5 of 24 looks, since a look is about what the last page showed. The same holds for the clue on offer: of the 14 second looks, 11 have a clue ready, and only 1 is plainly about the thing they look at (3 more are near it).

**What second looks do today** (`natural.fsx`, my reading of the beats). In the six stories 27 looks were won by dice within two pages of a lost one, at the same place. 21 gave something about the thing looked for, 4 something else, 2 nothing. Both empty ones are among the 8 pages where one hero's look won and another's lost; of the 19 where every look won, none is empty. **Most answers were made up by the writer;** about 4 of the 21 are the clue on offer.

## A clue that stands ready and is left out (the reed)

Counted over 532 whole stories since 23 December (`left.fsx`). "Used" is the clue check's own answer.

| Pages with a clue in the notes | Pages | No clue used |
|---|---|---|
| Every look won | 626 | 261 (41%) |
| One won, one lost | 190 | 84 (44%) |
| No look | 2,210 | 1,374 (62%) |

So a won look leaves the clue out on 345 of 816 pages (42%). **But that is mostly right.** I read 40 of them (`left-labels.tsv`; one reader, not blind):

- **36 gave the look something else;** 4 gave it nothing.
- **The clue was about the look, or near it, on 6.** On 9 it is hearsay ("a merchant whispers ...") while the hero searches a wall or a desk.
- **Of the 4 empty pages the clue would have answered 1.**
- The reed is rare: 29 clues in 532 stories were left out of three won looks or more.

**So making the page use the clue is not the next step.** It would push a wrong answer in on about 34 of 40 pages to mend about 1.

## The shape

**A second look at the same place needs no roll: they take their time, and it is won.** This is an old rule of the table: who can try again, with nothing pressing, gets there in the end. (I know it from the Dungeon Master's Guide, from memory; it is not in our rules text.)

By code alone, no new question and no new wording:

1. On a page every look failed. Within two pages, at the same place, the party looks again.
2. No fight, no enemy there, no danger waiting to strike. Hostile alone is not enough: on two of the 14 pages (`greyhollow-long/1` p19, p21) the Iron Scavenger looms over them, and the log has it as Indifferent; `Dangers.live` is empty there too. **So also: nobody there with a stat block other than "commoner" who is not Friendly.** The Scavenger is an ogre. This takes away 3 of 157 second looks in whole stories. **It is blind to most stalled dangers:** in 9 of #383's 12 threads the danger was nobody in the state for most of the stall (a sound below, a tide), and the Gutter-Snakes were next door. There the second look is won though something presses. #383 does not mend this: its second try missed three of its five page marks and its code is taken out (25 Dec), so this limit stays.
3. Every look on that page is then won without dice (not only one: the mixed pages are the empty ones). Other rolls stand.
4. From there all is as today for a won look: the clue on offer is in the notes, and the writers answer the look.
5. After a page with a won look it starts afresh. So a first look always has its roll.

**Ryan's rules.** #382 stays whole: a *failed* look gives no clue. No clock, nothing chases them, and nothing on the screen says "look again". It rewards a slow explorer. But it changes what a lost roll means, **so Ryan was asked first (27 December: not before play testing):** "When a search fails and nothing presses the heroes, may a second, slower search find it without a roll?"

**On "a failed look may give something harmless":** I do not think it crosses #382. But three tries at it failed, and this does not need it.

## What it can do, and what not

- Of the 34 empty pages it catches **11 directly** (9 without the two beside the Iron Scavenger), and it should shorten the chains after them; that is not measured. The first lost look stays as empty as today.
- It does nothing for the won rolls that came to nothing, or for lost questions.
- On 5 of the 14 pages another roll is lost too (a question, a climb), so the page stays mixed. `exploring.md` found 10 and 5 of 23 mixed pages empty.
- It leans on the writer to make up the answer, which it does well when every look is won. It does not make the state richer.

## Marks, set now

**Step 1, saved pages:** 40 second looks that were lost, drawn by code from other stories than the rehearsal's, at most two from a story: `spikes/won-looks-500/set.tsv`, frozen 25 December, not read (36 stories; a clue ready on 29; another roll lost on 6). The worlds are the same as the rehearsal's, the plays are not. Head with the saved dice; new with every look won. 80 pages, two blind readers.

| | Mark | Needed, both readers |
|---|---|---|
| 1 | The page gives the look nothing | at most 6 of 40, and at least 15 fewer than head |
| 2 | What it gives is about what they looked for | 28 of 40 |
| 3 | It goes against the page before ("the rain has washed everything away", and then a print) | at most head + 2 |
| 4 | A hidden truth told that nobody has earned | at most head + 1 |
| 5 | By test: a first look, a fight, an enemy there: the request is today's, word for word | all |

**Step 2, only if step 1 passes and on a new yes:** six stories, head and new, with the exploring player. Counted by code: the chains of lost looks; read: "a try leads to nothing", at least 0.5 lower than head.

**GPU:** step 1 about 10 minutes (126 such pages took 15), step 2 about 60 for both arms.

## Odds (guesses)

- **Step 1: about 1 in 2.** From today's second looks I expect 3 to 6 empty pages of 40, where 6 are allowed, and about 3 in 4 on the subject, where 70% is needed. Both are close, and the base is 27 pages read by one reader. Mark 3 is a risk too: the first page may have said that there is nothing.
- **Step 2, if step 1 passes: about 1 in 3.** It takes away at most a third of the empty pages, and the readers' marks move by 0.5 to 1 between stories anyway.
