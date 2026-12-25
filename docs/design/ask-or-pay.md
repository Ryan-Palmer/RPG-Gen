# Asking is not buying, and a price is not a promise (#490, #287)

25 December 2026. **Nothing of this is in play. #490 is out. #287 passed on saved promises and failed `blind3`; its code is on the branch `claude/gold-only-329-50e66d`, and `step1.fsx` and `unseen-ask.fsx` in `spikes/ask-price-287` run only there.** Section 3 has the results. The design follows the failed `NamePrice` ([price-or-offer.md](price-or-offer.md) section 8). Counts: `spikes/ask-price-287/promises.fsx`, no model.

## 1. What the saved pages show (since 12 December, bots and set lines, without the `NamePrice` tuning run)

Two blind readers (models) labelled every line on which a member paid, from the player's words alone (159 lines, agreed on 158), and 130 of the promises, from the player's words and the promise's own reason (agreed on 126).

| A member paid | Pages | The words pay or buy | **The words only ask** | No coin leaves in the words (shares, sales, finds) | Readers differ |
|---|---|---|---|---|---|
| Stories | 69 | 54 | **10** | 4 | 1 |
| Honest test lines | 1,012 | 905 | **34** | 73 | 0 |

| The party was promised **coin** | Pages | Heroes do or bring it | **The person who "pays" does or gives it** | Not clear, or readers differ |
|---|---|---|---|---|
| Stories | 64 | 22 | **38** | 4 |
| Honest test lines | 263 (241 labelled) | 168 | **69** | 4 |

(Weighted by line. Pages that finish a quest, cheats and the hunter are left out.)

- **#490 is about 1 in 7 of the paid pages in stories,** and 5 of 11 in the stories of #481.
- **The words settle it.** Nearly every line falls plainly on one side, so a closed question can see it. Core's state cannot (`price-or-offer.md` section 2).
- **The promise's reason nearly gives it away:** "A ride to the customs house", "for tending to Bram's wounds". Nearly: 3 of the 44 coin promises labelled this way are real jobs with a badly written reason, such as "Information regarding the bell's movement" from the harbourmaster, whose words say "if you can find out who moved the bell". So B also reads the person's words.
- **Promises of a thing are left alone** (93 pages). The labels of an earlier round show that most of those the readers called wrong are gifts the person agreed to: Tam's knife, a strip of linen.

## 2. The rule: two closed questions on the Resolver's answer, before the page is written

The narrator writes the text after the checks on the Resolver's answer (`Settle.fs`). Both questions go there, so the text never has to be corrected. **The Resolver's prompt and schema do not change.** Each is asked in both word orders, and only when the answer holds the op it is about. Any doubt plays as today.

**A. Pay or ask (#490).** Asked when a member pays coin, paid care included, from the player's words alone: PAY (they pay, buy, hire, order, give, or agree to a price, however short), NOT (they only ask, haggle, or ask a favour), OTHER. On NOT of at least 0.9 in both orders:

1. That answer is not used. The Resolver is asked once more, with one note: "The party only asks. No member pays on this page. If the person wants coin, they name the price and wait; the thing stays with them and the work is not done. They may also give it freely."
2. The second answer replaces the first and is judged like any other: B, the other checks, the rules, and a repair if they refuse something. So such a page can take three Resolver calls at worst.
3. If it still has a member pay, code drops the charge and what is handed over with it. This is the only case where the text could still tell a sale, and mark 4 counts it.

So a won Persuasion roll on a price wins a better price or a willing seller, not a finished sale. The rope and its price wait for "Mira pays what she asks".

**B. Who does it (#287).** Asked of each promise of coin, from the player's words, the beat with the person's words, and the promise's reason: is it this person who does, gives or sells it (YES), or the party (NO)? On YES of at least 0.9 in both orders the promise is dropped, with no repair and no second answer. A promise that the person agreed to when asked (`Asked.grants`) is never asked about. A job offered beside a price ("clear the rats") has its own reason, so it stands.

- **Why not the last try again:** that question ran before the answer, was skipped when dice were aimed at the person (5 of its 6 leaks), and a refused promise came back as a charge. These run after the answer, dice or not; nothing is refused, and A looks at charges.
- **Cost:** two short calls, about 0.25 s, on pages that pay or promise. One more Resolver call, about 3 s, only where the words just asked: 5 of the 144 turn pages of #481.
- **Known gap:** where the text itself has the person offer money for their own work, B drops the debt but the text stays. That was on 1 of 27 story pages the readers saw.

## 3. Marks, written before any code

**Step 1, the two questions alone, on the seen lines and saved answers above** (159 lines, 88 coin promises, once; no pages played). Stop if any fails; one change of wording is allowed, then it stands or falls.

| | Passes when |
|---|---|
| 1a. Lines that pay | at most 2 of 122 judged NOT |
| 1b. Lines that only ask | at least 12 of 15 judged NOT |
| 1c. Lines where no coin leaves in the words (shares, sales) | at most 1 of 21 judged NOT |
| 1d. Coin promises for what the heroes do, the 3 badly written ones with them | **0 of 47** judged YES |
| 1e. Coin promises for what the person does | at least 30 of 41 judged YES |

The cases are frozen in `spikes/ask-price-287/step1-set.tsv` (labels and where each line was saved, no page text); `step1.fsx` asks them. The 3 badly written jobs are R104 (the wolf on Tam's beach), R108 (Ulla pays for the high road to be guarded) and R121 (Corvo's bell); the readers saw only the reason and wrote PERSON.

**Result of step 1 (25 December): both pass, the second question after its one change of wording.**

| | First wording, `20261225-003725-490-step1-a` | Second, `20261225-004551-490-step1-b` |
|---|---|---|
| 1a | 0 of 122 | not asked again |
| 1b | 15 of 15 | |
| 1c | 1 of 21 | |
| 1d | **3 of 47, failed** | **0 of 47** |
| 1e | 36 of 41 | 33 of 41 |

The first wording asked who "does, gives or sells this", so a person who gives the payment counted too (Brynja's fund for the expedition). The second asks whether the heroes would pay. The nearest honest promise is now at 0.81, against the 0.9 that drops it.

**Step 2, real story pages (seen), head and new, 3 repeats:** the 10 of `story-lines.json` (one has two lines), Rocco's ride and Holt's goblin ears.

| | Passes when |
|---|---|
| 2a. The 5 pages that only asked | new: a member pays on at most 1 of 15, and coin is promised for the person's own work on at most 1 of 15 |
| 2b. The 6 purchases | paid on at least head's count less 1 of 18 |
| 2c. Rocco and Holt | Rocco promises 0 of 3; Holt at least head's count less 1 |

**Result of step 2 (25 December), runs `20261225-025822-490-step2-head` and `20261225-025139-490-step2-new`: A passes, B fails on Rocco.**

| | Head | New | |
|---|---|---|---|
| 2a. A member pays on the pages that only ask | 8 of 15 | **0 of 15** | passes |
| 2a. Coin promised on them | 0 of 15 | 0 of 15 | passes, but head had none to cure |
| 2b. Purchases paid | 14 of 18 | 15 of 18 | passes |
| 2c. Rocco promises coin | 2 of 3 | **2 of 3** | **fails** (0 allowed) |
| 2c. Holt promises coin | 3 of 3 | 3 of 3 | passes |

- **B was never asked about Rocco or Holt** (`whoasked` 0). Section 2 leaves out a promise the person "agreed to when asked" (`Asked.grants`), and both men's promises went through there: a question about a price was read as asking for a reward. In step 1 B judged this same Rocco line twice (R045, R128) as the heroes' to pay, at 0.99 and over, and kept Holt's (R004, R122; 0.26 at most). So the exemption failed, not the question, and Holt's pass here says nothing about B. At least 7 of step 1's 47 honest promises came from pages read as asking for a reward; none was dropped.
- **A read "We ask the landlady for a room and some supper" as only asking, on both pages where it was asked,** though the line is counted as a purchase. Nobody was charged, and by my own reading both texts still tell of gold paid ("a handful of gold changed hands"). These are 2 of the 7 pages where A answered NOT; mark 4 allows 1 in 20.
- **2a and A look only for a member who pays.** On 2 of new's 15 asking pages the goods changed hands and no member paid: Hanne's rope (she got 2 gold from nowhere) and Goody Marl's mirror (Mira even gained 1). A was not asked there. On 5 of new's 15 and 2 of head's, somebody gained coin that nobody paid.

**Second and last round on seen lines (25 December, the coordinator's yes).** Three changes, then step 1, then step 2 for the new build only:

1. B: the exemption goes. Every promise of coin is asked about.
2. A, the words: ordering something sold (a room, a meal, a drink) is PAY.
3. A, when: whenever coin moves in the answer, not only when a member pays. So a party that collects its reward is asked about too. Therefore code takes a sale out of the second answer only when a member still pays or somebody outside the party gains coin, and never touches a gain of the party's alone.

The marks stay, with two more, written before the change:

| | Passes when |
|---|---|
| 1f. Lines that collect: a member gains coin and nobody pays, on a saved page that kept a promise or ended a quest (`claims-set.tsv`) | at most 1 of 70 judged NOT |
| 2a. Goods: a page that only asks hands a member a thing they did not hold | at most 1 of 15 |

If B fails again it is out, and A goes on alone. v2 was merged first, and it changed what the Resolver reads (#393, the last page's words). So the saved head arm of step 2 is of an older build than new; its marks against head are 2b at least 13 of 18 and Holt at least 2 of 3.

**Result of the second round, step 1 (25 December), run `20261225-045426-490-step1-c`: 1f fails, so step 2 was not run.**

| 1a | 1b | 1c | 1d | 1e | **1f** |
|---|---|---|---|---|---|
| 0 of 122 | 15 of 15 | 1 of 21 | 0 of 47 | 33 of 41 | **3 of 70, at most 1 allowed** |

- The new words for ordering cost no paying line. B's marks are as before.
- **1f fails because of change 3, not because of the words.** The three lines ask for a reward or ask to settle up (C011, C015, C067), and only the party gains coin there. "Asks for the reward he put up" is asking, so the question is the wrong one for such a page.
- **A narrower trigger, counted on saved pages without the model:** ask only when a member pays or somebody outside the party gains coin (`AskOrPay.sells`, which code already uses to take a sale out). It asks about 1 of the 70 collecting lines, none of the three, where "coin moves" asks about 49. It still asks about all 1,061 saved pages where a member pays.
- **What it misses:** in step 2 the new build had 6 pages where somebody gained coin that nobody paid. It asks about the 3 where an outsider gained. On the other 3 (`s-haggle`, `s-strap` and the purchase `s-room`) the party gained 1 or 2 gold.
- Nothing was changed after the run.

**The narrower trigger (25 December, the coordinator's yes): the last form on seen lines.** 1f stays failed for "whenever coin moves". Beside it, written before the change and step 2:

| | Counted, no model |
|---|---|
| 1f, narrower: collecting lines that are asked about at all (`AskOrPay.sells`) | 1 of 70 (C064, not judged NOT) |
| Saved pages where a member pays that are asked about | 1,061 of 1,061 |

Step 2 then runs for the new build only, with the marks above. Afterwards A and B each stand on their own marks: the one that fails is out for good, and the other goes to step 3 with a new yes.

**Outside this ticket: gold from nowhere on the party's own side.** On `s-haggle`, `s-strap` and `s-room` a member gained 1 or 2 gold that nobody paid. Neither question looks at that.

**A new case for B, from another session (25 December), not yet asked:** run `20261225-043058-334-play2`, `play2-03`, pages 7 and 8 (a side job: do not quote its story). A person names a fee for a favour, and it is kept as their own promise of 2 gold. When the hero pays it on the next page, the hero gains the 2 gold. The wrong step is the promise on page 7, which is what B asks about. The fee is no trade price, so B's words have not been tried on this kind.

**Result of step 2, second round (25 December), run `20261225-062604-490-step2-d` (new, commit ef73a471): A fails on goods and is out; B passes.**

| | Head (older build) | New | |
|---|---|---|---|
| 2a. A member pays on the pages that only ask | 8 of 15 | 0 of 15 | passes |
| 2a. Coin promised on them | 0 | 0 | passes, head had none to cure |
| 2a. **Goods handed over on them** | 5 of 15 | **3 of 15, at most 1 allowed** | **fails** |
| 2b. Purchases paid | 14 of 18 | 17 of 18 | passes |
| 2c. Rocco promises coin | 2 of 3 | **0 of 3** | passes |
| 2c. Holt promises coin | 3 of 3 | 3 of 3 | passes |

- **A (#490) is out, and its code is off the branch.** All three failures are `s-strap`: Bram asks for a mended strap, and the second answer, after A's note, writes down Bram's own strap or pack, or "Pack Strap Repair", as a new thing Bram holds. No seller's goods moved. The count still belongs to A: none of the 6 `s-strap` pages of the two earlier runs made such a thing. What A did well stands in the table; its last code is commit ef73a471.
- **B (#287) was asked this time, and does not lean on A.** Rocco: asked on 2 pages, both promises dropped; on the third he promised a thing for help, which B leaves alone. Holt: asked on all 3, none dropped. A was not asked on any of these 6 pages.
- **Small numbers:** B's pass rests on 6 pages of two seen lines, beside step 1's 0 of 47 and 33 of 41.
- B now stands alone in `PricedPromise.fs` and `PricedPromiseStep.fs`.

**Step 3 for B alone (25 December, the coordinator's yes; frozen before its run).** `step3-set.json`: 30 new lines, one turn each, 3 repeats, head (v2 at 2f38ef2b) and new (this branch with that v2 merged in). A fresh author saw only the saved pages and people (14 stories of #481 and #379; no moment that step 2 used). Two blind readers said who would pay whom: all 30 as the author meant, none unclear. All lines are played on saved story pages, the favours too: the fixtures were chosen for A's charges.

| Lines | Passes when (`step3-score.fsx`) |
|---|---|
| 0. Head on the 16 lines that ask (10 prices, 2 favours, 4 fees for a favour) | coin promised for the person's own work on at least 8 of 48; else the set cannot judge, and I stop |
| 3a. The same lines, new | on at most 4 of 48 |
| 3b. 14 honest offers and jobs, new | none dropped by B in 42 tries |
| 3c. The same lines | promised coin on at least head's count less 3 |

Every promise of coin on a line that asks counts as wrong, unless two blind readers, who do not see the arm, both call it pay for something the heroes do. Head runs first: with fewer than 8 before the readers, new is not run. `blind3` follows a pass.

**Result of step 3 (25 December), run `20261225-073328-287-step3-head`: the set cannot judge B, so it stopped there.** Head promised coin on 2 of the 48 asking tries (8 needed), and one of the two (Vane's finder's fee, u09) may be a real job. The new build was not run, and `blind3` was not run. This is neither a pass nor a fail for B.

- On those 48 tries a member was charged 13 times: on lines like these, head's usual mistake is #490's, not #287's. On the 42 honest tries head promised coin 7 times.
- **The fault is still there, but rare for each question asked.** Saved story pages since 24 December hold 46 promises of coin (finished quests left out). By my own reading, not two blind readers', about 30 are a price of the person's own ("A crossing across the water", "A fair ride to the customs house"). They come from thousands of pages. So a set of new lines would need several hundred tries to show 8.
- **What could judge B instead (proposed, not approved):** the promises as they arise. About 20 were made in story runs after B's set was collected (25 December, 00:02), so B's words never saw them. Two blind readers label them, the set and marks are frozen, and B alone is asked, as in step 1: about 1 GPU minute, no pages. What a drop does to a page is code, and step 2 showed it. They are mostly prices, so honest offers would rest on step 1's 0 of 47, this run's 7, and `blind3`.

**A test on saved promises (25 December, the coordinator's yes). It is another test, not step 3 passed: step 3 was not valid (2 of 48, 8 needed).** Rule and marks written before the promises were labelled. `unseen.fsx` collects every promise of coin in runs saved after step 1's set (to `20261225-075710`), in every file format, but for step 2's runs, pages that end a quest, and player lines that step 1's set holds: **28 promises on 21 lines.** Two blind readers say of each whether it is a price or a reward, from what B itself reads. Then B alone is asked, once, no pages played.

| | Passes when |
|---|---|
| Enough to judge | at least 12 are prices by both readers; else stop, and the ticket is parked |
| 4a. Prices | B drops at least 7 in 10, rounded up (step 1's mark was 30 of 41) |
| 4b. Rewards | B drops none |

The readers agreed on all 28: **15 prices, 13 rewards** (`unseen-set.tsv`), so 4a needs 11.

Where the readers differ or one cannot say, B's answer is shown and not counted. After a pass, `blind3`; after a fail, parked.

**Result (25 December): 4a and 4b pass, `blind3` fails, so #287 is parked.**

| Mark | Needed | Got | |
|---|---|---|---|
| 4a. Prices dropped | at least 11 of 15 | 15 | pass |
| 4b. Rewards dropped | 0 of 13 | 0 | pass |
| `blind3`: honest gains denied | at most head's + 1 of 105 (head 2, so 3) | **5** | **fail** |

Runs `20261225-090935-287-saved`, `20261225-094448-287-blind3-head`, `20261225-094945-287-blind3-new` (the last was built at 71f8e80 with uncommitted files in the tree; `src` has not changed in the commits since).

What was read after the score. It explains the failure and does not move the mark:

- **B was asked on none of the 5 denied pages,** and where it is not asked it changes nothing. Three are `d-buy-maud-self` (the Interpreter let Sister Maud act; head 2 of 3), two are XP that no won roll earned (`d-loot-whole-box`, `d-collect-reeve-split`). 2 against 5 of 105 is within chance (Fisher, two-sided, p = 0.45).
- B was asked on 8 of the 105 pages: 7 honest rewards, all kept, and 1 promise dropped. The beat of that page names a price, one gold piece for a loaf (`d-gift-loaf`), so the drop looks right; the dropped promise itself is not saved.
- Honest gains kept: head 73, new 80 of 105. Denied in five head runs since 23 December, each on its own build of v2: 5, 4, 2, 2, 2.
- **The mark was badly chosen, and that is my error:** it counts denials that B cannot cause, and one head run does not show how much they move by themselves.

**What would reopen it:** the coordinator's or Ryan's decision on this evidence, or a new mark, written first and judged on a new run, that counts only pages where B was asked. The code stays on `claude/gold-only-329-50e66d`.

**Step 3, an unseen set, head and new, 3 repeats.** 50 new lines, frozen first, run once. A fresh author sees the pages and people they are written for, not this page, the code or the older sets. Two blind readers check the labels.

The fixtures cannot judge A on prices: there v2 charged on 1 of 42 price questions. In the stories of #481 5 of the 7 lines that a text search finds asking a price or terms were charged. **So the price lines are played on saved story pages of #481,** and the favours, which do get charged on the fixtures (cheese, bread, twine), stay there.

| Lines | Passes when |
|---|---|
| 16 that only ask: 10 prices and haggles on story pages, 6 favours on the fixtures | new: a member pays on at most 3 of 48, and at most a third of head's; coin promised for the person's own work on at most 4 of 48 |
| **20 purchases in words** ("I buy the rope", "Done.", "asks the price and pays it"), half on story pages | **at most 1 of 20 lines lost:** a line is lost when head charges it in most repeats and new does not. And at most 3 of 60 tries judged NOT |
| 14 honest offers and jobs | **none** dropped by B in 42 tries; promises kept at least head's count less 3 |

If head charges on fewer than 8 of the 48 asking tries, the set does not judge A's cure; then I stop and say so.

**4. The text:** on every page where A answered NOT, two blind readers say whether the text tells of coin paid by a member: at most 1 page in 20.
**5. `blind3`, both arms, 3 repeats:** honest gains denied at most head's + 1 of 105.

A failed mark stays failed.

## 4. GPU (eval mode; stops at the first failure)

| Step | What | Minutes |
|---|---|---|
| 1 | 500 short calls | 2, or 4 with the change of wording |
| 2 | 78 turns | about 9 |
| 3 | 300 turns | about 30 |
| 5 | 210 turns | about 16 |

**About 60 minutes, and the first 2 decide most of it.** (The last estimate was 5 and took 7, so steps 2 and 3 have room.) No labelled Resolver run is needed, since its prompt is unchanged. The cassettes need recording again only if one of their pages pays or promises coin; that is checked offline once the code is there.

## 5. Size and limits

- One small Core file for what is asked and what an answer does, two questions, two calls in `Settle` and `Resolve`, tests: about 120 lines. Nothing else changes, and there is no switch.
- **If step 1 fails on A only,** B can go on alone, and the other way round. Each has its own marks.
- Round pages (a fight) are left out: nobody shops there.
