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

So the question that is there for plain words was asked each time. It sees the Interpreter's wording of the act (with a sickle that the player never named), and nobody tells it what the hero did before, so "again" says nothing to it. What it answered was not saved; section 3 has it from a run.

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
