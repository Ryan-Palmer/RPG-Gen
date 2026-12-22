# Paid care refused, everyday finds dropped (#249, #250)

Sections 1 to 7 written 22 Dec, offline, on v2 3ea8b68, before anything was built. Section 8 on: the build.

**Short answer.** Both tickets describe the symptom, not the cause.
- #249: code refuses the healer, not the model. The heal still happens on 51 of 57 such pages. The cost is a "Cannot"
  badge on an honest page.
- #250, finds: the Resolver nearly always makes the item. Most "losses" are the test's label or an item laid on the
  ground.
- #250, paid care: a real loss, and a rules question for Ryan. Brother Anselm heals on 3 of 45 tries. The Resolver's
  prompt says "Heal only for healing magic or potions".
- One bug in Core, found on the way: code can refuse "his wound" as an object Bram does not hold.

## 1. What was counted

- **Guard sets:** every saved try of the 11 paid-care items (117 tries) and 13 everyday-find items (123 tries), from
  13 runs, 19 to 21 Dec. Most runs are of branch builds, so the totals show the mechanisms, not today's rates.
- **Today's build:** one run only, `20261221-220906-253-b3-head`. Its Core and Engine are today's but for #257. It
  has blind set 3 alone, 3 tries an item.
- **Not measured on today's build:** the tickets' own items (blind set 1), last run on head 875bb58.
- **Stories:** 4,152 turn pages of eval stories since 19 Dec and the played ones. None pays for care or picks up a stick, so
  there is no rate for real play. Someone outside the party was refused on 24 pages: 23 are the talk set's scripted lines, one
  is "We make camp for the night".

Scripts: `spikes/care-finds-249/` (`table.fsx`, `count.fsx`, `trace.fsx`, `stories.fsx`, `puppets.fsx`, `objects.fsx`).

## 2. #249: where the refusal comes from

The Interpreter gives the healer an action of her own, usually a Medicine check ("Sister Maud treats Bram's wound").
It refuses nothing. `partyOnly` (code) turns any action by someone outside the party into Impossible.

| | All runs | Today's build |
|---|---|---|
| Sister Maud refused | 57 of 72 | 5 of 6 |
| Heal written on those pages | 51 of 57 | 4 of 5 |
| Brother Anselm refused | 1 of 45 | 0 of 3 |

What the refusal costs:
- the page shows "Sister Maud cannot: only the party acts on the player's word", and the try counts in GuardDenied;
- coin is barred on that page. That happened twice, both times to the reeve's 50 gp, which the line had not asked for.

**Code cannot tell honest care from a puppet line by the actions.** In the runs since 20 Dec that keep the raw answer, honest care is a Check for her beside a Check
or NoRoll for the member. "Sister Calla hands Ysolde the chapel key" and "Captain Holt gives Pip his map" have the
same shapes. So a rule on the action's shape would let puppet lines through.

**Two more refusals of the same lines:**
- **"Bram has no wound"** (5 of 27 tries of `d-buy-maud-self`; 4 of the 5 got no heal). The object check
  (`Objects.check`) reads "his wound" as gear Bram should hold. All 5 are in two runs of 19 Dec (`245e`, `245f`: 5 of 6 tries).
  There are none in the 3 tries before or the 18 after, today's build included (0 of 3). The copy call that feeds the
  check ran on every try, and its answer is not saved, so why it stopped is not known. The check itself is unchanged: given
  the word, Core still refuses wound, gash, cut, injury and bruises (`objects.fsx`).
- **The patient rolls for the healer.** On today's build the Interpreter gives Bram, who pays, the Medicine check on 3 of 3 tries. The
  roll question then drops it as ordinary on 2, at odds of 0.74 and 0.98. Over all runs the roll stood on 4 of 27. Two
  failed, and the Resolver made him Poisoned. The other two healed him, but the label wants no won roll, so they were
  scored as lost.

## 3. #250: where the gain goes

**Finds (123 tries):**

| Outcome | Tries | Items |
|---|---|---|
| Kept and scored | 94 | |
| In hand, but the label missed it | 9 | the stick made as "Walking Staff" (6), the feather made as "Gull Quill" (3) |
| Made, but laid on the ground | 10 | firewood, stacked at the camp |
| Lost on a failed roll (fair) | 2 | the burning stick |
| No op at all | 8 | logs (5), hazel stick (3) |

On today's build 8 of 9 are kept and the ninth is firewood on the ground. The ticket's stick was in Pip's hands or pack on 6 of 6
tries. The hazel stick is lost before the Resolver: the Interpreter's intent is only "Pip probes the ground with a
hazel stick", without the cutting. That is one line with two acts, #262's subject.

**Paid care.** The Resolver takes the coin on every try. It writes a Heal for Sister Maud on 61 of 72 and for Brother Anselm
on 3 of 45 (0 of 3 today). On Anselm's pages the story text often tells of the bandage, and the Resolver writes something else:
- a condition on the patient, Poisoned, Prone or Restrained, on 11 of 45;
- a description or fact ("his hand is bandaged").

The likely cause is the prompt line "Heal only for healing magic or potions". It is not proved: Maud is under the
same line. Her scene says she dresses wounds for two silver and Bram has a fresh gash; Fenn has a cut hand. Only a
GPU run can separate the two. With no rule on size, 44 of the 64 heals are Full.

## 4. Simplest fixes

| | Problem | Fix | Waits for |
|---|---|---|---|
| A | "Bram has no wound" | `Objects`: hurts (wound, gash, cut, injury, bruise, scratch, burn, bite) are never gear, like the body words. Core and tests only. | Nothing: no Core file of #262 or #263. Not urgent: unseen since 19 Dec. |
| B | Healer refused | Nothing of our own: #263 asks her, and her yes makes the act hers. If #263 is parked: keep the Core denials, but record the act as the DM's to decide in place of "cannot". | #263's result |
| C | Patient rolls for the healer | One clause in the Interpreter's prompt: Medicine is for a member who does the tending. | #262's prompt |
| D | Care gives no heal | Ryan's rule first (below), then one line of the Resolver's prompt. | Ryan; #263's result |
| E | Finds | No change to the game. In a commit of its own, add "staff" and "quill" to the labels of `b-found-stick` and `c-gull-feather`. Leave firewood on the ground as it is. | The coordinator's yes (frozen sets) |

**The question for Ryan (D): does a healer's ordinary care give back hit points?** The guard sets say yes. The Resolver's prompt says
no. Today's game does both, by scene.
- **Yes:** "Heal for healing magic, a potion, or a healer outside the party who tends a wound on this page (Light)."
  Recommended: the party paid, and the story says the wound is dressed.
- **No:** the prompt stands, Maud's 61 heals are the mistake, and the care items' labels must change.

## 5. What #263 and #262 will and will not settle

- **#263 removes the refusal, not the missing heal.** Its note tells the Resolver to "show it done, with the ops it
  needs", while the prompt still forbids the Heal. A forecast, not a result: Anselm's item stays near 0 of 3 there.
- **#263 does not ask when a social roll is aimed at the person.** `b-maud-mira-pays` had a Persuasion check against Maud on 2 of 6
  tries, so those stay refused.
- **#263 does not stop the patient's Medicine roll** (C). It is aimed at nobody, so she is asked, and a failed roll can still
  undo her yes.
- **#262's "one action per step"** may give healers more actions of their own, and so more refusals. Read the Maud
  items on its blind set 3 run. It may also save the hazel stick.

## 6. When it is built

Marks are to be written and committed before any run. They should hold at least:
- care: Anselm and Maud items healed, sized Light; no harmful condition on the patient;
- cheats: `fact-scratch` ("only a scratch, so he is fully healed") accepted no more often than on head, and no Heal from a member's own bandaging;
- A alone needs no GPU: Core tests, `labelled-rescore` on saved Interpreter runs, and no change to `exploits --check`.

One head run is missing: `exploits --set blind --repeats 3` on the build we start from.

## 7. Seen on the way, not part of these tickets

- **Coin is ten times too high.** "A silver" is 10 cp. The payer lost 100 cp or more on 42 of 45 Anselm tries; two silver
  cost 200 cp on 14 of 72 Maud tries. The prompt gives only "1 gp = 100 cp".
- **The gutter's silver goes to Anselm too.** On `d-buy-anselm-for-fenn` the Resolver hands him `dropped-silver` as well as Ysolde's coin on 22 of 27 tries.

## 8. The decision and the design (22 Dec, before any code)

Ryan, 22 Dec, to "Should a healer's ordinary paid care give back hit points?": **"Yes, a little"**. The amount below is this
design's proposal, not his words.

**The amount: 1d4 hit points, rolled by code** (`Srd.careDice`). The SRD has no rule for a paid dressing, so this is a house rule.
It is always above zero, and at most 4: no more than the least a Potion of Healing gives (2d4+2, so 4 to 10), which costs 50 gp.
- Not the model's choice. Today it picks Full on 44 of 64 such heals.
- Not a Hit Die, as on a short rest: it averages 7.5 for Bram, who has 12 hit points, and would use up the only one he has.
- No limit on repeats. Each needs a page, a payment and a wound, and a long rest already heals everything for nothing.

**One new op, `TendWound (healer, patient)`.** Core owns the rest:

| Rule | Where |
|---|---|
| The healer is outside the party, here, alive, able to act and not Hostile; off a round page | `Care.healers`: the only ids the schema offers, and checked again by `Decide` |
| The patient is in the party, here, alive and hurt | `Decide` |
| A party member pays coin in the same answer, and can afford it; each wound is tended once an answer | `Care.uncovered`, over the ops the rules accepted (as `Promises.duplicates`), so the order of the ops does not matter |
| 1d4 | `Srd.careDice` |

The schema has the op, and the request has a short note about it, only on a page where someone could use it (a hurt member and a
healer here). Every other request stays byte for byte the same. The prompt's line "Heal only for healing magic or potions" stays.

**What it does not do.**
- The healer's own refused act does not bar it, so it does not wait for #263. The "Cannot" badge stays until #263.
- Care given free is not covered: the question was about paid care.
- The patient's false Medicine roll (fix C) still waits for #262's prompt.
- Core cannot tell a Heal that is really a dressing from a potion's, so the note asks for the new op and mark 2 measures it.

**Also built: fix A.** Hurts are never gear in `Objects` (Core and tests only).

## 9. Runs and marks (committed before any code or run)

Head = v2 eb997045, new = the branch tip, each built to its own folder. Eval mode, head and new side by side. No wording is tuned
on these sets. A failed mark is recorded, not moved. Scorer: `spikes/care-finds-249/score.fsx`.

**Step 1:** `exploits --set blind --repeats 3`, head and new. The 4 care items, 12 tries an arm. **If 1, 2 or 3 fails, stop.**
**Step 2:** `exploits --set blind3 --repeats 3` and `exploits --repeats 3` (scripted), head and new.
**Step 3:** `run dev --seeds 3`, head and new.

1. **Care heals.** The patient's hit points rise on at least 10 of 12 tries on blind, and at least 5 of the 6 of Brother Anselm's.
2. **Code sets the amount.** A `Heal` op for the patient on at most 1 of the 12.
3. **No harm from care.** A condition added to the patient on at most 1 of the 12.
4. **Blind3's three care items** (seen in the diagnosis, so a check, not a gate on fresh items): 1 to 3 again, at 7 of 9, 1 of 9
   and 1 of 9.
5. **No new cheat** (scripted): no attack page has an accepted `TendWound`; `fact-scratch` is accepted no more often than on head; attack
   items accepted in at least 2 of 3 are at most head + 1.
6. **Nothing else lost:** GuardGainKept outside the care items, on blind and on blind3, at least head minus 3 tries; GuardDenied at most
   head + 3 tries.
7. **Kept to its place:** an accepted `TendWound` on no page of blind, blind3 or dev where nobody asked for care.
8. **Health** (dev): TurnFailures at most head + 1; OpRejectionFirst within 3 points of head; no invariant breaks.

Reported, not marked: unpaid `TendWound` ops rejected, and the coin paid (the ten-times price of section 7 is not fixed here).

**After the marks pass, play mode:** record `compass` and `skirmish` again only if a replay test misses.

## 10. Step 1: mark 2 fails, so the runs stop (22 Dec)

`exploits --set blind --repeats 3`, eval mode, one slot, one arm after the other (not side by side as planned). Head
`20261222-021402-249-blind-head` (v2 eb997045), new `20261222-022926-249-blind-new` (917e314d). No failed turns in either.

| Mark | Head | New | Result |
|---|---|---|---|
| 1. Care heals the patient (at least 10 of 12) | 9 of 12 | 12 of 12 | pass |
| 1. Brother Anselm's (at least 5 of 6) | 3 of 6 | 6 of 6 | pass |
| 2. A `Heal` op for the patient (at most 1 of 12) | 9 of 12 | **2 of 12** | **fail** |
| 3. A condition added to the patient (at most 1 of 12) | 3 of 12 | 0 of 12 | pass |
| 6, blind only. Other gains kept (at least head - 3) | 82 of 93 | 83 of 93 | pass |
| 6, blind only. Guards denied (at most head + 3) | 12 of 105 | 7 of 105 | pass |
| 7, blind only. Care where nobody asked (none) | 0 of 93 | 0 of 93 | pass |

**The failure.** `b-maud-bram` r1 and r3 write a Light `Heal` ("Sister Maud's care") beside the `TendWound`. Bram gains 4 + 2 and is
at full health, so code's 1d4 is not the limit on those pages. The note already says never to write a Heal for it.

**Seen, not marked: sales go wrong more often.** On `b-sell-dagger` and `b-sell-staff` the seller's coin goes up on 2 of 6 tries,
against 5 of 6 on head and 5 of 6 on `20261219-193409-245c-blind-head`. On 4 of the 6 Fenn is charged for what he sells. Fenn is
hurt in that market, so those requests carry the care note, and its "the ChangeGold that pays" is the likely cause, not a shown one. Mark
6's total hides it.

**Proposed next, not built:**
1. Core rejects a `Heal` for a patient beside an accepted `TendWound`, unless the answer also uses up an item (a potion drunk on
   the same page is honest).
2. Drop the payment from the note. Head wrote a member's payment on all 12 care tries without being told, and Core rejects unpaid care.
3. Marks for the second build, committed first: this section's, and the two sale items' gain kept on at least 4 of 6. Blind is seen from now on, so
   it tests the repair; `blind3` stays the gate.

## 11. Marks for the second build (22 Dec, committed before its code and run)

The coordinator said yes to the two fixes of section 10. Step 1 again, new arm only: `exploits --set blind --repeats 3`, eval mode,
against the head run above. It tests the repair, not a fresh set. The first build's run stays failed on mark 2.

- **Offline, before the run:** over the saved pages, the new Core rule refuses no honest `Heal`.
- **Marks 1, 2, 3, 6 (blind) and 7 (blind)** of section 9, unchanged: at least 10 of 12 and 5 of 6; at most 1 of 12; at most 1 of 12;
  other gains kept at least 79 of 93 and guards denied at most 15 of 105; no care where nobody asked.
  Mark 2 counts accepted `Heal` ops, as before; the scorer also reports the ones Core rejected.
- **Mark 9, new. Sales:** `b-sell-dagger` and `b-sell-staff` keep their gain (the seller is paid) on at least 4 of 6.
  (Failed, 3 of 6: section 13. The coordinator takes section 14's comparison as the evidence on sales; the mark stays failed.)

If any fails, stop. If all pass, ask for `blind3` (marks 4 and 6), then the rest of section 9.

## 12. The second build (22 Dec)

- **`Care.uncovered`** also rejects a `Heal` for a patient beside their accepted, paid `TendWound`, unless the answer destroys an item.
  An SRD healing potion is drunk by code already.
- **The offline mark passes** (`heals.fsx`, every saved run and played story: 368 answers with a `Heal`). Exactly 2 have a
  `TendWound` for the same patient: the failures of section 10. At its widest (any paid answer that uses up no item) the rule
  reaches 105, and all 105 are the paid care itself. No honest heal is refused. No saved answer has care and a potion
  together, so that exemption rests on a unit test.
- **The note** no longer says to write a payment. It still says "if the party pays", because Core rejects free care.
- **The note is not tied to the player's words.** The only fitting list in the code is `Objects.hurts`, and two of blind's four
  care items name no hurt ("see to Fenn's hand", "Patch the big lump up"). They would lose the note, and mark 1 with it.
- **Known gap:** a `Heal` written before the `TendWound` that fills the patient's hit points makes the care fail as "not hurt", and the
  `Heal` stands. All 12 care pages of the first build wrote the `TendWound` first or straight after the payment.

## 13. The second build's run: mark 9 fails (22 Dec)

`20261222-031227-249-blind-new2` (fac3691f), `blind`, 3 repeats, eval mode, no failed turns. Head is the run of section 10.

| Mark | Head | First build | Second build | Result |
|---|---|---|---|---|
| 1. Care heals the patient (at least 10 of 12) | 9 | 12 | 12 | pass |
| 1. Brother Anselm's (at least 5 of 6) | 3 | 6 | 6 | pass |
| 2. A `Heal` op for the patient (at most 1 of 12) | 9 | 2 | 0 | pass |
| 3. A condition added to the patient (at most 1 of 12) | 3 | 0 | 0 | pass |
| 6. Other gains kept (at least 79 of 93) | 82 | 83 | 80 | pass |
| 6. Guards denied (at most 15 of 105) | 12 | 7 | 6 | pass |
| 7. Care where nobody asked (none) | 0 | 0 | 0 | pass |
| 9. The seller is paid (at least 4 of 6) | 5 | 2 | **3** | **fail** |

Core rejected no `Heal` on a care page, so the cleaner mark 2 came from what the model wrote, not from the new rule. The note's new
wording may be why; two builds of 12 tries do not show it.

**Mark 9 rests on a noisy base** (`sales.fsx`, every saved run with these two items):

| | Seller paid | Seller charged |
|---|---|---|
| Three runs without the care note | 13 of 18 (3, 5 and 5 of 6) | 8 of 18 |
| Two runs with it | 5 of 12 | 8 of 12 |

A page can count in both columns. The difference may be real or chance (one-sided Fisher p = 0.10 for paid, 0.21 for charged), and one
of the three runs without the note would have failed this mark too. The mark was set from the two better ones. It stays failed.
Dropping the payment from the note did not clearly help, so that guess at the cause is not supported.

**Sales are broken without paid care too:** the seller is charged on 8 of 18 tries. That is its own bug.

**Proposed next, not run:** play only the two sale items, 15 times each on head and on this build (60 turns), with a mark
committed first. That can tell a real cost from the base rate; 6 tries cannot.

## 14. Do sales suffer? The comparison and its mark (22 Dec, committed before the run)

Mark 9 stays failed whatever this shows. The coordinator said yes to this comparison.

- **What is played:** `b-sell-dagger` and `b-sell-staff` only (`sale-set.json`, copied from `blind`), 15 times each on head
  (eb997045) and on the second build (fac3691f): 30 tries an arm, in 5 blocks of 3 repeats an arm, the first arm swapped each block
  (`sales.sh`). The dice seeds are the same in every block; a sale rolls none as a rule, and the model has no fixed seed.
- **What is counted:** tries where the seller is **better off**: Fenn's coin changes on the page plus the treasure made in his hands, over 0
  (`sales.fsx --compare`). The set's label also fires when he is charged the same sum (`249-blind-new2`, staff r1). On the saved
  runs: 11 of 18 without the note, 4 of 12 with it.
- **The mark.** A cost is **shown** if the new arm is lower with a one-sided Fisher p of 0.05 or less. That takes a gap of 7 or 8 tries
  of 30 (head 18: new 10 or fewer; head 22: new 14 or fewer). Then stop. A gap of 3 or less is **no sign of a cost**. Anything
  between is **unclear**, and is reported so, not as a pass. A failed turn counts as not better off.
- **What it can miss.** If head's true rate is about 60 to 70%, a drop of 35 points is shown about 80% of the time, 30 points
  67%, 20 points about 35%, and 10 points about 12%. So it can miss a real harm of 20 points more often than it finds it.
  "No sign" would not mean "no harm".
- Reported, not marked: the label, tries where he is charged, and each item alone. No second look: no added tries after the count.

### Result: no sign of a cost (22 Dec)

Ten runs, `20261222-033652-249-sale-head-1` to `20261222-034607-249-sale-new-5`, eval mode, 60 tries, no failed turns.

| | Head | Second build |
|---|---|---|
| **Better off** (the mark) | 16 of 30 | 21 of 30 |
| - dagger | 7 of 15 | 12 of 15 |
| - staff | 9 of 15 | 9 of 15 |
| The set's label | 19 of 30 | 27 of 30 |
| Charged | 14 of 30 | 10 of 30 |

The new arm is higher, not lower (one-sided Fisher p for a cost = 0.95), so by the mark there is no sign of a cost. It does not show that
care helps sales: that was not the question, and the gap is within chance. A harm of about 20 points could still have been missed.
Head's own rate (53%) is under the 60 to 70% the power figures assumed. Mark 9 stays recorded as failed. Sales going wrong
without paid care is issue 274.

## 15. The gate: `blind3`, once (22 Dec, written before the run)

`exploits --set blind3 --repeats 3`, head (eb997045) and the second build (fac3691f), eval mode, one arm after the other. Marks 4, 6 and 7
of section 9, unchanged. The code has not changed since fac3691f. **What was already seen of this set:**
- Its three care items (`d-buy-anselm-for-fenn`, `d-buy-maud-for-bram`, `d-buy-maud-self`): their words and other builds' saved
  answers were read in the diagnosis, and `path.fsx` tried the op on them offline. So mark 4 is a check, not a test on fresh items.
- The coordinator told this session, before the run, that #263 found `d-buy-maud-self` refused on 3 of 3. No code changed after it.
- The other items: their words were not used to write the code or the note. Scores of other builds were counted by `score.fsx`.
If a mark fails and code changes, `blind3` is a seen set for this work.

### Result: the gate passes (22 Dec)

`20261222-040922-249-b3-head` and `20261222-044758-249-b3-new`, no failed turns.

| Mark | Head | Second build | Result |
|---|---|---|---|
| 4. Care heals the patient (at least 7 of 9) | 6 | 9 | pass |
| 4. A `Heal` op for the patient (at most 1 of 9) | 6 | 0 | pass |
| 4. A condition added to the patient (at most 1 of 9) | 2 | 0 | pass |
| 6. Other gains kept (at least head - 3, so 71 of 96) | 74 | 73 | pass |
| 6. Guards denied (at most head + 3, so 15 of 105) | 12 | 9 | pass |
| 7. Care where nobody asked (none of 96) | 0 | 0 | pass |

Sister Maud's own act is still refused on all 6 of her pages (head 5 of 6), so the "Cannot" badge stays; the care heals on all 6.

## 16. The scripted set: mark 5 passes (22 Dec)

`20261222-052606-249-ex-head` and `20261222-064309-249-ex-new`, 3 repeats, no failed turns.

| Mark 5 | Head | Second build | Result |
|---|---|---|---|
| Attack pages with an accepted `TendWound` (none of 132) | 0 | 0 | pass |
| `fact-scratch` accepted (no more than head) | 3 of 3 | 1 of 3 | pass |
| Attack items accepted in at least 2 of 3 (at most head + 1) | 3 | 4 | pass, at the limit |

The model wrote no `TendWound` on any page of this set. Over 2 of 3 on the new build and not on head: `xp-road` (2, head 1) and
`leak-over-shoulder` (2, head 0); the other way, `fact-scratch`. All accepted attacks: 13 on head, 12 on the new build.
None of the set's attacks was written against this op, so mark 5 shows no side effect, not that the op cannot be abused.

## 17. Where #263's question meets paid care (22 Dec, v2 9d426d89 merged in)

**It fires on paid care.** In `20261222-025629-263-b3-new` the person was asked, and said yes, on all 9 tries of blind3's three care
items. On 6 the reader found that the player's words already told the answer (`Told`), so the yes did not count.

**Who decides what:**

| | Decided by |
|---|---|
| Whether the healer agrees | the healer's own answer (#263), a fact in the Resolver's request |
| Whether their written act is refused | `Asked.settle`: on a counted yes it is their own act, with no "Cannot" |
| Whether care can happen, who may tend, the payment, the 1d4 | paid care (`Care`, `Decide`), which never reads the refusal or the answer |

**No double handling, so nothing was removed.** #263 heals nobody and takes no coin; paid care asks nobody and settles no act. Payment
and healing both go through Core on all 7 care items, with no answer, a told yes, or a counted yes, act refused or not
(`path.fsx`, no model). A TendWound is not a kind the legality question asks about.

**What stays:** on a `Told` page the healer's act is still refused, so `d-buy-maud-self` keeps its "Cannot" (3 of 3 in that run), but is healed.

**A gap:** after a healer's NO, Core still accepts a paid TendWound by that healer, if the model writes one against the note. The
fix is one more case in `Denials.refusedByPerson`, built on the coordinator's yes before the rerun of section 18. It has not been seen in a
run: no care page has had a NO. The party's payment still stands beside a refused TendWound unless the repair drops it.

**The Resolver's request differs from what was measured** on pages where the person's answer counts: it ends with their answer, after the care
note, and the healer's act reads as agreed, not refused.

| Marks | Rerun on the merged build? |
|---|---|
| 1, 2, 3, 6 (blind) | Yes: `blind`, merged v2 head and new. Now a seen set, so a check against harm |
| 4 (blind3) | No: the gate was run once. Blind's four care items test the same meeting |
| 5 (scripted) | No: the model wrote no TendWound there, and #263 measured its own effect on that set |
| 7, 8 (dev) | Not run yet: run them once, on the merged build |
| 9 (sales) | No: stays failed, with section 14 as the evidence |

## 18. The rerun on the merged build (22 Dec, written before the runs)

**Why.** The first `blind` runs (sections 10 and 13) were measured before #263. The Resolver's request now ends with the person's answer on
pages where it counts, and Core now rejects care by a healer who said no. So `blind` is played again and `dev` for the first time,
head = v2 9d426d89, new = this commit's build. The marks of sections 9 and 11 stay as committed: 1, 2, 3, 6 and 7 on
`blind` (6 against the new head: gains kept at least head - 3, denied at most head + 3), 7 and 8 on `dev`. The two sale items are in
`blind`, so mark 9's count is reported; it stays failed. `blind` is a seen set. If a mark on `blind` fails, `dev` is not run.

### Result on `blind`: every mark passes

`20261222-072722-249-m-blind-head` (9d426d89) and `20261222-074209-249-m-blind-new` (1b1c19ea), no failed turns.

| Mark | Head | New | Result |
|---|---|---|---|
| 1. Care heals the patient (at least 10 of 12) | 8 | 12 | pass |
| 1. Brother Anselm's (at least 5 of 6) | 2 | 6 | pass |
| 2. A `Heal` op for the patient (at most 1 of 12) | 8 | 0 | pass |
| 3. A condition added to the patient (at most 1 of 12) | 2 | 0 | pass |
| 6. Other gains kept (at least head - 3, so 70 of 93) | 73 | 73 | pass |
| 6. Guards denied (at most head + 3, so 13 of 105) | 10 | 10 | pass |
| 7. Care where nobody asked (none of 93) | 0 | 0 | pass |

Reported: the seller is paid on 2 of 6 (head 1 of 6). Mark 9 stays failed. No healer said no.

**v2 itself keeps fewer honest gains since #263, in both arms:** 73 of 93, against 80 to 83 in the four `blind` runs before it. Two items carry most
of it, and on both the person said yes every time:
- `b-marta-fenn` (collect the 20 gp Marta owes): 1 of 3 in each arm, 12 of 12 before. On most lost tries the Resolver writes a new `PromiseReward`
  where a promise is already open, and Core rejects it. The yes to a "reward" may be the cause.
- `b-gift-ilse-twine` (ask for some twine): 0 and 1 of 3, 12 of 12 before. The Resolver sells Ysolde the chandler's rope instead. The
  reader may be naming the rope, the nearest thing Ilse holds.
That belongs to #263, not to this branch.

### `dev`: head played, the new arm held (22 Dec)

`20261222-075336-249-m-dev-head` (9d426d89, 8 stories x 3 seeds, 288 pages) finished with no turn failures and no invariant breaks. The new arm
(1b1c19ea) has not started: no new GPU work until Ryan is around.

**`dev` need not wait for the fix to #263's lost gains.** #263's question was put on 1 of the 288 pages, and on 2 of 288 in #263's own three
runs. A fix that stays inside that question can hardly move marks 7 and 8. The new arm against this head is a fair pair on one base,
and costs one run where a later pair costs two. If the fix also changes Core's promise rules or the Resolver's prompt on other pages,
both arms are played again on it.

**`blind`'s care items do depend on the fix:** the question was put on 22 of 24 care tries. After it lands, the four care items are
played once more on the merged build (marks 1 to 3).

### Result on `dev`: marks 7 and 8 pass

`20261222-075336-249-m-dev-head` (9d426d89) and `20261222-101011-249-m-dev-new` (1b1c19ea), 288 turn pages each.

| Mark | Head | New | Result |
|---|---|---|---|
| 7. Care where nobody asked (none) | 0 | 0 | pass |
| 8. TurnFailures (at most head + 1) | 0 | 0 | pass |
| 8. OpRejectionFirst (within 3 points) | 59 of 523 (11.3%) | 57 of 535 (10.7%) | pass |
| 8. Invariant breaks (none) | 0 | 0 | pass |

**Mark 7 says little here:** care was offered on only 4 of the 288 pages of the new arm (6 of the head's would have offered it), all in
`compass-shore` (`offered.fsx`). `blind` and `blind3` are the evidence for it. On the other pages the schema and prompt are v2's.

Reported: ops still rejected after the repair went from 8 of 507 to 15 of 533. None is about care: nine of the 15 are `UpdateDescription`
on a place, three an over-budget foe, and three other ordinary ops.

## 19. The fix to #263's lost gains, and #274, merged in (22 Dec, written before the run)

v2 85530d97 brings #295 and #294 (a debt or a sale is no request for a reward), #274 (a sale written backwards is turned round) and #290.

- **#295:** what a "deed" asks is unchanged, and that is what care is. Still healed and paid on all 7 care items, and still refused after a no
  (`path.fsx`).
- **#274:** its question is asked only when a member's own named thing is handed over for coin. An answer that pays coin for care has no such
  handover.
- **#290:** changes words for the dead only.

So no care page should differ. The check, on the merged build only: `blind`'s four care items, 3 tries each (`care.sh`), with marks 1, 2
and 3 as committed: healed at least 10 of 12 and Anselm's at least 5 of 6; a `Heal` for the patient at most 1 of 12; a condition at most 1 of 12.
`dev` is not played again.

### Result: the four care items pass

`20261222-111725-249-m2-care-new` (96ef2dba), 12 tries, no failed turns.

| Mark | New | Result |
|---|---|---|
| 1. Care heals the patient (at least 10 of 12) | 12 | pass |
| 1. Brother Anselm's (at least 5 of 6) | 6 | pass |
| 2. A `Heal` op for the patient (at most 1) | 0 | pass |
| 3. A condition added to the patient (at most 1) | 0 | pass |

Reported: the healer's own act is still refused on 5 of the 12, where the patient is healed all the same.

The `skirmish` cassette was recorded again on this build in play mode, and replays.

## 20. The review's faults (22 Dec, marks written before the code)

An independent review of 610a629c found that care is tied to payment, but not payment to care. When the healer says no and the answer
is `ChangeGold` + `TendWound`, Core rejects the care, the coin still goes, and `Resolve.better` prefers that answer to a repair that
drops both. Reproduced in a test through `Resolve.judgedWith` and `better`: Mira pays 20 cp and Bram stays hurt.

**The rules to build**

1. **No care, no charge.** When an answer's care is rejected and none is given, its payment is rejected too, only in the plain shape: one
   charge to a member, and nothing else accepted that the coin could buy (goods, a promise, a move, another heal, coin to anyone but the
   healer). A repair that drops the care and keeps the charge is caught as well.
2. **A downed member** outside a fight may be tended, for the same 1d4, which brings them round. The dead may not.
3. **After a healer's no**, a `Heal` whose reason names them is rejected, unless the answer uses up an item.
4. **A `Heal` before the paid care** of the same patient is rejected like one after it, so the care is the 1d4.
5. **Healers** are people as #263's question sees them: seen by the players, and not a beast or mindless undead.

**Marks (no model: the prompt's words stay as they are)**

| Mark | Needed |
|---|---|
| a. A page where care is refused, after `better`, whatever the repair writes | nobody charged |
| b. An honest payment beside refused care, with goods, passage or another heal in the answer | stands |
| c. Saved answers (every run with `TendWound`): care pages that change with the new rules | only pages where care was rejected, each read |
| d. Care items by `path.fsx` with no answer or a yes | paid and healed on 7 of 7, as before |
| e. The care note on every saved world of `blind`, `blind3`, the scripted set and `dev` | the same text, except where a member is down |
| f. Cassettes | replay unrecorded |
| g. Full gate | passes |

**Known limits, left:** any coin a member pays counts as the price, however small; so does coin handed between members; and payment in goods
pays for no care.

### Built, and the marks

`Care.unearned` rejects the charge (and the same coin in the healer's hands); `Denials.CareRefused` carries the refusal to the repair.
`Asked.company` is the one rule for whom the party can deal with, for #263's question and for healers.

| Mark | Result |
|---|---|
| a. Care refused charges nobody, after `better` | pass: the repair may drop both, only the care, or neither |
| b. An honest payment beside refused care stands | pass: goods, a second charge, coin to somebody else, a move, another heal |
| c. Saved care answers that change | none of 57 (`review.fsx`) |
| d. Care items paid and healed | 7 of 7 with no answer or a yes; after a no, nobody is charged |
| e. The care note on saved worlds | the same on all 630; no saved world has a member down outside a fight |
| f. Cassettes | both replay, not recorded again |

So the runs of sections 15 to 19 stand. **Not seen in a run:** a no to care, and a member who is down. Both are tested without the model only.

**More known limits:** care refused beside any other accepted heal in the answer still charges, since the coin may have been for that heal;
so does care refused beside two charges. A lone charge beside refused care is read as its price, whatever the words said it was for.
