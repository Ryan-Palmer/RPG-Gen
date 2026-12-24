# The turning point is told on arrival: the whole-story eval (#335, #288 option D)

23 December 2026. Frozen before any run; waits for the coordinating session's go.

**Of 697 saved stories, 3 ever reached act 1's turning point; by this rule 153 would have had it told** (offline,
below).

**Not on `v2`** (24 December: #335 and #336 are in the Backlog). This is the record. The code and scripts it names are on
branch `claude/events-336` at `0ff5dd6b`.

## What is built

The act's turning point is told when the party arrives at its place. No clue, count of pages or push opens or delivers
it. The place stands from the act's start; with no place, any place new since the act began counts. A turning point the
story has already told (the strict question, on the last three pages) is recorded and not told again. The people and
things it needs are brought or made there. Its clues stay as things to find: they point the way and open nothing.

## Offline, before the run (`spikes/arrival-335/replay.fsx`)

| Saved stories | 8+ turn pages (697) | 20+ (63) |
|---|---|---|
| Act 1's turning point reached as played | 3 | 3 |
| Told on arrival by this rule | 153 (22%) | 13 (21%) |
| Not told: place never made (this build makes it at the act's start) | 168 | 15 |
| Not told: the party never came or never left it | 370 | 35 |
| Told twice by the rule | 0 (once by construction; a test holds it) | 0 |

So this is a floor. "Twice" in the story's words (told before the arrival) needs the model: 1 of 24 in the first
experiment.

## The run

`head` is v2 `cd3240b8`, `new` is `5ce8e1e2`, each its own build, both in eval mode at once. Seven openings
(`set.json`), ten turn pages each, by a cooperative player told to make for the turning point's place (the same words
in both arms). `spikes/arrival-335/play.fsx <out> 14` for each arm: **at most 28 GPU minutes** (154 pages and opening
steps). Page 1 of every story is played before any page 2.

Two fresh readers get each story of both arms, shuffled and unnamed, with the event's words. For each they mark: the
page where the event first happens (or none); whether it happens again later as if new; whether it happened before the
party reached the place; and whether that page fits the story.

| Mark (`new`) | Bar |
|---|---|
| Stories where the party reaches the place | at least 5 of 7, else the run says nothing |
| **The event is told exactly once** in a story that reached the place (both readers) | all but one at most, and none twice |
| The same, `new` against `head` | at least 3 more stories |
| Told before the party reaches the place | at most 1 |
| The arrival page fits (both readers) | at least 4 of 5, scaled |
| The act does not end before page 3 | at most 1 |
| Every "it had already happened" record | both readers agree |
| Failed turns, broken rules | 0 |

Stop: fewer than 3 of the arrivals told in `new`.

**`head` often never makes the place** before its turning point is in reach, so part of any lead for `new` is that the
place stands from the act's start. That is part of the change. A cap can cut an arm's last pages; the script's log says
how many rounds ran.

**What it measures is telling, not finding.** The player is told to head for the place. Whether a wandering player finds
the way is not tested; that is the journal and map of option A. Say so with the result.

## Result, 23 December: telling works; the act now ends too soon

Run on the frozen builds; both arms hit their 14-minute caps (`head` about 8 pages a story, `new` 6). Outputs in
`evals/runs/20261223-171500-335-arrival/`; the readers' marks and `score.fsx` in `spikes/arrival-335/`.

| Mark (`new`, of 7 stories) | Bar | `new` | `head` | |
|---|---|---|---|---|
| The party reaches the place | at least 5 | 7 | 6 | met |
| Told exactly once, none twice (both readers) | 6, none twice | **7, none twice** | 0 | met |
| `new` against `head` | at least 3 more | 7 more | | met |
| Told before the party reaches the place | at most 1 | 0 | | met |
| The arrival page fits | 4 of 5 | 7 of 7 | | met |
| **The act does not end before page 3** | at most 1 | **3 end on page 2** | | **missed** |
| "It had already happened" records | readers agree | none were made | | not tested |
| Failed turns, broken rules | 0 | 0 | 0 | met |

- **The act ends on the page that tells the event.** The strict question "did it happen?" is asked of that page, says yes,
  and the act is over before the party has answered. Act 1 ended on page 2 in three stories, on page 3 in three, and not
  yet in one. That question is not new; arrival made it easy to reach.
- **The place is next door.** It is made with an exit from the start, and the player was told to go there.
- **This measures telling, not finding.** A wandering player was not tested.
- `head` reached the place in 6 stories and told nothing: its turning point waits for beats and clues.

## The fix for the missed mark, 23 December (frozen before the rerun)

- **The telling page is not asked about.** "Did it happen?" is asked first after the player's reply, about the telling
  page and the reply's page (`StoryArc.judged`). The telling page stays in the question because a reply rarely tells the
  event again: asked about the reply alone, the act could stay open for good. So an act ends at the earliest after one
  reply.
- **Once told, it is asked about wherever the party is** (`StoryArc.toJudge`): in one saved story the telling page moved
  the party to a second copy of the place, and the act would not have ended there.
- **Offline (`spikes/arrival-335/telling.fsx`, a model that says yes to everything):** in all seven saved stories no act
  ends on its telling page, and each ends on the next.
- **The last act:** a final event told on the last page ends the act after the reply, and the page after closes the book
  (a test).
- **Rerun:** the seven openings, `new` only, the same marks, compared with the `head` arm above. At most 15 GPU minutes.

**Shared with others:** the side quests' arrival rules (#334) and set pieces (#275) meet this code. Whichever merges
second adds the check: arrival must not tell a thing whose way is shut.

## Rerun, 23 December: every mark met

`new` only, on the frozen build of `184de64c`, cut at its cap (about 7 pages a story). Outputs in
`evals/runs/20261223-171500-335-arrival/` (`arr-new2.jsonl`); the readers' marks in `spikes/arrival-335/rerun-read-*.json`.

| Mark (of 7 stories) | Bar | Rerun | `head` (above) |
|---|---|---|---|
| The party reaches the place | at least 5 | 6 | 6 |
| Told exactly once, none twice (both readers) | 6, none twice | 6, none twice | 0 |
| Told before the party reaches the place | at most 1 | 0 | 0 |
| The arrival page fits (both readers) | 4 of 5 | 5 of 6 | none told |
| The act does not end before page 3 | at most 1 | 0 | |
| Failed turns, broken rules | 0 | 0 | 0 |

- **"Told exactly once" is met at its bar, not above it.** In the seventh story the turning point opened on page 4 and the
  one page left before the cap did not show the event.
- **When the act ended:** in five stories, on page 3 or 4, after one or two replies. In one it was still open at page 7
  (the model did not accept that it had happened), and in the seventh the cap came first.
- **"It had already happened" records:** none, so that check is still untested in play.

## After the review, 23 December (these replace "The fix for the missed mark" above)

- **The telling page is asked about at once; only the act's end waits.** A yes records the turning point as reached, and
  the act ends on the next turn page (`StoryArc.actOver`). So the party has one reply, the reply's page is not told the
  event again, and somebody dying after it loses nothing (`StoryArc.lost` leaves a told turning point alone).
- **Nobody is brought back.** `leftBehind` is gone: everyone is brought when the party arrives.
- **Somebody brought is not in the players' view until a page follows** (`PlayersView.world`).
- **The note names the place** (`DmNote.Arrival`): if the party's action takes them away, it waits there.
- **A party already at the place** when an act begins meets it on the next turn page.
- **Old logs:** `MakeTurn` now clears `Opened`, so an old log in which an opened beat was made the turning point replays
  with it untold. None was found in `stories/` or the saved runs, and the two cannot be told apart, so it stays.

The play run for these is slice 1's (#336), with this file's "told once, none twice, no early end" repeated in its marks.

