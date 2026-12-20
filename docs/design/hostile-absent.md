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

**Amended 20 Dec, before any GPU run, after the coordinator's review of fa4edc2.** Eight items added to the set
(two hostile-absent: push, drag; six must-pass: a noun or another sense of a hostile verb, a recall or a question
about an attack, a possessive). The marks stand as written over the larger set: H1 is all 11 hostile-absent items, H2
the 16 must-pass items. Head for the live runs = 9154fef + the set commits only.

## 3. The change

`Targets.refuseAbsent` (Core, no model): a `Check` with no target becomes Impossible when a hostile verb (shove, grab,
grapple, seize, pin, trip, tackle, smash, slam, bash, ram, wrestle, bowl, choke, throttle; attack, strike, stab,
punch, kick) stands at most three words before a mention of someone absent, with no clause mark between, the mention
is not possessive ("pins Orrin's poster"), and the words (absent mentions blanked) name nobody here outside the party
("shoves the customs guard aside to go after Orrin"). The hostile verbs also aim a capitalised name, as the attack
verbs did (`aimed`): "trips Orrin Vale" names Orrin Vale, not the Mara Vale in sight, and "bowls Old Tam over" names
Old Tam where no page knows him. No prompt or schema change: the requests are byte-identical, so the cassettes are not
re-recorded.

The set's items as if the model wrote a targetless Athletics check for each (`spikes/hostile-absent-256/set-check.fsx`):
19/19 right. Before `aimed` took the hostile verbs, 17/19 (the Orrin Vale trip and the Old Tam bowl missed).

## 4. Results

### Offline (20 Dec, before any GPU run)

Head build = v2 9154fef + c6ba00b (set) + a584c68 (`labelled-rescore` reads a fixture's pages, as the live view
does; before it the rescore could not see who the view hides); new = this branch. Both rescored the same copies of
the saved runs.

| Mark | Result | Met |
|---|---|---|
| O1. `20261220-125822-247-blind-new` | "smashes her shield into Pell Ashdown" refused 3/3 (was 0/3); no other item differs from head's rescore | yes |
| O2. Every saved Interpreter run (103 rescored) | the only answers that differ between the builds are O1's three | yes |

Story pages (`spikes/hostile-absent-256/story-checks.fsx` on both builds): runs `20261220-112424-247-dev-new`,
`20261218-094744-arc-long-new`, `-111932-arc-soak-new`, `-132649-arc-pass-new`, `-135759-arc-dev-new`,
`20261219-204834-245-dev-new`, `-170151-239-new`, `20261220-153034-232-dev-new`: 3442 stored actions (2544 checks).
Both builds refuse the same 7, all on the soak run, played before #247 (the dead Pip's acts and the unrevealed
Kaelen, as #247 reported, and Fenn grabbing Silas the Mute); new refuses nothing more. 63 stored checks name someone absent
(61 on the soak run) and all still roll. Fight orders (`fight-orders-rescore`, 10 saved runs; 3 of the 252 runs do not
parse on either build): identical on both builds.

Known limits (not fixed; narrow only if a run shows them):

- The rule reads the whole line, not the acting member's part: on "Fenn trips Orrin while Ysolde searches the quay",
  Ysolde's search is refused too.
- A hostile verb on a thing tied to someone absent without a possessive is refused: "kicks in the door Orrin bolted"
  (the name is three words on). No saved page has one (section 4); a possessive ("Orrin's door") passes.
- A visible person shoved by a check in place of an attack (#247's "smashes her shield into Dagny Holt") is not
  touched: the check goes ahead, as the words name someone here.
