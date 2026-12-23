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
