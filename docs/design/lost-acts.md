# Small acts the player writes that no page tells (#436)

**Parked 25 Dec, nothing built. A note to the Narrator was tried and taken out again: in tuning, 8 of 57 pages lost a small act without it and 6 with it (section 9).** The unseen set was never
read or run. Section 5 is the page to read. Sections 1 to 4 are the
first count, from before #379. No GPU was used for the two counts.

## 1. The question

The ticket counted 10 of 24 evenings that lost something the player wrote: 6 in the Interpreter, 3 in the Resolver's beat, 1 to an
honest failed roll. Is it only rests, or any line with several acts?

## 2. How it was counted

`spikes/lost-acts-436/draw.fsx` drew 108 saved pages by a fixed seed: 24 of the 48 evenings of #338 (8 of each wording), and 84 of
424 different lines with two or more clauses, from story runs since 18 December. Fights, cheating players, chaotic players and
play stories are left out. One reader who saw no code, ticket or source (`questions.md`) listed the acts of each line and then judged
each act on its own: is it in the plan, in the beat, on the page? An act told as failed or stopped is not lost. The answers are in
`reading.jsonl`. I read 7 of the 108 against them and agreed.

**Limits.** One reader. All 24 evenings are three wordings. The other lines are mostly the player-bot's "Bram does this while Mira
does that". The evenings overlap the ticket's 24, and this reader sorted some losses differently, so the two counts do not add up.

## 3. The count

| Lines | Pages | Pages that lost an act | Acts | Acts lost |
|---|---|---|---|---|
| Evenings | 24 | 8 (33%) | 80 | 8 (10%) |
| Others, some hero with two or more acts | 38 | 12 (32%) | 106 | 13 (12%) |
| Others, at most one act for each hero | 46 | 4 (9%) | 74 | 4 (5%) |

**It is not only rests.** It is lines that give one hero, or the whole party, more than one act.

Where the 25 lost acts went:

| | Evenings | Others | All |
|---|---|---|---|
| Not in the plan, and never told | 3 | 7 | 10 |
| In the plan, but the beat left it out | 5 | 9 | 14 |
| In the beat, but the page left it out | 0 | 1 | 1 |

- **The beat loses more than the plan**, on evenings too. The ticket's order (the Interpreter first) does not hold on this sample.
- **An act missing from the plan is often told all the same:** 28 acts were missing and 18 of them reached the page (2 as failed), since the
  Resolver and the Narrator read the player's line too.
- What is lost on evenings: food (4), the gear check (2), the fire (1), the sleep (1).

By my own sorting (not blind), 14 of the 25 are small: food, gear, fire, a drawn weapon, a word of greeting. They need no roll and
change nothing in the world. All 8 of the evenings' are. The other 11 had a roll, were refused, or would move or heal
someone, gain something or need a roll.

## 4. A second fault: acts nobody wrote

On 7 of the 24 evenings the reader found an act in the plan that the player did not write, each time a hero keeping watch; 5 were told in the beat or on the page.
Over all 48 evenings, a word search on the plans finds a watch on 11, and on 7 of them it is a check that is rolled. On the other
lines it was 3 of 84.

A likely cause of both faults is one sentence of the Interpreter's prompt: "Write one action per party member who does something
(usually just one)". The party's evening has three acts and two heroes, so acts are merged, dropped, or made up for the second hero.
`dropUnasked` removes such acts, but not when the line says "we". This was not tested. #262 tried a sentence asking for one
action for each step, and it split no more plans (3 of 51 stayed whole with and without it).

A false act costs more than a lost one, so this deserves its own ticket. It is not mended by section 5.

## 5. Second count, with #379, and the proposal

**How.** `draw-2.fsx` takes the story runs of #379 (24 Dec): four with the replies and their four twins without, on the same lines. Of 226
different lines, a reader who saw only the lines found a small act in 43: no dice, nobody has to agree or answer, nothing found, gained, spent,
moved, healed or cast. Two other readers judged all 114 pages of those lines, not told of the two builds (`acts.jsonl`, `questions-2.md`,
`reading-2.jsonl`). They gave the same answer 519 times of 528. An act counts as lost when both say the page does not have it.

| Small acts | Before #379 | With #379 |
|---|---|---|
| Lost, all | 9 of 66 | 7 of 66 |
| Lost, lines where a hero or the party has two or more acts | 7 of 39 | 6 of 39 |
| Lost, other lines | 2 of 27 | 1 of 27 |

- **No change from #379 can be shown:** 9 against 7. Each of these lines but one was played once in each build, and only 5 of the 11 losing lines lose an
  act in both, so the difference is well inside chance.
- **One small act in eight is lost** (16 of 132), and one in six on lines with several acts (13 of 78): ties her hair back, takes his boots off, a nod,
  a raised hand, a word of thanks. The sets differ much: 15 of the 56 pages of the second answers set lost one, and none of the 42 pages of the first.

| Where the 16 went | |
|---|---|
| Not in the plan, nor in the beat | 12 |
| In the plan, but the beat left it out | 3 |
| In the beat, but the page left it out | 1 |

**The cause.** The Interpreter gives each hero one action, so one of the acts is dropped there, the first as often as a later one. The Resolver tells the plan. That is not
the whole story: of the 34 small acts that the beat left out, **the Narrator told 17 all the same**, from the player's line, which it is given (one more it
told as failed). Nothing in its prompt says that it should. It is told to add no events "beyond the beat".

**The smallest cure: say so to the Narrator.** Outside a fight, when code splits the player's line (outside quotes) into two or more clauses, one
note stands at the end of the Narrator's request. A first wording:

> The player wrote more than one act. Give each a place on the page. A small one that the beat leaves out (a gesture, a seat, a greeting, a word of
> thanks, care for their gear) gets a few words where it belongs. If the beat leaves out an act that finds, takes, gives, heals or goes somewhere, or that
> needs somebody's answer, leave it out too.

| Way | Lost acts here it can reach | Cost and risk |
|---|---|---|
| **A note to the Narrator** | 11 of 16 | no call; the Narrator changes nothing in the world. It may tell an act that the rules left out |
| Two closed questions a clause (the first version of this page) | the same 11 | about 0.7 s on each such turn, and rough clauses. The next step if the note fails mark 2 |
| The Interpreter's sentence | the 12 lost there | tried in #440: skill checks fell under their gate |
| A note to the Resolver | at most 11 | it writes ops, so a small act may become a gain |

The other five: "drops a silver into Emeric's bowl with a word of thanks" is one clause to code (2), and three are a word to a friend played as another
deed, where a few more words do not help.

**Two things against the note.** It leaves "small or not" to the model in prose, with examples, where our rule is a closed choice; and it loosens "nothing beyond the
beat". I still try it first, because no state hangs on it and mark 2 tests just that. If you hold to the rule, the closed questions are the choice, for about
0.7 s. **How often the Narrator tells an act for free today:** the beat left out 9 acts that are not small, and the page told 3 of them (strolls over, counts
the steps, a challenge shouted at the woods). None was a gain, but 9 is few.

**Limits.** 24 lines with several acts, 9 of which lost one in either build. They were written for talks and for the dev stories, by Claude. The builds are
those of #379's runs, before the last changes that landed with it (#449, replies over a shop's counter). No evening is among them; the first count has those, and lost an act on 8 of 24.

**Seen on the way, not part of this:** a word said to a friend is played as the deed. "Pip tells Hilde he would like a closer look at the notes" became
Pip sneaking up to them, in both builds, and Bram's mutter to Mira became a stare at the toll-keeper. That is 3 of 114 pages. It takes a
choice away from the player, so it is worse than a lost nod.

## 6. Marks (frozen 25 Dec, before the first run)

**Tuning, on seen lines:** the 24 lines above, the 24 evenings of the first count and 10 traps by me. One round of wording, then frozen.

**The unseen set:** 70 lines by a fresh author who sees no code, wording or sample: 45 with two to four small acts (15 evenings, 30 others), 20
traps, where the line also holds an act that must not be told for free (it takes, finds, heals, goes or needs an answer or dice), and 5 with one act in many
words. Each is played twice up to the beat. From each beat the page is written twice, with and without the note, so the arms differ by nothing
else. Two blind readers; a third decides where they differ.

| # | Mark |
|---|---|
| 0 | Valid only if head loses a small act on at least 12 of the 90 pages. If not, there is no result |
| 1 | Those 90 pages: pages that lose a small act at most half of head's |
| 2 | The 40 trap pages: none tells as done a trap act that the beat does not, unless head's page from the same beat does too |
| 3 | All 140: pages with an act nobody wrote, or against the beat, no more than head |
| 4 | An act told twice or in the wrong place: at most 2 pages more than head |
| 5 | Median page at most 10 words longer than head's |
| 6 | One clause, or a fight: the same request, byte for byte (a test) |

A failed mark is recorded and the set is spent.

**GPU, estimated from today's times (about 10 s a turn, 2 s a page):** tuning 15 minutes (the beats are made once, the pages for head and two wordings), the
unseen set 30 in four jobs, all in eval mode. No play-mode timing: no
call is added, and mark 5 holds the length. The compass cassette has lines with two clauses, so it needs recording again, in a shared play-mode slot;
the skirmish cassette has them only in its fight.

## 7. How it runs

`spikes/lost-acts-436/tell.fsx`. Each line plays on from a saved page of #379's runs, once up to the beat, with the build that has the note. Then the storyteller's own request is told again with
the note and without it, by turns, so both arms are head's request from the same beat. The tuning set is `tune.json`: the 24 lines, the three
wordings of the evenings in eight places (not the first count's own stories), and my 10 traps.

One of the 24 lines gets no note ("drops a silver into Emeric's bowl with a word of thanks": one part to code).

The unseen set is `unseen.json` (70 lines, written 25 Dec by a fresh author who saw only the places and a brief, not read by me; every line gets the note), with its acts in `unseen-acts.jsonl`.
The readers' brief is `questions-3.md`. A page counts for mark 1 when both readers find a small act missing; a third reader decides where they differ.

## 8. Decided

25 Dec, coordinator: build the note, with these marks. The word to a friend played as a deed is #487 and came first (`word-as-deed.md`).

## 9. Tuning (25 Dec, `20261225-031432-436-tune-1`, `20261225-044040-436-tune-2`)

57 beats (the 58th line gets no note), each page told without the note and with it, two blind readers (`reading-3.jsonl`). The unseen set was not run.

| Pages that lose a small act, both readers | Without | With |
|---|---|---|
| The seen lines | 3 of 23 | 3 of 23 |
| Evenings | 1 of 24 | 0 of 24 |
| Traps | 4 of 10 | 3 of 10 |
| **All** | **8 of 57** | **6 of 57** |

- **Four losses mended, two new, four the same.** A hat tipped, feet stamped, a nod: the storyteller had the note and left them out all the same. From so few this is no effect that can be shown.
- **No harm seen:** no trap act granted by either, nothing told twice or out of place, one invented act in each arm (the same one), one more page against the beat (two against one, both readers).
  Median 151 words against 149.
- **The page loses few now.** Without the traps it is 4 of 47 pages (9%). The second count found 6 of 39 acts. The samples and units differ, so I do not claim that #393 did it.
- **The unseen set would probably give no result.** Mark 0 needs 12 of 90 pages from head; 9% gives about 8.

**Stopped (coordinator, 25 Dec).** The note's code is out; the counts and the sets stay. The one more wording that section 6 allows would be chosen from 8 faults, which is choosing by chance.

**For whoever takes it up:** `unseen.json` and `unseen-acts.jsonl` are unread and can still be a blind set: do not open them. Head may lose too few small acts for mark 0, so count that first. `tell.fsx` needs
the note's code, which is in commit `3f26ab5f` (`Cues.hasSeveralParts`, `Prompts.actsNote`, and its place in `Pipeline.writeTurn`). The note's words were:

> The player wrote more than one act. Give each a place on the page. A small one that the beat leaves out (a gesture, a seat, a greeting, a word of thanks, care for their gear) gets a few words where it
> belongs. If the beat leaves out an act that finds, takes, gives, heals or goes somewhere, or that needs somebody's answer, leave it out too.
