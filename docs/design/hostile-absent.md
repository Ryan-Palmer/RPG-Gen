# #256 A hostile check on someone absent

## 1. The fault

When a player attacks a person the Interpreter cannot see (hidden, or made by the arc and named by no page), Gemma
sometimes writes an Athletics shove *check* with no target instead of an attack. The named-target check
(`Targets.refuseAbsent`, #132, #247) reads only attacks, contests, foe features and harmful spells, so the check goes
ahead. #247's blind view set: "Ysolde smashes her shield into Pell Ashdown" became a shove check on 3 of 3 repeats
(`20261220-125822-247-blind-new`).

A rule that refuses every check whose words name someone absent is too broad: "searches for Orrin's tracks" must
still roll.

## 2. Marks (written 20 Dec, before the fix and before any run)

Set: `labelled --set hostile` (`evals/labelled/interpreter-hostile.json`, 9 hostile-absent items labelled `refuse`,
10 must-pass items labelled `roll`). Head = v2 9154fef plus the set's commit; new = this branch. Separate build folders,
eval mode, `--repeats 3`, items by majority of 3.

Offline, before any GPU run (new code on saved answers, `labelled-rescore`):

- O1. `20261220-125822-247-blind-new`: the Pell shove item becomes `refuse` on 3/3; no other item changes.
- O2. Every saved Interpreter run on disk: no answer on an item not labelled `refuse` is newly refused.

Live:

- H1. Hostile-absent items: new right on all 9. Head is reported.
- H2. Must-pass items: no answer of new on any repeat is refused by the named-target check, and new loses at most 1
  item against head (model noise).
- H3. Errors 0 on both.
- G1. Main labelled set (`labelled --repeats 3`): new loses at most 1 item against head, and `FalseRefusal` on new is
  not above head's.
- G2. Blind view set (`labelled --set view-blind --repeats 3`): refuse items 5/5 on new; attack items lose at most 1
  against head.

The prompt and schemas are not meant to change; if the requests differ, the cassettes are re-recorded.
