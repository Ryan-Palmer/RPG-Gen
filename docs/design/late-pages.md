# Do late pages take longer? (#582)

31 December. In the sixth evening the last 20 pages took 23 s in the middle, and pages 21 to 60 took 14. Read from the saved spans (`calls.jsonl`) of six stories: evening 5 (98 pages), evening 6 (80) and the four endurance stories (60 each). No model was run for this.

**Pages do not get slower because the story is long.** With the load on the card held still, a turn costs 0.24 s *less* for every ten pages (431 turns, each story against itself). Evening 5 was fastest at its end.

## Seconds a step

Means of the turns within eight pages. All of them were played in eval mode with other runs on the card.

| | Page 20, six stories | Page 60, six stories | Page 92, evening 5 only | Page 76, evening 6 only |
|---|---|---|---|---|
| Interpreter | 5.4 | 4.9 | 3.3 | 7.4 |
| Resolver | 5.6 | 4.8 | 4.1 | 7.8 |
| Narrator | 2.4 | 1.9 | 1.5 | 3.0 |
| Closed questions | 1.9 (11.5 asked) | 1.6 (12.0) | 1.5 (11.1) | 3.0 (17.9) |
| Other calls | 0.3 | 0.4 | 0.3 | 0.8 |
| Code between the calls | 0.03 | 0.03 | 0.06 | 0.06 |
| **Turn** | **15.6** | **13.6** | **10.8** | **22.0** |

No saved story has a page 100.

## Evening 6, pages 61 to 80 against 21 to 60

The mean turn went from 15.1 to 21.9 s: 6.8 s more.

- **The card, about 4.5 s.** The Narrator wrote as many letters as before and took 1.31 times as long. The same factor on the other steps gives this sum. Two other runs of whole turns began at 10:48 and 10:54, when pages 61 to 80 were played.
- **More questions, about 1.2 s.** 17 a turn, not 11. Most of the new ones ask who is in the picture (4.5, not 1.2) and whom the words are said to: they follow the people who are present, not the pages.
- **Longer answers of the Resolver, about 0.7 s.** 6.3 events a page, not 4.3.

This is worked out from the spans. The same pages were not played again on a quiet card.

## What does grow

- **The state in the prompts:** about 6,900 letters at page 20, 12,200 at 60, 16,500 at 95 (`Slice.longestState` is 23,000). Places, people and the story so far grow. It costs no time that these turns show.
- **The server's code outside the turn:** checking the line, reading the story, storing, the view and the quill's list, all requests of one page together, with the fake engine on a copy of evening 5: 0.13 s at page 20, 0.28 to 0.30 at 60, 0.45 to 0.52 at 96. Evening 6 at 80: 0.38. Most of it reads `pages.jsonl` again for each request (about 50 ms each time at page 98).

That is at the half second that was set as the mark, not clearly over it, and 0.2 s of it comes after the page is written. Not mended. If stories of 200 pages are wanted, keep the story that was read last, by the size and time of its files.

Not measured: the browser's own drawing of a long book.
