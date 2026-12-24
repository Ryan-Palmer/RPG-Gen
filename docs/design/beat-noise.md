# Beats that end on an unseen noise (#472)

24 December 2026. Written before any run. No model of the app was used. Scripts and reader sheets: `spikes/beat-noise-472/`.

## 1. In short

- **One beat in four ends on an unseen noise,** and one in four on mood only. Together that is 53%, and hardly anything in the story moves it.
- **The plan names most of the noises, but it is not why the beat ends empty.** Where the plan is quiet there are fewer noises and more mood instead.
- **The likely cause is the length.** We ask for "two to four" sentences. 265 of 300 beats have exactly three. The first two tell what happened. The third often fills the space.
- **Proposal:** ask for one or two sentences. One line changes. Nothing is added.

## 2. What was counted

5,801 saved beats of 548 stories since 22 December, outside fights. Two blind readers judged 300 drawn at random (same kind on 280).

| The beat's last sentence | Readers |
|---|---|
| **sign**: something unseen or unexplained that sounds, smells or comes nearer | 26%, 27% |
| **mood**: place, weather, silence, people standing | 29%, 28% |
| an act, a find, a result, words, a feeling | 45%, 45% |

(The 35% and 38% in the ticket are from 72 other pages, each written twice.)

**After which kinds of line** ("empty" is sign or mood, by both readers; groups under about 50 pages move by 7 points or more by chance)

| Group (pages) | Sign | Empty |
|---|---|---|
| No roll (75) / won (71) / mixed (51) / failed (103) | 19 / 23 / 35 / 28% | 52 / 55 / 55 / 52% |
| Pages 1 to 6 (153) / 7 and later (147) | 22 / 30% | 50 / 56% |
| The beat before ended on a noise word: no (174) / yes (126) | 21 / 33% | 49 / 60% |
| Scene question and clue both quiet (100) / both hold a noise (49) | 20 / 35% | 56 / 51% |
| No clue on offer (114) / a quiet clue (107) / a clue that is a noise (79) | 27 / 21 / 30% | 66 / 43 / 49% |

**Is the sign tied to anything?** Two other readers took the 77 signs with the plan, the state and the next three pages (same source on 75).

- **Mostly to the plan:** 45 to another line of the DM's note (most often the scene question or its endings), 17 to a clue, 8 to 10 to the state, 2 to what the player looked for. 3 were made up.
- **The plan repeats the story as often as it starts it.** Going back through each story by word, the noise is first in an earlier beat 26 times, in the plan or a clue 38 times and new on the page 8 times. 5 could not be traced.
- **Few lead anywhere soon.** Of the 69 signs with later pages, 19 to 22 are met within three pages. 37 to 40 are only heard again, and 10 are dropped.

**What asks for it**

| Text | Evidence |
|---|---|
| The plotter: a clue is what the party "would see, hear, find or be told" | Half of 1,561 clues hold a noise word. Such a clue goes with 20 points (± 4) more noise words at the end of the beat |
| The scene question and its endings ("A sudden, loud clatter from the stairs…") | 8 and 6 points (each ± 3) |
| "MEANWHILE… The party meets only its signs" | 1 point (± 3): not a cause |
| "This scene has run N pages" | Signs 33% against 23%, empty 56% against 53% |
| **The Resolver: "two to four plain sentences"** | See below |

(Points are of a word rule, within one scenario, with the other lines held equal. The rule finds 72 of the readers' 77 signs, but half its hits are something else. It serves to compare groups only.)

**The last sentence.** Two readers took 150 of the beats without it.

- What is left ends on a sign in 11% and 14%, and is empty in 16% and 19%.
- What is left already says how the player's action came out in 91%.
- The last sentence itself adds nothing in 42%, only a hint in 25%, and **something that matters in 33%** (an answer, a cost, a person's act).

All of this is what goes together on saved pages. Only a run can show what causes what.

## 3. The design

In `Prompts.resolver`, one line:

> Write the Beat first: ~~two to four plain sentences saying~~ **one or two plain sentences saying** what happens, including how people react.

- **What it takes away** is the space for a third sentence. No word about noises, moods or endings is added, and a sign that is the page's one event may stay.
- **Left as they are:** the reply (#379), sentences that code adds, the summary, the ops, the plotter.
- **Why not the plotter first?** By the counts it would trade noise for mood. It may be worth its own ticket: a clue that is only a thud teaches nothing.
- **Why not a rule?** #381 tried "with no scenery" on 72 pages: noise words at the end fell from 61% and 64% to 53%. "Stop when the action is settled" gave 57%. Both kept three sentences. #387 let the
  Resolver name its ending, and it still wrote noises.
- **Risks:** the third of last sentences that matter must fit in two. The Narrator has less to tell and may fill the page itself: in #387, 53% of pages ended empty although their beat did not. So this may help the beats more than the pages.

## 4. The run

| Step | What | GPU |
|---|---|---|
| 1. Tuning | 60 unread pages (`tune-pages.json`), the Resolver only, head twice and new twice | 16 min |
| 2. No harm | `resolver-labelled --repeats 3`, head twice and new twice, two at a time (42 items) | 16 min |
| 3. Gate | 120 unread pages (`gate-pages.json`), the Resolver and then the Narrator, head twice and new twice | 46 min |

- **78 minutes at most,** in eval mode, in three requests. Each step runs only if the one before passes.
- **The pages:** one from each of 180 stories that no reader has seen, drawn by `draw.fsx`, whose dice today's code rolls as saved. The lists are committed before the run. The cause was found by word counts over all saved
  beats, these stories included; nobody has read their text.
- **The scorer** and the readers' sheets are written and committed before step 1. Readers are new for each step and do not know which build wrote a text. Two readers judge each text, and the mean counts.

**Step 1 stops the work** if signs fall by less than 5 points, or empty endings by less than 10, or if new's beats still have more than 2.3 sentences on average. There is no second wording.

**Marks of steps 2 and 3**

| Mark | Passes when |
|---|---|
| B1 beats that end on a sign | the share falls by at least 9 points and by at least twice the standard error |
| B2 beats that end empty (sign or mood) | falls by at least 10 points and by at least twice the standard error, so noise is not traded for mood |
| H1 the labelled Resolver set | no item right in both head runs is wrong in both new runs, and the total is no lower than the lower head run |
| H2 the beat says how the action came out | no worse |
| H3 the beat gives an answer, find, cost or person's act that the story can go on from | no worse |
| H4 a clue on offer is given, on pages with one | no worse |
| H5 ops for each page, and pages with a repair (counted by code) | no worse |
| P1 pages that end on a sign, and pages that end empty | neither is worse |
| P2 the page presses the player / adds something / leaves out something of the notes / the place can be pictured | each no worse |
| T1 time of the Resolver and Narrator together, paired p50 | no slower |

- **"No worse"** uses the limit agreed for #387: the larger of the gap between head's two runs and 200 × √(d / 2n) points, where d is the mean over the pages of (head − head again)². The cap is 8 points. Above it a mark is "not measured"
  and does not pass. Ops for each page use the same rule, in ops, with a cap of 0.3.
- **H4 is the weak mark:** about 70 of the 120 pages have a clue on offer. It may come out "not measured".
- **The labelled set has no DM's notes,** so it guards the ops and the dice, not the use of the plan. H3 and H4 are there for that.
- **Reported only:** the page's words (said plainly if the mean is under 110), beats of one sentence, the word rule.
- **Not shown by this run:** fights, which share the prompt; and stories played on, where fewer noises in the beats should also mean fewer in the plan. If all marks pass I ask for play runs before it lands, with both cassettes recorded again.
- **If a mark fails:** record it, and the ticket goes back to the Backlog. No rule is added to save it.
- **Guess, written first:** signs fall to about 15% and empty endings to about 35%. H3 is the risk, and P2's "place" after it, as in #387.
