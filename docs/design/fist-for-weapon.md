# An armed hero strikes with a fist (#543)

27 December. Built; marks 1, 3 and 4 hold, mark 2 says nothing (see Result). Scripts and data: `spikes/fist-543/` (`list.fsx`, `rule.fsx`, `labels.tsv`, `fresh.tsv`).

## The count

93 round pages since 22 December where a hero's written weapon became none. Many replay the same saved line, so there are only 55 different lines (hero and line). One reader (this session) labelled them, not blind.

| What the player's line says of this hero | Pages | Lines | Hero holds the written weapon |
|---|---|---|---|
| A hand, foot or bite: right as it is | 25 | 7 | 18 |
| **A blow, nothing named: the fault** | **26** | 19 | **24** |
| A thing that is no weapon (a stone, a shield) | 7 | 2 | 2 |
| Another weapon, or one that is hurled | 3 | 3 | 2 |
| No blow at all (dodges, retreats, casts, guards) | 32 | 24 | 25 |

- **So about a quarter is this fault, not half.** The largest group is a blow that nobody wrote. That is the strike question's work (#509).
- **Where the strike question was asked:** 77 attacks with a held weapon, 7 lost it: 5 are the fault, 1 is a written punch, 1 a hurled bow, and none is a blow that nobody wrote. Small numbers, from 11 runs.
- **Four of the 93 never met the attack question.** They are later rounds, where `ownWeapon` (#518) decides. Two are written punches and two are no blow, so `ownWeapon` needs no change here.

## The odds: there are none

The attack question is one structured call, asked in one order. Its answer is not saved, and the traces are gone. So the odds "in both orders" cannot be counted. It is also not known which pages answered UNARMED and which IMPROVISED: both give no weapon.

## The cause

The question sees the Interpreter's sentence for the hero, but not the weapon that the Interpreter chose.

| The sentence | Weapon kept | Weapon lost |
|---|---|---|
| Names the weapon | 752 | 3 |
| Does not name it | 51 | 75 |

The prompt does not say what to answer when nothing is named. The same sentence ("Hilde lunges to intercept the Brute's descending strike") kept the hammer once and lost it twice.
(Since 22 December, pages outside a round included; a loose match on weapon words, `rule.fsx`.)

## A word list fails

Tried first, because it costs no call: UNARMED wins only if the words name a punch, a kick, a bite and so on. It is right on all 18 saved body blows. But another writer, who had not seen the list, wrote 40 new ones, and **it reads only 21 of 40**. It misses "boots the wolf", "socks the ruffian", "chomps", "cuffs". Each miss could turn a written punch into a sword blow.

## The rule

**UNARMED beats a weapon that the Interpreter wrote and the hero holds only when the player's words may tell of a blow with the body.** One closed question decides, in both orders:

> Does the player say that {hero} strikes with their own body?
> BODY: the words tell of a part of {hero}'s own body that strikes, kicks, bites, shoves or holds, by its name or by the verb
> OPEN: the words do not say what {hero} strikes with, or they name a weapon, whatever the others do

- OPEN at 0.8 or more in both orders: the Interpreter's weapon stands. Any doubt, or a failed call: UNARMED, as today. Both words are one token for Gemma, so the odds can be read.
- It is asked only after UNARMED against a held weapon: at most about 1 attack in 10, about 0.3 s.
- IMPROVISED, a weapon that is not held, and later rounds stay as they are. After NOBODY it is asked too when the act stays an attack (changed while building, before any run).
- It goes in `AttackChoice` and `askAttack`, beside `settle`. It touches no line of #535 (`ownWeapon`) or #509 (`settleStrike`).
- **Known cost:** if a blow that nobody wrote passes the strike question, it now lands with the weapon and not with a fist. The same for a blow with a stone, if the question answered UNARMED and not IMPROVISED (2 pages at most).

## Marks, before any run

**Tuning:** the labelled lines and the 80 fresh ones (40 body, 40 plain; I have read some of them). The wording may change here only.

**Gate:** 80 new lines of the same two kinds, by another writer, committed unread and run once. Each line runs through the Interpreter, the strike question, the attack question and the new one.

1. The question alone, on the 40 body lines: OPEN wins on at most 1.
2. The 40 plain lines, played: a fist on at most 2. If there would be fewer than 8 without the new question, the set is too easy and the mark says nothing.
3. The 40 body lines, played: the new question gives a weapon to at most 1.
4. Compass and skirmish replay with no new recording.

**GPU:** about 1 minute for tuning and 5 for the gate, from saved call times (Interpreter 2.7 s, attack question 0.5 s, a closed question 0.13 s), without start-up.

## Result

One wording, never changed. Build of `fists`: the commit before `e03db0dd5`, which froze the gate lines. About 5 GPU minutes in all.

**Tuning** (`20261227-174045-543-tune1`, the question alone): 47 of 47 body lines stay a fist; 56 of 59 plain lines are open.

**Gate** (`20261227-174344-543-gate`, run once; a second reader who did not know the kinds agreed on all 102 lines written, and the first 40 of each kind were taken):

| Mark | Result |
|---|---|
| 1. The question alone: OPEN wins on at most 1 of 40 body lines | **Holds: 0.** Six plain lines are not open, which leaves today's fist |
| 2. Plain lines played: at most 2 fists of 40 | **Says nothing.** 2 fists, but only 4 without the question, and 8 were needed: the set was too easy |
| 3. Body lines played: at most 1 gets a weapon from the question | **Holds: 0.** Only 17 of the 40 became an attack (most others are shoves and grapples, as contests or checks), and it was asked on 8 |
| 4. Compass and skirmish replay with no new recording | **Holds**; a test fails if skirmish ever asks it |

**Extra, planned after the gate, so no mark** (`saved.fsx`): the saved round blows that lost a held weapon, one of each act, put again through the strike, attack and fist questions. Their lines were seen in tuning.

| Label | Blows | Weapon given back | Weapon not taken this time | Fist | No blow (strike question) |
|---|---|---|---|---|---|
| Plain: the fault | 18 | 12 | 3 | 3 | 0 |
| Body | 12 | 0 | 0 | 12 | 0 |
| No blow written | 21 | 0 | 0 | 4 | 17 |
| A thing, or a hurled bow | 3 | 0 | 0 | 3 | 0 |

So 15 of 18 faults are cured, no written punch is lost, and the known cost was not seen.

**Not cured, and not from this change:** on 2 of the 17 gate body lines that became attacks (g15, g30) the attack question itself named the hero's weapon, so a written body blow is struck with it. The new question is asked only after UNARMED.

## Later rounds (#558, 27 December): two rules tried, parked, no code

**The fault:** "Hilde punches Cob in the face with her bare fist", in round 2, was a warhammer blow. The second hunt found 2 of 4 different punches in later rounds played with the weapon.

**Why:** in a later round one call, the orders call, picks the weapon as well. No attack question follows it, so there is no UNARMED, and the question above is never asked. `ownWeapon` leaves a weapon that the hero holds as it is. In the saved fault the order's own sentence said "with her bare fist", and its weapon was the hammer.

**How common such blows are** (`spikes/fist-later-558/count.fsx`, runs since 22 December): 1,839 later-round pages, 810 with a hero's blow with a held weapon; 477 different lines, and in 328 of them the player's words do not name that weapon.

**The rule:** in a later round the same question, word for word, is asked of every order of a hero to strike with a thing. BODY at 0.8 or more in both orders: the blow is made with the body. Any doubt, or no answer: the order stands. The second order is asked only when the first says BODY, so a plain blow costs one short call (about 0.13 s).

It goes the other way round than on the first page: there the question can only give a weapon back, here it can only take one away. So it cannot give a weapon to a written punch.

### Marks, before the run

One wording, #543's; nothing is tuned. `live.fsx`: at most 3 GPU minutes. The 40 fresh lines (`fresh.tsv`) are by another writer, for the scene of the seen fault, and I have not read them.

1. **Harm, fresh:** of 20 blows with a weapon or with nothing named, most with a misleading body part, at most 1 loses the weapon.
2. **Harm, saved:** of all different saved later-round blows, at most 3 lose the weapon where the player's words tell of no blow with the body. Two readers judge every one that loses it.
3. **Cure, fresh:** 20 body lines through the orders call: of those that become an attack, at most 2 are struck with a weapon.
4. **Cure, #543's 40 blind body lines, the question alone:** BODY is clear on at least 36.
5. **The two seen faults** become a fist.
6. Compass replays unchanged. **Skirmish needs a new recording:** its later rounds now ask the question.

### Result: marks 1 and 4 missed, so it is not ready to go in

One run, 2.6 GPU minutes (`answers.tsv`: ids and odds).

| Mark | Needed | Found | |
|---|---|---|---|
| 1. Harm, fresh: the question takes the weapon | at most 1 of 20 | **3** | **missed** |
| 2. Harm, saved | at most 3 of 511 | 0 | met |
| 3. Cure, fresh: a written body blow struck with a weapon | at most 2 | 1 of 11 attacks | met |
| 4. #543's blind body lines, BODY clear | at least 36 of 40 | **35** | **missed by one** |
| 5. The two seen faults | both | both | met |
| 6. Compass replays; skirmish needs a new recording | | | as said |

- **The three harms:** the hero elbows through brambles and then shoots; kicks a stone away and then hits with the hammer; leans a shoulder on the gate and then swings the hammer. The question reads any body part that moves, although it asks for one that strikes.
- **Mark 2 needed no readers:** only two saved blows lost the weapon, and both are the seen faults ("Cass punches Odrin", "Hilde punches Cob").
- **Of the 20 fresh body lines, 9 became no attack at all** in the orders call. All 11 attacks were first written with a weapon, and the question mended 10. So it is needed: without it no written body blow in this set was made with the body.
- Mark 4's misses leave the weapon, as today.

**A second rule, not built (no new wording):** ask only when the order's own sentence does not name its weapon. That sentence tells of this hero alone, and in both seen faults it says "with her bare fist" and "with her fists". In the saved orders it names the weapon in 377 of 477 (`intents.fsx`), so the question would also be asked about a fifth as often. Whether it stops the three harms is not known: the run did not save those sentences. It was thought of after the run, so it needs 40 new lines and marks 1 and 3 again: about 3 GPU minutes.

### The second rule, before its run (27 December, evening)

**Built:** `AttackChoice.mayBeBody`. The question is asked only of an order whose own sentence does not name the thing it strikes with. The wording and the 0.8 stay.

**Skirmish needs no new recording any more:** its later rounds never ask the question now, and a test fails if they do.

**The run** (`live-2.fsx`, once, at most 3 GPU minutes): 40 new lines (`fresh-2.tsv`) by another writer on another model, with the same brief, unread by me. All 40 go through the orders call, as in play. The marks are the old ones:

1. **Harm:** of the 20 blows with a weapon or with nothing named, at most 1 loses its weapon. If the orders call gives fewer than 15 of them a weapon, the mark says nothing.
3. **Cure:** of the 20 body lines that become an attack, at most 2 are struck with a weapon.

If one fails, #558 is parked and the code comes out. Mark 4 stays missed.

### Result of the second rule: mark 3 failed, #558 is parked

One run, 1.7 GPU minutes (`answers-2.tsv`: the order's weapon, the blow as played, whether it was asked).

| Mark | Needed | Found | |
|---|---|---|---|
| 1. Harm: weapon blows that lose the weapon | at most 1 of 20 | 0 of 19 attacks | met |
| 3. Cure: body blows struck with a weapon | at most 2 | **5 of 8 attacks** | **failed** |

- **Why:** on 4 of the 5 the orders call had already written the weapon into its own sentence. "pip punches cob" became "Pip strikes Cob Harrow with his shortsword", so the question was never asked. On the fifth ("uppercut the big lump") it was asked and in doubt.
- **The two rules fail in opposite ways.** Asked of every order, the question mends 10 of 11 punches but takes the weapon from 3 of 20 misleading blows. Asked only when the sentence names no weapon, it harms none and leaves 5 of 8.
- The other 12 body lines became contests, not attacks (9 of 20 in the first set became no attack either). A kick is then a try that does no harm by itself.
- **The code** of the first rule is in `8308912dc`, of the second in `91237e20f`; the scripts here need those builds.
- **What would reopen it:** a change where the weapon is picked. The orders call may leave the weapon out for an unarmed blow, but it seldom does: all 19 body blows of both sets came back with a weapon. The attack question of the first page has UNARMED as a word of its own. That is a change of prompt and schema, with both fight recordings made again.
