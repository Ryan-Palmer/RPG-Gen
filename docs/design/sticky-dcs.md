# Sticky DCs: the same thing keeps its DC (#135)

Move 7 of the #130 audit (`code-vs-model.md`). Ryan: yes, last in order. Built 10 Dec on branch
`claude/sticky-dcs-14e51c`. No GPU was used: nothing here is measured live yet.

## What it does

- A check can say what it is made against: a person, a thing lying here, or an exit.
- The first roll against a thing sets its DC for that kind of check. Code stores it.
- A later check of that kind against the same thing rolls at the stored DC. The Interpreter's pick is ignored.
- When a page changes the thing, code forgets its DCs.

The Interpreter keeps the judgement (what is this check against?). Code owns the number.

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

- A thing is: a person here who is not of the party and not dead; an item lying here; an exit the players can see.
- An exit is one thing from both sides (the two places it joins).
- Not the place itself (see above). Not what someone carries.
- Another approach has its own DC. Picking a lock (Sleight of Hand) and forcing it (Strength) are two keys.
- Saving throws are left out. A save resists something that happens to the character.
- Advantage and Disadvantage are not stored. Rain, darkness or help change the roll, not the DC.
- Fights are left out. A round's orders have no `against`.

## How the Interpreter says it

`Check` has a new last field, `against`: one id from a short list, or null.

- The list (`Obstacles.offered`): the things here that the player's line names, and the things here that already
  hold a DC. "Bram climbs up after her" names no cliff, but the cliff's DC is set, so it is offered.
- With an empty list the field is not in the schema. That turn's request is byte-identical to before.
- The field is last. The grammar is unchanged up to that point, so the kind, skill and difficulty of the first
  action should not move. This is a claim to check in the A/B, not a result.
- No prompt text changes. The Interpreter is not told about stored DCs. Code overrides its difficulty.
- Code checks the answer (`Obstacles.settle`). `against` stays only if the thing is here and the action's words name
  it. The id list forces some id, and a wrong id would give a wrong DC.

How many requests change:

- Frozen Interpreter sets: 97 of 179 (main 33 of 60, confirm 29 of 64, adversarial 16 of 32, owner 19 of 23). Their
  lines name the fixtures' people and things.
- Saved dev runs: 334 of 4,203 turn pages (8%) by name. The dev lines were written before the stories, so they
  seldom name what a story made. A reader's own lines will name things more often.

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
| Person | attitude, life, a condition added or removed, moved, a tag, a new description |
| Item | transferred, destroyed, a tag, a new description |
| Exit | an exit added between its two places; a tag or new description on either place |

When in doubt, forget: the Interpreter then picks again, as it does today. In the saved runs, 34 of 116 neighbouring
pairs had such an event between them (new description 19, tag 10, condition 8, moved 3, exit 3).

Not covered: time passing, weather, and facts (`SetFact` names no thing).

## Retries

Not changed in this ticket. A member can try again at the same DC.

- A stored DC makes a retry fair, but it also makes it free. Today a retry gets a fresh DC, which is no better.
- The brief says the SRD may ask for a change of approach. I did not check the SRD text.
- Refusing a retry in code needs a precise `against`. That precision is not measured yet. A wrong refusal is worse
  than a wrong DC.
- The new `Retries` count (docs/evals.md "Sticky DCs") shows how often it happens. #30's fail-forward note already
  asks that a failed roll change the situation.

## Limits

- Things with no id (a wall, the shingle, a bell frame) are not covered.
- "Mira tries again" on the page after a failure works only if the first check set a DC.
- The first check sets a DC only if the player's line names the thing.
- A different task on the same thing with the same skill is tied to the first DC (search a gondola for loose items,
  then for hidden compartments).
- The gate matches words. "Old tales about this coast" offers Old Tam. The model may answer null.
- `against` quality is unknown until a live run.

## Choices for Ryan

1. **People.** A person's DC stays until their attitude, condition or description changes. A second, different
   request to the same guard (Persuasion again) is tied to the first DC. Keep people in, or things and exits only?
2. **Retries.** Leave as is, or should code refuse the same member, thing and skill after a failure until something
   changes?
3. **Things with no id.** Leave out, or add a second step: a SAME or NEW side question when a check of the same kind
   was made in this place at another DC (about 35 per dev run)?

## Measure (GPU; not run)

Head is `v2` at the time. New is this branch merged onto it. Build each with
`dotnet build src/RPGGen.Eval -o .run/ab135-<head|new>` and run `dotnet .run/ab135-<x>/RPGGen.Eval.dll ...` from the
repo root, alternating head and new.

```
labelled --repeats 3 --label main135-head-a
labelled --repeats 3 --label main135-new-a
labelled --repeats 3 --label main135-head-b
labelled --repeats 3 --label main135-new-b
labelled --set confirm --repeats 3 --label conf135-head
labelled --set confirm --repeats 3 --label conf135-new
labelled --set adversarial --repeats 3 --label adv135-head
labelled --set adversarial --repeats 3 --label adv135-new
run dev --seeds 3 --label dev135-head
run dev --seeds 3 --label dev135-new
compare main135-head-a,main135-head-b main135-new-a,main135-new-b
compare conf135-head conf135-new
compare adv135-head adv135-new
rescore <dev135-new folder>
```

What to look at:

- **Main set, two pairs** (#119's first pair misled). The frozen fixtures hold no DC, so this measures drift only:
  skill, DC, missed and false rolls, refusals, per item. Head against head gives the noise.
- **`against` on the main set.** Read `outcomes.jsonl` of a new run for the 33 offered items. Expected: the iron
  chest on its two items (one Sleight of Hand, one Strength), the rune door, the harbourmaster on the three talks,
  null on "old tales about this coast".
- **Dev stories.** `Overall.Sticky` (the `rescore` line): expect about 20 offered pages and a few `DcsKept`. Read
  both pages of every `DcsChanged`. State marks within noise of head.
- Then re-record both cassettes with the new build (`play --record .../compass`, `play --skirmish --record
  .../skirmish`, old folders deleted first).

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

A miss on 1, 2 or 4 means no merge; 3 is reported for Ryan.
