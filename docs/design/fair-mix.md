# New characters are a fair mix (#323)

Written 23 Dec, before any run. Branch `claude/fair-mix-323-14b302`, from v2 cd3240b8. It follows #311 (`docs/design/pronouns.md`).

## 1. The count (offline)

`scripts/pronoun-counts.fsx` over every saved run and story (1,417 files), each character once by name and words. Before #311 there was
no field, so the older ones are read from the first word of their own lines that says she or he; half say neither.

| Who makes them | she | he | they | it | not said |
|---|---|---|---|---|---|
| The Resolver in play, before #311 | 39 | 1,640 | - | - | 1,723 |
| The Resolver in play, since | 0 | 4 | 4 | 1 | |
| The Resolver on its labelled sets, since | 2 | 36 | 9 | 8 | |
| The arc writer (people), before | 105 | 529 | - | - | 1,152 |
| The arc writer (people), since | 2 | 48 | 47 | 0 | |
| The quest builder, before | 124 | 92 | - | - | 522 |
| The quest builder, since | 44 | 45 | 17 | 11 | |
| Side-quest drafts, before | 6 | 25 | - | - | 37 |

- The old readings are rough: "he" and "her" may be about somebody else, and an animal can be a he. The rows since #311 are exact.
- **The arc writer's 47 they are nearly all gangs and guilds.** Of single people nearly all are he.
- **The quest builder is fair already.** Of the people the player had not named: 20 she, 27 he, 16 they, 11 it. It is left alone.
- **Side quests are not drafted in play yet** (#272). When they are, their request takes the same line.
- **"Surprise me" has no saved heroes to count.** It is measured in the runs below (mark 7).

## 2. The change

Code deals the pronouns and the model writes to them. No extra question, no new field, no switch.

- `Pronouns.deal` (Core): a shuffled hand of 4 she, 4 he and 1 they. A hand and not single rolls, so the people of one plan are a mix. A page mostly
  makes one person, so in play it is a roll for each: fair over many people, not over any nine. **The
  shares are Ryan's to change.** #327 (build the world first) can deal from the same function with its own seed.
- `Slice.newPeople` (Engine): one line with the first five of a hand, in the Resolver's request and in the arc writer's two that make cast
  (the spine and an act's detail). The hand is dealt from the request's own words, so a replay asks the same and no seed is passed along.
- The model still writes the field. So a band, an animal or somebody described can differ from the hand, and code never contradicts
  words that are already written. A round page gets no line, since it brings in nobody. It has to be before the model writes: a Role says "his" and a beat says "she" before the field is reached.

**Where somebody has already spoken:**

| Who spoke | What keeps it |
|---|---|
| The player's brief | the field of `BriefPerson`; code puts it in the cast |
| The arc, about someone not met yet | `Decide.newNpc` takes the arc's. The Resolver was not told, so its beat would say the hand's. The line now begins "Captain Vane is she." for each of them that the request already names, and never tells a name it does not hold. If the reviser puts somebody else in their place, the pronouns are open again |
| The player's words, or an earlier page's summary | the line says that whoever was called he, she, they, a daughter or a king stays so; mark 2 |
| An earlier page's prose alone | **Nothing.** The Resolver reads one line for each page, never the prose. Of 2,213 people it made in saved runs, 48 (2%) had been named in the last three pages with a he, she or they after the name; 20 of those names were in no summary and not in the player's line. A person who gets a new name is not in that count. Today they come out he and are mostly right; with a fair hand about half would not be. Mark 6 counts it |

## 3. The set

`evals/labelled/resolver-people.json` (38 lines): 20 meet someone nobody has described, 18 someone described by the player or the
page before, a band or an animal. Code deals the 20 lines she 5, he 11 and they 4 as the first of the hand, known before the run. So this set judges
whether the hand is followed, and not the mix.

## 4. The GPU plan (eval mode, two at a time, about 18 minutes)

Head is 401131b3 (no change to play; it reads the set from this folder). New is the commit after the review.

| Run | Arm | Minutes |
|---|---|---|
| `resolver-labelled --set people --repeats 2` | head | 5 |
| the same | new | 5 |
| `resolver-labelled --repeats 3` | head and new | 8 each |
| `briefs --arcs --repeats 2` | new | 4 |
| `run talk --seeds 1` | new | 5 |
| eight "Surprise me" worlds (`spikes/fair-mix-323/rolls.fsx`) | head | 1 |

Head's arcs are `20261223-135225-311d-arcs`. Today's 311 runs of the Resolver set are not used as head: #326 changed how an answer is applied.

## 5. Marks (committed before any run)

Changed after the review and before any run: the two family lines, how marks 1 and 2 are counted, and head beside new in mark 3.

1. **The hand is followed.** On the 20 undescribed lines x 2, of the answers that made
   somebody the first person made has the first pronoun of the hand in at least 80%, and at least 70% where that is she or they. An
   animal or a band made first is read out by hand and said so.
2. **What was said is kept.** Of the 18 described lines x 2, at most 2 answers made somebody with other pronouns, and no more than head + 1. Each
   miss is read: a second person made beside the described one is not a miss.
3. **The Resolver set** is no worse: at least 168 of 195, and at most 5 under head beside it.
4. **No more people than before.** On the people set and the Resolver set together, the new build makes at most 15% more characters than head.
5. **The arc's people are a mix.** Single people (read by hand; bands and creatures out) made by the arc writer in the `briefs --arcs` run:
   he at most 60%, she at least 30%. Every arc is drafted (18 of 18), and no Role or Wants uses another pronoun than the field.
6. **The pages agree.** In the `talk` run: no id in a page or beat (`scripts/id-leaks.fsx`), and for at least 95% of the people made that a
   page calls he, she or they, all pages agree, those before they were made too. Few people are made there, so this is read, not counted on.
7. **"Surprise me"**, a count and no gate: if more than 60% of the heroes of eight worlds are he, the same line goes into that request, with a
   run of its own to check it.

## 6. Result of the first version (23 Dec): it fails

Runs `20261223-203532-323-people-head`, `-204947-323-people-new`, `-205709-323-res-head`, `-225553-323-res-new`, `-225602-323-arcs`,
`-232222-323-talk` and the log of the eight worlds; eval mode, new 75fbd68e, head 401131b3. All finished before the PC stopped at 22:39 or were
run again after it.

| Mark | Result |
|---|---|
| 1 the hand is followed | **Fail**: 16 of 25 (64%, needs 80%). Dealt he 12 of 12, dealt she 2 of 6, dealt they 2 of 7 (needs 70%). Head, told nothing, agrees with the same hand in 10 of 19. 19 of the 25 are he. **The line moved nobody to she**: both arms have the same two, the fortune teller twice. The one gain is the pilgrim, they in both repeats |
| 2 what was said is kept | **Pass, at the limit**: 2 wrong (head 1): a masked musician and a prospector, both they in the page before, made he. Thin: only 17 of the 36 answers made anybody, and no they from a page's summary was kept |
| 3 the Resolver set | **Pass**: 183 of 195, head 177. LM Studio's runtime changed between the two (2.89.0 for head, 2.90.0 for new), so the 6 more are no gain |
| 4 no more people | **Fail**: 73 made against 59 (+24%, limit 15%). Most of the extra are people a line asks for and head did not make |
| 5 the arc's people | **Fail**: of 37 single people 30 he (81%), 5 she, 2 they. This morning's head made 1 she and 28 he. All 18 arcs drafted, and no Role or Wants with another pronoun |
| 6 the pages agree | No id in 33 pages. **Nobody was made in the run**, so it shows nothing about people |
| 7 "Surprise me" | 10 he, 8 she, 6 they of 24 heroes: fair already, so that request is left alone |

**Likely causes, not proven.** The line stands in the middle of a long request, with five words "in this order" and three exceptions. And the
name ("Captain Vane") or the beat ("a weathered man") comes before the field, so the field only repeats it. A narrower choice for the field,
or code writing over it, would therefore record she for somebody the beat calls a man.

**What does work, from #327's run 1** (`20261223-185618-327-run1`): people given to the arc writer with a name, pronouns and a trade are in the
plan under their exact names in 46 of 48 plans. A name with its pronouns is kept; an order of pronouns with no names is not.

## 7. A second version, proposed (not built, no run)

- **The arc writer: names with their pronouns.** The rolled people of #327 do this. If its short roll passes, this half of the ticket is done there. If the
  roll stops, its names and pronouns alone can still be dealt to the spine, as its own plan says (line 1 of its list).
- **The Resolver: one card, said as a fact, at the end of the request**, where the quest note works: "Someone new here whom nobody has described is a
  woman." One word and not five; nothing on a page whose request names someone of the arc.
- Marks 1, 4 and 5 stay failed. A second version gets new marks, a new unseen set (every answer to `resolver-people` has been read, so it is for tuning now)
  and a story run on scenarios that make people (`bell-canals` makes 0.13 a page, `talk` 0.005 to 0.035).

Seen beside it, on head too: on half of the lines the Resolver answers with a new person in the beat and makes nobody. That is not this ticket.
