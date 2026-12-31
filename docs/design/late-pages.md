# Do late pages take longer? (#582)

31 December. In the sixth evening the last 20 pages took 23 s in the middle, and pages 21 to 60 took 14. Read from the saved spans (`calls.jsonl`) of six stories: evening 5 (98 pages), evening 6 (80) and the four endurance stories (60 each). No model was run for this.

**Pages do not get slower because the story is long.** With the card's load held still, and each story set against itself, the turns show no rise with the page number. Evening 5 was fastest at its end. In evening 6 the late pages asked more questions, and every step was slower.

## Seconds a step

Means of the turns within eight pages. All were played in eval mode with other runs on the card. No saved story has a page 100.

| | Six stories, 20 | Six stories, 60 | Evening 5, 20 | 60 | 92 | Evening 6, 20 | 60 | 76 |
|---|---|---|---|---|---|---|---|---|
| Interpreter | 5.4 | 4.9 | 5.9 | 4.3 | 3.3 | 6.5 | 6.8 | 7.4 |
| Resolver | 5.6 | 4.8 | 7.1 | 5.0 | 4.1 | 6.1 | 6.8 | 7.8 |
| Narrator | 2.4 | 1.9 | 3.0 | 1.9 | 1.5 | 2.2 | 2.4 | 3.0 |
| Closed questions | 1.9 | 1.6 | 4.4 | 1.2 | 1.5 | 1.2 | 2.0 | 3.0 |
| Other calls | 0.3 | 0.4 | 0.3 | 0.3 | 0.3 | 0.2 | 0.3 | 0.8 |
| Code between the calls | 0.03 | 0.03 | 0.02 | 0.03 | 0.06 | 0.04 | 0.03 | 0.06 |
| **Turn** | **15.6** | **13.6** | **20.7** | **12.6** | **10.8** | **16.4** | **18.3** | **22.0** |
| Questions asked | 11.5 | 12.0 | 10.3 | 9.3 | 11.1 | 11.0 | 14.6 | 17.9 |

## Evening 6, pages 61 to 80 against 21 to 60

The mean turn went from 15.1 to 21.9 s: 6.8 s more.

- **Questions: 1.6 s.** 17 a turn, not 11. Most of the new ones ask who is in the picture (4.5, not 1.2) and whom the words are said to. They follow the people who are present.
- **The three long answers and the rest: 5.2 s** (Resolver 2.4, Interpreter 1.7, Narrator 0.7, other calls 0.4). The Narrator wrote as many letters and took 1.31 times as long, which points to the card. The Resolver had more to write: 6.3 events a page, not 4.3. The spans cannot say how much is which: the closed questions were only a little slower each, and the late turns with quick questions were slow too. Only the same pages played again on a quiet card would tell.

The prompt is not the cause: evening 6's state was smaller at page 80 (10,059 letters) than at 60 (12,961).

## What does grow

**The state in the prompts:** about 6,900 letters at page 20, 12,200 at 60, 16,500 at 95 (`Slice.longestState` is 23,000). Places, people and the story so far grow. No cost in time shows, so nothing is proposed.

**The server's code outside the turn.** Timed with the fake engine on a copy of evening 5:

| Milliseconds | Page 20 | Page 60 | Pages 88 to 96 |
|---|---|---|---|
| Check of the line | 13 | 41 | 61 to 78 |
| The turn's request, the fake engine with it | 70 | 116 | 159 to 214 |
| One read of the story | 27 | 95 | 132 to 181 |
| The quill's list | 16 | 44 | 65 to 78 |

The real page reads the story three or four times a turn: when the page is done, when its picture and its notes are. So all of it together is about 0.8 s at page 90. Of that the player waits for the check and for what the turn does before its first call, at most 0.3 s; the rest runs while they read.

**Tried and taken out:** keeping the parsed page lines in memory. Before and after, in turn: 538 and 394 ms, then 416 and 427. The time is spread over many small parts (parsing 14 ms, notes 6, people 25, headings 18, dice 9), so no single mend helps. If it ever matters, read the story less often from the page.

## Proposed, not built

**Finish the page before the picture's questions.** Who is in the picture (`castcheck`) and where it is set (`settingcheck`) are asked one after the other when the Narrator is done, and the page is finished only after them (`Pipeline.fs`, from `castChoiceCounted` on). In evening 6 they took 0.9 s a turn on pages 21 to 60 and 2.0 s on 61 to 80; on page 69 fourteen of them took 4.6 s. Everybody present outside the party is asked about in both orders, and again when the shot's words disagree.

The player can read the words by then, but cannot write the next line. The answers are for the picture only. But the page keeps them (`Cast`, `Setting`), and a page's line is never changed, so they would need a line of their own beside the picture's. The questions stay the same, so no eval of them is needed; what else reads the two fields must be looked at first.

Not measured: the browser's drawing of a long book, apart from two turns at pages 95 and 96 without one long task.
