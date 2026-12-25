# Another story in the same world (#482)

24 December. **Tested: way K passed all four marks (§ 6) and is built (§ 7).** Two stories begun in one world have nearly the same plot (96% of pairs, #327).
Today's plans hang together, so they stay. The question is how to make the next one another story.

## 1. What we know already

- **The idea was half tried in #223, and it failed there.** The arc writer was shown the earlier book's throughline and ending
  question, and told to write "a new story with a new throughline" that "never tells it again". 6 of 24 plans were new stories.
  Without the quoted lines it was 3 of 24 (`sequel-books.md` § 9, requests A and B). The request also held the old book's
  facts and last scene, which a new story in the same world does not. So this is a warning, not a proof.
- **The plot comes from the world's own words.** In #327's saved plans the writer takes the first idea that the world offers. "No
  magic without pigment" gives a stolen pigment in 8 plans of 8. Tides that answer songs give a silence in 7 of 8. Power asleep
  in giants' bones gives "marrow" in 8 of 8.
- **What did work in #223:** code picked the kind of trouble from a list, never one of the earlier book's. 21 of 24 were new.
  The request also was short and the place was new, and nobody knows which of the three did it.
- **Holly's lessons speak both ways** (`holly-lessons.md`). Words quoted in a rule become stock phrases. But a short note at the end
  that named the worn phrases, and said not to say the same thing in other words, stopped the repeats (0 of 16, from 5).

So I propose to try two ways on worlds already used, and to test only the better one.

## 2. The two ways

Each adds one block at the end of today's request. The rest of the request stays as it is.

**T, the plots told** (the ticket's idea):

> STORIES ALREADY TOLD IN THIS WORLD:
> 1. *throughline* Behind it: *the villain's role*. The last danger: *its name; what it wants*.
>
> Write another story. Its trouble, the one behind it and its last danger are of another kind than in every story above, and it
> does not turn on the same thing. The world, the place and the party stay the same.

**K, the kind picked:** code picks a kind of trouble that no story told here has had, from the 12 of `Sequel.threats`:

> The trouble at the heart of this story is *a feud between two families or guilds*.

K never shows an old plot, so it cannot call one up. It uses parts that sequels have: the list, the pick by the story's seed, and
the yes-or-no question that names an earlier story's kinds (about 4 seconds for each story asked about; a kind that code picked is
stored, so only the first story needs it).

## 3. The questions of the ticket

**How does code know that it is the same world?** By the world's title, in the first event of each saved story (`StoryBegan`),
with case and punctuation ignored (`Slug.ofName`).

- It works for the three sample tales, a world typed again with its title, and a sequel, which keeps the world's title.
- A world typed again under a new title is missed. The story is then as today.
- Two different worlds with one title match by mistake. The harm is small: a story avoids a plot that nobody told there.
- No model is asked, and the player is not asked.

**Which stories count?** Every saved story of that world that has a plan, also one that was left after a page. If its plan
changed in play, the newest one is read. A sequel counts. A fork does not: it is the same plot. A story that was deleted may be told again.

**What is shown (T)?** Not the title: it is the world's, the same for all. The throughline is the title's work here. The villain
is shown by role and not by name, so that the name does not come back.

**The fifth story, and later?** T shows the newest 8 plots, about 50 tokens each. After that, the oldest may come round again. K
has 12 kinds; a story uses one or two, so they last for about 8 stories, and then the one used longest ago comes back. The
risk at the fifth story is another one: the world's easy ideas are used up, and the plot may no longer suit the world. The run looks at that.

**When is nothing added?** For the first story in a world: the request is then the same as today's, byte for byte (a test). For a
story with a quest from the builder: the player has said what it is about. For a sequel: it has its own way.

**What does a player see?** Nothing new. The plots go only to the arc writer, in the secret part of the DM screen.

**Where in the code?** The server finds the plots when a story begins and gives them to the opening. Evals give none.

## 4. The run

Eval mode, about 13.5 s a plan (measured in #327), the arc's shape only, as in #327. No app code changes: a script adds the block.

| Step | Plans | GPU |
|---|---|---|
| 1. Try T and K on the six worlds of #327's last run, with saved plans as the stories told: one story told, and four told | 24, and K's questions | 7 to 8 min |
| 2. The test, once, on 8 new worlds, with the better way only | 64 | 15 min |

**About 23 minutes in all,** at most 25. If it runs slow, the fifth stories go first: they are only reported. One wording each: step 1
chooses and does not tune.

**Step 1's rule.** One fresh reader sees each new plan beside the stories told and says if it is one of them again, if it
hangs together, and if it suits the world. A way is out if fewer than 9 of its 12 plans are new, or if more than 2 of them do not
hang together, or more than 2 do not suit. Of those left, the one with more new stories goes on; at a tie, T. If none is left, the
run stops there and #482 is not solved this way.

The four stories told are today's plans, so they are one plot four times. Step 1 thus tests a long block, not a list of different
plots. Only the fifth stories of step 2 show that.

**Step 2.** A fresh author writes the 8 worlds and their parties first; nobody here has used them. In each world:

- *story 1:* today's request, shared by both arms;
- *new:* stories 2 to 5, each told of, or picked against, the ones before it in its own row;
- *today:* stories 2 to 4, by today's request.

The place and the party stay the same in a row. That is the hardest case, and it is what a sample tale does.

**Marks,** on stories 1 to 4, by two fresh readers who are not told that there are two arms. Names of people and places are masked, as in #327.

| # | Mark | Pass |
|---|---|---|
| 1 | The same story: pairs within a row, 6 in each of 8 worlds, the mean of the readers | at most 12 of 48 (today's should be near 46) |
| 2 | Hangs together: stories 2 to 4; a plan fails if either reader says that it does not | at most 2 more failures of 24 than today's |
| 3 | Suits the world and the party: the same count | at most 2 more failures of 24 than today's |
| 4 | Names kept, by code: the plan calls the start place and the heroes by their own names, and names nobody in an act who is not in its cast | at most 2 more failures of 24 than today's |

All four must pass. Mark 1's bar is #223's: Ryan accepted a next book that repeats one time in four.

- **"Names kept" can be read in another way:** a new story has no person or place of an earlier one. Code counts that too, without the
  start place, and it is reported. Stock names such as Vane come back in any plan, so it would be a poor mark.
- **How sure is mark 2?** With 24 plans it is rough. If 5% of today's plans fail and the new way changes nothing, it passes
  95% of the time. If the new way fails as often as #327's roll did (25%), it still passes 16% of the time.
- **Reported beside them:** same story by place in the row; the fifth stories, read alone; and, for T, how many
  of the told lines' own words come back.

**Fixed before the run** (24 December, after the coordinator's yes; `spikes/another-story-482/`: `worlds.json` by a fresh author,
`run.fsx`, `marks.fsx`):

- *Step 1's told stories:* plans 1 to 4 of today's arm in `20261224-183022-327-places-gate`. A new plan is compared only with those
  that it was told of. Its reader sees masked names, and is not told that there are two ways.
- *K's pick:* by a number made from the world's id and the story's number, from the kinds left.
- *A missing plan* fails marks 2 to 4, and its pairs count as the same story. In step 1 it is not new.
- *Mark 1:* each reader sorts a world's 8 plans into groups that are the same story under other words, in #327's words. The mean of
  the two readers counts. Today's rate is reported and is no part of the mark (63% in #327's first run, 96% in its last).
- *Mark 4:* a plan fails if a sentence has a capital word that is in no name of its cast and nowhere in the world's own words. On old
  plans this also flags a few harmless words, alike in both arms.
- *The time:* step 2 is given what step 1 left of 25 minutes. The fifth stories are made last and are left out when it is used.

**If it passes,** the app gets it, with the test for the first story and a look at the start wait. **If it fails,** #482 stops, or waits
for another idea; nothing is tuned on the 8 worlds.

## 5. The odds

A guess: T alone passes one time in five, as #223 speaks against it. K passes one time in three: it should give new stories, but a kind that does not
suit the world is what hurt #327's roll. The run as a whole: about one in three.

## 6. The result (24 and 25 December)

**K passes all four marks.** GPU: 5.2 + 13.5 = 18.7 of 25 minutes. Nothing was tuned between the steps.

**Step 1** (`20261224-234248-482-step1`, 24 plans, one reader): K goes on.

| Way | New (at least 9 of 12) | Told of one | Told of four | Does not hang together | Does not suit |
|---|---|---|---|---|---|
| T | 7, out | 3 of 6 | 4 of 6 | 2 | 0 |
| K | 9 | 5 of 6 | 4 of 6 | 0 | 1 |

**Step 2** (`20261225-024722-482-step2-K`, 64 plans, none missing, two readers):

| # | Mark | K | Today | Pass |
|---|---|---|---|---|
| 1 | The same story, of 48 pairs | 6 and 6 | 32 and 31 | yes (at most 12) |
| 2 | Does not hang together, of 24 | 2 | 1 | yes (at most 2 more) |
| 3 | Does not suit, of 24 | 4 | 2 | yes, **exactly on the line** |
| 4 | Names, of 24 | 2 | 1 | yes (at most 2 more) |

- **A story that is an earlier one again:** 4 of K's 24, by both readers. Today's: 19 and 18 of 24.
- **Where the repeats are:** all 6 of K's same-story pairs are in two of the 8 worlds, fen and kites. There the world's own idea wins
  over the kind that code picked. The other six worlds have none.
- **Suits is the weak side.** Raft 4 (a forbidden rite) needs weather magic that its world forbids; fen 4 (a debt) has ghosts that take
  things, and they cannot; ember 3 (a beast) has magic with no made thing to hold it; dusk 3 (a disputed claim) turns on a lie by fair
  folk. Each reader alone failed 3 of K's, and they agreed on two. Four against two in 24 can be chance, and it can be real.
- **The fifth stories** (8, only reported): 3 are an earlier one again, by both readers; 1 does not hang together, 2 do not suit. So
  the way gets weaker as the row gets longer, as § 3 feared.
- **Names of an earlier story** come back in 14 of 24 plans, in both arms. K does nothing about that.
- **Time:** 12.5 s a plan, today 12.0, beside the questions about the first story.
- **What this does not show:** pages. The readers read plans, always with the same place and party.

## 7. As built (25 December)

- **The pick is an event on page 0,** `TroublePicked(trouble, earlier)`: the kind, and the kinds of the stories before it. It sets
  `World.Trouble`, and the arc writer's request ends with the tested line. A plan that failed and is asked for after a later page has it too.
- **Which stories are read:** `Store.told` goes back from the newest story of the world's title to the first one with a
  `TroublePicked`, which holds all before it. Only stories newer than that are asked about, and at most the newest 3.
- **The start wait:** about 2.5 s more for each story asked about (from step 1's times, eval mode; § 2 guessed 4 s;
  not measured in play), so 8 to 12 s at most. The `troublepick` span has it; page 0's own timings do not. In the usual case that is once
  in each world, at its second story. After that the pick costs nothing.
- **A deleted story** still counts if a later story holds its kind. This differs from § 3.
- **Nothing is added** for the first story (a test: byte for byte), for a quest from the builder, for a sequel, and in evals.
- **One live start** (25 December, the real server, eval mode with another run beside it): a second story in the world of The Silver
  Compass, after a saved eval story. The `troublepick` span took 2.7 s of a start of 29.3 s. The kind was "a sickness", and
  the plan is about a wasting sickness in a coastal village. But its last act wakes a "Deep Hunger" from the sea, and the first story was
  about a hunger from the sea too: the world's own idea still comes in at the end.
- **The kinds may run out sooner than § 3 says.** The questions found 4 kinds in that one story, not one or two. With the one alike,
  7 of 12 were left for the second story.
