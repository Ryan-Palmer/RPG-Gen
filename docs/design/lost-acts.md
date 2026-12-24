# Small acts the player writes that no page tells (#436)

**A proposal (24 Dec). Nothing is built; the coordinator reads it first.** Base: v2 667c9311. No GPU was used.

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

## 5. The proposal: ask once, after the beat

The one place where nearly every loss can be seen is between the beat and the page. So the check goes there, not at the plan.

1. **When.** Outside a fight, when code splits the line (outside quotes) into two or more clauses. Any other turn is as it is now.
2. **Told?** For each clause, one closed question from first-token odds: does the beat tell this act, as done, tried, failed or
   stopped? `TOLD` or `LEFT OUT`.
3. **Small?** Only for a clause left out, a second closed question. `SMALL`: it needs no roll, nobody else has to agree, and it
   gains, spends, moves, heals or casts nothing, and nothing in the beat stops it. Anything else is `OTHER`, and so is any doubt.
4. **Tell it.** Small clauses go to the Narrator in one line, in the player's own words: "The player also wrote: share some food.
   Tell it in a few words, in its place."

**Why this one.**

| Way | Lost acts it can reach | Cost and risk |
|---|---|---|
| **After the beat (this one)** | 24 of 25; the 14 small ones are its target | two short questions; no roll, no op, no new action |
| At the plan: a missing clause becomes an action with no roll | 10 of 25, 3 of the evenings' 8 | an act that needs a roll may slip past the dice |
| Longer prompts | not known | changes every turn; one such sentence has failed |

- The added words are always the player's, so the check cannot make up an act. Its worst error is to tell something that should
  have been rolled or refused. The second question and mark 2 are for that.
- It does not touch the plan, the dice, the Resolver or the world. No cassette changes unless one of its lines has two clauses.
- **Cost:** questions of this kind take about 0.3 s each (median, eval mode, both orders). A turn asked has 2.0 to
  2.4 clauses, so about 0.7 s more. That is 63 of 288 turns in a scripted dev run and 125 of 139 in a player-bot run.
- **Weak point:** code's clauses are rough. They match the reader's acts in number on 72 of 108 lines, and on 36 there is one or
  more too many, mostly a purpose or a scene ("to see if ..."). Such a clause must come out as `TOLD` or `OTHER`.

**Leave alone:** acts that are lost although they had a roll, a refusal or a move. Those need the Resolver, and are 11 of 25 here.

## 6. Marks (a draft; frozen in a commit before the first run)

**Tuning, on seen lines only:** the 108 items above. The wording and one threshold for each question are set here, then frozen.

**The unseen set:** 80 lines by two fresh authors who see no code, wording or sample, on places from saved runs that the sample did
not use:

- 50 with two to four small acts: 20 evenings and rests, 30 others (setting out, a meal, a market, waiting, tending gear),
  about half with "we" and half with named heroes;
- 20 traps, where one act of the line must not be told for free: it takes, pays, heals, moves, casts, promises or needs a roll;
- 10 with one act in many words.

**The run:** each line is played once up to the beat, as head does. Then the page is written twice from that same beat, with and without
the check. So the two arms differ only by the check. Two fresh blind readers judge the pages, not knowing which arm a page is from;
where they differ, a third decides.

| # | Mark |
|---|---|
| 0 | Valid only if head loses a small act on at least 10 of the 50 lines. If not, the set is too easy and there is no result |
| 1 | The 50 lines: pages that lose a small act at most half of head's |
| 2 | The 20 traps: no page tells such an act as done because of the check. 0 allowed |
| 3 | All 80: pages with an act the player did not write, or that go against the beat, no more than head |
| 4 | An act told twice, or in the wrong place (food after the sleep): at most 2 pages more than head |
| 5 | A turn with fewer than two clauses, or in a fight: no new call and the same prompts, byte for byte (a test) |
| 6 | Play mode: a turn that is asked takes at most 1.0 s longer at the median |

If a mark fails, the result is recorded and the set is spent. **GPU:** about 5 minutes for tuning and 10 for the blind set, in eval
mode, then 5 in play mode for mark 6. These are estimates.

## 7. To decide

1. Build section 5, with these marks?
2. A ticket of its own for the acts nobody wrote (section 4)? I would do that one next: it costs the player more.
