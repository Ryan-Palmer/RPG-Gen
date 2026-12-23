# Everyone's own pronouns (#311)

Written 22 Dec, before any run. Branch `claude/pronouns-311-4cde91`, from v2 f7899975. Advisor consulted on the design.

Ryan (22 Dec): "Genders don't have to be binary anyway."

## 1. What is wrong

Nobody's pronouns are recorded. Every reader works them out again from the words near a name, and some know only a man or a
woman. A player cannot rely on a "they" hero, and code gives his boat to Mira.

## 2. The field

`Pronouns = She | He | They | It` (`Core/Pronouns.fs`), and `Character.Pronouns: Pronouns option`.

- **They is a full choice.** No code reads it as "unknown", and nothing falls back to it.
- **None means a log older than this ticket**, and nothing else. No old story is guessed at. Each reader below says what it does.
- Never changed after the character is made. (An event to change them is a follow-up, if wanted.)

Who chooses:

| Character | Chosen by | How |
|---|---|---|
| A hero | the player | a choice on the new-story form with nothing chosen at first; Core refuses a hero without one |
| A hero of "Surprise me" | the world roller | the same field in its schema, changeable on the form |
| Someone the Resolver makes | the Resolver | `NewCharacter.Pronouns` |
| Someone of the story arc | the arc writer | `CastEntry.Pronouns`; it also wins when the Resolver makes that person on a page |
| Someone the player asked for in the quest builder | the brief's writer | `BriefPerson.Pronouns`, then as the arc's |
| A companion, or anyone in a sequel | nobody | they keep theirs |

The three records are stored in logs, so the field is an option there. A model is never offered null: `Schema` writes a
`Pronouns option` as the four words alone.

## 3. Every place that guesses today

| Place | Today | Now | None (old log) |
|---|---|---|---|
| `Speakers.sounds`, `Clips.description` | reads "he muttered" after a quote; "A man" or "A woman", nothing else | from the field: a woman, a man, a person with an androgynous voice; only "a female voice" and so on when nothing says it is one person; `It` is the look alone | as today: `sounds` is read only here |
| `Illustrate.lead` | looks for woman, man, girl, boy, female, male, lady in the look, then the concept | from the field: a woman, a man, a person (a girl, a boy, a child when that is the first such word), but only for one person: someone with a class, or whose look or concept says so. Else "female" or "male", and nothing for they; `It` says only the people | as today |
| `PersonLook.Who`, `LookPrompts` | the look writer picks Woman, Man, Girl, Boy or Person from the page's he and she | it picks Adult, Child, Band or Creature; the noun comes from the field | "person", "child" |
| `Objects.cued`, "whose thing" | any his, her, their or its is the actor's own | a possessive the actor's pronouns allow, and a his or her that nobody else here or named could be. "Their" may always be theirs: it can be the party's | as today |
| `Objects.otherOwnerNamed` | asks the owner question whenever anyone else is named before the possessive | asks only when the word fits the actor and also someone else named | as today |
| `Objects.weaponMatch` | "never behind an its" | never behind a possessive that is not the attacker's | as today |
| `Mechanics.dropUnasked` | an order is kept only if its hero is named | also when "she" or "he" opens a clause of its own ("and she shoots it"), fits that hero, and cannot be anyone named (section 6). Never "it": "kicks the door and it falls" | as today |
| `Cues.group` ("they", "them") | always the whole party | the same, a named hero who is they or not (section 9) | as today |
| `ClassFeatures.lacking` (removed by #326) | "it", "they", "them" is always someone else | someone else unless it fits the member; "she" and "he" count too | as today |
| The slice (`Slice.fs`) | says nothing: the models guess | `Wren [wren] (they/them): ...` for the party and everyone here; the Resolver and the Narrator get a line of their own that says whom to call what (section 11) | left out |

Left alone, because they are lists of English words and give nobody a pronoun: the stop words (`Objects`, `Pacing`, `Spellcasting`,
`AskSet`, `Checklist`), `Cues.ownership`, `Rulings`, `Targets`, `Names`. `FightMetrics` reads he and she in prose; it is a metric, and
is not changed in the commit it would score.

The peoples in `Illustrate` (dwarf, elf) are not pronouns and stay.

## 4. The two lines of the ticket

Both fail in code, so both are fixed in code.

- "Mira haggles with Old Tam to buy his boat": Mira is she, so "his" is not hers. No question is asked.
- "Bram swings at the wolf and she shoots it": Bram is he, so "she" is Mira, and her order stays. With two heroes who are both she
  ("Hilde swings and she shoots") the word fits the one who is named, as today.

"Mira unlocks the chest with its key" (a known miss of 8 Dec) goes the same way.

## 5. Marks (committed before any run)

Offline, no model:

1. The two lines of section 4, and "its key", as unit tests.
2. Saved Interpreter runs rescored (`labelled-rescore`): the only items whose answer changes are ones with a possessive or a
   subject pronoun that is not the actor's, and none changes from right to wrong.
3. Every saved story in the main checkout that loads on head loads on this build, and folds to the same world.
4. The frozen picture set (`evals/images/dev.jsonl`) gives the same prompts as head once its characters have the field. One
   exception, known from a pinned prompt in the unit tests before this check was run: Fenn's look ("slender elf") never said he is a man, so his lead becomes "a man, an
   elf".

Live, head against this build:

5. **The page.** A lone "they" hero, 3 seeds of 8 turns, nobody else in the opening. Pages that call the hero he or she: at most 1
   of 24. Counted by reading, every page with he, she, him, her, his or hers in it. The story is `evals/scenarios/lone` (written
   22 Dec, before any live run).
6. **The Interpreter set** (`labelled --repeats 3`): every mark of `docs/evals.md` met, and no worse than head beyond head's spread.
7. **The Resolver set** (`resolver-labelled --repeats 3`): the same.
8. **People made in play.** In the stories of mark 5 and one `run talk`: everyone made has pronouns, and the pages agree with
   them for at least 95% of the people a page calls he, she or they. An animal or a thing may be "it", a talking person never.
9. **The arc.** 6 arcs: no cast person's Role or Wants uses a pronoun other than the chosen one, and no arc fails to draft that
   drafts on head.
10. **The brief.** `briefs --repeats 3` meets the marks of `docs/design/quest-builder.md`.
11. **The look.** 12 looks of arc-made people, 3 each of she, he, they and it: the noun is the field's in all 12 (code decides it),
    and no other word of the look says another.

How a "they" voice sounds is for Ryan's ear and has no mark.

How the live runs go (written before the first one). Two arms, each from its own frozen build: head d9b3a589 and new f303750b.

- New, in this order: `run lone --seeds 3` (mark 5), the twelve looks (11), `labelled` (6), `resolver-labelled` (7),
  `run talk --seeds 1` (8 and 9), `briefs --repeats 3` (10). Head beside it: `labelled`, then `resolver-labelled`.
- Changed 23 Dec, before the first run (the coordinator): every part runs, and all are scored afterwards. Each arm stops after
  35 minutes; a part cut off by that has no result.
- The six arcs of mark 9 are those of the three `lone` and three `talk` stories. Head draws no arcs: an arc that fails to
  draft counts as a failure of the mark.
- Mark 8 counts people made in play (by the Resolver or the arc), not those a scenario's own setup makes.

The people of the frozen eval fixtures (`Eval/Fixtures.fs`) have pronouns too, given before any live run: new play has no world
where the heroes have them and the others do not.

## 6. Result, offline (22 Dec)

Head is d9b3a589. No model was called.

1. **Pass.** `tests/RPGGen.Core.Tests/PronounsTests.fs`, with the same lines in a log without the field.
2. **Pass, but it shows little.** 16,062 saved Interpreter answers of 109 runs: no score differs from head. The rescore skips the
   object check on every line with a possessive, so it cannot show the change. A second check does: each possessive in the 303
   different lines of those runs was put to the object check, on both builds.
   - 25 refusals are gone, all false ones ("Mira haggles with Old Tam to buy his boat", "Mira unlocks the iron chest with its key",
     "Shen lays his hands on Korga" for Korga). No new refusal, and no new owner question.
   - The first version of the order rule failed here. It kept Fenn's order on "Ysolde watches the harbourmaster's face to judge
     whether he is lying", and two lines like it. So the pronoun must now open a clause of its own, and a named person whose
     pronouns are not known blocks it. After that no line keeps an order that head drops.
3. **Pass.** Of 733 folders with a `pages.jsonl`, 527 load on both builds and fold to the same world. The other 206 load on neither,
   with the same error: nearly all are a run's own list of pages, not a story.
4. **Pass.** 133 prompts: the same text, but for Fenn's lead.

An old story's new pictures lose the "a woman" that was read from the look. The look itself still says it.

## 7. Result, live (23 Dec): mark 6 fails

Runs `20261223-11*-311-*`, eval mode, new f303750b against head d9b3a589.

| Mark | Result |
|---|---|
| 5 the page | **Pass**: 0 of 24 pages call the lone hero he or she (every he and she read; all are other people) |
| 6 the Interpreter | **Fail**. The marks of `docs/evals.md` are met (errors 0, missed roll 0%, false roll 6%, refuse 96%, skill 88%), but two lines that head almost never misses are lost: the tax collector's lie 3/3 -> 0/3 (26 of 27 in nine saved runs) and "Pip asks Hilde about her grandmother" 3/3 -> 1/3 (27 of 27). In all 166 of 180 against 169 |
| 7 the Resolver | **Pass**: 176 of 195 against 171. The one label lost (a quest ended, 2/3 -> 1/3) is one answer |
| 8 people made in play | **Pass, on few people**: 6 made, all with pronouns, and no page disagrees. All six are "he" |
| 9 the arc | **Pass**: 6 of 6 drafted; no Role or Wants with another pronoun |
| 10 the brief | **Pass**: every mark the command scores (`docs/design/quest-builder.md` 0 to 6) |
| 11 the look | **Pass**: the right noun in 12 of 12 |

**Why mark 6 fails.** The state text told every step "Use the pronouns after a name for them, always". The Interpreter obeyed: 54 of
its 201 orders open with "she" or "he" where head's open with a name (2 of 203). The Interpreter writes orders, not prose, so the rule
is not for it.

**Nearly everyone made up is a man.** The Resolver made 13 he, 9 it, 2 they and no she in its set; head's looks there read as 11 men and
2 women. So the leaning is older than this ticket; the field only makes it easy to count. Left for a ticket of its own.

## 8. Second version, and its marks (written before its runs)

The rule is out of the state text. The Resolver (its Beat) and the Narrator have it in their own instructions; the Interpreter and the
arc writer see only the brackets.

12. **Orders open with a name**: at most 6 of about 200 in `labelled --repeats 3` open with he, she, they or it (head 2).
13. **Mark 6 again**: the marks of `docs/evals.md`; the two lost lines right in at least 2 of 3 each; at least 167 of 180, the lowest
    of the saved head runs of this set in eval mode.
14. **The confirm set** (`labelled --set confirm --repeats 3`), head beside it: no line that is 3/3 on head falls to 0/3.
15. **Marks 5 and 7 again**, as written, since the Narrator's and the Resolver's instructions change. Mark 8 and 9 are read again from
    the `lone` stories only.

Marks 10 and 11 stand: their requests do not change.

This version was reviewed before it was run, and never run: section 9 changes it.

## 9. Third version, after the review of 0e43bda1 (23 Dec)

- **The noun is only for one person.** "A band of goblins" was drawn as "a person" and a he-dragon as "a man". Nothing records a band or
  a creature, and the stat block does not say: in the saved stories a suit of armour is a "commoner" and a hooded watcher a
  "brown-bear". So the noun needs a class, or a word for one person in the look or concept. Without one, "female" and "male" are said:
  they are true of a dragon too. The first such word decides who is a child, as before #311.
- **Prompts.** Only a party member who is they/them "is one person"; a band may be they. The arc writer is told the pronouns of the
  brief's people, of a sequel's heroes and of the one who comes back; the suggester and Ask the DM those of the party and of who is there.
- **Whose thing.** A his or her that nobody else could be is the actor's, so "with her obsidian key" is refused for a lone they hero.
  Somebody named but not here counts too ("looks for Old Tam's boat and his lantern").
- **"They" keeps every order.** Before, a named hero who is they took the word from the party, and the others' orders were dropped without
  a word. Which way to fail was a choice: an unasked order costs a needless roll, a lost one costs a player their turn. So "they" is
  the party again, and "Wren climbs until they reach the ledge" may keep an order for Bram that nobody asked for.
- **Older stories** read the words of the look and of the page again, for a character with no pronouns only: Hilde is "a woman, a dwarf"
  (#112). The next book of an older one asks for each hero's pronouns before it begins; its other people keep none.

Offline, again: the 16,062 saved answers and the 303 lines give the same as in section 6, and the picture prompts are the same.

Marks 12 to 15 stand as written, for this version. And, since the arc's request changes:

16. **Marks 7 to 9 of `docs/design/quest-builder.md`** (`briefs --arcs --repeats 3`), and its marks 0 to 6 again.

## 10. Result of the third version, live (23 Dec): not good enough

Runs `20261223-13*-311c-*`, eval mode, new 3bd6597e; head d9b3a589.

| Mark | Result |
|---|---|
| 12 orders open with a name | **Pass**: 5 of 201 (limit 6). On the confirm set, which the mark does not cover, 12 of 239 against 2 on head |
| 13 the Interpreter | **Pass**: 170 of 180 (limit 167, head 169); the two lost lines are right in 2 of 3 and 3 of 3 |
| 14 the confirm set | **Pass**: 170 of 192 on both; none from 3/3 to 0/3, two from 3/3 to 1/3 |
| 15 the page | Mark 5's count is met: 0 of 24 pages call the hero he or she. **But the page is broken, see below** |
| 15 the Resolver | **Not scored**: cut off by the time limit |
| 16 the brief and the arc | **Not scored**: cut off after 7 of 18 arcs, all 7 drafted; the brief set did not start |

**Ids in the prose.** 25 of the 27 pages say things like "Kaelen [kaelen] froze mid-stride". None of the 60 pages of the first version did,
nor any of 17,913 pages of other runs since 16 Dec. No mark looked for it; it was seen in the reading for mark 5. The likely cause is the
Narrator's new line, "Pronouns are given in brackets after a name": the ids are in brackets after the names too. It would be read aloud.

## 11. Fourth version, and its marks (written before its runs)

The line about brackets is out of both instructions. After the state, the Resolver and the Narrator get one plain line, with no bracket
and no id: "PRONOUNS, always: Wren: they, them, their, one person. Kaelen: he, him, his." The Narrator's names only the people it is
shown. The Interpreter's request is the same text and the same schema as in the third version, on 124 labelled items and 366 played pages
(compared by hash), so marks 12 to 14 stand.

The cause of the ids is not proven, so one seed of the `lone` stories comes first. An id in any page or beat there stops the work.

17. **No id shown.** `dotnet fsi scripts/id-leaks.fsx <run>` finds none in any page or beat of the `lone` and `talk` runs: nothing in
    square brackets, and no id with a hyphen written as one. It finds 25 pages and 9 beats of 27 in the third version's run.
18. **Marks 5, 7, 8, 9 and 16** as written, none of them with a score yet for this version.

Known before the runs: beats show ids without this ticket too. In 60 story runs of other tickets since 20 Dec (9,133 pages), 4 pages and
36 beats do. 14 of those beats are in one `talk` run of 99 pages (`20261221-211947-253-talk-new`). So `talk` is played on head as well, and a
beat there that fails mark 17 is reported beside head's count. The mark is not moved.

## 12. The fourth version's runs, made with a literal \n, and the fix (written before the rerun)

The coordinator's review found that the line was built in a triple-quoted string, which reads no escapes. So the model was sent a
backslash and an n on each side of the line, and no line break. These runs (`311d`) were made with that text:

| Mark | Result |
|---|---|
| One seed first | no id in 9 pages or beats |
| 17 | no id in 27 `lone` and 33 `talk` pages, or in their beats; head's `talk` run also none in 33 |
| 5 | 0 of 24 turn pages call the "they" hero he or she |
| 7 | 171 of 195, head 171 |
| 8 | the eight people made have pronouns, and no page contradicts them |
| 9, 16 | arcs drafted 18 of 18, asked used 72 of 78, quest kept 18 of 18; every brief mark passes |

They are evidence that the plain line keeps ids out, but not for the text that ships. The line now has real line breaks. `lone` (3 seeds),
`talk` and the Resolver set run again, and marks 17, 5, 7 and 8 are scored on that run as frozen. The arc and brief requests are the same text in
both builds (153 compared by hash), and so are the Interpreter's (490), so marks 9 (drafting), 12 to 14 and 16 stand.

The same mistake was in the Resolver's request on a round page since #210 (17 Dec): "TURNS, in turn order:\n" and then the first turn, on one
line. It is fixed here because the new test (`LineBreakTests`) covers every string in the Engine and every recorded request. **No mark here
measures a fight,** so that change is untested by an eval. It is one line
break and only on round pages, so the coordinator decided it needs no A/B (23 Dec): a few round pages of the new `skirmish` cassette are read
instead, when it is recorded. The test on that cassette fails until then.

## 13. The rerun with real line breaks: every mark passes

Runs `20261223-142043-311e-lone`, `-142506-311e-talk` and `-142116-311e-res-new`, all finished, exit 0.

| Mark | Result |
|---|---|
| 17 | no id in 27 `lone` and 33 `talk` pages, or in their beats |
| 5 | 0 of 24 turn pages call the "they" hero he or she (limit 1) |
| 7 | 174 of 195 (head 171). Two lines are under head: the goblin told to drop its blade 1 of 3 (head 3), the rune door 1 of 3 (head 2). Both have scored as low in runs from before this ticket |
| 8 | the eight people made have pronouns, and no page that calls one of them he, she or they contradicts them |
| 9 | the six arcs of these stories are drafted, and no Role or Wants uses another pronoun |
| 12 to 14, 16 | stand from sections 10 and 12: their requests are unchanged |

Mark 6 failed on the first version, and that stays recorded (section 7); marks 12 and 13 judge what replaced it. Not measured: the round's line break
(section 12).

## 14. The cassettes and the full gate

`compass` (97 files) and `skirmish` (141) were recorded again in play mode on 23 Dec, on the merge with v2. The full gate passes, the
browser tests too (143). The five Resolver and three Narrator requests of the `skirmish` rounds were read: every turn is on its own line, no request holds
a backslash and an n, and the pages tell the turns in order with the right hits, misses and pronouns. In round 1 the Resolver copies the turn
lines word for word, as it did in the old cassette.
