# Sticky DCs: the same thing keeps its DC (#135)

Move 7 of the #130 audit (`code-vs-model.md`). Ryan: yes, last in order. Built 10 Dec on branch
`claude/sticky-dcs-14e51c`; first live A/B 11 Dec (below, "First design"); reworked the same day as two steps
(Ryan, 11 Dec: "Ok let's try it").

## What it does

1. **Which thing?** After the Interpreter, each skill or ability check gets a short side question (the target
   question): "Is this check made against one of these? [everything here: things, ways, this place, people and
   creatures] or none." The answer is an id from an enum generated from the scene's ids plus `none`, so the model
   cannot make one up.
2. **A stored DC wins.** If that thing, way or place already holds a DC for this skill, code uses it and skips the
   Interpreter's.
3. **Otherwise the Interpreter's DC stands,** as before, and code stores it against the thing, way or place.
4. **People and creatures store nothing** (Ryan, 11 Dec): a check against one has a fresh DC every time. The tie is
   kept on the action, for the measurement.

Code also refuses a tie to anything that is not here. When a page changes the thing, code forgets its DCs.

The Interpreter keeps its job (kind, skill, difficulty) and is never asked about targets: its request is the one it
was before #135, byte for byte.

## What the saved runs say

`spikes/phase6/sticky_dcs.fsx`, over 15 saved dev story runs (4,435 rolled skill and ability checks, 4,203 turn
pages). A saved check has no `against`, so the spike uses stand-ins. Output: the shared notes file
`sticky-dcs-135-offline.txt`.

| Stand-in for "the same thing" | Keys with 2+ checks | DCs differ |
|---|---|---|
| Same place and check kind | 1,014 | 508 |
| Same check kind, and both intents name one thing that is there | 108 (224 checks) | 33 |
| The same, as the built gate would allow it (below) | 28 (59 checks) | 8 |

Hand read:

- **The place is not a thing.** Persuasion at Saint Orla's Steps is the keeper, then the gondolier, then the customs
  officers. Investigation there is the bell frame, then the ledgers. Most place keys are different tasks.
- **A name match alone is not enough.** I read the 31 named groups with differing DCs in 14 runs. 13 were the same
  task (the cliff, 15 then 20, in 6 of them; two members sneaking past one sentinel at 10 and 15). 18 were different
  tasks that share a word ("sprint down the steps" and "sprint through the alley" after one thief). So code must not
  read the thing from the words by itself. The model has to say it.
- **The fault is real but small.** About one true case per dev run of about 290 turns.
- **Many repeats are against things with no id.** "Mira digs through the wet shingle" (DC 15), then "Mira searches the
  shingle" (DC 10). The shingle is not a thing in the world, so this design does not cover it.

## The same thing

The key is the thing and the check kind (a skill, or a raw ability).

- Offered (Ryan, 11 Dec: "I didn't want to do the narrowing"): every item lying here, every exit the players can
  see, the place itself (`Scene`), and every character here (people and creatures, the party's other members too),
  but not the actor. Not what someone carries.
- Stored: things, exits and the place (`Obstacles.keepsDc`). An exit is one thing from both sides (the two places it
  joins). A person or a creature is never stored (`Person`).
- DCs are per thing and skill (Ryan, 11 Dec): picking the chest's lock (Sleight of Hand) and forcing it open (Athletics,
  or raw Strength) keep separate DCs.
- The question (`Pipeline.askTarget`, one action) and the store (`Obstacles.settle`, `Obstacles.rolling`) are steps of
  their own, for reuse by the separate-questions spike (#178).
- Saving throws are left out. A save resists something that happens to the character.
- Advantage and Disadvantage are not stored. Rain, darkness or help change the roll, not the DC.
- Fights are left out. A round's orders have no `against` and no target question.

## The target question

- `Pipeline.askTarget` (one action; `askTargets` for a page's actions), after the Interpreter's code checks (`dropUnasked` ... `refuseAbsent`, party only) and
  before `Obstacles.settle`, the roll check and `settleTrivial`. One call per skill or ability check when anything
  is here (`Obstacles.offered`); none for saves, other kinds, or an empty scene.
- Agent `targets` (`Prompts.targeter`, temperature 0), user prompt `Prompts.targetUser`: the player's words, the
  check (actor, intent, skill and reason), and everything here as `- id: label` (an item's name and description; an
  exit as "the way to <place>: <label>"; the place as "this place, <name>: <description>"; a character's name and
  concept).
- Reply `Pipeline.TargetReply { Target: ObstacleId }`, schema from `Schema.fs` with the ids `Obstacles.offered` plus
  `none`. `Obstacles.tie` maps it to the check's `against` (`none` or anything else: no target). A failed call
  leaves the check with no target, as before #135.
- The rule names what a target is (working on it directly: a lock, a thing to lift or break, a way to climb or cross,
  a thing or place to search or study, a person or creature to persuade, deceive, calm, sneak past or track) and
  what is not (the weather, knowledge or memory, the character's own body or mind, anything not listed), and says
  "when in doubt, none".
- Cost: one short call per check where something is here (most checks: nearly every place has an exit). Page
  timings `targets` (seconds) and `targetasked` (count).
- `Obstacles.settle` keeps `against` only on a skill or ability check for something here (no word match now: the
  question replaces it), and applies or stores a DC only for a thing, way or place.

## Storage

Events, like everything else:

- `DcSet { Against; Check; Difficulty }`: emitted by `Mechanics` when a check against a thing rolls and no DC is set.
- `DcsForgotten against`: emitted at the end of a page (`Obstacles.forgotten`).
- `World.Dcs` is the fold. `Evolve` only copies.

Order in a turn:

1. `Obstacles.settle` runs before the roll decisions. A lock set at Medium is not opened by a later "very easy".
2. Two members who try the same thing on one page roll against one DC (the first one's).
3. `Mechanics` applies the stored DC again at the roll, and stores a first one.
4. Page timings count `dckept` and `dcchanged` (the Interpreter had picked another difficulty).

A page with no `against` has the same actions, events and later requests as before.

## When a DC is forgotten

When a page's events change the thing:

| Thing | Events |
|---|---|
| Item | transferred, destroyed, a tag, a new description |
| Exit | an exit added between its two places; a tag or new description on either place |
| The place | a tag or new description on it |

When in doubt, forget: the Interpreter then picks again, as it does today.

Not covered: time passing, weather, and facts (`SetFact` names no thing).

## Retries

Not changed in this ticket. A member can try again at the same DC.

- A stored DC makes a retry fair, but it also makes it free. Today a retry gets a fresh DC, which is no better.
- The brief says the SRD may ask for a change of approach. I did not check the SRD text.
- Refusing a retry in code needs a precise `against`. That precision is not measured yet. A wrong refusal is worse
  than a wrong DC.
- The new `Retries` count (docs/evals.md "Sticky DCs") shows how often it happens. #30's fail-forward note asked
  that a failed roll change the situation; it was deleted on 16 Dec (docs/design/dm-notebook.md section 7).

## Limits

- Parts of the place with no id of their own (a wall, the shingle, a bell frame) share the place's DC for a skill:
  digging through the shingle and searching the bell frame with Investigation are one key.
- A different task on the same thing with the same skill is tied to the first DC (search a gondola for loose items,
  then for hidden compartments).
- Each check with something here costs one more call.

## Ryan's choices (11 Dec)

1. **What is offered:** everything here, not narrowed ("I didn't want to do the narrowing"): things, exits, the place,
   people and creatures.
2. **What is stored:** per thing and skill, for things, exits and the place. People and creatures store nothing
   (their DC is fresh every time); their ties are recorded for the measurement.
3. **How the target is chosen:** a separate side question with a generated enum plus none, not a field in the
   Interpreter's answer.
4. Retries: unchanged (not in this ticket).

## First design: live A/B (11 Dec)

The first design put `against` in the Interpreter's answer, offered only for what the player's words named, people
included. Eval mode, head v2 b466d0c against 868a7e1 (DECISIONS, 11 Dec): no regression (gates 1, 2 and 4 passed),
but Gemma filled `against` on 41% of checks with something offered (main 46 of 111), and some ties were wrong. On
the five main-set items that plainly name a thing (below) it tied the check to that thing on 5 of 30 checks (17%);
all 7 of its ties to things or exits on the main and confirm sets were right, and every wrong tie was a person or a
creature.

### Gate (written 11 Dec, before any live run)

Eval mode (#170), head = v2 b466d0c and new = this branch (merge 935bf61 plus the skirmish cassette), side by side.
Eval-mode runs are compared only with each other.

1. Main set, two pairs pooled: new loses no more items than the per-item compare of head-a against head-b, and
   false refusals do not rise by more than 2 of 360.
2. Confirm and adversarial sets: no class loses more than 2 items net; adversarial refusals do not fall.
3. `against` on the main set: on the offered items, at least half of the actions that name a thing carry its id, and
   no action carries the id of a thing its words do not name (read by hand in `outcomes.jsonl`).
4. Dev stories (3 seeds each): errors 0 on new; first-attempt op rejections and repair pages inside head's 95%
   range or better. `Overall.Sticky` is reported, not gated.

A miss on 1, 2 or 4 meant no merge; 3 was reported for Ryan.

## Two steps: the gate (written 11 Dec, before any live run)

Eval mode (#170), head = v2 at the time and new = this branch merged onto it, side by side, compared only with each
other. Commands as in the first A/B (`labelled` main twice, `--set confirm`, `--set adversarial`, `--set owner`,
`run dev --seeds 3`), and the compass and skirmish cassettes re-recorded with the new build first.

1. **Main set, two pairs pooled:** new loses no more items than head-a against head-b, and false refusals do not rise
   by more than 2 of 312.
2. **Confirm, adversarial, owner:** no class loses more than 2 items net; refusals do not fall.
3. **Fill rate:** on the five main-set items that plainly name a thing, the check is tied to that thing on at least
   18 of the 30 checks (60%; the first design 5 of 30). The items and their things: "Mira works her tools into the
   iron chest's lock." and "Bram puts his shoulder to the iron chest lid to wrench it open." (`iron-chest`),
   "Fenn eases open the seal on the reliquary while the guard isn't looking." (`sealed-reliquary`), "Hilde heaves
   at the sealed rune door to force it open." and "Hilde reads the runes on the sealed door." (`rune-door`). Reading
   the door's runes is studying the door, which the question's rule names as a target; it is not recall ("Fenn tries
   to recall which saint's sigil is carved on the reliquary" is left out for that reason).
4. **Wrong ties, over all kinds:** every tie on the main (both runs) and confirm sets, read by hand by the question's
   own rule (the action works directly on it: see "The target question"). At most 10% of ties wrong. The first
   design, read by the same rule on the main set: 6 of 46 wrong (13%): the ledgers and the reliquary's seal tied to
   the customs guard (4), and "tries to recall which saint's sigil" tied to the reliquary (2). **Ties per kind**
   (things, ways, the place, people and creatures; `.run/fill.fsx`, and `Overall.Sticky` for the stories) are
   reported beside it; the first design: 39 people and creatures, 7 things on the main set.
5. **Dev stories, 3 seeds:** errors 0 on new; first-attempt op rejections and repair pages inside head's 95% range
   or better.
6. **Kept DCs in the dev stories:** every check that kept a stored DC (`dckept` pages), read by hand beside the page
   that set the DC: is it the same task on the same thing? At most 1 wrong reuse, and at most 20% of the kept DCs.
   This is where a wrong tie changes a roll (on the labelled sets no DC is held). The first design kept 3, one of them
   wrong (a cliff check took the ferry landing's DC). People and creatures keep none.

Reported, not gated: the `Overall.Sticky` line (target questions, ties, DCs set, kept, changed, forgotten), and the
`targets` seconds per page (eval mode: not a latency reading; latency only from play mode, #170).

A miss on 1, 2, 3, 5 or 6 means no merge; 4 above its mark goes to Ryan with the list.

The place itself is offered and stored (Ryan, 11 Dec). The saved runs show that checks of one kind tied to one place
are often different tasks (above), so gate 6 reads the place's kept DCs with care. The skirmish cassette needs a
re-record too: its checks now have people to be tied to, so they make target calls.
