# A hero's condition needs a source that code knows (#281, #293)

Status: step 1 and step 2 (new stories, section 5) passed, 23 Dec; Ryan said yes to the fear part. Not merged yet.

The parked question (`no-cause-conditions.md`) asked what caused a condition after the Resolver had given it. This asks less: the Resolver is asked which state
a hero is in, not what happened, so it names a state for nearly every failure. **A condition on a hero then comes only from what code plays:** a fall that
hurts, 0 hp, a spell, a won shove or grapple. What the Resolver gives a hero is dropped. A condition on anyone else stays as it is.

**An example from a recording** (the `skirmish` cassette, 23 Dec). The wolves are dead and the player writes "We keep fighting." Mira looks for more danger and fails a Perception check, 6
against 15. The beat says her eyes "miss a subtle movement in the brush". The Resolver's op says Mira is Blinded. Nothing on the page touched her eyes, but the rules would then give her
Disadvantage on attacks.

## 1. Two versions

| | The note's version | This one |
|---|---|---|
| Who | nobody gets a condition from the Resolver | heroes only |
| How | hide the op, delete the prompt line | code drops the op, before the rules see it |
| Prompt, schema, cassettes | all change | no prompt or schema change; a cassette is recorded again only if it holds such an op (`skirmish`, 23 Dec) |
| Risk: the cost moves to `Damage` or `Fall` | yes, and only a run can tell | not on the page itself: the request and the answer are the same, one op is taken out |
| What stays possible | - | a foe tied up, knocked out, scared off; #286 reads those as an answer to a danger |
| Cost | - | the model goes on writing an op that does nothing |

Creatures' attacks gave no conditions in this code when this was written; since #346 a wolf's bite and a bear's claw knock heroes Prone (`creature-abilities.md`). Poison as damage is left out: it could drop a wizard, and Ryan has not been asked.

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

## 3. Results of step 1 (23 Dec, no GPU)

The hero reader's file was on disk when section 2 was committed, but had not been opened. The reader of the conditions on others had already reported. Each sample had one reader (Claude).

| | Mark | Result |
|---|---|---|
| 1. Held heroes | at most 1 story in 20 | about 30 in 2,190 stories, 1 in 73: met |
| 2. Other real ones | at most 1 story in 3 | about 355, 1 in 6: met |
| 3. Harm | no more than before | 15 before and after on the two condition sets, 21 on the main and `confirm` runs: met |
| 4. Others | no label moves | 0 moved over 8 saved main and `confirm` runs: met |

On the two condition sets all 133 conditions on heroes go: 43 false ones, and all 46 real ones those sets were written to hold.

**What gave the hero the condition** (readers' sample, scaled in `shares.fsx`):

| Condition | Given | Read | Shown on the page | By what |
|---|---|---|---|---|
| Poisoned | 485 | 60 | 25 | swallowed 17 (mostly one scripted line, a dark pool), smoke or foul air 4, magic 4 |
| Restrained | 288 | 60 | 11 | captors or a creature 3, rockfall 3, mud and the like 4, magic 1; no net or trap |
| Prone | 3,418 | 50 | 14 | fell 11, knocked down 3 |
| Blinded | 162 | 30 | 13 | mostly a snuffed torch |
| Stunned | 70 | 30 | 13 | mixed |
| Unconscious | 50 | 30 | 9 | mostly asleep |

Frightened (1,848) was not read again: #281's readers found 19 of 160 real.

**When a real one is dropped**

- **Page:** unchanged. The beat still says she is sick, or pinned.
- **State:** nothing. No Disadvantage from poison, and Lay on Hands finds no poison to cure.
- **Next page, held heroes:** all 7 were read. In every one the next page went on with the hero still held or led away, from the words of the page before. Those stories had the
  condition in the state, so this shows the words agree, not that they are enough. Outside a fight Restrained does one thing: Disadvantage on Dexterity saves.

**People who are not heroes** get 734 conditions, against 6,418 for heroes. In 19 of 120 read, the heroes had won something the state would forget: a foe scared off, tripped or
calmed. #286 also reads a condition on the foe as an answer. So the rule is for heroes only.

**Reported, and the real cost:** failed-check pages that change nothing in the state, on calm pages since 18 Dec: dev 130 to 358 of 2,193 (6% to 16%), soak 17 to 92 of 729 (2% to 13%),
long 4 to 25 of 246. Today 936 of 4,310 dev pages and 1,069 of 1,667 soak pages begin with a hero Poisoned or Frightened, with Disadvantage on every check.

## 4. What is open

- **Fear is answered.** Asked "Should fear affect dice rolls only when a creature or spell causes it?", Ryan said "Yes, real causes only" (23 Dec). So Frightened stays in the drop, as built.
- **But no creature can frighten a hero yet.** The only source in code is the Fear spell, and only heroes cast. None of the 15 stat blocks has a frightening power, so nothing is
  missing today. A creature that has one (a mummy, a dragon) must bring it in code, played with its save. The model no longer can. In the 19 frights #281's readers called real, none was a
  creature's power: they were pleas to guards, noises in the dark and nerves.
- **Step 2, new stories,** is done (section 5): the cost did not move to `Damage` or `Fall`, and stories did not grow too easy.
- **Poison** has no source for heroes at all after this. What a real poison should do is Ryan's question.

## 5. Step 2: new stories (marks committed before the run; all four met)

Dev set, 3 seeds, head (`origin/v2`) beside new in eval mode, about 75 minutes. "Calm" is outside fights; "hurt" is an accepted `Damage`, `Fall` or `AddExhaustion` on a hero.

| | Mark |
|---|---|
| 1. Sound | no more turn failures or broken invariants than head |
| 2. The cost does not move | a hero is hurt on at most 4% of calm pages with a failed check (head was about 2%) |
| 3. Not too easy | heroes pass at most 55% of their checks (dev was 45.8%; the same dice without the two conditions gave 49.2%) |
| 4. Failures still cost | a blind reader, 40 failed-check pages from each build: those that cost nothing even in words are at most 3 more than head's |
| Reported | failed-check pages with no op; fights begun; conditions on others; tags and facts set on heroes, in case the state moves there |

Mark 2 missed: the design stops and is written up, with no new wording. Mark 3 or 4 missed: the numbers go to the coordinator, since the answer would be a choice about difficulty.

**Result (23 Dec): all four marks met.** Runs `20261223-145024-281-dev-head` (e4a9fbd8) and `20261223-150441-281-dev-new` (6b27a824), 24 stories and 288 turn pages each, eval mode. Scored by
`spikes/condition-sources-281/stories.fsx`; the scorer and the reader's prompt were committed before either run had a page.

| | Head | New | |
|---|---|---|---|
| 1. Turn failures; broken invariants | 0; 0 | 0; 0 | met |
| 2. A hero is hurt on a failed-check page | 2 of 139 (1.4%) | 3 of 143 (2.1%) | met |
| 3. Heroes' checks passed | 150 of 308 (48.7%) | 155 of 316 (49.1%) | met |
| 4. Pages of 40 that cost nothing even in words | 21 (1 of them unclear) | 15 | met |
| Failed-check pages with no op | 14 of 139 (10.1%) | 25 of 143 (17.5%) | reported |
| Failed-check pages with a fact set | 24 of 139 (17.3%) | 41 of 143 (28.7%) | reported |
| Failed-check pages with a tag set on a hero | 2 | 0 | reported |
| Pages that begin with a hero Poisoned or Frightened | 32 of 285 (11.2%) | 0 of 286 | reported |
| Conditions from ops, on heroes; on others | 62; 7 | 0; 8 | reported |
| Fights begun | 1 | 2 | reported |

- Mark 4 is one reader on 40 pages an arm. They called about 11 pages soft (a danger that draws nearer, but perhaps not because of the failure), so read it as "no worse", not "better".
- More failures leave nothing in the rules: 1 in 6, against 1 in 10. Facts are set more often, so some of the state may have moved there. Neither had a mark.
- Dev stories are 12 turns long. Longer ones, where conditions piled up most (soak), were not played.
