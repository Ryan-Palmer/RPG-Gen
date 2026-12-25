# A thing found in a new place is stored somewhere else (#519)

25 December 2026. Found while reading #511's stories. Sections 1 to 3 were written before the blind set was read.

## 1. How often

333 saved runs, no model (`spikes/new-place-519/count.fsx`). New things that lie somewhere, not those somebody holds:

| The heroes end the page | Things | Stored where they are | Stored elsewhere |
|---|---|---|---|
| In a place made on this page | 412 | 173 | **239** |
| In another known place | 118 | 58 | 60 |
| Where they were | about 4,690 | about 4,450 | about 230 |

In a place just made: 135 name the old place by its id, 61 a third place by its id, 43 say "here" before the move. **The cause:** a new place has no id on the page that makes it, and the prompt says so. "Here" would do, but the Resolver often writes an id that it knows.

## 2. Is it wrong?

108 pages, two blind readers, who agree on 103. Where the thing is when the page ends:

| How the answer puts it | Pages | With the heroes | Held | In the place they left | Other, unclear, differ |
|---|---|---|---|---|---|
| New place; an older place by its id | 50 | **37** | 8 | 1 | 4 |
| New place; "here" before the move | 15 | 9 | 1 | 3 | 2 |
| Known place; "here" before it, or the old place by its id | 25 | 7 | 4 | 10 | 4 |
| Stored with them already | 18 | 14 | 2 | 0 | 2 |

- Of the 50, 42 are listed after the move: 33 with the heroes, 5 held, and the state is right in none.
- **"Here" before the move and the known places stay as they are:** there the state is often right.

## 3. The rule and its test

**The rule, in Core, no model:** when the answer has taken the heroes into a place it made, a new thing that a later op puts by id in a place from before the page lies where the heroes are. A person or a container as the destination stays. The op itself is not changed, so what #449 reads is the same.

**The blind set:** 40 other pages of this kind (no script, page number and thing from section 2), with 10 pages of the kinds that the rule leaves alone, so that not every answer is the same. Two new readers, the same sheet. Counted where both agree:

| Mark | Needed |
|---|---|
| The state as stored was right, so the rule would break it | at most 2 of 40 |
| The thing is with the heroes | at least 26 of 40 |

## 4. The result: both marks met, the first at its limit

Readers agree on 49 of 50 (`spikes/new-place-519/readers/blind`).

| Mark | Needed | Found |
|---|---|---|
| The state as stored was right, so the rule breaks it | at most 2 of 40 | **2** |
| The thing is with the heroes | at least 26 of 40 | **30** |

- **The two it breaks:** a crate on the beach below the ledge they climbed to, and a sheet that drifted against the steps outside their alcove. Both lie one step away.
- **The other 8:** five things are held by somebody (a keeper's keys), two are not on the page, one is only heard farther down. The rule cures none of these and breaks none.
- **Of the 10 the rule leaves alone,** 6 are with the heroes and 2 to 3 are where they were.

## 5. What is built, and what is left

`foundWhere` in `Core/Rules/Decide.fs`, with tests in `DecideTests`. No prompt, schema or op changes. Of the 299 things stored elsewhere on moving pages it moves 173, of which about three quarters were wrong and are now right (63 of the 82 read in both sets).

**Left as they are:** "here" written before the move (43 things in a new place, 33 in a known one), an older id written before the move, and known places. There the answer may mean what it says, so a rule would break about as much as it cures. It would take a question.
