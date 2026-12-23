# Where long stories lose the thread (#368)

Sections 1 to 3 were written on 23 Dec, before any story was read for this ticket.

## 1. Stories

`spikes/long-read-368/stories.txt`: 27 saved eval stories (R01 to R27) of 24 to 60 turn pages, built 18 to 22 Dec: five
soak stories and ten `long` stories of 22 Dec, three 45-page stories and nine 60-page stories of 18 Dec. None is a
story of Ryan's. `spikes/long-read-368/digest.fsx` writes each one out for the readers (no model): the pages, the log,
what the storyteller is shown for each page, and the world after each page. What is shown is built by today's code, not
by the build that played the story.

## 2. The counting rule

A **contradiction** is a statement on a page that cannot be true together with

- **P**: what an earlier page (or an earlier line of the same page) told, with nothing told in between that explains the change; or
- **W**: the world in the log at that page, when no earlier page contradicts it (a reader could not notice); or
- **M**: here the statement is the chronicle's or the notebook's, and the pages or the world say otherwise.

Quote both sentences. Count it once, on the first page that has it; it counts again only if the story goes back to the
right version and then loses it again. One mistake that shows in several subjects is one row.

Not counted: mood, metaphor and style; repeated phrases; a change that could have happened unseen; a rumour, a lie or a
character's guess; a rules mistake that the pages tell consistently; the player's own words, unless the page tells them
as true; a thread that is dropped but not contradicted.

**Subject**, the first that fits: `place` (who or what is where, the way in or out), `life` (alive, dead, down, awake),
`hurt` (wounds, conditions, standing or lying), `side` (friend or foe), `holds` (who has which thing, used up, dropped),
`coin`, `thing` (the state of a thing or place: lit, open, broken), `promise` (promised, owed, agreed, the quest),
`learnt` (what somebody knows, what a thing turned out to be), `event` (what was done or said before), `time`,
`weather`, `who` (one person or place as two, two as one, a changed name), `looks`, `pronoun`, `count`.

**Weight**: 1, a slip few would notice; 2, a reader stops at it; 3, the story no longer makes sense there.

**Cause**, the first thing that went wrong:

- `N` never recorded: an earlier page told it, and no op, fact, tag, description or summary holds it.
- `R` recorded wrongly: the world or the summary holds something else than the page told, or a change that was told was
  never taken off the record.
- `H` recorded, but not in what the storyteller is shown for that page.
- `S` shown and ignored.

**Entered by**, where the wrong statement first appears on its page: `player` (the player's words said it and the page
agreed), `resolver` (the beat, the summary or an op), `narrator` (only the page's words), `code` (dice, facts, a rule).

## 3. Reading

Two readers for each story, each alone. Each reads the pages first and writes the facts and the P rows, before opening
the log; then the W and M rows and the causes. A third reader takes both lists, joins rows about the same mistake, and
keeps or strikes each one by the rule, with the pages open. The kept rows are the result.

Reported: agreement (rows both found, of all rows; and of the kept rows), kept contradictions per ten turn pages by page
number, and the share by cause. Weight 2 and 3 are also reported alone.
