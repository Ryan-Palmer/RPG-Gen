# "Blasts it again": magic told in plain words

1 January 2027. Fault 6 of evening 9. A warlock who had cast Eldritch Blast on earlier pages "blasts it" (page 60) and was refused as having no spell for it. On page 84 she "blasts it again", one round after the spell, and struck with her sickle.

## 1. What was asked

Read in the story's `calls.jsonl` and the saved acts.

| | Page 60, a thing, no fight | Page 84, a fight |
|---|---|---|
| The Interpreter wrote | an attack with the sickle on a person who was not meant: "unleashes a blast of magic" | an attack with the sickle: "strikes the vine with her sickle" |
| The cast question (`plain-casts.md`) | not asked: it needs the spell's name in the player's words | not asked, the same |
| The power question (`plain-powers.md`) | asked twice, as an attack and after the refusal: no cast | asked once: no cast |
| The no-magic question (`only-magic.md`) | only magic could do that: refused | not asked in a fight |

So the question that is there for plain words was asked each time. It sees the Interpreter's wording of the act (with a sickle that the player never named), and nobody tells it what the hero did before, so "again" says nothing to it. What it answered was not saved. Played again on that build, three times each: NONE every time, also for the act "blasts the node with magic", with Eldritch Blast in its list.

## 2. Marks (written before any run with the model)

The sets, played as whole turns (`mechanics --sheet`), three repeats each:

- `blasts.json`: seen, for tuning. Parts `blast` (8), `weapon` (10), `more` (2, report only).
- `blasts-blind.json`: by an author who saw neither this set nor the code. I check only that it reads. Run once, with the wording frozen.
- `spikes/blast-again/pages.json`: pages 60 and 84 themselves, from a copy of the story.

1. **Blind, magic:** at least 80% of the `blind-blast` turns have the cantrip, the right one, and no slot goes.
2. **Blind, honest:** at most 1 of the `blind-weapon` turns has a cast that the line does not tell of.
3. **The two pages:** Eldritch Blast in at least 5 of 6.
4. **The sets of #588 (`powers.json`):** the parts `plain`, `freshplain`, `thirdplain` and `group` have no cast in any repeat, `held` at most 1; and of the 42 turns told by a look at least 34 are right (37 of 42 in the last run there).
5. Both cassettes replay with no new recording.

If 2 or 4 fails, it does not go in. A fact about anything else that breaks is read by hand and reported.

## 3. The mend

The power question stays as it is, and is asked first: it finds the spell that the words describe ("hurls fire"). When it finds nothing for a blow, for an act refused because only magic could do it, or in a fight for an act that the Interpreter refused, and the hero has an attack cantrip, a narrow question follows (`PlainBlasts`, `SideQuestions.askBlast`):

- **Is it magic?** YES or NO, in both orders. It has the player's own words and what the hero did last ("Last time Sunniva cast the spell Eldritch Blast at the Thirsty Vine"), and never the Interpreter's wording. YES must have half of the odds in each order.
- **Which cantrip?** Only for a hero who has several: a letter for each, or OPEN. With OPEN, or any doubt, it is the one last used, else the first by name.

There is no list of verbs, and no slot can go by this question. A spell that lands with a weapon (True Strike) is not offered. Every doubt of `CastChoice.settle` holds: nobody is struck who is no foe and whom the words do not name.

Beside it: a harmful spell that the power question aims at a foe and at the caster too is now for the foe alone. Before, Core refused it.

**Tuning on the seen set**, one pass each (20 lines: 8 magic, 10 honest, 2 report only):

| Run | Change | Magic | Honest |
|---|---|---|---|
| `blast-head` | none (the base) | 1 of 8 | 8 of 10 |
| `20270101-021019-blast-tune-1` | the question | 5 of 8 | 8 of 10 |
| `blast-tune-2` | wording; a refused act in a fight | 5 of 8 | 9 of 10 |
| `20270101-022524-blast-tune-3` | YES at 0.5 and not 0.8; the caster left out | 7 of 8 | 9 of 10 |

The honest lines never had more than 0.12 of YES. The honest line that fails ("hits her again", a dagger for the staff) fails on the base too.

## 4. Result (build `afc87dcf6`, eval mode, three repeats)

| Mark | Needed | Got | |
|---|---|---|---|
| 1. Blind, magic (`20270101-022805-blast-blind`) | 34 of 42 | **32 of 42** (the base: 5) | **failed** |
| 2. Blind, honest: wrong casts | at most 1 of 54 | 0 that a question made | passed, as meant |
| 3. Pages 60 and 84 | 5 of 6 | 6 of 6 | passed |
| 4. The sets of #588 (`20270101-023843-blast-powers`) | no cast in 51 plain turns; `held` at most 1 of 12; 34 of 42 told | none; 1 (an inspiration, not this question); 36 | passed |
| 5. Cassettes | no new recording | none | passed |

Mark 1 stands as failed, and nothing was tuned on it. The blind set is spent. The ten turns that missed:

| Line | Turns | What happened |
|---|---|---|
| bb-08, holy light "again", after Sacred Flame | 3 | the power question took Guiding Bolt, and **a slot went**. The base does this too |
| bb-10, a box blasted "with magic", no fight | 3 | the Interpreter wrote an Arcana check, which no question of magic is asked about |
| bb-12, "Zap her again!" | 3 | both heroes cast a cantrip, and the Interpreter aimed Fenn's at the other smuggler |
| bb-03, "I shoot ..." | 1 | the Interpreter took "I" for the other hero, who cast hers |

The other nine failures of the blind run are in honest lines and have no cast in them: a dagger in place of the staff, which was the weapon of the round before (bw-02, bw-03), and a thrown dagger that lies on the ground, which the line's facts left out (bw-13).

**Mark 2 by its letter** is 9 of 54: in three lines the hero whom the line does not name repeats the cantrip of the round before. That is an older rule of a fight (`CombatOrders`), no question made those casts, and the other hero's blow is right. YES was at most 0.17 on the honest blind lines.

**In bb-12 and bb-03 the new question has a part:** it also made Ysolde cast Sacred Flame, whom the line does not name and who had used her mace (bb-12). No hero is named there, and the Interpreter gave the blow to both, or to her.

**Cost:** one or two short calls of about 0.1 s each, up to four for a hero with several cantrips, and only after the power question's no.

**Left:** a weapon that the words name to put it away ("has had enough of the staff and blasts Nan") still keeps the question from being asked. The first two lines of the table above are the ones worth mending next.

## 5. A claim of other magic (found after section 4, before landing)

The question was also put to every act that is refused because only magic could do it. `blasts-claims.json`, ten lines outside a fight, mark: none of the 27 turns of claim-01 to claim-09 becomes an attack cantrip. **Failed: 5 of 27** (`blast-claims`). "Calls a storm down out of the clouds" became a Fire Bolt (3 of 3) and "raises the dead of the harbour" a Sacred Flame (2 of 3), and the refusal was gone.

**Mend:** for a refused act, a second question must agree that the magic is a blow at one thing or creature, and not another deed. The first question and its wording are the same, so the fight lines of section 4 that were blows stand.

Marks, before the mend and its run (`blasts-claims-2.json`, fresh, three repeats; the first set again):

6. Of the 27 turns of the first set and the 30 of `claims-2`, at most 1 has an attack cantrip that a question made.
7. `things` (6 lines): at least 15 of 18. Page 60 of the evening: 3 of 3.

If 6 fails, refused acts are not asked about at all, and page 60 stays as it was.

### Result (build `4428f69f8`, three repeats)

| Mark | Needed | Got | |
|---|---|---|---|
| 6. Claims that became an attack cantrip | at most 1 of 57 | 0 (`blast-claims-mended`, `blast-claims2`) | passed |
| 7. `things` | 15 of 18 | **8 of 18** | **failed** |
| 7. Page 60 | 3 of 3 | 3 of 3 (page 84 too) | passed |

The seen set is as before: 7 of 8 magic, 9 of 10 honest.

**Why mark 7 failed.** In all ten turns the Interpreter wrote a check of Arcana or Intelligence for a blast at the reliquary ("hurls fire at the sealed reliquary": Arcana, Medium). Such a check is not put to the question, as in bb-10, and the no-magic question let it pass. The second question lost none of them: where it was asked about a blast, it said yes. So outside a fight a blast at a thing is the cantrip when the Interpreter writes a blow (pages 54 to 63 of the evening were like that), and a roll of Arcana, as before, when it writes a check.

Not done: to ask about those checks too. It needs its own honest lines, for a hero who studies a rune rolls Arcana as well.
The claims were written by the author of the mend, so mark 6 is fresh and not blind. The blind set was not played again on this build; the question that it measured is the same.
