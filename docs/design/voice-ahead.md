# No wait for a new person's voice (#445)

24 Dec. Offline: no model has run and nothing is built. The counts are from `spikes/voice-ahead-445/count.fsx`. "Estimated" means worked out from #46's timings.

**In play since 24 Dec (Ryan: "Yes, put it in"): voices are made after each page (sections 8 to 12). The first design, a voice made at the person's line, failed two of its four marks (section 6) and is not in.** Sections 1 to 5 are as they were before the run.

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

(Changed 31 December, see DECISIONS: a turn or a tear-out in the pause ends the reading, and the voice being made is thrown away. A page that comes while the storyteller is muted is not read at all.)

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

## 6. The marks: 2 and 3 fail (24 Dec, 13:35 to 13:50, build 8c963fd8)

Play mode, Gemma loaded and idle, nothing else on the card. Log and recordings: `.run/445-marks` in this branch's worktree, not committed. **Way (a) of section 3 does not merge.**

| # | Mark | Result |
|---|---|---|
| 1 | First sound, new less kept: median at most 0.5 s, no page over 1 s | -0.02 s, most 0.37 s: pass |
| 2 | Silence after 45 s of sound: at most 1 s | 3.22, 2.06 and 3.73 s: **fail** |
| 3 | Silence on any page: at most 5 s | 6.55 s: **fail** (the others 4.76 and 3.71 s) |
| 4 | GPU memory: at most 30.5 GB | 27.5 GB: pass |

**Why the lead was so small: three numbers were wrong, all in the same direction.** Sound is measured in the recordings; "saved up" is the time the voice took less the silence heard.

| | Expected | Measured |
|---|---|---|
| The narrator's pace, so the sound before the line | 11.2 characters a second | 14.3 to 15.7: a quarter less sound (page 4: 39.5 s, not 52.1 s) |
| Time to make 1 s of sound | 0.84 s | 0.87 to 0.91 s, once 0.95 s |
| Saved up for each second read | 0.16 s | 0.12 to 0.14 s, on page 6 0.06 s |
| Making a voice | 7.2 s | 6.8 to 9.2 s, median 7.8 s |

On page 4 the design expected 8.3 s saved up. The pace takes away 2.0 s and the speed 1.2 s, so 5.1 s was left for a voice of 8.3 s: 3.2 s of silence.
The pace came from **one** page of 409 characters with short lines and pauses, which was too little to set it by. Page 6 was made more slowly than the same page minutes before
(0.95 against 0.89 s a second); why is not known. LM Studio had no request in that time.

## 7. Two other ways (offline; nothing built)

**(a) The narrator says everybody's lines on their first page, and the voice is made after it**, as is built for children. No silence at all, and less code: nothing is made during a
reading. The next turn waits for the same work as now. The person has their own voice from the next page they speak on.

**(b) The voice begins as soon as the page's text names the speaker.** The lead cannot carry it. The text is known before the reading begins, but the voice and the
reading share one model, one at a time, so an earlier start only moves the silence towards the start of the page. To hide a voice of 8.1 s takes about 65 s of sound before the line.
None of the 44 pages has that (56 s at most); worked out with these numbers, all 44 would have a silence, 3.3 s in the middle. Before the picture there would be time, but the picture would come
7 to 9 s later, and the two cannot be on the card together. **Not possible as asked.**

**How often (a) would be heard**

| | Talk (#379's two blind runs, 19 stories, 190 pages) | Ordinary play with #379 (`379-dev-a-new`, `-b-new`, 8 stories, 96 pages) |
|---|---|---|
| Pages where a person speaks | 142 | 9 |
| Of these, a person's first, so in the narrator's voice | 44 (31%) | 6 (67%) |
| People who speak | 44 | 6 |
| Speak again on a later page | 41 | 2 |
| **Speak on one page only, so never in their own voice** | **3 (7%)** | **4 (67%)** |

The talk speakers are the blind reader's; the ordinary ones I named myself from the pages (`ordinary.fsx`), and one of the 6 is the leader of a band. The stories are 10 and 12 pages long,
so somebody met late has less time to speak again. The ordinary sample is small, but it is the play that is closest to Ryan's.

**A small addition that would mend this:** after a page is read, make the voice of everyone who is *here*, not only of those who spoke. All 50 people above were here at least one page before
their first line, so each could have had a voice by then, if the player does not go on too soon. It is the same loop as in (a) with a longer list; the voice being made must then stop when a
player acts (today a first take is finished), or a turn waits up to 9 s for someone who may never speak. In the ordinary runs that is 7 voices for 8 stories.

**Proposed:** (a) with that addition. Whether the narrator may say a person's first lines, and for how many people always, is Ryan's to say.

## 8. Decided 24 Dec: the pause stays, and voices are made after each page

Ryan, asked by the coordinator "May the narrator read a new person's lines while their voice isn't ready": **"Let's keep the pause for now, and see how it feels."**
So sections 3 (a) and 7 (a) are out, for children too, and the code of section 4 is taken back. A missing voice is made before the page is read, as in the live version.
To make that rare, a voice is made after each page for everybody present who has none.

**When.** Last of a page's steps, after its picture, reading, chronicle entry and plot step (which may write the look a voice is made from). One at a time, new people in the
order they are listed. Not for: the party, the dead, hidden people, someone with no look or no recorded pronouns (a story from before #311, where the page's own words are needed), or
someone who has a voice. The file in `clips/` is the only record, so nothing new is stored.

**Stopping (checked in the code, offline).** Whatever a player asks for goes through `Pictures.settled`, which already ends a child's extra takes; it will end these voices too, the first take
included, and no other begins.
- *The server* drops the request at once and the turn goes on. It does not wait for the sidecar.
- *The sidecar* looks every 0.2 s whether its caller is still there, and between two pieces of sound (each a fraction of a second) whether to stop. For that long the turn's first question to
  Gemma may share the card with it.
- *The half-made voice* is thrown away: a clip is written only when it is whole. A child's takes too, even if one was done, so a grown-up-sounding boy is not kept because
  the player was quick. The next page begins again.
- Suggested moves (off unless the reader turns them on) and new music do not stop it, and wait for it, as they wait for the rest of a page's steps.

**GPU memory.** It runs where the reading ran, with the same model and no other: ComfyUI has freed its memory before the reading, and the next picture parks the voice first. So the peak should be the
reading's, 27.5 GB.

**How often a first line still waits (estimated)**, on the 44 first lines of the talk runs, with section 6's times, 4 s for the plot step, and a player who sends the next
line some seconds after the sound of the page is over:

| Seconds after the sound | 0 | 5 | 10 | 20 | 30 |
|---|---|---|---|---|---|
| First lines that wait | 44 | 42 | 14 | 3 | 0 |

Today all 44 wait. These stories begin with two or three people at once. A player who does not hear the page out leaves no time, and gets today's wait.

## 9. Marks for section 8, set before anything is built

**Tests (no model):** voices are made after the plot step, once for each person, none for those listed above; a player who acts stops the one being made and no other begins; nothing of it is kept and the next
page makes it; one already made is not made again, by the next page or by its reading; a voice that fails costs nothing else; the live version's own tests are unchanged.

**With the real sidecar, Gemma and ComfyUI, play mode.** Fixed work, so the differences are not the model's: one question to Gemma (the same words, temperature 0) stands for a turn's text, and one
saved page is drawn with the same seed. "Stopped" is with a voice being made when the player acts, "none" is without, in turns.

| # | Mark | Limit |
|---|---|---|
| 1 | From the player's act until the turn may begin, at 10 moments of a voice | at most 0.3 s each |
| 2 | Text: from the act to the end of Gemma's answer, stopped less none, 6 pairs | mean at most 0.5 s, none over 1 s |
| 3 | Picture: from the act to the picture, the text between, stopped less none, 3 pairs | mean at most 1 s, none over 2 s |
| 4 | A chain of 4 saved pages of one story, drawn and read, the next asked for 20 s after the sound is over: first lines that wait | none of those whose person was there a page before |
| 5 | The same chain: voices made to the end, for each person | exactly 1; no clip changes after it is written |
| 6 | GPU memory in use, all through | at most 30.5 GB |
| 7 | The estimate above, worked out again with the times measured, at 20 s | at most 5 of 44 wait |

**How (written with the script, before the run).** The chain is the opening and pages 1 to 3 of `compass-answers` seed 2 in the run `20261224-054406-379-blind-new`: three people come in on the opening, and one of
them speaks for the first time on each later page. Its quotes are given to that person, so no model decides it, and its plot step is a wait of 4 s. Three first lines are few: marks 4 and 5 show that the
parts work together, and mark 7 says how often. `slot.sh` runs it all in about 14 minutes.

The pairs' own spread is reported beside the means. Marks 2 and 3 say what a voice costs a player who acts while one is being made; a player who acts later pays nothing.

## 10. Section 9's marks: 4 and 7 fail (24 Dec, 15:42 to 15:54, build 71a0a5ca)

Play mode, one run, log in `.run/445-ahead` of this branch's worktree. The limits are not moved.

| # | Mark | Result |
|---|---|---|
| 1 | Until the turn may begin, 10 moments: at most 0.3 s | at most 0.001 s: pass |
| 2 | Text later by: mean 0.5 s, most 1 s | 0.14 s, 0.19 s: pass |
| 3 | Picture later by: mean 1 s, most 2 s | 0.58 s, 1.06 s: pass (with none, the pictures differ by 0.52 s among themselves) |
| 4 | First lines that wait, of 3: 0 | 3: **fail** |
| 5 | Voices made more than once, clips changed: 0 | 0: pass, but no voice was made ahead in the chain, so it says little |
| 6 | GPU memory: at most 30.5 GB | 29.5 GB: pass (section 8 expected 27.5) |
| 7 | The estimate with the times measured, 20 s after the sound: at most 5 of 44 wait | 14: **fail** |

**Why the lines waited: no voice was ever begun ahead.** The script acted too early. It took the sound to be over at the first sound plus the length of the sound, which is true only when the voice is made
faster than it is heard. This time a second of sound took 1.34 to 1.66 s (0.87 to 0.91 in section 6). Page 0 was 64.9 s of sound that took 99 s to make: the script's moment, 85 s after the first
sound, was already past when the reading ended, so it acted at once, about 3 s after the last sound and not 20. The plot step's 4 s were still running (the turn then began after 0.93 s, which is what was left of
them, on every page). With the player waiting, no voice is begun. So each was made before its page, as today. The clips were never "made and not used".

So mark 4 did not try what it was written to try. That is a fault of the script; it does not show that the feature works.

**What is not the script's fault.** With a slow voice nothing is saved up while a page is read, and a voice took 10.7, 11.5 and 13.8 s (6.8 to 9.2 before). At 20 s after the sound there is time for one voice, not two or three:

| Seconds after the sound | 0 | 5 | 10 | 20 | 30 |
|---|---|---|---|---|---|
| Of 44 first lines, waiting, by section 6's times | 44 | 42 | 14 | 3 | 0 |
| By this run's times | 44 | 44 | 44 | 14 | 3 |

**Why the voice was slow is not known.** Gemma's answers were steady (0.79 to 0.85 s), so the card was probably not shared. Other sessions built and tested on this PC in those minutes, and the sidecar needs
the CPU too; the load was not recorded, so this is a guess.

## 11. New marks, set before the next run

They do not replace 4 and 7, which stay failed. `slot.sh <folder> chain` runs only the chain, up to the first line of its last page, and now records the CPU load.

| # | Mark | Limit |
|---|---|---|
| 8 | The same chain, each page asked for 20 s after its sound is over **as the reader hears it** (each piece when it comes, or when the one before ends): first lines that wait, of 3 | 0 |
| 9 | Section 8's estimate with that run's times, 20 s after the sound | at most 5 of 44 |

Told beside them: the seconds to make a second of sound, each voice's seconds, and the CPU load. The PC should be as in play: no builds or tests of other sessions. About 6 minutes, 9 if the voice is as slow
as in section 10. If either fails, voices made after each page do not make the pause rare enough, and Ryan decides whether they are worth having.

## 12. Section 11's marks pass, 9 with little to spare (24 Dec, 17:36 to 17:42, commit 71538790)

Play mode, the card held for this, CPU load 19% at the median (the most 81%, for some 20 s). Log in `.run/445-chain` of this branch's worktree.

| # | Mark | Result |
|---|---|---|
| 8 | First lines that wait, of 3, the act 20 s after the sound: 0 | 0: pass |
| 9 | The estimate with these times, at 20 s: at most 5 of 44 | 3: pass |

After page 0 two voices were made and the third was stopped by the act 0.3 s in; the turn went on at once, and that voice was made after page 1. So mark 5 now says something too: each voice made once, while made
ahead. GPU memory was 29,956 MiB at most, 0.5 GB under the limit.

A second of sound took 0.93 to 0.99 s, and a voice 7.0, 8.7 and 10.0 s. These are better than section 10's times and a little worse than section 6's. The load was not recorded for section 10, so its slowness
stays unexplained.

**Mark 9 is close.** It turns on whether two voices fit between two pages, which at 20 s they do up to about 9 s each. With voices of 9.3 s the same estimate gives 14, not 3:

| Seconds after the sound | 0 | 5 | 10 | 20 | 30 |
|---|---|---|---|---|---|
| Of 44 first lines, waiting, by this run's times | 44 | 44 | 44 | 3 | 0 |

So what a player gets: one who hears the page out and then takes 20 s or more hardly ever meets the pause; one who sends the next line within 10 s meets it as today. Nobody waits longer than today, and a turn is
not held up (section 10, marks 1 to 3).

**#14's live check, from the same run** (told, no mark). First sound 10.0 to 14.9 s after the page is shown: its picture first, with a new portrait or two, then 1.6 to 2.4 s for the voice. Pauses heard within the
three pages read whole: 17, one of them over 0.1 s (0.12 s), 0.7 s in 190 s of sound. In section 10's slow run the voice would have fallen 0.3 to 0.7 s behind for each second of sound.
