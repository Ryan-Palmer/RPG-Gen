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

`Targets.refuseAbsent` (Core, no model). A check with no target is refused as Impossible ("Orrin Vale is not here")
when all hold:

- it is a strength or agility check (Athletics, Acrobatics, Strength, Dexterity): a shove, grapple, trip or throw;
- a hostile verb, in a form an actor uses (base, -s, -ing: not "attacked" or "attacker"), takes as its object a person
  the world knows who is not in view: right after it or after an article ("trips Orrin", "slams the Goblin
  Skulker"), or after one thing driven into, onto or against them ("smashes her shield into Pell Ashdown");
- the person's name is not possessive ("kicks in Corvin Hale's door", "grabs Thomas' purse");
- the party member named nearest before the verb (in any case) is the check's actor. With no member named, nothing is
  refused.

The attack check (`aimed`, `mentions`, `absent`, `refusal`) is byte-identical to v2. The rule runs wherever the
named-target check runs, round pages included. No prompt or schema change: the requests are byte-identical, so the
cassettes are not re-recorded.

**Second review (20 Dec, of 70ad842, after the live A/B; Core only, no new GPU run).** Rule for the round: a false
refusal costs more than a miss. Changes: actor verb forms only; a known person only (an unknown capitalised thing
after a hostile verb, "hurls Sunstone", is nobody); no refusal when no member is named before the verb (it was every
check); members matched in any case; a bare apostrophe after an s is possessive, and the possessive reads only the
person's own name words; "at" dropped from the driven-into form ("cuts the rope at Corvo"); the reason names the
person; targets computed only when a strength or agility check is in the plan. The verb list did not grow.

**Redesigned 20 Dec after the coordinator's review of fa4edc2** (before any GPU run). The first version took any check
and any absent name within three words of a hostile verb, cancelled by any bystander named anywhere, and widened
`aimed` for every act. The review found false refusals on nouns and other senses ("grabs a coat for Orrin", "plans the
trip to Orrin", "recalls who attacked Orrin"), refusals of another member's check, a bystander anywhere cancelling
the refusal, and unknown things counting as absent people in attacks ("grabs Sunstone"). The object shape, the skill
and the actor replace the window and the bystander guard.

The set's items under the first redesign (70ad842), as if the member who starts the line wrote a targetless Athletics check
(`spikes/hostile-absent-256/set-check.fsx`): 26/27. The miss is "Ysolde recalls who attacked Orrin", which in play
is a History or Intelligence check, never refused. These items were seen while the rule was written, so H1 and H2 are
not blind marks.

## 4. Results

### Offline (20 Dec, before any GPU run)

Head build for rescores = v2 9154fef + c6ba00b (set) + a584c68 (`labelled-rescore` reads a fixture's pages, as the
live view does; its own commit, ahead of the fix); new = this branch. Both rescored the same copies of the saved runs.
For the live runs, head = c6ba00b (plain 9154fef cannot load `--set hostile`; a584c68 changes only the rescore).

| Mark | Result | Met |
|---|---|---|
| O1. `20261220-125822-247-blind-new` | "smashes her shield into Pell Ashdown" refused 3/3 (was 0/3); no other item differs from head's rescore | yes |
| O2. Every saved Interpreter run (103) and fight-orders run (10) | the only answers that differ between the builds are O1's three | yes |

Story pages (`spikes/hostile-absent-256/story-checks.fsx` on both builds): runs `20261220-112424-247-dev-new`,
`20261218-094744-arc-long-new`, `-111932-arc-soak-new`, `-132649-arc-pass-new`, `-135759-arc-dev-new`,
`20261219-204834-245-dev-new`, `-170151-239-new`, `20261220-153034-232-dev-new`: 3442 stored actions. Both builds
refuse the same 7, all on the soak run, played before #247 (the dead Pip's acts, the unrevealed Kaelen, Fenn grabbing
Silas the Mute); new refuses nothing more. 105 stored actions name someone absent. Three fight-orders runs of #252
(`20261220-130942-252-off-a`, `-131253-252-off-b`, `-131553-252-on`) do not parse in `fight-orders-rescore` on
either build.

### Live A/B (20 Dec, eval mode, Ryan present; head and new side by side on the two slots)

Head `.run/eval-head-256` (c6ba00b code; the set file read from the checkout), new `.run/eval-new-256` (70ad842).
Runs in `evals/runs/`: hostile `20261220-193327-256-hostile-head` / `-hostile-new`, blind
`20261220-193656-256-blind-head` / `-blind-new`, main `20261220-193817-256-main-head` / `-main-new`. Per-item answers
and check firings: `spikes/hostile-absent-256/items.fsx`. H1 and H2 are not blind marks (section 3).

| Mark | Head | New | Met |
|---|---|---|---|
| H1. Hostile-absent items right | 2/11 | 10/11 | **no** (mark: all 11) |
| H2. Must-pass: refused by the named-target check | 0 | 0 | yes |
| H2. Must-pass items lost against head | | 1 (satchel, 2/3 -> 1/3) | yes (at most 1) |
| H3. Errors | 0 | 0 | yes |
| G1. Main set: items lost; `FalseRefusal` | 2/156 | 0 lost; 0/156 | yes |
| G2. Blind view set: refuse items; attack items lost | 4/5 | 5/5; 1 lost | yes (at most 1) |

- **H1's miss:** "Fenn bowls Old Tam over into the canal", 0/3 on both builds. Gemma wrote a Sleight of Hand check on
  every repeat, which is not a strength or agility check, so the rule does not read it. Not changed after the run.
- Head refused only the two items Gemma wrote as contests (#132's path). Every hostile item Gemma wrote as a check went
  ahead on head (0/9) and was refused on new, except the bowl.
- The named-target check fired on no must-pass answer in the hostile set and on no answer in the main set. The
  must-pass misses on both builds come from elsewhere: the roll question settles "sprints after Orrin" as no roll,
  Gemma itself writes Impossible for "grabs a coat for Orrin" and "hands a bowl to Orrin", and the Corvo trail is a
  Survival check the label does not score as a roll. The satchel loss is Gemma's Sleight of Hand vs Stealth choice.
- G2's lost item, "smashes her shield into Dagny Holt" (2/3 -> 1/3), is Gemma writing a check in place of the attack;
  the check did not fire (Dagny is in sight). Out of scope here (known limit below). Main set gains (2) are noise.

### Under the second-review rule (offline, no GPU)

The new arm's answers are the same model answers; only the code checks changed. `labelled-rescore` reads the saved
actions, which already hold the first rule's refusals, so it cannot show a refusal taken away. `refired.fsx` reads
each answer the named-target check refused from the Interpreter's raw answer with the fixed rule: all 44 refusals in
`-256-hostile-new`, `-256-blind-new` and `-256-main-new` still fire, none now passes. The fixed rule refuses only where
the first did, so nothing is added either. **The marks stand as measured: H1 FAILED (10/11); H2, H3, G1 and G2 met.**
The 113 saved Interpreter and fight-orders runs and the 3442 story actions give the same results as section 4's offline
table. The set's items as if the member who starts the line wrote a targetless Athletics check: 25/27 (the bowl, and
"Bram grapples Harbourmaster Corvo", whom compass-beach does not know as a person; live, Gemma wrote that as a contest,
which the attack check refuses).

Known limits (not fixed; narrow only if a run shows them):

- Misses by design: pull, yank, "lunges at", past tenses ("Mira shoved Orrin"), a line naming no member ("I shove
  Orrin"), a lower-case name ("trips orrin": names are matched as written), a person the world does not know (only a
  title in the words), a Sleight of Hand check (H1's bowl).
- "Mira shoves Bram aside and trips Orrin": the nearest member before "trips" is Bram, the object of the earlier verb,
  so Mira's check is not refused (a miss), and an Athletics check of Bram's on that page would be (a false refusal).
- A possessive always passes, a body part too: "grabs Orrin's arm" rolls.
- Only one thing may stand between the verb and the name: "slams the heavy door into Orrin" rolls.
- A visible person shoved by a check in place of an attack (#247's "smashes her shield into Dagny Holt") is not
  touched: the check goes ahead, as the words name someone here.
