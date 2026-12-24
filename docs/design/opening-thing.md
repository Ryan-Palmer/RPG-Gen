# The thing in the opening's event (#434)

24 Dec. **Not built: today's build passes the mark.** A player who goes for the opening's thing could notice something wrong in 3.5 of 39 tries (4 and 3 in two passes; mark: 4 or
fewer), against 13 of 39 on pages of 17 to 22 Dec. The first sections are the reading of those old pages; the replay is below, and after it the fix that was designed and is not needed.

## What was counted

`spikes/opening-thing-434/`, no model: `wanted.fsx` finds the cases, `sheet.fsx` writes the readers' sheet, `reader.md` has their questions, `tally.fsx` counts. The cases and
both readers' answers are in `evals/runs/20261224-120000-434-read` (local). A rough word list finds the things.

- 882 saved stories with an arc. In 799 the first line is a set's own, used in many openings, so it does not answer this one.
- **83 were played by a player bot that had read the opening**, all between 17 and 22 Dec. In 60 the event has a thing that is nowhere in the state after page 0.
- In 41 of the 60 the player's words name it on pages 1 to 3, mostly on page 1. Two blind readers judged those 48 cases with the pages after, and differ on 2 of 192 answers. In 44 the
  player goes for the thing. Five of those repeat another's opening and line, so there are **39 different tries**.

## What the player gets

A fault counts when either reader names it.

| The 39 tries | Passed over on the page | Wrong on a later page | A player could notice | Twice in the record only |
|---|---|---|---|---|
| All 39 | 6 | 7 | **13** | 3 |
| In the state by page 6: 10 (2 before the words, 4 on that page, 4 later) | 0 | 3 | 3 | 3 |
| Not in the state by page 6: 29 | 6 | 4 | 10 | 0 |
| The player puts hands on it (takes, opens, lifts, searches): 16 | 0 | 3 | 3 | 2 |
| The player looks at it or goes to it: 23 | 6 | 4 | 10 | 1 |

- "Wrong on a later page": there is another crate, it is gone with no reason, or it is told another way.
- **The harm on the ticket was not seen.** No page says there is no such thing, no op was refused, and the party never holds something from it that the state lacks: a pouch or a ledger found
  in the crate is made. Who opens, takes or searches is always answered. (Hands or eyes is a rough split by the player's words.)
- **What does go wrong** is a player who only goes to look: 6 of 23 are passed over.
- All 6 of those are among the stories where the state never got it. That is a weak hint that having it helps. It may as well run the other way: a page that
  deals with the thing is a page that makes it.

## Limits

- Since 24 Dec the Resolver is told of the event on pages 1 and 2 (#386), and a thing lying there is taken and not made again (#424). The first bears on the pages that pass over the try, the second on
  the doubles. Neither can be seen here: no saved story since has a player who read its opening. (The later stories that seem to are copies of these.)
- The players are bots, and the numbers are small.

## The replay of today's build (marks set 24 Dec, before any run)

The coordinator's decision, 24 Dec: replay first. It waits until #433 is in v2 or dropped, since that changes what the pages are told.

**What is played** (`replay.fsx`): the 39 tries of `tries.txt`, each from its saved pages and its saved line, then two pages with the player bot, as the server plays them
(`Runner.playInput`). Two passes, with other dice; the difference between them is the noise. The tries have been read before, but nothing was tuned on them.

**How it is read:** `sheet.fsx`, then for each pass two new readers with the questions of `reader.md`, unchanged but for one thing: a double that only the record has is now marked by the reader
("record only:"), where I listed the four of the first reading by hand from both readers' remarks. `tally.fsx` counts.

**The mark:** the tries that a player could notice going wrong (passed over on the page, or wrong on a later page, when either reader says so), as a mean of the two passes.

| | Of 39 |
|---|---|
| The old pages, 17 to 22 Dec, by the same count | 13 (6 passed over, 7 wrong later) |
| **Close #434 as not planned** | **4 or fewer** |
| Take the fix below back to the coordinator, with what the replay showed | more than 4 |

- A pass counts only if at least 36 of the 39 tries have all three pages. If not, nothing is concluded and the coordinator is told; it is not run again without a word.
- Reported beside it, with no mark: tries answered (old 33), in the state by the last page (old 10, but read to page 6), and doubles in the record only (old 3).
- 35 minutes of GPU at most for both passes, so each stops starting pages after 17 minutes. Every try's first page is played before any second.

**Checked without a model:** `replay.fsx check` reads all 39 (before #433, 38 told the Resolver of the event; not the try on page 3, where #386's line had gone).
`replay.fsx cassette` takes the `compass` recording through the same three pages and files. The player bot's call and the plot step are the eval's own and were not run.

**#433 is in** (9a6e47cc, merged here 24 Dec): page 0's record is written as the new build would have saved it (`today` in `replay.fsx`, #433's own `openingRecord`). `check` now: 38 of 39 have the
event in the record and the Resolver is told of it, the try on page 3 among them. In the other (a `compass-chaotic` story) #433's rule keeps the event off, as it would in play.

**Pass 1 was cut short** (`20261224-185457-434-replay-1`, eval mode, no turn failed): pages took about 13 s with two evals at once, not 8, so the 17 minutes gave the first two pages of all 39 tries and one third page.
By the rule above it did not count as it stood. Pass 2 stopped at the same place (`20261224-185735-434-replay-2`). **So the runs were finished in two parts:** with the coordinator's word for up to 20 minutes more,
`replay.fsx resume` played only the 38 missing pages of each pass, from the saved stories, with the same dice and the same frozen build. Nobody read a page before both were whole. The marks and the 36 of 39 did not change.

### What it gave

Runs `20261224-193946-434-replay-1-whole` and `20261224-194543-434-replay-2-whole`, eval mode, all three pages of all 39 tries in both, no failed turn. Two new readers for each pass.

| Of 39 | Old pages | Pass 1 | Pass 2 |
|---|---|---|---|
| Passed over on the page | 6 | 4 | 2 |
| Wrong on a later page | 7 | 0 | 1 |
| **A player could notice (mark: 4 or fewer, mean of the passes)** | **13** | **4** | **3** |
| Double in the record only | 3 | 0 | 0 |
| In the state by the last page | 10 | 8 of 37 tallied | 9 of 36 tallied |

**Passed: 3.5.** It is close to the mark, so what could move it:

- **Tries that the tally left out.** The new readers said of three tries (2 in pass 1, 3 in pass 2) that the player goes for another crate or boat than the event's, so their pages were not judged; the old readers had judged them, and found
  one fault and one double in the record. Two faults more would have failed the mark. So, after the tally, two more readers judged those tries for the thing the player does go for, with the old pages of the same tries mixed in,
  unlabelled (`20261224-200000-434-other-things`). Both found nothing wrong in the six new ones, and both found the fault and the double in the old. The mean stays 3.5. This check was not set before the run.
- **What is left is mostly one kind:** the player goes to look, and the page turns to something else. Two tries do it in both passes. The state has no part in that. Taking, opening or searching the thing (15 tries) went well every time.
- The state still gets the thing in only 8 or 9. That was the ticket's complaint, and it is as before; it now seldom shows on the page within three pages. Longer than that was not looked at.
- The 39 are the same openings and lines, not new ones, and the pages before the try are the old build's. What of the gain is #433's and what other changes' since 17 Dec was not measured.

## The smallest fix (not built; kept in case it is needed)

1. The arc writer's Present line also asks for the thing that the event is about, if there is one. By the rule that is there, it is then in the cast.
2. `StoryArc.ofSpine` keeps things in Present, and `ArcStep.openingPeople` makes them as it does the people.

Step 2 without the prompt change, for a cast thing that the event names, would mend only the 48 of about 590 openings that have it in the cast already. The prompt change needs both cassettes, an
arc check and a dev run.

Marks, head against new on the same scenarios and seeds, in one run, with two passes of head for the noise:

1. The event's thing is in the state after page 0 in at least 9 of 10 openings that have one.
2. Tries that a player could notice going wrong: at most half of head's.
3. Tries answered, and doubles in the record: no worse than head by more than head's own two passes differ.
4. Events kept off page 0's record (#433, `spikes/story-bugs/opening-names.fsx`): no more than head's by more than 3 in 100. #433 keeps an event off when it names something of the cast that
   page 0 does not, so casting every crate could hold back more of them (today 29 of 1,020, by its author's corrected count of 24 Dec; recount with the spike as #433 lands it).
