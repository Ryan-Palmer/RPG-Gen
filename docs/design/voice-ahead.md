# No wait for a new person's voice (#445)

24 Dec. Offline: no model has run and nothing is built. The counts are from `spikes/voice-ahead-445/count.fsx`. "Estimated" means worked out from #46's timings.

**Proposal: way (a). A grown-up's voice is made when the reading comes to their line, not before the page.** No state is added. The first sound is then as fast as on
any page, but about 1 first line in 6 has a pause of 1 to 4 s before it (estimated). A child's first page is read by the narrator (section 4).

## 1. Where the 6 to 7 s go

After the picture, `Voice.readPage` asks who speaks (0.43 s), makes **every** missing voice (`linesOf`), and only then says the first sentence.
The sidecar makes a voice by speaking the clip's fixed words, about 8 s of sound, so the time is the clip's length. A shorter clip would be quicker, but
`Clips.words` must not change. A child's voice is three takes, about 22 s. The first voice after the sidecar starts took 14 s.
`voice-first` in `voice.jsonl` does not show this wait: it starts at the first sentence.

## 2. What the stories show

The two blind runs of #379 (new arm, 19 stories, 190 turn pages, mostly talk):

| | |
|---|---|
| People outside the party who could have a voice; of them, speak | 46; 44 |
| First lines on the page a person comes in on; one page later; two or more | 0; 14; 30 |
| Sound before a first line, at the narrator's 11.2 characters a second | 20 s at least, median 52 s, 73 s at most |
| First lines that open the page; pages with two people's first lines | 0; 0 |
| Children | 2 of 46 |

The speakers are those named by one blind reader in each run (A and C). Their files are in #379's worktree (`.run/379-marks`, `379-marks-2`) and are not committed.

Ordinary play has fewer people: 22 in 288 pages (`406-dev-new-s1` to `s3`), of whom a player's line speaks to 13. These were played without #379, so this
is who would be asked to answer, not who spoke. The count looks only at people who were there before the page, so it cannot say how often one speaks on arrival.

## 3. The ways

**(a) At the line.** The narrator makes 1 s of sound in 0.84 s, so the reading gains 0.16 s on the listener each second. That hides a voice of 7.2 s after
45 s of sound. Estimated silence before the 44 first lines: none for 28, over 1 s for 7, over 2 s for 2, 4.0 s at most. Today it is 6 to 7 s for all.

**(b) Ahead.** After a page's plot step, make a voice for each person here who has none, and stop when a player acts, as `Voice.hurried` stops a child's extra takes.
No new state: the clip file is the record. It would hide all 44 from a reader who listens to the end, children too. But 9 of 22 voices in ordinary play would not be used,
the page's request (and so suggested moves) lasts 7 s longer a person, the voice is made from an earlier look, and a reader who plays on early gets today's wait.

**(c) Both.** (a) is the smaller part, and what (b) would fall back on, so it comes first either way.

## 4. What changes

In `Server/Voice.fs` only. `say` gets the clip when it comes to the first line that needs it. A voice that cannot be made joins the page's `Failed` set, as a clip
that fails does now: the narrator speaks for that person to the end of the page.

- **Page, picture, next turn, GPU memory:** no change. The reading is after the picture, the turn waits for the same work, one job at a time.
- **A line that opens the page** waits as now.
- **Tear-out** waits for the reading, then `pruneClips` deletes the voice if the person is gone, as now.
- **The server stops meanwhile:** a clip is written whole or not at all. The next page they speak on makes it.
- **A stuck sidecar:** the voice's deadline (about a minute) falls in the middle of the page, not before it.

**Children** (decided 24 Dec by the coordinator; Ryan is told, and it goes on the play-testing list). At the line, three takes would leave a silence of about 14 s in the
middle of a page. So the narrator says a child's lines on their first page, and the takes are made after that page is read. `hurried` stops the extra takes, as now; the first
is finished. A person with no look yet is the narrator's in the same way.

**What the reader sees and hears in the pause.** Nothing on the page moves or waits: its words and picture are there, and the quill is free. The storyteller's
button stays lit (`data-state` is `live` until the page is `saved`), so it does not look finished or stuck. No sentence is skipped: sound is
played in the order it comes, and a late piece starts when it arrives. The page is silent; nothing says that a voice is being made.

- **Mute, in the pause:** the line comes in silence, and unmuting brings the sound back.
- **Another page, in the pause:** the reading goes on unheard and is saved. Back on the page, it goes on from the next sentence, as after any page turn.
- **Tear-out, in the pause:** it waits for the reading, then the voice goes with the person if the page brought them in.

## 5. Marks, set before anything is built

**Tests (no model):** the sentences before the line are said before the voice is made; one voice for a person with two lines; a voice that fails is asked for once, and the narrator
says the rest; the words said are the same as now; a child's first page is the narrator's and the voice is made after it; mute, a page turn and a tear-out in the pause.

**With the real sidecar** (play mode, Gemma loaded and idle, about 15 minutes of GPU; the speakers are the labels, so Gemma is not asked). Six of the 44 pages, all of
grown-ups, by the sound before the line: the two shortest, then a quarter, the middle, three quarters and the longest. Each is read to the end of the first line three times:
twice with the clip kept, then with no clip. The voice is parked before every reading, as a picture does in play. Silence is worked out from when each piece of sound
arrives. Each mark is the new reading less the mean of the two kept ones, and the spread between those two is reported beside it. One voice is made first and not counted.

| # | Mark | Limit |
|---|---|---|
| 1 | First sound, from the start of the reading | median at most 0.5 s, no page over 1 s |
| 2 | Silence before the line, the three pages with 45 s of sound or more before it | at most 1 s on each |
| 3 | Silence before the line, any page | at most 5 s |
| 4 | GPU memory in use | at most 30.5 GB |

If mark 2 or 3 fails, (b) is designed in full and the marks stay. **Mark 3 accepts a pause that can be heard**, up to 5 s on a page with an early line.
The recordings of the six pages are kept, so Ryan can hear the longest pause.
The marks were accepted as written and are frozen (24 Dec, before the build).
