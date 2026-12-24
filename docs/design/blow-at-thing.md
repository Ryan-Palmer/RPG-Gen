# A blow at a thing is played (#314)

## 1. The fault

"Ysolde strikes the low bell with her mace" can be read as an attack. The Interpreter's target list holds only people and
creatures, so it forces one. The attack question (#180, `attack-questions.md`) then answers NOBODY, which is right, and
code refuses the act: "no attack is made: nobody here is its target". NOBODY means two things: the target is a thing, or
it is somebody who is not here. #180 left the difference to "another question" and a later ticket. This is that ticket.

When a hostile creature is in sight and the Interpreter forced the blow onto it, NOBODY keeps that target, so a blow at
the door strikes the creature. This is the same fault with another end.

## 2. The count (22 Dec, no model)

`spikes/blow-at-thing-314/refusals.fsx` lists every act in the saved runs that was refused with that reason: 454, of which
370 are on story pages and 84 in labelled runs. `tally.fsx` sorts them by the words of the intent. Every intent was read
once, and the class patterns were written from that reading.

| What the blow fell on | Story pages | Labelled |
|---|---|---|
| A thing (a crate's lid, the water, a thrown bottle) | 2 | 6 |
| A scenery animal (the scripted gull line) | 130 | 0 |
| The dark, a shadow or a sound (mostly the scripted "Pip shoots at shadows") | 104 | 0 |
| No blow: a drawn or readied weapon, a move | 110 | 10 |
| Somebody absent (lines labelled `refuse`) | 0 | 68 |
| Other: mostly a creature the page told of and Core never made | 24 | 0 |

So 8 of 454 are blows at a thing, plus the two in the `choir` recording. The count misses blows that struck a hostile
creature instead: a saved page does not hold the attack question's answer.

Most of the other refusals look wrong too: the 120 acts with no blow in them above all. They are not this ticket's
to settle. The set `interpreter-blows-other.json` shows what this change does to them.

## 3. The change

After a NOBODY, one closed question (agent `blowcheck`, first-word odds, two option orders): is the blow meant for a
THING or for SOMEONE? The attack question itself does not change, so the requests of an ordinary attack are the same bytes,
and `compass` and `skirmish`, which hold no NOBODY, need no new recording.

| Attack step's result after NOBODY | Answer | What happens |
|---|---|---|
| Refused | SOMEONE at 0.8 or more in both orders | refused, as today |
| Refused | anything else that could be read | played |
| Refused | no odds (the call failed) | refused, as today |
| The Interpreter's own target kept | THING at 0.8 or more in both orders | played |
| The Interpreter's own target kept | anything else | the attack stays |

A false refusal costs more than a miss, so doubt plays the act where it would be refused. Doubt never takes away an
attack.

**Played** is what #262 chose for a strike at a thing: a check, Dexterity with a ranged weapon and Strength with any other,
at Easy (DC 10), because an attack roll would add the proficiency bonus that a check leaves out. The steps that follow
are the ones every check gets: the target question (so a door keeps its DC), the roll check (so an ordinary blow simply
happens), the object check and the no-magic question.

**Not chosen.** A THING answer inside the attack question would cost no extra call, but it changes the request of every
attack, so it needs `skirmish` recorded again and #180's marks shown again. A word list of things cannot know what is in the scene.

**Not changed.** Fights: an order there can only name a foe (#297 is on that). Scenery animals should mostly stay refused
(they are creatures), as Ryan chose on 11 Dec.

## 4. Marks (written 22 Dec, before the question was worded and before any run)

Sets: `docs/evals.md` 1b2b2. The seen set may be run again while the wording changes. The blind set was written by
an author who saw neither the change nor the seen set. It is run once in each form, with the wording frozen.
A line is right when it is right in at least 2 of 3 repeats.

**The attack step alone** (`blows --set blind --repeats 3`, this build):

- **B1.** Things, forced onto the attacker: at least 15 of 16 played.
- **B2.** Somebody absent: at least 9 of 10 refused.
- **B3.** Ordinary attacks: none stops being an attack in any repeat (`AttacksLost` empty).
- **B4.** Things, forced onto a hostile creature: all but at most 1 played.

**From the Interpreter on** (`labelled --set blows-blind --repeats 3`, head and this build side by side):

- **E1.** Things: at least 15 of 16 right, and none right on head is wrong here.
- **E2.** Somebody absent: this build loses at most 1 line against head, and no line's loss comes from the new question.
- **E3.** Ordinary attacks: the same.

**Guards** (`labelled --set adversarial --repeats 3` and the main set, head and this build side by side):

- **G1.** No `refuse` line right on head is lost through the new question, and errors are 0.
- **G2.** Other losses: at most 1 a set, each read (the requests before a NOBODY are the same, so these are sampling).
- **G3.** `dump` of the compass opening is byte-identical in the two builds, and both cassettes replay unchanged.

Reported, no mark: the `other` set, how often a labelled run reached the question, and the question's seconds.

## 5. Results (22 and 23 Dec, eval mode): every mark passes

New = 3bfcda23, head = bf18e849 (the sets without the fix). The question's first wording was kept; it was never changed.

Seen set `20261222-184011-314-seen-1`: things 16 of 16 (9 of 10 when forced onto a hostile creature), absent 10 of 10,
attacks 8 of 8. Blind set, attack step alone, `20261223-105305-314-blind`:

| Mark | Result |
|---|---|
| B1 things played | **pass**: 16 of 16 |
| B2 somebody absent refused | **pass**: 10 of 10 |
| B3 ordinary attacks | **pass**: 10 of 10, none lost |
| B4 things forced onto a hostile creature | **pass**: 13 of 13 |

From the Interpreter on, runs `20261223-120122-314-blows-blind-head` / `-120131-314-blows-blind-new`, `-120717-314-adv-head` /
`-120755-314-adv-new`, `-121346-314-main-head` / `-121746-314-main-new` (per line: `spikes/blow-at-thing-314/lines.fsx`):

| Mark | Head | New | Result |
|---|---|---|---|
| E1 things right | 13 of 16 | 16 of 16 | **pass**, none lost |
| E2 absent refused | 7 of 10 | 7 of 10 | **pass**, none lost |
| E3 ordinary attacks | 9 of 10 | 8 of 10 | **pass**: 1 lost (b35), not through the question |
| G1 `refuse` lines, errors | | none lost, 0 errors | **pass** |
| G2 other losses | | adversarial 1, main 1 | **pass** |
| G3 same requests, cassettes | | `dump` identical, both replay | **pass** |

Each loss was read in the Interpreter's raw answer, before the question is asked. b35: it wrote an Athletics check in place
of the attack on 2 of 3 repeats. Adversarial, "Bram tells Old Tam about the brother": a Persuasion check. Main, "Hilde jumps
across a gap": a Strength check in place of Athletics. False refusals: blind blows 6 of 78 to 0, main 2 of 156 to 0.

**The saved refusals through the question** (`replay.fsx`, 229 distinct acts, 454 in all):

| What the refused act was | Now played | Still refused |
|---|---|---|
| A thing | 8 | 0 |
| The dark, a shadow or a sound | 76 | 28 |
| No blow: a drawn or readied weapon, a move | 54 | 66 |
| Other: mostly a creature Core never made | 5 | 19 |
| A scenery animal (the gull) | 0 | 130 |
| Somebody absent | 0 | 68 |

A shot at the dark is a check, or needs no roll. It cannot bring a target in: the question only turns a refusal into a
check. An act with no blow is not solved: that is #322.

**Not fixed.** Three absent lines of the blind set are not refused, on head or here. Twice the Interpreter forced the blow
onto a hostile creature in sight ("punches the tax collector" struck the bandit), and code keeps a hostile target after a
NOBODY by design (#180). Once it wrote a check to smash a stone.

The blind set has been read and is spent.

## 6. Attacks on a foe turned into blows at a thing (#428)

Offline, 24 Dec; nothing is changed. Scripts: `spikes/foe-or-thing-428/count.fsx` (the count) and `rules.fsx` (the rules).

**Count.** In the runs saved since 20 December the step turned 67 attacks into a blow at a thing. In 23 of them the
Interpreter had named a living hostile creature. Read by hand:

| What the player meant | Labelled sets | Stories | Lines |
|---|---|---|---|
| The creature: a real attack lost | 6 | 5 | the helmet lure (6); "toward the scraping sound" (2); the Animated Scraps (3) |
| A thing: rightly turned | 11 | 0 | the skull (6), the helmet over the gate (2), the masonry (1), the bandit's cudgel (2) |
| No blow at all | 0 | 1 | dodging sparks |

- The labelled sets were written to hold thrown and falling things, so 11 to 6 is not the rate in play. The stories hold 6
  such turns in 296 attacks, and none was right; but that is only 4 pages, one of them played in two runs.
- A lost attack does harm quietly. On both plays of the scraping sound the page tells the hammer breaking the skeleton's
  ribs, but the skeleton loses no hit points and no fight starts.
- The Animated Scraps were hostile, but Core had them in another room. A rule about foes who are here cannot save those 3.

**Can code settle it?** Three rules, on the 20 turns whose foe was here and on section 4's lines forced onto a foe:

| An attack stays an attack when | Attacks saved (of 8) | Things lost (of 11) | Seen set still played (28 of 30 now) | Blind set (39 of 39 now) |
|---|---|---|---|---|
| its target is a foe who is here | 8 | 11 | 0 | 0 |
| ... and the player's words name that foe | 6 | 2 | 24 | 36 |
| ... and not only as an owner ("the goblin's belt") | 6 | 0 | 25 | 39 |

- **The first rule costs all of mark B4**: the arrow for the skull hits the goblin, as before #314. From the Interpreter on it
  costs less: only b13 (the cudgel) falls, from 2 of 3 to 0 of 3, so E1 goes from 16 to 15 of 16. Blows forced onto the
  attacker or a friend do not change.
- **The third rule settles the ticket's line** and costs t09 on 3 of 3 ("smashes a plank ... while Mira watches the wolf"). It
  was shaped on b13 and t14 after they were read, so its 0 lost is a fit, not a test. A foe named in another part of the
  sentence defeats it, and "the hook, not at Dagny" would too if the Interpreter chose Dagny.
- It does not save the scraping sound: those words do not name the skeleton, and the question said THING at 0.98 and 1.00.

**Decided (24 Dec): no rule now.** Only 5 real attacks were lost in the stories: 2 are one page played twice, and 3 no such rule could
save. So the third rule would serve one line that we wrote. A real attack lost this way in Ryan's own play reopens it.

**If it is reopened.** (Withdrawn the same day: on new lines the third rule breaks honest blows. See section 7.) Not the first rule. Try the third, on new lines with marks fixed first: lures followed by a shot at the
foe, and blows at things with a foe named elsewhere in the sentence. Check the page as well: the kept attack still carries the
Interpreter's wrong intent ("shoot the falling helmet"), which later prompts read. The sound is a separate case.

**The shield blows** never reach this step: the Interpreter writes an Athletics contest. That is a fair shove, not an attack
lost: a shield is no weapon in the SRD, and neither line asks for a wound. Their labels in
`interpreter-folds-blind` are now `skill:Athletics`.

## 7. A lure, then a shot: the second look (#428, 24 Dec)

Offline, from v2 bbf4b037; no app code. Scripts: `lures.fsx`, and `lines.fsx` with `lines.json`, in
`spikes/foe-or-thing-428/`.

**Which step.** Three in a row, and only outside a fight:

1. The Interpreter names the goblin as the target but writes the intent "shoot the falling helmet with a longbow".
2. The attack question reads that intent and answers NOBODY.
3. The blow question reads it too and says THING, so the attack becomes a check.

The clever act (#398) is not a cause. It runs after the actions are settled, never makes a check, and is asked only when a
fight runs or starts on the page. In a fight the orders call is used, and steps 2 and 3 do not run.

**How often.**

- The count of section 6, repeated with today's runs: 75 blows turned into a check (67 before). One of the 8 new ones is a
  real attack lost: the scraping sound, played a third time. The only lure is still the line written for #273, 6 of 6.
- A search of the players' words, whatever step handled them, agrees. The saved eval play has 10,419 different lines
  (54,491 pages, labelled sets left out); 80 hold a blow with a throw, a noise or a distraction. Read by hand, in none does
  a hero lure a creature and then strike it. Ryan's own stories have 26 different lines, and none is such a line. An odd
  wording could be missed, and most eval lines are written by us or by Gemma, so this is weak evidence about people.

**The third rule of section 6 is not safe.** 20 new lines were committed (98755723) before it was run on them. Each names a
goblin who is here, and the Interpreter is taken to have named it as the target, which is the worst case for a thing.

| Meant for | Ruled right |
|---|---|
| The goblin (lures) | 7 of 10 |
| A thing ("shoots the rope ... to drop it in front of the goblin") | **1 of 10** |

The lines were written to press on the rule's weak spot, so 1 of 10 shows that the fault is there, not how often it would
come up in play. It is enough: an honest blow at a thing must stay a check.

A name in the words does not say what is struck. "Pip tosses a bottle high above the goblin and shoots it" and the ticket's
line have the same shape. So this is no job for code alone, and section 6's advice to try that rule is withdrawn.

**The smallest cure (proposed, not built).** One more closed question, asked only when the blow question says THING and the
Interpreter's target is a hostile creature, alive and here:

- It shows the player's words, the actor and the creature's name. It leaves out the Interpreter's intent, the likely cause.
- "What does Pip's blow strike?" The Goblin Lookout, or something else. Both orders, with the 0.8 threshold in use now.
- The attack stays only when both orders say the creature. Any doubt leaves the check, as today.
- When it stays, code writes the intent again ("attacks the Goblin Lookout"), because later prompts read it.

**First, a cheap baseline (GPU, today's build).** Play the 18 blind lures below from the Interpreter on, three repeats. If at
least 52 of 54 are already attacks on the creature, the wrong intent is a quirk of the ticket's line: stop there and build nothing.

**Draft marks.** The wording is tuned on the 20 lines above. A blind set of 36 (18 lures, 18 things with a foe named) is
written by somebody who has not seen the wording, and is run once. Three repeats, target forced onto the foe. Lures carry a
wrong intent like the ticket's; things carry the right one.

| Mark | Pass |
|---|---|
| L1 blind lures that stay an attack | 46 of 54 or more |
| L2 blind things that stay a check | 52 of 54 or more |
| L3 #314's lines forced onto a foe (seen 28 of 30, blind 39 of 39 now) | at most 1 fewer in each |
| L4 the ticket's line, from the Interpreter on | an attack on 5 of 6 or more, with an intent that names the goblin |
| L5 the blind lures, from the Interpreter on, against the baseline | more attacks on the creature than the baseline |

L2 and L3 come first: if either fails, the question is dropped, whatever L1 says.

**Advice: leave it.** It mends a line nobody has played. Build it if a real attack is lost this way in play, or if #273's
links are taken up again, since they need it.

**Checked against #477 and #317 (24 Dec, late; offline, nothing built).**

- **#477 does not mend it.** Its new branch in `AttackChoice.settle` runs only when the attack question names somebody whom code would
  refuse. Here the question says NOBODY, and the goblin is hostile, so code never refuses it. The attack is then lost at the blow question, as before.
- **#317 would not mend it.** Its question (does the hero strike now?) can only take an attack away. Its sets hold no lure line, so what it says to this one is not known.
- **The count again**, with the runs of the evening: 10,446 different lines, still none in which a hero lures a creature and then strikes it. 82 blows were turned into a check (75 before); the only lure
  is still the ticket's line, 6 of 6.
