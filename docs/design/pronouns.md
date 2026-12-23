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
| `Speakers.sounds`, `Clips.description` | reads "he muttered" after a quote; "A man" or "A woman", nothing else | from the field: a woman, a man, a person with an androgynous voice; `It` is the look alone. `sounds` and its pattern are deleted | the look alone |
| `Illustrate.lead` | looks for woman, man, girl, boy, female, male, lady in the look, then the concept | from the field: a woman, a man, a person; `It` says only the people. The word list is deleted. A look that says it is a child gives girl, boy or child | the people only |
| `PersonLook.Who`, `LookPrompts` | the look writer picks Woman, Man, Girl, Boy or Person from the page's he and she | it picks Adult, Child, Band or Creature; the noun comes from the field | "person", "child" |
| `Objects.cued`, "whose thing" | any his, her, their or its is the actor's own | only a possessive the actor's pronouns allow. "Their" may always be theirs: it can be the party's | as today |
| `Objects.otherOwnerNamed` | asks the owner question whenever anyone else is named before the possessive | asks only when the word fits the actor and also someone else named | as today |
| `Objects.weaponMatch` | "never behind an its" | never behind a possessive that is not the attacker's | as today |
| `Mechanics.dropUnasked` | an order is kept only if its hero is named | also when "she", "he" or "it" opens a clause of its own ("and she shoots it"), fits that hero, and cannot be anyone named (section 6) | as today |
| `Cues.group` ("they", "them") | always the whole party | not when a named hero is "they": then it is them | as today |
| `ClassFeatures.lacking` | "it", "they", "them" is always someone else | someone else unless it fits the member; "she" and "he" count too | as today |
| The slice (`Slice.fs`) | says nothing: the models guess | `Wren [wren] (they/them): ...` for the party and everyone here; the Resolver and the Narrator are told how to use them (section 7) | left out |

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
arc writer see only the brackets. Nothing else changes.

12. **Orders open with a name**: at most 6 of about 200 in `labelled --repeats 3` open with he, she, they or it (head 2).
13. **Mark 6 again**: the marks of `docs/evals.md`; the two lost lines right in at least 2 of 3 each; at least 167 of 180, the lowest
    of the saved head runs of this set in eval mode.
14. **The confirm set** (`labelled --set confirm --repeats 3`), head beside it: no line that is 3/3 on head falls to 0/3.
15. **Marks 5 and 7 again**, as written, since the Narrator's and the Resolver's instructions change. Mark 8 and 9 are read again from
    the `lone` stories only.

Marks 10 and 11 stand: their requests do not change.
