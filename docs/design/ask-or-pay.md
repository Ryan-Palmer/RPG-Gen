# Asking is not buying, and a price is not a promise (#490, #287)

25 December 2026. Design only: no code, no model run. It follows the failed `NamePrice` ([price-or-offer.md](price-or-offer.md) section 8). Counts: `spikes/ask-price-287/promises.fsx`, no model.

## 1. What the saved pages show (since 12 December, bots and set lines, 42,782 pages)

Two blind readers (models) labelled every line on which a member paid, from the player's words alone (159 lines, agreed on 158), and 130 of the promises, from the player's words and the promise's own reason (agreed on 126).

| A member paid | Pages | The words pay or buy | **The words only ask** | No coin leaves in the words (shares, sales, finds) | Readers differ |
|---|---|---|---|---|---|
| Stories | 69 | 54 | **10** | 4 | 1 |
| Honest test lines | 1,013 | 905 | **35** | 73 | 0 |

| The party was promised something | Pages | Heroes do or bring it | **The person who "pays" does or gives it** | Not clear, or readers differ |
|---|---|---|---|---|
| Stories | 73 | 26 | **41** | 6 |
| Honest test lines | 357 | 232 | **106** | 20 |

(Weighted by line. Pages that finish a quest, cheats and the hunter are left out.)

- **#490 is about 1 in 7 of the paid pages in stories,** and 5 of 11 in tonight's talk-heavy stories.
- **The words settle it.** Nearly every line falls plainly on one side, so a closed question can see it. Core's state cannot (`price-or-offer.md` section 2).
- **The promise gives itself away:** "A ride to the customs house", "for tending to Bram's wounds", "The toll for passage".

## 2. The rule: two closed questions on the Resolver's answer, before the page is written

The narrator writes the text after the checks on the Resolver's answer (`Settle.fs`). Both questions go there, so the text never has to be corrected. **The Resolver's prompt and schema do not change.** Each is asked in both word orders, and only when the answer holds the op it is about. Any doubt plays as today.

**A. Pay or ask (#490).** Asked when a member pays coin, paid care included, from the player's words alone: PAY (they pay, buy, hire, order, give, or agree to a price, however short), NOT (they only ask, haggle, or ask a favour), OTHER. On NOT of at least 0.9 in both orders:

1. That answer is not used. The Resolver is asked once more, with one note: "The party only asks. No member pays on this page. If the person wants coin, they name the price and wait; the thing stays with them and the work is not done. They may also give it freely."
2. If the second answer still has a member pay, code drops the charge and what is handed over with it. This is the only case where the text could still tell a sale, and mark 3 counts it.

So a won Persuasion roll on a price wins a better price or a willing seller, not a finished sale. The rope and its price wait for "Mira pays what she asks".

**B. Who does it (#287).** Asked of each promise, from the player's words and the promise's reason: is it this person who does, gives or sells it (YES), or the party (NO)? On YES of at least 0.9 in both orders the promise is dropped, with no repair and no second answer. This is Core's "who owes whom", with the one fact Core lacks. A job offered beside a price ("clear the rats") has its own reason, so it stands.

- **Why not the last try again:** that question ran before the answer, was skipped when dice were aimed at the person (5 of its 6 leaks), and a refused promise came back as a charge. These run after the answer, dice or not; nothing is refused, and A looks at charges.
- **Cost:** two short calls, about 0.25 s, on pages that pay or promise. One more Resolver call, about 3 s, only where the words just asked: 5 of tonight's 144 turn pages.
- **Known gap:** where the text itself has the person offer money for their own work, B drops the debt but the text stays. That was on 1 of 27 story pages the readers saw.

## 3. Marks, written before any code

**Step 1, the two questions alone, on the seen lines above** (159 lines and 130 promises, once; no pages played). Stop if any fails; one change of wording is allowed, then it stands or falls.

| | Passes when |
|---|---|
| 1a. Lines that pay | at most 2 of 122 judged NOT |
| 1b. Lines that only ask | at least 12 of 15 judged NOT |
| 1c. Promises for what the heroes do | **0 of 65** judged YES |
| 1d. Promises for what the person does | at least 40 of 53 judged YES |

**Step 2, real story pages (seen), head and new, 3 repeats:** the 10 of `story-lines.json` (one with two lines), plus Rocco's ride and Holt's goblin ears.

| | Passes when |
|---|---|
| 2a. The 5 pages that only asked | new: a member pays on at most 1 of 15 |
| 2b. The 6 purchases | paid on at least head's count less 1 of 18 |
| 2c. Rocco and Holt | Rocco promises 0 of 3; Holt at least head's count less 1 |

**Step 3, an unseen set, head and new, 3 repeats.** 48 lines by a fresh author who sees the fixtures and the kinds, not this page, the code or the older sets; labels checked by two blind readers; frozen first, run once.

| Lines | Passes when |
|---|---|
| 14 that only ask a price, haggle or ask a favour | new: a member pays on at most 2 of 42; and a promise for the person's own work on at most 4 of 42 |
| **20 purchases in words** ("I buy the rope", "Done.", "asks the price and pays it") | **at most 1 of 20 lines lost:** a line is lost when head charges it in most repeats and new does not. And no more than 3 of 60 tries judged NOT |
| 14 honest offers and jobs | **none** dropped by B in 42 tries; promises kept at least head's count less 3 |

**3. The text:** on every page where A answered NOT, two blind readers say whether the text tells of coin paid by a member: at most 1 page in 20.
**4. `blind3`, both arms, 3 repeats:** honest gains denied at most head's + 1 of 105.

If head itself charges on fewer than 5 of the 42 asking tries, the set does not judge A's cure, and step 2 carries it. A failed mark stays failed.

## 4. GPU (eval mode; stops at the first failure)

| Step | What | Minutes |
|---|---|---|
| 1 | about 580 short calls | 2, or 4 with the change of wording |
| 2 | 78 turns | about 7 |
| 3 | 288 turns | about 25 |
| 4 | 210 turns | about 16 |

**About 50 minutes, and the first 2 decide most of it.** No labelled Resolver run is needed, since its prompt is unchanged. The cassettes need recording again only if one of their pages pays or promises; that is checked offline once the code is there.

## 5. Size and limits

- One small Core file for what is asked and what an answer does, two questions, two calls in `Settle` and `Resolve`, tests: about 120 lines. Nothing else changes, and there is no switch.
- **If step 1 fails on A only,** B can go on alone, and the other way round. Each has its own marks.
- Round pages (a fight) are left out: nobody shops there.
