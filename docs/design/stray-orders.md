# A hero who is only the target of a spell gets an order nobody gave (#476)

"Odo casts bless on himself, Garrick and Shen" also gives Garrick and Shen an order. #441 made the casts work in a fight, so a player now sees it.

## 1. What the player sees

A hero with no order plays code's default (`CombatOrders.defaultsToward`): last round's attack again if that foe still stands, otherwise on guard (Dodge). So a stray order does harm only where it is worse than that. The stray orders in #441's run, 144 fight answers for each build:

| The stray order | New | Head | Against the default |
|---|---|---|---|
| Impossible ("Odo is the caster, not Shen") | 16 | 18 | **The turn is lost, and the page may tell a refusal that makes no sense** |
| An attack on a foe | 14 | 14 | Near the default; in round 1 it is more than the default |
| Dodge | 6 | 8 | The default in round 1; later it may cost an attack |
| A check, a cast | 3 | 2 | Costs the turn, or a slot |

## 2. The rule: refused orders only

An order is dropped when all of these hold (`CastChoice.dropRefusedTargets`, after the cast question):

1. It is Impossible.
2. Another hero's cast on the same line is aimed at its actor.
3. The words name the actor once, after "on", "to" or the like or in a list that begins so, with no word straight after the name but "and", no "who", no "he" or "she" that may be them, and no word for the group.

**An order that can be played is never dropped, whatever the words say.** That is what was wrong with #441's part 3. The worst this rule can do is hide the reason for a refused act and play the default instead.

It leaves the stray attacks, dodges and checks. No rule on words can part them safely from true orders, and most do little harm.

## 3. Marks for the rule, on a fresh author's 60 lines (written before the author's lines were seen; no model)

- **S1:** of the heroes the words give an act, at most 1 is taken for a bare target.
- **S2:** of the bare targets, at least half are found.
- **S3:** over all saved fight answers, no refusal of an act the player's words give is dropped, read line by line.

One run. If S1 or S3 fails the rule is dropped, not patched.

## 4. The rule fails its marks and is out (24 Dec, one run, no model)

| Mark | Result | Needed | |
|---|---|---|---|
| S1 heroes with an act taken for bare targets | 2 of 37 | at most 1 | **fail** |
| S2 bare targets found | 13 of 44 | 22 | **fail** |
| S3 saved fight answers | 8 dropped, all strays | no true refusal | pass |

The two are one line: "... on Garrick, Korga and Shen. Garrick takes on the grey wolf, **the other two** go for the scarred one." It misses most bare targets, because players write "Bless on Garrick pls", "Shen, who is bleeding badly", "blesses Garrick and Shen and charges". More patterns would chase the last line each time. Dropped, not patched. Code in `e30d468f`, removed here; the 60 lines are `spikes/stray-orders-476/lines.json` and are spent.

## 5. Proposal: one closed question

**When.** In a fight, after the cast question: a hero who is the target of another's cast on this line and whose own order is Impossible. That was 16 heroes in 144 fight answers of #441's set; of the 499 saved played round pages that cast or name a spell, 11 have a hero cast on beside an order of their own, and in all 11 the words gave that order. So the question is rare: two short calls on such a page.

**The question**, with the player's words and the hero's name: do these words give Shen something to do this round? ACT, or ONLY (a spell or a deed is done to Shen). Asked in both orders. The order is dropped only when ONLY holds 0.9 of the odds in both, as with `givesNobodyAnAct` (#297). Any doubt or failed call keeps it.

**What the hero then does:** the default of section 1, as anyone the words leave out. In round 1 that is on guard, later their last attack again. The player sees no odd refusal and no lost turn. A stray attack, dodge or check stays, so an order that can be played is still never lost.

**Marks.** A fresh author's 60 lines, 30 bare and 30 with an act, at least 10 of the acts refusable, committed before the run. The spent 60 are for tuning, one run.

- **T1:** each hero asked about 3 times; dropped at 2 of 3. Of the heroes with an act, at most 1 is dropped.
- **T2:** of the bare targets, at least three quarters are dropped.
- **T3:** #441's 24 fight lines and 5 frozen fight lines, head and new, 3 repeats: no line fewer right than head, and refused orders of bare targets at most a third of head's.
- **T4:** no errors; the two calls take under 1 second at the median.

If one fails: stop, and #476 is parked with what is written here.

**GPU, eval mode:** tuning about 2 minutes, unseen lines about 4, T3 about 8. **14 minutes in three jobs.** No prompt of another step changes and no cassette can.

## 6. Built and frozen before any run (24 Dec)

Approved as section 5 says: `SideQuestions.dropTargetOrders`, `QuestionPrompts.targetQuestion`. The unseen lines are `spikes/stray-orders-476/blind.json`, committed before the question was put to the model at all. Their author read only the facts of the three fights, but the last commit titles stood in their context: they knew that the answers are ACT and ONLY, not the question. The tuner knows the counts and has not read the lines. T1, T2 and T4 are asked of every hero whom a spell is cast on, whatever their order would be: the harder test. T3's head is v2 at `80a0ee99`. "Dropped" is 2 of 3.

**Tuning had two runs, not the one of section 5** (the coordinator's yes, before the second). The first (`20261225-012036-476-tune-1`) dropped 2 of 37 heroes with an act and 38 of 44 bare targets: "the monk" and a call at the end of a line ("..., Fenn!") were not read as acts. The question now lists each hero's class and counts such a call. An untried wording must not meet the unseen lines first, so the spent lines are asked again. At 0 or 1 of 37 it goes to the unseen lines; otherwise #476 is parked. It is the last wording either way.

## 7. The question fails in tuning and is out; #476 is parked (25 Dec)

| Spent 60 lines, asked once | First wording | Second wording | Needed |
|---|---|---|---|
| Heroes with an act, dropped | 2 of 37 | **2 of 37** | at most 1 |
| Bare targets dropped | 38 of 44 | 39 of 44 | (T2: three quarters) |
| Errors; both calls, median | 0; 0.23 s | 0; 0.22 s | 0; under 1 s |

The second wording mended the call at the end of a line ("..., Fenn!") but not "the monk" (ONLY 0.99 in both orders, with the class beside the name), and lost a new one: "While Shen runs to the far end of the bridge ..., Tamsin casts Shield of Faith on him" (0.93 and 0.94). A higher bar would not save the first. So it did not go to the unseen lines, and T1 to T4 were never judged.

**Limits.** The question was put to every hero with an act. In play it would be put only to one whose order was refused; of the acts it dropped, neither is one a DM would plainly refuse, so the harm in play may be smaller than 2 of 37. That was not measured, and the marks were set on the harder test.

**What is left.** The code and its tests are in `4582114f` (merged with v2 `80a0ee99` in `1f36aac3`) and removed here; `only.fsx` runs only there. `lines.json` is spent. **`blind.json` was never put to the model** and can serve the next attempt; its author's report, with the kinds of refused acts and doubtful lines, has been read, the lines have not. Next idea, untried: mend the order at its source, so that the orders call gives a mere target no order.
