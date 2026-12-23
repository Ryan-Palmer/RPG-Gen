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

- `Pronouns.deal` (Core): a shuffled hand of 4 she, 4 he and 1 they. A hand and not single rolls, so nine people are always a fair mix. **The
  shares are Ryan's to change.** #327 (build the world first) can deal from the same function with its own seed.
- `Slice.newPeople` (Engine): one line with the first five of a hand, in the Resolver's request and in the arc writer's two that make cast
  (the spine and an act's detail). The hand is dealt from the request's own words, so a replay asks the same and no seed is passed along.
- The model still writes the field. So a band, an animal or somebody described can differ from the hand, and code never contradicts
  words that are already written. It has to be before the model writes: a Role says "his" and a beat says "she" before the field is reached.

**Where somebody has already spoken:**

| Who spoke | What keeps it |
|---|---|
| The player's brief | the field of `BriefPerson`; code puts it in the cast |
| The arc, about someone not met yet | `Decide.newNpc` takes the arc's. The Resolver was not told: it now sees "Captain Vane (she/her)" where the story may bring them in, or the beat would say the hand's |
| The player's words, or an earlier page's summary | the line says that whoever was called he, she, they, a man or a woman stays so; mark 2 |
| An earlier page's prose alone | **Nothing.** The Resolver reads one line for each page, never the prose. Of 2,213 people it made in saved runs, 48 (2%) had been named in the last three pages with a he, she or they after the name; 20 of those names were in no summary and not in the player's line. A person who gets a new name is not in that count. Today they come out he and are mostly right; with a fair hand about half would not be. Mark 6 counts it |

## 3. The set

`evals/labelled/resolver-people.json` (36 lines): 20 meet someone nobody has described, 16 someone described by the player or the
page before, a band or an animal. Code deals the 20 lines she 5, he 11 and they 4 as the first of the hand, known before the run. So this set judges
whether the hand is followed, and not the mix.

## 4. The GPU plan (eval mode, two at a time, about 14 minutes)

Head is 401131b3 (the set and the count, no change to play). New is the commit after this one.

| Run | Arm | Minutes |
|---|---|---|
| `resolver-labelled --set people --repeats 2` | head | 5 |
| the same | new | 5 |
| `resolver-labelled --repeats 3` | new | 8 |
| `briefs --arcs --repeats 2` | new | 4 |
| `run talk --seeds 1` | new | 5 |
| eight "Surprise me" worlds (`spikes/fair-mix-323/rolls.fsx`) | head | 1 |

Head's numbers for the Resolver set and the arcs are this morning's (`20261223-140100-311d-res-new`, `-142116-311e-res-new`, `-135225-311d-arcs`).

## 5. Marks (committed before any run)

1. **The hand is followed.** On the 20 undescribed lines x 2, the first person made has the first pronoun of the hand in at least 80%. Of the
   lines dealt she or they, at least 70%.
2. **What was said is kept.** Of the 16 described lines x 2, at most 2 answers made somebody with other pronouns, and no more than head + 1.
3. **The Resolver set** is no worse: at least 168 of 195 (head 171 twice, 174 today).
4. **No more people than before.** On the people set and the Resolver set together, the new build makes at most 15% more characters than head.
5. **The arc's people are a mix.** Single people (read by hand; bands and creatures out) made by the arc writer in the `briefs --arcs` run:
   he at most 60%, she at least 30%. Every arc is drafted (18 of 18), and no Role or Wants uses another pronoun than the field.
6. **The pages agree.** In the `talk` run: no id in a page or beat (`scripts/id-leaks.fsx`), and for at least 95% of the people made that a
   page calls he, she or they, all pages agree, those before they were made too. Few people are made there, so this is read, not counted on.
7. **"Surprise me"**, a count and no gate: if more than 60% of the heroes of eight worlds are he, the same line goes into that request, with a
   run of its own to check it.
