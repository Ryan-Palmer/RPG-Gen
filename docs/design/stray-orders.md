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
