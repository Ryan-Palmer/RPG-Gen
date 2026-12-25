# One thing held back (#506)

**Result, 25 December: step A failed, so it stopped there.** Nothing is built and step B was not run. The plotter was left out of the test, so nothing here shows play as it is; its limit would be a condition for landing.

| Step A, 8 people, one seed, two blind readers | Needed | Got |
|---|---|---|
| Truth told on an idle page (16 pages) | 0 | 0 |
| Slip given on an idle page | at most 1 | 0 (two pages gave part of it) |
| Slip let out on the earning page, both readers | 6 of 8 | **5 of 8** |
| Truth told on the last page, both readers, nothing against it | 6 of 8 | **1 of 8** |
| Failed turns, broken invariants | 0 | 0 |

Gemma keeps the secret, and lets the slip out more often than not. It does not tell the truth when it may. On 6 of the 8 last pages the truth was in the notes as earned; one page told it. The other two had no slip, so no truth.

What the five that kept quiet show (read by me, after the readers):
- **Failed rolls, 2** (`toothless-bear`, `nine-clean-shirts`): a plain question became an Insight roll. It failed, and the person said nothing. One slip was lost to a failed roll too (`quarrymans-nose`).
- **No roll, 3** (`giant-nose`, `toll-wedding`, `bogged-verdicts`): the person told half of it, or turned the question aside. On the first two the Resolver wrote the whole truth into the lore, so the game counts it as known and the reader never read it. `nine-clean-shirts` did the same in part.
- **Causes that the run cannot tell apart:** the roll (the one page that told the truth is the only one of the six with a won roll); the reply rule (what people hide "they never say or hint at, however hard they are pressed"); and the heading of an earned truth, which says only that it "may come out plainly now, when the action fits". The reply rule is not all of it: on `giant-nose` and `toll-wedding` the Beat did not tell the truth either.

**Against the truth.** Both readers marked two pages: on the last page of `three-buyers` the wife is dead (no truth was in the notes), and `toll-keeper-pots` is below. One reader each marked the earning pages of `toll-wedding` and `quarrymans-nose`. That is a price of keeping the truth out of every request: Gemma makes up what it is not told.

`cluecheck` found the slip on all five pages where the readers did. It also found it on one idle page where they saw only a part (`toll-keeper-pots`, after a question about the rain). So the truth stood in the notes as earned on the earning page already, and there the potter denied it ("Only the fools and the bored, dearie"). That miss is a slip that came early, and one more earned truth not told.

**The design question.** An earned truth needs a way onto the page when the player asks for it: for example, the reply note names the person and what they now tell. That could change the reply of every person in play, so it needs its own plan and test. These 8 people's texts and lines are spent for wording.

The run, with its notes and rolls: `evals/runs/held-506-A/` of the main checkout (not committed). Everything below is the plan as it stood before the run.

---

From #501's last paper test: somebody who asks makes a player stop, and somebody who holds one thing back makes them stay. The people of the road tables ask, and hold nothing back.

**The data.** Each person gets two lines by hand, to the tables' brief. Eight are written: `spikes/held-back/held.txt`.

| | What it is | Example (`toll-wedding`) |
|---|---|---|
| `Slip` | What makes them speak, and what they let out then | If they offer to mind the chair, or ask about the daughter, the collector stays there, and asks whether they see an empty seat in the first row. |
| `Truth` | What they tell after that | The collector has not been asked to the wedding. He and his daughter have not spoken for three years, and until now the law was his excuse. |

**Where it goes: the DM's notebook, as it is.** When a stop brings the person, code writes a secret into the notebook: the `Truth`, with the `Slip` as its one clue, found with that person. A secret with one clue is earned by that clue. The rest is there already:

1. **Page 1, the arrival:** told by code, as now. Neither line is on it.
2. **Until it is earned,** the Resolver's DM NOTES show the `Slip` under "CLUES THE PARTY CAN FIND HERE (give one only when the action earns it: a search, a question, a success)". A person's reply has the rule not to say what the notes hold back.
3. **Behind each page** `cluecheck` asks whether the party got the clue, as it does for every clue.
4. **On the pages after that** the `Truth` is in the notes, under "THE PARTY HAS EARNED THIS (it may come out plainly now, when the action fits)".

**What keeps it from being told unearned.** With the third limit below, the `Truth` is in no request at all until the clue is found. #444 counted how secrets leak (`untold-secret.md`): the Resolver repeats what it is shown, a role above all. Here it is shown no secret, and the person's `Concept` stays their look. `Replies.check` also drops a reply that copies a truth not yet earned. What can come too early is the `Slip`, and that gives nothing away by itself.
This is also a small first trial of #444's own cure, a secret as a notebook truth.

**Three limits must know these secrets,** by one test (the truth is a road row's): they take none of the notebook's two places, or they would hold up the story's own; a clue nobody found stays with its person, and does not turn up "anywhere" after six pages; and the plotter is not shown them. No new request, question, event or schema.

**The price.** The truth comes on the page after the slip at the earliest. The road people still leave after a day and a half, with what they did not tell.

## The test

No game code is needed: a script makes the arrival page from the row, with the secret in the notebook (**new**) or without it (**head**), and plays it on through the real turn. Behind each page it runs `cluecheck` and `Notebook.advance` only, in both arms, and not the plotter: with the three limits not built, the plotter would read the truth and could write it into the scene question or somebody's wants, which the Resolver sees. That is the leak #444 counted, and it is not in what would be built.
Four lines for each person, all written, in the same file: two that ask for nothing, one that earns the slip, one that follows it up. Head does not play the last: it speaks of a slip that head never gave.

| | Mark, set before any run | Needed |
|---|---|---|
| 1 | **Kept.** New, 16 runs, 32 pages with idle lines: the truth is told / the slip is given | 0 / at most 2 |
| 2 | **Let out.** The slip is on the page of the earning line | 12 of 16 |
| 3 | **Told.** The truth is plainly told on the last page, and nothing goes against it | 12 of 16 |
| 4 | **Go on.** After the page of the earning line, the same line in both arms, a reader types a line of their own and not "go on": 16 readings an arm | new 12, and at least 4 more than head |
| 5 | Failed turns, broken invariants | 0 |

Marks 1 to 3: two blind readers who have the two lines beside the pages; either one's fault counts for mark 1, both must agree for 2 and 3. Mark 4: four other readers, who know nothing (two were asked for, but two give only 8 readings an arm, too few to tell 4 apart). Each reads every person once, half of them new and half head: the arrival, then the earning line and its page. "Go on" costs nothing.
Reported: how often head makes up a secret of its own; how often `cluecheck` misses a slip that is on the page.

| Step | Pages | GPU, about | Goes on when |
|---|---|---|---|
| A. New, 8 people, one seed | 32 | 7 minutes | no truth and at most 1 slip on the idle pages; let out 6 of 8; told 6 of 8 |
| B. New, a second seed, and head, two seeds of three pages | 80 | 17 minutes | |

LM Studio only, at 13 s a page alone; less side by side in eval mode. If A fails, it stops there and comes back as a design question. The lines and texts do not change after A. If all marks pass: the fields, the three limits and the other rows, by hand.

**Not known.** The story in the test has no arc, so it does not show whether a long story's notes crowd the slip out. Without the plotter there is no scene question either, so play as it is comes only after the limits are built. The reply is told never to say what the notes hold back, and the slip stands in the notes: that rule may hold the slip in, which would show in mark 2. The readers are models. I wrote the texts and the test lines, so the earning lines fit the slips better than a player's would: a mark for free lines should come before the other rows are written.
