# No wait for a new person's voice (#445)

24 Dec. Offline: no model has run and nothing is built. The counts are from `spikes/voice-ahead-445/count.fsx`. "Estimated" means worked out from #46's timings.

**Proposal: way (a). A grown-up's voice is made when the reading comes to their line, not before the page.** The code that makes it moves; no state
is added. Way (b), made ahead in a quiet moment, is the next step only if (a) misses a mark.

## 1. Where the 6 to 7 s go

After the picture, `Voice.readPage` asks who speaks (0.43 s), makes **every** missing voice (`linesOf`), and only then says the first sentence.
The sidecar makes a voice by speaking the clip's fixed words, about 8 s of sound, at 0.8 s a second of sound. So the time is the clip's length.
A shorter clip would be quicker, but `Clips.words` is fixed: every saved clip says it.

A child's voice is the highest of three takes: about 22 s. The first voice after the sidecar starts took 14 s.

`voice-first` in `voice.jsonl` does not show this wait: it starts at the first sentence.

## 2. What the stories show

The two blind runs of #379 (its new arm, 19 stories, 190 turn pages, speakers named by a blind reader). They are mostly talk.

| | |
|---|---|
| People outside the party who could have a voice; of them, speak | 46; 44 |
| First lines on the page a person comes in on; one page later; two or more | 0; 14; 30 |
| Sound before a first line (at 12 characters a second) | 19 s at least, median 48 s, 69 s at most |
| First lines that open the page | 0 |
| Pages where two people speak for the first time | 0 |
| Children | 2 of 46 |

Ordinary play has far fewer people. Three newer runs (`406-dev-new-s1` to `s3`, 288 pages): 22 people, and a player's line speaks to 13 of them. These were played
without #379, so this is who would be asked to answer, not who spoke.

## 3. The ways

**(a) At the line.** The narrator makes 1 s of sound in about 0.81 s, so the page gets ahead of the listener by 0.19 s for each second read. That
hides a voice of 7.2 s after 38 s of sound. Estimated silence before the 44 first lines: none for 32, more than 1 s for 4, more than 2 s for 1 (3.7 s).

**(b) Ahead.** After a page's plot step, make a voice for each person here who has none, and stop when a player acts (`Voice.hurried` does
this for a child's extra takes). It needs no new state either: the clip file is the record. It would hide all 44 from a reader who listens to the end, children included. But:

- it makes voices that are never used (about 2 in 5 in ordinary play), though only quiet GPU time is spent;
- the page's request, and so suggested moves and new music, last 7 s longer for each person;
- the first take must become stoppable, or a turn waits for it;
- a voice is frozen before the person speaks, so from an earlier look (looks changed later for 4 of 77 people in five dev runs and three long ones);
- a reader who plays on early stops it, and then today's wait is back.

**(c) Both** hides nearly everything, for the cost of both. (a) first: it is smaller, and it is what (b) would fall back on.

## 4. What changes

In `Server/Voice.fs` only. A line carries its person; `say` gets the clip when it comes to the first line that needs it. A voice that cannot be made joins
the page's `Failed` set, as a clip that fails does now: the narrator speaks for that person to the end of the page.

**Children stay as they are: made before the page, about 22 s.** At the line they would leave a silence of about 13 s in the middle of a page. So the ticket's
"as fast as on any other page" is not met for a child's first line (2 of 46 people). Only (b) mends that.

| At that moment | |
|---|---|
| The page's words and picture | Both are done before the reading starts, as now |
| The next turn | Waits for the reading to end, as now. The total is the same |
| A line that opens the page | Waits 6 to 7 s, as now. None of 44 |
| Two new people on a page | Each at their own line; the second has less time saved up |
| Tear-out | Waits for the reading, then `pruneClips` deletes the voice if the person is gone, as now |
| The server stops while a voice is made | A clip is written whole or not at all. The next page they speak on makes it |
| The sidecar is stuck | The voice's deadline (about a minute) now falls in the middle of the page, not before it. Then the narrator goes on |
| GPU memory | The same work, one at a time (`Lane`): 26.4 GB at most in #46 |

## 5. Marks, set before anything is built

**Tests (no model):** the narrator's sentences before the line are said before the voice is made; one voice for a person with two lines; a voice that fails leaves the rest of
that person's lines to the narrator and is asked for once; a child's is made before the first sentence; the words said are the same as now.

**With the real sidecar** (play mode, Gemma loaded and idle, about 12 minutes of GPU; no model questions, the speakers are the labels). Six pages of the 44, all of
grown-ups, sorted by the sound before the line: the two shortest, then those at a quarter, the middle, three quarters and the longest. Each is read to the end
of the first line, once with no clip and once with the clip kept. Silence is worked out from when each piece of sound arrives, as the page plays it.

| # | Mark | Limit |
|---|---|---|
| 1 | First sound, new voice less kept voice, from the start of the reading | at most 0.5 s on each page |
| 2 | Silence before the line, new voice less kept voice, after 38 s of sound or more | at most 1 s on each page |
| 3 | The same, on any page | at most 5 s |
| 4 | GPU memory in use | at most 30.5 GB |

One voice is made first and not counted, as the first after a start is slow. If mark 2 or 3 fails, (b) is designed in full and the marks stay.

**Not known until then:** whether the narrator keeps 0.81 on long pages (#46 measured pages of 32 to 36 s), and whether a pause of 1 to 2 s before a new person's first line is
heard as a fault. Ryan can judge that from the recordings.
