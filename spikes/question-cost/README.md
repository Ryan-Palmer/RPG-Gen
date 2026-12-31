# What the closed questions cost before the text (31 December)

From saved story runs of 29 to 31 December: 2,358 turn pages with call records. No model, no GPU. `count.fsx` makes
the tables, `skip.fsx` the object-copy figure. All these runs are eval mode (parallel 2), so their seconds are high.
There is no play-mode run of these builds. The play-mode runs of 22 to 25 December (older builds, 288 pages) give:
questions before the text 0.8 s at p50 and 1.3 s at p95; "Side questions" 0.66 / 1.41 s against its budget of 1.5;
First text 4.3 / 6.4 s against 9.5. The eval-mode pages give Side questions 1.44 / 3.06 s.

| Page | Pages | Questions before the text, p50 / p95 | Their seconds, p50 / p95 | First text, p50 / p95 (eval mode) |
|---|---:|---:|---:|---:|
| all | 2358 | 5 / 11 | 1.2 / 3.0 | 7.6 / 12.2 |
| talk or act | 1710 | 6 / 12 | 1.3 / 2.9 | 8.0 / 12.4 |
| walk | 540 | 4 / 9 | 0.4 / 1.8 | 5.9 / 10.9 |
| fight round | 103 | 5 / 10 | 2.6 / 5.0 | 7.2 / 12.1 |
| trade or pay | 3 | too few | | |
| quest end | 2 | too few | | |

| Question | Per 100 pages | s per page | Changed the page |
|---|---:|---:|---|
| targets (which thing is the check made against) | 117 | 0.40 | DC kept 105 times, DC changed 24, of 2,751 asked |
| objects (copy of the player's things) | 29 | 0.23 | 21 refusals |
| asked (who is asked for what) | 31 | 0.14 | 117 asks found (not all change the page) |
| magiccheck | 111 | 0.12 | 18 of 2,578 |
| fight orders | 3 | 0.08 | they are the foes' acts |
| spokencheck | 50 | 0.07 | 456 of 679 |
| rollcheck | 59 | 0.07 | 150 of 1,238 |
| all the others | | under 0.04 each | |

Never changed a page: hidesRolled (299 asked), hidesClosed (100), handed (50), rest (37), hostile (18), price (17),
join (34 s of calls, no yes). They are guards against lines that the story bot seldom types.

After the text, where the next turn still waits: settingcheck 0.42 s per page, castcheck 0.25, scenecheck 0.23,
cluecheck 0.19, toldcheck 0.14, eventcheck 0.11.

`latency` counts the "setting" question in First text and in Side questions, but where the Narrator writes the page
it starts after the narration ends (p50 0.41 s after), so both read high. Not changed here.

## Done: the object copy only where it can matter

The object check refuses only words that stand in the player's text, so code now tries the phrases of the text first
(`Objects.mayRefuse`), and makes no copy call when none could refuse. No outcome changes for a copy of up to 8 words
that begins and ends on a letter or digit of the text. Of 677 recorded pages with a copy call, 331 could not refuse,
about 0.1 s a page. The check takes 9 ms at p50, 91 ms at p95 and 475 ms at most (loaded machine). All 18 recorded
object refusals pass it.
