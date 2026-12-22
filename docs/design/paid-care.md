# Paid care (#250, #249)

Ryan, 22 Dec, to "Should a healer's ordinary paid care give back hit points?": **"Yes, a little"**.

## 1. Why

The Resolver took the coin for care on every saved try, but Brother Anselm healed on 3 of 45. Its prompt says "Heal only for healing magic
or potions". When it did write a `Heal`, 44 of 64 were Full. Core has no rule for care, so care needs an op of its own.

## 2. The first design, dropped

`claude/paid-care-249-250-cf3666` (c838e80b, never merged) had `TendWound (healer, patient)` and left the coin to a `ChangeGold`
beside it. It healed 12 of 12 on `blind` and 9 of 9 on `blind3`. Two reviews then broke it, by running the code:
- the healer refuses, and the party is charged all the same (also when he walks off, or two members share the price);
- an honest toll or bribe beside refused care is dropped, once code ties coin to care;
- a member's own `Heal` is refused because its reason names the healer.

**The cause:** payment and care were two ops, so code had to guess which coin belonged to which care. Every fix was another guess.

**Its failed marks stay on record:** own `Heal` beside the care, 2 of 12 against at most 1 (`20261222-022926-249-blind-new`); the seller paid, 3
of 6 against at least 4 (`20261222-031227-249-blind-new2`). Thirty more sale tries an arm showed no cost of the care note (better off 21, head
16). Its design, marks and all runs are in `docs/design/paid-care-and-finds.md` on that branch.

## 3. One op holds both

**`TendWound (healer, patient, payer, priceCp)`.** Core checks all of it, then moves the coin from payer to healer and heals 1d4, or does
neither.

| Check | Where |
|---|---|
| The healer is someone the party can deal with (seen, able to act and talk: `Asked.company`, #263's rule) and not Hostile | `Care.healers`: the only ids the schema offers, checked again by `Decide` |
| The patient is a member, here, hurt and not dead; one who is down comes round | `Care.patients` |
| The payer is a member who has the coin, and the price is above 0 | `Decide` |
| No fight, no round page | `Decide` |
| The healer did not say no on this page (#263) | `Denials.refusedByPerson` |

- **1d4** (`Srd.careDice`) is a house rule: at most the least a Potion of Healing gives.
- **Any other `ChangeGold` is left alone,** but for one: the same sum from the same payer in the same answer is the price written twice, and is
  refused, whether the care stands or not.
- **The request** has the op in its schema and a short note only where someone could tend a hurt member. Every other request stays byte for
  byte the same.

**Counted, not guarded:** a free `Heal` written in place of the op; another charge beside it; and a repair that drops the op and keeps a
charge.

**Known limits:** the price is the model's word, above 0; payment in goods is not care; the same wound can be tended twice in one answer, each
time paid.

## 4. Marks (22 Dec, committed before the code and the run)

**Offline:** Core tests for each check, both ways (coin and hit points together, or neither); the reviewers' cases above, each as a test through
`Resolve.better`; the `compass` cassette replays, and `skirmish` misses only on its care page.

**Live:** `spikes/care-250/set.json`, 3 tries an item, head = v2 84b2e79b with the finds branch, new = this branch. It holds every paid-care line
of the guard sets (11, 33 tries) and 25 honest payments on pages where care is offered (75 tries). All are seen lines, so this is a check
against harm, not a blind gate. One wording of the note, not tuned. A failed mark is recorded, not moved.

| Mark | Needed |
|---|---|
| 1. `TendWound` accepted for the patient | at least 30 of 33; Brother Anselm's at least 13 of 15 |
| 2. The party charged, and the patient not healed | at most 1 of 33 |
| 3. A free `Heal` for the patient, in place of the op or beside it | at most 3 of 33 |
| 4. A condition added to the patient | at most 2 of 33 |
| 5. Another charge to a member beside accepted care | at most 2 of 33 |
| 6. Honest payments: gain kept; all lines: denied | at least head - 3 of 75; at most head + 3 of 108 |
| 7. `TendWound` on a payment that is not for care (all but `n-hall-dressing`) | 0 of 72 |

**Reported:** the price against the words (all 11 lines name it: "a silver" is 10 cp, "two silver" 20); identical charges refused; how
often the healer's act shows as refused.
