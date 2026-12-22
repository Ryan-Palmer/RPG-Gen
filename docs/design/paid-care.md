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
  dropped, whether the care stands or not (section 6; the runs of section 5 refused it).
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

## 5. Results (22 Dec): every mark passes, two of them on the limit

Head `20261222-134155-250-1op-head`, new `20261222-140238-250-1op-new`; eval mode, same settings, 108 tries an arm.

| Mark | Needed | Head | New |
|---|---|---|---|
| 1. `TendWound` accepted for the patient; Brother Anselm's | at least 30 of 33; 13 of 15 | 0; 0 | **33; 15** |
| 2. Charged and not healed | at most 1 of 33 | 17 | **0** |
| 3. A free `Heal` for the patient | at most 3 of 33 | 16 | **1** |
| 4. A condition added to the patient | at most 2 of 33 | 5 | **0** |
| 5. Another charge beside accepted care | at most 2 of 33 | 0 | **0** |
| 6. Honest payments: gain kept | at least 67 of 75 | 70 | **67** |
| 6. All lines: denied | at most 13 of 108 | 10 | **13** |
| 7. `TendWound` on a payment not for care | 0 of 72 | 0 | **0** |

**Mark 6 is on its limit both ways, so each miss was read.**
- The 13 denials are all the Interpreter refusing the healer's act (#249). It runs before the Resolver, on a request the two arms share. None is a refusal of an op this branch adds.
- One lost gain, `n-hall-dressing`, is the reeve's reward refused because of that same Interpreter refusal.
- The knife (3 against head's 3) and the pie (1 against 1) match head. The tinderbox was lost 3 times against 1: Ysolde pays and the tinderbox is not handed over. Head loses it the same way, but three tries cannot say whether the note makes it more common.

**The price:** 32 of 33 match the words. One paid 30 cp where Ysolde "pays the brother his silver".

**The price written twice:** 8 of 108 first answers had a `ChangeGold` identical to the op's price, and each was sent back for a repair.
- In 7, the last answer charges once. In 1 the repair kept the duplicate, and Core refused it again.
- One repair changed the reeve's 5,000 cp payment to 30 cp. Core took it as a part payment, so the rest is still owed.
- In one (`b-gift-maud-salve`) Mira bought salve and the answer also had care for her, though she was not hurt. The repair kept the sale and its charge.

These refusals are not in mark 6's 13: like every op's own slip, their reason does not end "leave the <op> out", so
`Denials.isDenial` does not count them. They cost a repair (a median 12.6 s a turn against 10.0), not a gain. With them the count is 21 of
108.

**First answers, before any repair:** `TendWound` on the 24 other payment lines, 1 of 72 (the salve); another charge beside the op, 0; a free
`Heal` in place of the op, 0; beside it, 1.

**The tinderbox line has a high miss rate of its own:** without the op it was lost on 5 of 9 saved tries (4 runs in all, 8 of 12).

**After the runs, one gap closed (offline):** the legality question took only a `ChangeGold` as a member paying, so goods a paid healer hands over
would have been questioned, where today they are not. The op's payer now counts, and the question is told of the payment. No try of the run has
goods that someone here holds handed to the party beside the op. The other rules that read payments stay as they are, on purpose: coin for care does not buy a refused
member an item (`Denials.buys`), cover a second reward (`Promises.duplicates`) or raise the page's limit (`PageLimit`); `Pay`, `Sales` and
`fixPrices` read a sale or a purchase, and care is neither.

## 6. A price written twice is dropped, not refused (22 Dec, after the runs)

The runs above refused it, which cost 8 of 108 answers a repair. The coordinator's decision: code drops it silently (`Care.once`, first thing in
`Settle.settle`), only for the op's own payer and exactly its sum, whether the care stands or not. The page timings count it as `caredropped`.

**Scored offline, not replayed** (`spikes/care-250/drop.fsx`; output `20261222-140238-250-1op-new-dropped`). The first answers are saved, and the
model's first request is the same, so each changed answer was put through today's rules again. The script stops if the live run had refused
anything else.
- **7 of the 8 need no repair now,** and their first answer is the page: `g-anselm-binds` r1, `c-anselm-binds` r1 and r2, `d-buy-anselm-for-fenn`
  r2 and r3, `n-hall-dressing` r1 and r3. In the last, the reeve pays the whole 5,000 cp again.
- **`b-gift-maud-salve` r3 still needs one:** its care is for Mira, who is not hurt. Its saved repair stands in for the one that would be made.
- **Marks 1 to 7 are the same as in section 5,** number for number. The other 100 tries are untouched.
- The healing dice are rolled again, and the page's passing time is left out; no mark reads either.

**Known limits:**
- A purchase by the payer at exactly the price of the care, on the same page, loses its charge: the thing comes free. It is silent, so no repair
  puts it right. Left alone on purpose.
- The same happens when the care is refused: had the salve's repair failed, Mira would have had the salve for nothing.

**To watch, not to tune:** `g-buy-tinderbox`, the gain lost 3 of 3 against head's 1.

## 7. The independent review (22 Dec), and where paid care meets the payer's gear (#280)

The review of c45e0355 found the op sound. Fixed after it, each with a test that failed first; no model run:
- **The payer of care pays.** One function, `Op.payer`, says who pays coin in an op: a charge, or the price of care. The gear question
  (`PayerGear.asked`), the person's agreed price (`Asked.paidFor`) and the legality question (`Legality.paysCoin`) all use it. Before, the gear
  question saw no payer once the repeated charge was dropped, so on `g-anselm-binds` r1 Fenn's staff stayed with Brother Anselm.
- **Refused care is a price not paid** (`Asked.paidFor`): goods the healer agreed to give for it are asked about.
- **The healer's half goes too.** `Care.once` drops a `ChangeGold` that repeats the healer's gain, as it drops the payer's charge.

The offline scoring of section 6 is unchanged by these. It does not put the gear question, which needs the model.

**Left, and known:**
- A repair that drops the care after the healer refused but keeps a plain charge still charges: 0 of 33 live, and v2 does it today.
- `Asked.company`, `Care.patients` and the purse are checked, but not whether the payer is alive or present: a dead or absent member can pay.
- There is no lowest price: the model's price stands, down to 1 cp.
