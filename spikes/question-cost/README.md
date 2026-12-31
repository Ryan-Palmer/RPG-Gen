# What the closed questions cost before the text (31 December)

From saved story runs of 29 to 31 December: 2,600 turn pages with call records, 58 runs. No model, no GPU.
`count.fsx` makes the tables, `skip.fsx` the object-copy figure. All these runs are eval mode (parallel 2), so
their seconds are high. Play-mode runs of 22 to 25 December (older builds, 288 pages): questions before the text
0.8 s at p50, 1.3 s at p95.

| Page | Pages | Questions before the text, p50 / p95 | Their seconds, p50 / p95 | First text, p50 / p95 (budget 9.5) |
|---|---:|---:|---:|---:|
| all | 2600 | 5 / 11 | 1.1 / 2.9 | 7.6 / 12.4 |
| talk or act | 1861 | 6 / 11 | 1.3 / 2.9 | 8.0 / 12.4 |
| walk | 626 | 0 / 8 | 0.0 / 1.7 | 6.2 / 12.6 |
| fight round | 109 | 5 / 10 | 2.5 / 5.0 | 7.2 / 12.1 |
| trade or pay | 3 | 12 / 13 | 1.7 / 4.1 | 9.6 / 11.5 |
| quest end | 1 | 10 / 10 | 2.7 / 2.7 | 9.8 / 9.8 |

| Question | Per 100 pages | s per page | Changed the page |
|---|---:|---:|---|
| targets (which thing is the check made against) | 105 | 0.36 | DC kept 107 times, DC changed 24, of 3,124 asked |
| objects (copy of the player's things) | 26 | 0.21 | 21 refusals |
| asked (who is asked for what) | 27 | 0.12 | 126 asks found (not all change the page) |
| magiccheck | 99 | 0.10 | 20 of 2,909 |
| fight orders | 3 | 0.07 | they are the foes' acts |
| rollcheck | 53 | 0.06 | 170 of 1,457 |
| spokencheck | 43 | 0.06 | 565 of 819 |
| all the others | - | under 0.02 each | |

Never changed anything: hidesRolled (347 asked), hidesClosed (115), handed (53), hostile (25), price (14), join
(no yes). These are guards against lines that the story bot seldom types.

After the text, the next turn still waits: settingcheck 0.40 s per page, scenecheck 0.23, castcheck 0.22,
cluecheck 0.19, toldcheck 0.14, eventcheck 0.11.

`latency` counts the "setting" question in First text, but it starts about 0.45 s after the narration ends
(run 20261231-000520-380-head), so First text reads about 0.4 s high. Not changed here.

## Done: the object copy only where it can matter

The object check refuses only words that stand in the player's text, so code now tries every phrase of the text
(to 8 words) first (`Objects.mayRefuse`). Of 674 recorded pages with a copy call, 329 could not refuse, about
0.1 s a page. The check takes 8 ms at p50, 71 ms at p95 (loaded machine). All 18 recorded object refusals pass it.
