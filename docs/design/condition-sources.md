# A hero's condition needs a source that code knows (#281, #293)

Status: step 1, 23 Dec. Not merged; part of it waits for Ryan (does story fear still touch the dice?).

The parked question (`no-cause-conditions.md`) asked what caused a condition after the Resolver had given it. This asks less: the Resolver is asked which state
a hero is in, not what happened, so it names a state for nearly every failure. **A condition on a hero then comes only from what code plays:** a fall that
hurts, 0 hp, a spell, a won shove or grapple. What the Resolver gives a hero is dropped. A condition on anyone else stays as it is.

## 1. Two versions

| | The note's version | This one |
|---|---|---|
| Who | nobody gets a condition from the Resolver | heroes only |
| How | hide the op, delete the prompt line | code drops the op, before the rules see it |
| Prompt, schema, cassettes | all change | none change |
| Risk: the cost moves to `Damage` or `Fall` | yes, and only a run can tell | not on the page itself: the request and the answer are the same, one op is taken out |
| What stays possible | - | a foe tied up, knocked out, scared off; #286 reads those as an answer to a danger |
| Cost | - | the model goes on writing an op that does nothing |

Creatures' attacks give no conditions in this code, so they are not a source today. Poison as damage is left out: it could drop a wizard, and Ryan has not been asked.

## 2. Marks, committed before the hero sample's labels were read

Because the request is byte-identical, a GPU run of the condition sets would only draw fresh answers for the same rule. Saved answers and saved pages give the same
test with more pages, so step 1 is offline.

**What is read.** Of all conditions ops gave since 11 Dec (165 runs, 2,190 stories, 29,635 turn pages), a random 290 given to heroes on calm pages, by condition (`sheets.fsx`). A blind reader
names what gave the hero the condition, or "none".

| | Mark | Why this much |
|---|---|---|
| 1. Held heroes | a real one held by captors, a net or trap, or a rockfall is dropped in at most 1 story in 20 | The state then lets them walk off, and the page before says they cannot. That contradicts the story. |
| 2. Other real ones (not Prone, not Frightened) | at most 1 story in 3 loses one | The page still tells it; the state only stops making them worse at checks |
| 3. Harm | no more `Damage`, `Fall` or `AddExhaustion` on any saved answer of the condition sets than before the drop | It must be 0 by construction; this checks the code |
| 4. Others | no label of the main and `confirm` Resolver sets moves | Nothing changes for anyone who is not a hero |
| Reported | Prone; Frightened; failed-check pages left with no op; conditions on others that the heroes won | |

- **Mark 1 missed:** a held hero needs a source of their own, an op that says who or what holds them. It is designed before anything merges.
- **Mark 2 missed:** the same for poison, and Ryan is asked what a poison should do.
- **Prone** is not marked: outside a fight it ends on the hero's next act, and in a fight code already owns it (#117).
- **Not shown by step 1:** how stories go on when heroes carry fewer conditions. Only new stories show that (step 2, below, on a yes).
