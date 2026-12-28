# The log falls behind the page about people (#573)

28 December. No GPU, nothing built. Asked for after #572 (`event-without.md`).

**The fault is real, about 1 page in 23, but almost nobody follows the party. The person is simply at the new place, because the Resolver's own beat puts them there and it writes no order for it. The harm that code can see is small. No sign in code is good enough, so the proposal is one closed question, asked only when a page names somebody whom the log has elsewhere. It waits for a GPU slot and is not urgent.**

## 1. What there is today

- **There is no check for #391 in the code.** It was designed, tuned and parked (`who-moved.md` sections 7 and 8), and it asked about the heroes, never about other people.
- **When the party moves, nobody else does.** `PartyMoved` takes the party only. Another person moves by the Resolver's `MoveCharacter`.
- **The Resolver nearly never writes it.** On 333 cases where somebody stood beside the party as it moved, the log moved 3 of them along. In 2 the answer had an order for them, and both worked; the third was code's. So no order is lost on the way.
- **It has been told where they are:** its request lists the people at each known place.

## 2. The count

331 stories since 27 December, 4,508 different pages outside fights. A person is alive, not in the party, and named by some page so far. Two blind readers read 244 scenes (the page with those before and after). They agree on where the person is in 234.

| The log says | All | Read | The pages have them with the heroes | Apart | Not told, or split |
|---|---|---|---|---|---|
| Left behind as the party moves on this page | 333 | 90 | **16** | 28 | 46 |
| Elsewhere, and the page names them | 297 | 80 | **45** | 24 | 11 |
| Beside the party, and the page names them (the party stays) | 1,145 | 70 | 67 | **2** | 1 |
| Sent away by the log | 4 | 4 | 0 | 4 | 0 |

- **Left behind wrongly:** about 225 cases, on about 1 page in 23. It lasts: many are the same person on the pages that follow.
- **Kept wrongly after they went:** 2 of 70. `gone-people.md` (#527) counted this side with more care: 1 page in 50, leave it.

## 3. How it begins

53 of the 61 wrong cases began with a move of the party. They are 41 partings. Two more blind readers agree on 40.

| On the pages | Partings |
|---|---|
| **Simply at the new place, no word of how** | **23** |
| The heroes did not really go anywhere (#410: the party's false move) | 7 |
| A foe came after the heroes, or they after the foe | 5 |
| They arrive later, and it is told | 2 |
| **Follows, or shows the way** | **1** |
| **Led or carried** | **1** |
| The heroes came back to them | 1 |
| The readers differ | 1 |

In two of the 23 the person was dying or unconscious and must have been carried, but no page says so. So **the first idea, that somebody whom a page takes along moves with the party, mends 2 to 4 of 41.**

**Where the 23 come from.** In 17 the beat names them when they are first told of again (in 4 of those the page is given an event of the plan), in 3 the Narrator alone, in 1 the player's line; 2 could not be matched by name. So Kaelen is "already" at the wreck, and Elowen at the landing on page 1.

## 4. The harm

By code, within three pages:

| | Cases | An event waits for them | An order that names them is refused | A second one of a like name | Any |
|---|---|---|---|---|---|
| The log is wrong: just left behind | 16 | 2 | 0 | 0 | 2 |
| The log is wrong: elsewhere | 45 | 6 | 3 | 2 | 10 |
| The log is right or it is not told: just left behind | 74 | 11 | 0 | 1 | 12 |
| The log is right or it is not told: elsewhere | 35 | 3 | 2 | 1 | 5 |
| Beside the party, rightly | 67 | 1 | 2 | 0 | 3 |

- **A wrong log does hardly more harm than a right one.** 12 of 61 against 17 of 109 for people left behind or elsewhere.
- **The story heals itself:** the next page keeps the person with the heroes in 40 of the 61, as often as when the log is right (39 of 67).
- Not counted: what the picture, the DM screen or the options show, and whether a reader notices.

**A ticket?** Both lines fixed below are crossed: came along or simply there is about 1.6 in 100 pages (needed 1), and 13 wrong cases have a harm (needed 10). The second line was a poor one, since it had no control in it. So the ticket is filed, in the Backlog.

## 5. No sign in code is good enough

| Code's sign that they are with the heroes | Read | With them | Apart |
|---|---|---|---|
| Named by the page, outside speech, on the page of the move | 26 | 11 | 13 |
| Named by the page, outside speech, on a later page | 76 | 45 | 23 |
| Named on two pages running, after a move | 31 | 22 | 7 |
| Named on three | 11 | 9 | 2 |

To move somebody wrongly breaks a told page, which is worse than the fault. Naming is a good time to ask, not an answer.

## 6. The proposal

**Code decides when to ask, one closed question, code makes the move.**

- **When:** outside fights, after the page's text, and only when it names, outside speech, a living person whom the log has elsewhere. Not one whom an order has moved on this page (2 of 8 were there), and not a hostile one: a foe comes in through the fight budget. That is at most 1 page in 14.
- **The question:** with the page before and this page, where is NAME as the page ends? With the heroes, somewhere else, or only spoken of. Both orders; only a sure "with the heroes" counts.
- **Then** code moves the person to the party's place in the log, with no news of an arrival. No prompt of the Resolver or the Narrator changes. Whether a cassette meets the question is not checked.

**Why it could do better than #391's questions**, which found 0 or 1 of 9 lost moves: they asked where the heroes are, which a page seldom says. Here the page has the person act or speak beside the heroes. That is a hope, not a finding.

**Marks**, on `reserve.tsv` (170 cases that nobody has read; 95 of them name the person outside speech, before the two exceptions above). Two blind readers label them first. Words are tuned on the 244 only.

| | Mark |
|---|---|
| 1. Moved, though the readers have them apart or only spoken of | at most 1 in 20 of those |
| 2. Moved, of those the readers have with the heroes | at least half |
| 3. Replay of the saved stories: jobs, side stories and fights | none changes |
| 4. Time | at most 1 s at p95 |

If 1 or 2 fails: parked, no second round. The run is about 2 GPU minutes (an estimate from `page-place.md`: 437 pages in 207 s).

**Is it worth it?** It is cheap to test, but the gain is a truer log more than a better page. I would put it after anything that a player sees.

## 7. Limits

- Bots or typed scripts played the stories; about four in five of the scenes read come from two openings, on mixed builds.
- Only people whom a page has named are counted, and only by that name. "The frantic clerk" is missed, so the count is the least. When a page of a move does not name them the readers mostly could not tell (39 of 90).
- At most two cases of one story and list were read, so the shares lean away from stories with long runs of the fault.
- One kind of reader. The brief for section 3 was written after I had seen the first readers' reasons.

## Fixed before the readers' answers were opened

What was known then: the totals that the readers reported over all 244 scenes together (CAME 5 and 4 times), and the size of the lists. Not known: which answers belong to which list.

- **The kinds.** Four lists, each with its own rate; they are never pooled without weights.
- **The log is wrong** when both readers say `WITH` and the log has the person apart, or both say `APART` and the log has them with the party. `TALK` and split answers are not faults.
- **Harm, by code** (`measure.fsx`), within three pages, beside the STAY list: an event at the party's place waits for the person; a second character with a like name is made; an order that names them is refused; they are brought "here" again.
- **A ticket only if** the kinds that a rule could mend (the person came along, or is simply there after a move) are at least 1 in 100 of the pages outside fights, **or** at least 10 of the wrong rows have a harm by code. Otherwise: say so and stop.
- **Kept unread for a gate:** `reserve.tsv`, the next rows by the same draw.

## Files

`spikes/log-behind/`: `collect.fsx` (the lists), `draw.cjs`, `reader.md`, `measure.fsx` (origin and harm), `join.cjs`, `signs.cjs`, `rule.cjs`, `kinds.md`, `kinds-draw.cjs`, `kinds.cjs`, and the readers' answers.
