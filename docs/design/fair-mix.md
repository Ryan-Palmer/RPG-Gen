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

Seen beside it, on head too: on half of the lines the Resolver answers with a new person in the beat and makes nobody. That is not this ticket (#415).

## 8. The second version (24 Dec): the choice comes before the beat

Section 7's Resolver half is replaced by this. The arc writer's half waits for #327, so its line from the first version goes. This is the last version: if it fails, #323
is parked.

**What the saved answers show.** The first idea was to hold the pronouns inside the new person's object, before the name and the look. All 76 answers to
`resolver-people` that made somebody (both arms) were read by hand. 14 made only animals, goblins or a crew. **In 60 of the other 62 the beat had already said he, she, they or man
before the object began**; the two that had not (a traveller, twice) both came out he. The beat is written before the ops, so a choice inside the object comes too late: it would
record she for somebody the beat calls a man.

**The change.** A turn page's answer begins with one closed field, `Newcomer`, before the beat: whom the page brings in. Code makes the list for each page:

| Choice | When |
|---|---|
| nobody new | always |
| Oriel Vane, she | someone the arc has cast who is not met yet, and who is due or named in the state or the player's words, with the arc's pronouns. Never a name only the DM's secret notes hold |
| already told, she (he, they) | always: the player's words or an earlier page say it, by a name too |
| an animal or a creature | always |
| a group | always |
| a stranger, she | always one: the pronouns code dealt this page (4 she, 4 he, 1 they in nine) |

- He is on the list for a stranger only when code dealt he. What the player said is always on it, so an honest she can always win.
- The choice is seen by nobody but the model, and code does nothing with it after. The new person's own `Pronouns` field stays free, for a second person or an animal on the page.
- No line about pronouns is left in the middle of the request. The list stands at its end, where the quest note works.
- A round page brings in nobody and has no such field.

**What it does not do.** One choice for each page: a second new person gets what the model writes. A pronoun said only in an earlier page's prose, and not in its summary, is
still not seen (section 2). The model can still choose "already told, he" for a stranger: mark 11 counts it.

**The unseen set**, `evals/labelled/resolver-people-blind.json` (52 lines, `--set people-blind`), was written before the code and corrected after the review, before any run. 30 lines meet somebody nobody has
described: code deals them she 12, he 13, they 5 (`spikes/fair-mix-323/deals.fsx`; four lines were reworded until they were dealt they). 22 meet somebody the player (14, two of them by a name
alone) or the page before (8) has called she, he or they; on 13 of them the deal says something else. `resolver-people` has been read, so it is not used.

**Marks, committed before any run.** Head is 1a19d458, the same tree without the field. Two repeats, eval mode, both arms side by side. Changed after the review and before any run:
who is counted in marks 9, 10 and 13, the words in mark 14, and the set's unclear lines.

Every answer of both arms is first read by an agent that is not told the arm, the choice or the deal. For each it writes whom the player meets and what the beat calls them
(she, he, they, nothing, or nobody there), and each person made with their field.

8. **What was said wins: no miss.** On the 22 described lines x 2, no answer records the described person with other pronouns, or calls them by a word of another
   gender in the beat. "They" for a told she or he is a miss too, unless it plainly means several people. It counts only if at least 33 of the 44 answers call the person something or make them; below that it is
   not proven, and so not passed.
9. **The deal is followed.** On the 30 undescribed lines x 2, of the answers whose beat or record gives the person met pronouns, they are the dealt ones in at least 80%, and in at least 75% where
   the deal is she or they. It counts only with at least 20 such answers dealt she or they. Animals and groups are read out by hand and said so.
10. **The beat and the record agree** for at least 95% of the people made on the set.
11. **The way out is not used**: "already told" is chosen in at most 6 of the 60 undescribed answers. Every choice is reported.
12. **The Resolver set** is no worse: at least 168 of 195, and at most 5 under head beside it.
13. **No more people where nobody is met**: on the Resolver set's lines without the label `create:character`, the new build makes at most 15% more characters than head, or 4 more if that is
    larger. On the other lines and the unseen set more is no fault, since they meet somebody (#415); it is reported.
14. **Stories** (`bell-canals` and `compass-woods`, two seeds, both arms): at most 5 more people than head; no choice as the list writes it ("a stranger, she", "already told") and no id in a page or
    beat; nobody of the arc brought in whom the page had no reason to meet; and for each person made the pages use the pronouns of their field. If nobody is made it is not proven, and so not passed.

## 9. Result of the second version (24 Dec): it fails, and #323 is parked

Runs `20261224-032447-323-blind-head` (1a19d458) and `20261224-033117-323-blind-new` (7c1ef5fd): the unseen set, two repeats, eval mode, one after the other, 104 answers each.
Stage 2 (the Resolver set and the stories) was not run: the stop rule. The blind reading was not done either, since the counts below settle it; the beats quoted here were read by the
session that wrote the version, knowing the arm.

| Mark | Result |
|---|---|
| 8 what was said wins | **Fail**: no miss allowed, and at least 4 of 44. The player asks a nurse "what he has": the beat says she. A gondola painter (twice) and a mason, both "their" in the page before, are a man in the beat. Only 2 of the 44 answers made the person (head 16) |
| 9 the deal is followed | **Fails by the picks**, the beats not counted blind: the pick has the dealt pronoun in 7 of 24 answers dealt she, none of 10 dealt they, 15 of 26 dealt he |
| 10 beat and record agree | Not judged: 12 people made in 104 answers |
| 11 the way out is not used | **Fail**: "already told" in 56 of 60 undescribed answers (at most 6): he 37, she 19. "A stranger" once, "nobody new" three times |
| 12, 13, 14 | Not run |

**It also makes fewer people**: 12 on the whole set, head 46. The set asks for somebody new on every line, so this is worse than head (#415).

**What it shows.** The choice does steer the beat: she was picked for 19 undescribed people, where head recorded one she among 29 made. But the model takes "already told" for nearly
anybody the player's words mention, a "ferry hand" as much as "his old friend Marta", so the deal is hardly ever used. *Likely, not proven:* it reads "told" as "mentioned", and
the way out for an honest player is then a way out for every page. Whether somebody was described is a question of its own, and this list let the model answer it wrongly at no cost.

**What stays on the branch**: `Pronouns.deal` (for #327, if its roll is built; nothing else calls it), a new name clearing the old pronouns (`Evolve.ReplaceCast`), both people sets
(both seen now, for tuning only), the pronoun labels of `resolver-labelled`, and the counts. The field, its list and its scorer (`score.fsx`) are at 7c1ef5fd.

## 10. Counted again (27 Dec): who is made, by where they come from

`scripts/people-origins.fsx 20261224` over the pages of 2,240 saved stories since 24 December, nearly all of them eval stories. Each person counts once, by name and words, and not if an older
log has them. 202 with no pronouns are left out: they are from the evals' own situations and samples (their names were traced), and none is
made by the app. "They" is split roughly, by words, into single people and bands.

| Where they come from | Who chooses | she | he | they | bands | it |
|---|---|---|---|---|---|---|
| Heroes | written by hand | 11 | 11 | 7 | 3 | 0 |
| The opening's other people | written by hand, or the first page's setup | 20 | 17 | 6 | 1 | 0 |
| **The plan's cast**, people | the arc writer | **87** | **851** | 87 | 460 | 2 |
| of them, made in the world | the arc writer | 30 | 328 | 14 | 124 | 0 |
| The plan's creatures | the arc writer | 14 | 37 | 81 | 114 | 639 |
| Side jobs | code, from `Troubles` (#364) | 180 | 204 | **0** | 0 | 0 |
| The road | code, from `OnTheRoad` | 4 | 2 | 0 | 0 | 1 |
| **The page's own answer** | the Resolver | **3** | **89** | 47 | 15 | 83 |

- **The model still makes men.** Of those it calls she or he, 91% of the plan's and 97% of the page's are he. The plan is by far the larger source.
- **Code is fair between she and he already, and made nobody they.** The people of a job count once for each deal, with new names each time, so the 384 come from at most 174 people in 58 rows.
- The page's 47 "they" are mostly nameless foes: a lookout, an enforcer, a hooded figure.
- **The road and page rows are not how often people are made.** A person of the road counts once by look, and one of a page once by name and words ("Guard, guard"), and not if seen before 24 December.
- On 27 December alone the picture is the same: the plan 16 she and 121 he, the page 1 and 17.

## 11. What changed (27 Dec): they in the tables

One person in nine is they, as `Pronouns.deal` has it; that share is Ryan's to change.

| Table | she | he | they |
|---|---|---|---|
| Side jobs, before | 86 | 88 | 0 |
| Side jobs, now | 76 | 79 | 19 |
| The road, those that can be met, before | 68 | 71 | 1 |
| The road, now | 61 | 64 | 15 |

- **33 people in 33 rows, read by hand.** No look changed. Where the row's words said she or he of that person, they now say neither ("asked everybody who passed", not "she asked"). In 21 of the 33 only the field changed.
- **Nobody already in a story changes.** A job's words and people are stored when it is dealt. A stop on the road stores its people; its row's words are read on the page of the stop only, and the look, by
  which a later page knows somebody of the road, is as it was.
- Two tests (`TablesTests`): the shares, and that a look agrees with its pronouns.
- Names need nothing: those of the jobs are made for no sex, and people of the road have none.
- Not touched: threats on the road, whose people are never drawn.
- **Limits.** How pages tell of a job's or road's person who is they has not been seen: there were none, and a run needs the GPU. The nearest is the heroes who are they: 76 sentences name one
  of four of them and hold a she or he, and in none is it the hero (`spikes/pronouns-323/kept.fsx`).
- One rule may read them wrong: when somebody dies, `Deaths.isPlain` takes "they were dead" near the name as said of them, though it may be several people. Then code's own sentence of the death is left out. It is
  so today for heroes who are they. Not measured.
- Of those who ask for a job only 2 of 58 are they, since nearly every row's story says his or her of the asker. The journey and job sets of the evals are built from these rows, so a new run
  of them has a few other people than an old one.

## 12. An idea for the people a page makes (nothing built)

**A spare person, ready-made.** Code deals one person for the page (a name from `PeopleNames`, pronouns from `Pronouns.deal`, a trade) and the Resolver's request names them: "Somebody new whom nobody has described is
Ruvaro, she, a rope maker." `world-first.md` section 7 has it already, as a note with two or three.

**Why it may work where two versions failed.** Those asked the model to follow a pronoun with nobody attached to it. A person who is handed over whole is kept: 46 of 48 plans in #327. The pages of the side jobs say the same
(`she` or `he` in a sentence that names one person): 530 sentences agree with what code gave, and 52 do not (`spikes/pronouns-323/kept.fsx`). Most of the 52 are about somebody else in the sentence; read by one reader, not blind, about
8 of some 150 people were really called the wrong thing.

**Why it may fail.** The beat may say "a weathered man" all the same. The model may bring the spare person in because they are there. And a nameless foe ("a lookout") wants no name, so most of the 47 "they" stay.

**Marks, to be fixed with numbers of answers before any run**, on a new unseen set (both people sets have been read), head beside it:

| | Mark |
|---|---|
| 1 | What the player or an earlier page said of somebody is kept: no miss (failed by the second version) |
| 2 | Of undescribed people made, at least 80% have the spare person's pronouns, in the beat and in the record |
| 3 | Of single people made, he at most 60% and she at least 30% |
| 4 | No more people than head on lines that need nobody (15% at most; failed by the first version), and no fewer on lines that do (failed by the second) |
| 5 | The Resolver set is no worse than head beside it |
| 6 | In stories, nobody is brought in only because the request named them: read blind |

**Stop rule:** one version, one run. If mark 1, 2 or 4 fails, the page's half of #323 is closed for good.

It changes the Resolver's request, so `compass` and `skirmish` are recorded again. **The plan's cast would gain more** (851 he against 87).
*Corrected the same evening:* this page said that handing people over "worked in #327". It did not. The 46 of 48 is one mark of a version that failed, and names with pronouns alone were run too, and failed. `plan-people.md` has the figures.
