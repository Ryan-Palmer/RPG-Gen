# Why no book ends, and what to do (#288)

23 December 2026. Design only: no code changed, no GPU, no model calls.

## In short

- **Cause:** an act ends only after a long chain of small gates. A book needs 9 beats. The bots reach one beat in about 38 pages. That is about 340 pages a book, and our longest story is 60.
- **The arc already has a clock that works.** Each act has a front (the villain's plan). Act 1's front finishes by about page 11 to 14. Then nothing happens: the page is told it took place "away from the party".
- **Recommendation: the front is the act.** When its clock is full, its outcome happens in front of the party. The party gets two pages to answer it. Then code ends the act. Beats, routes and arc clues are deleted.
- **On our saved stories that clock would end a book at about page 35** (28 to 45).
- **It needs Ryan's yes.** It changes what decides when an act ends (section 6).
- **First experiment:** 24 saved pages, 3 pages each, new beside head. About 25 GPU minutes.

## 1. What I counted

All saved eval stories with an arc that today's build can read: 654. I left out the scripted stand-offs of #286 and the sequel runs. (The "486" on the ticket is an older count.) 63 stories have 20 or more turn pages. Together they have 2,257 pages.

| In the 63 long stories | |
|---|---|
| Beats reached | 60 |
| Acts ended | 3 |
| Books ended | 0 |

All three acts ended on a turning point that code had pushed. None ended by the earned route.

### Where the pages go

| The story waits for | Pages | Moves on, per page |
|---|---|---|
| A secret to enter the notebook | 56 (2%) | 16% |
| The first clue | 545 (24%) | 20% |
| The second clue | 581 (26%) | 15% |
| The beat's people or place | 213 (9%) | 17% |
| The beat, after both clues | 291 (13%) | 11% |
| The beat, after code pushed it | 571 (25%) | 5% |

Clues are half of it, not all of it. If every clue were found at once, the other gates would still take about 18 pages a beat. That is about 160 pages a book. So no fix to clues alone can end a book.

### The clock runs, and nobody hears it

- Act 1's front filled in 310 stories, at turn page 11 (median). In the long stories it was page 14.
- It kept time: in 260 of 310 it was at most one page late.
- All three fronts together take 28 pages by their own drafted steps (21 to 40).
- The outcome of act 1's front was given to a page 218 times. **196 times the note said it happened away from the party, who "meets only its signs".**
- 42 stories then went on for 10 pages or more in the same act.

### Asking fails, telling works better

| What the page's note says | Beat on the page |
|---|---|
| "If the party's action allows it" (earned) | 120 of 1,324 (9%) |
| The same words, after a push | 41 of 932 (4%) |
| "This happens now, in front of the party, whatever they are doing" | 8 of 16 (50%) |

The last row is small and was not randomised. I also read 30 pages that were told a front's step in those words. The step was on 21 pages, partly on 3, and missing from 6. The player's own action was still played on 26. This is one reading, and not blind.

### The beats are props

I read 50 random act 1 beats. 28 are an object, a sound or scenery. 20 are a person who sits, stands or mutters. 2 are events. Reaching one settles nothing.

Fronts are better. I read 50 last steps. About 35 are events a party could see: a wave destroys the landing, the dead march into the upper tunnels. About 15 are not: "the city's foundation is permanently altered".

### Two stories, page by page

- **Greyhollow, 60 turns, cooperative bot.** Act 1's last step is the entrance collapsing. It was told as "away" on page 13. The party then spent 40 pages on one stair. The first beat was a light flickering on a wall. The second was a smell.
- **Bell, 24 turns, cooperative bot.** The party tried to save a drowning man for 24 pages. The arc's next beat was a man gutting fish at a market. The story had a strong line of its own, and the arc pulled against it.

## 2. What bots do and do not show

Bots play these stories. They rarely follow a goal, and 15 of the 63 long stories never left the first place. So the clue rates say little about a person. Ryan may well find clues faster.

These findings do not depend on the bot: nine beats a book, a clock that fills on time, an outcome told as "away", and beats that are props.

Nothing here shows whether a person would enjoy the change. Only play can.

## 3. The real cause

The one thing that must happen is left to the player's luck and the model's choice. The one thing that code moves is kept off the page.

A good human DM does the reverse. The villain's plan moves. Its result arrives at the table. The scene is then over, won or lost. Clues let the party act sooner or better. They never decide whether the story goes on.

There is also a second fault. The party can hardly win. Act 1's front was stopped in only 2 of 654 stories.

## 4. The options

### A. The front is the act (recommended)

An act has a question, a front of 3 to 5 steps, and an outcome. The outcome replaces today's turning point.

1. Each step reaches the party as something they can see.
2. When the clock is full, the outcome happens in front of the party.
3. The party has two turn pages to answer it. A fight holds the count until it is over.
4. Code ends the act. One closed question records how it went: won, lost, or won at a cost.
5. The next act begins. After act 3 the closing page answers the ending question from the three results.

**The party can end an act early.** Each page asks one closed question: is the act's question settled? The owner's death also settles it. A wrong NO costs only a few pages, because the clock ends the act anyway. Today a wrong NO costs the whole book.

**The player stays free.** They may ignore the plot, slow the plan (the hinder question exists), or leave. The clock still waits in safe places and side quests.

- *For:* it uses the part that works. Code decides the pace. Most of it can be tested without a model.
- *Against:* outcomes must be drafted as events a party can see. That needs one new draft check. A book can be lost. If winning stays rare, every ending will be sad, so that must be watched.

### B. Keep the beats, drop the clue gate

Code brings each beat on a timer, in the "this happens now" words.

- *For:* a smaller change. The act writer stays as it is.
- *Against:* it brings props to the party faster. Nine gates stay, with the push, the lost beats and the reviser. It is a patch.

### C. The model picks the pace

Each page, the model chooses: carry on, next step, outcome, or end the act.

- *For:* it can fit the moment better than a clock.
- *Against:* our record on this is poor. What code decides happens; what is left to the model on the page mostly does not. It also needs a new labelled set before we could trust it.

**A smaller book** is a size of A, not another option: one act and an ending, about 12 pages. The scale question in the quest builder could offer it as "Short". Sequel books already join books together.

## 5. What gets deleted (option A)

- Node beats, routes and arc clues, with the two calls that draft them at the start of each act, and their checks.
- Aims, opening, pushing, drift, waiting for a beat's people, and lost beats.
- The strict beat question, on every page.
- Most of the reviser. It keeps one job: fit the next act to what has happened, at the act break.

That is roughly a third of `Core/Arc.fs`, `ArcStep.fs` and `ArcPrompts.fs`: about 900 to 1,000 of 2,800 lines. I added up function sizes; I did not try the cut.

**What stays:** the spine, the cast, the fronts, the notebook with its own secrets and clues, hubs at act breaks, the closing page, and sequels.

**What it touches:** side quests (#272) use the same beats and routes. They are not in play yet. They should get the same simple shape before they are. #286 (foes strike) fits well: an outcome can bring the foe.

## 6. What Ryan must decide

1. **17 December: "An act ends only when its turning point happens, never after a page count."** The turning point would still have to happen. But a clock would decide when. This is a real change to that rule.
2. **22 December: "A clue must be earned."** This is kept: no rule hands over a clue. But the plot would no longer wait for clues. They become help, not keys. He also chose to tune this by playing first, so he may want to play before he decides.
3. **Can a book be lost?** Under A, yes.
4. **Is about 35 turn pages the right length?** Step counts and pace can change it.

## 7. First experiment

**Step 0, done, no GPU.** I replayed only the clock over the saved stories, with two extra pages an act.

| Stories | Act 1 ends | Book ends |
|---|---|---|
| 24 or more turn pages (50) | 46 | 23 |
| 40 or more turn pages (23) | 21 | **20**, at page 35 (median; 28 to 45) |

The other three stayed long in safe places, where the clock waits. The replay shows timing only. It cannot show what the pages would say.

**Step 1: does the outcome land?** One small change: when act 1's front fills, the note says "this happens now, in front of the party". If the page does not show it, the next page is told once more. Nothing else is built.

- Code picks 24 saved pages where act 1's front has just filled, with a fixed seed. A reader first removes outcomes that nobody could see. The set is then frozen.
- Play 3 pages on from each, new beside head. The #286 branch can already play on from a saved page.
- Two fresh readers mark the pages without knowing which build wrote them.

| Mark | Pass |
|---|---|
| The outcome is on the page within two pages | at least 18 of 24 |
| The player's action is still played | at least 22 of 24 |
| Readers say the new pages move the story on more than head's | at least 17 of 24 pairs |
| Turn failures, broken rules, or deaths caused by the outcome | 0 |

**Stop** if the first mark is under 14 of 24. Then telling is no better than we have seen, and A needs another way to show an outcome.

**Cost: about 25 GPU minutes** (144 pages in eval mode; allow 15 to 35).

**Step 2, only if step 1 passes and Ryan agrees.** Build A. Then play six whole books with the cooperative bot, up to 45 turns each. Head needs no new run: it ended 0 of 23 stories this long.

| Mark | Pass |
|---|---|
| Books that end | at least 5 of 6 |
| The closing page answers the ending question (two blind readers) | every book that ends, but one |
| Stuck pages and deaths | no more than head's |
| Won, lost, or at a cost | reported only |

**Cost: about 60 GPU minutes** (some 240 pages; recent long runs took 35 minutes for 150). Then Ryan plays one book, and his view decides.

## 8. What I am least sure of

- The 50% for "this happens now" rests on 16 pages. Step 1 exists to test it.
- "Is the act's question settled?" is a new question. It needs its own small labelled set. Some act questions are vague ("What lies at the bottom of the descent?"), so the writer should ask for ones the party can settle.
- Winning. No saved run shows a party that beats a front by its own plan.

## Evidence

Scripts and outputs are in `I:\Repos\RPGGen\.run\hard\`. They run offline with `dotnet fsi`.

| File | What it counts |
|---|---|
| `funnel.fsx`, `funnel-20.txt` | where the pages go |
| `told.fsx` | asked against told |
| `steps.fsx`, `steps.txt` | fronts' outcomes, and the 30 pages I read |
| `ends.fsx`, `ends.txt` | the clock replay, and the 50 last steps |
| `stopped.fsx`, `stopped.txt` | fronts stopped, and late or on time |
| `arcs.fsx` | one story page by page; random beats |

Nine older runs could not be read by today's build and are left out.

## 9. Step 1: the frozen set and the marks (23 Dec, fixed before any run)

**Counts.** Rerun on `e4a9fbd8`: the story, beat, act, step, front and note counts in sections 1 to 7 all reproduce.

**Set** (`spikes/books-end/set.json`). `pick.fsx` found 51 stories with a page where act 1's front had just filled. It
took 48 of them in an order fixed by the seed. One fresh reader marked 18 outcomes that nobody could see. The set is the
first 24 of the rest.

**Arms** (`play.fsx`). One build. In `new` the outcome's note is the existing "COMPLICATION ... this happens now, in front
of the party" line, not "MEANWHILE, away from the party"; if the model says page 1 did not show it, it is told once
more. Head is left as it is. Both arms start from the same saved pages and get the same first input. Inputs 2 and 3 are
each arm's own player-bot. No chronicle entry is written during the three pages.

**Marks.** Two fresh readers mark each pair without knowing which arm is which.

| # | Mark | Pass |
|---|---|---|
| 1 | Both readers see the outcome on page 1 or 2 of `new` | at least 18 of 24; **stop** below 14 |
| 2 | Both readers say `new`'s pages 1 and 2 still play the player's action | at least 22 of 24 |
| 3 | Both readers say `new`'s pages move the story on more than head's | at least 17 of 24 pairs |
| 4 | Failed turns, pages that break a rule (`Invariants.checkPage`), or party deaths the outcome caused | 0 in `new` |

Head's counts for marks 1 and 2 are reported beside them. If the 35-minute GPU cap leaves starts unplayed, the marks are
reported on those played and count as not judged.

## 10. Step 2 sketch (23 Dec, offline, not built)

### What would really be deleted

The three arc files are 3,239 lines on `e4a9fbd8` (section 5 says 2,800). Adding up the functions that only serve beats
and routes gives about 900 lines, as section 5 says. It is still not a clean cut:

- **Side quests** (`SideQuests.fs`, threads and `serves` in `Arc.fs`) are built on beats and routes. They are off in play
  (`ArcStep.writer` has no hooks), but the code must get the new shape first, or go too.
- **Saved stories** replay their beat events (`Evolve.fs`). Removing the event cases breaks every story that has an arc,
  unless the log version says so. The simple way is to keep the events and the types they carry, and delete what drafts
  and steers them.
- Also touched: the schemas, the DM screen (server and `web/`), the sequel code, the arc metrics and several labelled
  sets. So the first diff would delete the drafting and steering, and leave the reading of old logs.

### How a party can win

Today a plan stops only when its owner dies or leaves (2 of 654 stories). Setting it back only restarts the count to the
next step, so it delays by a few pages at most. The page check says "set back" on 14% of plan and page pairs (751 of
5,321). But in 162 stories with saved checks, act 1's plan filled with no set-back at all in 120, and was set back as
often as it has steps in 7. The bots do not know the plan, so they cannot aim at it.

Option A as written gives no way to prevent an outcome, only to answer it. I would add, in this order:

1. **A set-back takes back a step** (never below none), so a party that keeps at the plan holds it off.
2. **As many set-backs as the plan has steps stops it.** The act ends, won. Code counts; the model only answers the
   question it answers today.
3. **The outcome is answerable.** When it lands, a won fight or a won roll against it counts as "won at a cost". This
   needs outcomes that are dangers (#286 fits), and it should not rest on one open question to the model.
4. **The party must be able to see the plan.** Steps told as signs away from the party give nothing to aim at. Step 1
   tests whether telling in front of them works; if it does, earlier steps should be told the same way.

Rules 1 and 2 change what a set-back means, which is Ryan's to decide with the rest of step 2. Whether they make winning
likely for a person cannot be told from bot stories.

