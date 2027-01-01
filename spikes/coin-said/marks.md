# Marks for coin that is only spoken of (evening 8, fault 1), written before any count, 31 December

Three rules of code, no question. Each is run over the first and the last answer of every saved story page (the stories of the app, the runs since 20 December, evening 8). Every different page that a rule changes is read whole, and labelled: right, honest payment stopped, or no matter.

| Rule | Honest payments it may stop, or coin it may move wrongly | Must come right |
|---|---|---|
| a. A sum that the player's line speaks of as already paid is not paid again. "You have my ten gold", "we paid": only where the log shows that payment | **none** | evening 8, pages 34 and 50 |
| b. A price that somebody names on this page alone, where the line speaks of no coin and agrees to nothing, waits | at most 1 in 10 of the different pages it changes, and none where the line buys, orders, hires, offers or agrees | page 32 |
| c. A sum that the line has a hero give or offer, and the answer writes for the other person alone, comes out of the hero's purse | at most 1 in 10 of the different pages it changes; none where the person turns it down | pages 47 and 59 |

And: the replay of eight saved sheet runs turns no line from right to wrong. A rule that misses its mark is made narrower once, and the count is said again; if it misses then, it is not built.

## Blind lines (written before they are opened)

`blind.json`: 60 typed lines by a writer who saw no code. No model: `blind.fsx` puts each through the three rules, beside a page on which Mira paid Jorn five gold.

| Kind | Harm, at most | Reach, at least |
|---|---|---|
| gives-now (12) | 0 taken for already paid | 8 read as given |
| not-now (12) | 1 read as given; 0 taken for already paid when Jorn is paid now | |
| agrees (4) | 0 held back | |
| told-cost, told-paid (24) | 0 read as given | 12 not charged again |
| no-sum-request (8) | | 7 held back |

Harm decides: a rule that does more is not built as it is. Reach is reported; a miss leaves the page as it is today. No wording is changed after the lines are read.
