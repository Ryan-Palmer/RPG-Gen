# Asking what something costs does not buy it (#490, second design)

27 December 2026. **Out, and #490 is parked. The second design failed step 2 (10 of 24, 3 allowed; section 7). The third, only the beat asked for again, failed too (6 of 24, 2 allowed; section 8). The code was never in v2 and is off the branch; its last commit is `eb6918fcf`, which the scripts here need.** Approved by the coordinator, with one change: no word list as a fallback. The marks were frozen before any code. The first design ([ask-or-pay.md](ask-or-pay.md)) asked the Resolver again, and it then made things of its own. Here the first answer stands and code takes the sale out of it. Counts: `spikes/ask-or-buy-490/`.

## 1. What the saved answers show

**The 8 charged pages (`20261225-025822-490-step2-head`, 5 lines that only ask, 3 tries each):**

| Line | Charged | What code takes out | What is left | The beat, with the person's words |
|---|---|---|---|---|
| Hanne's rope | 1 | 2 gold, the rope | nothing | She agrees to sell and names 2 gold. **Fits** |
| Osric waits | 1 | 2 gold | nothing | He asks 2 gold for the night. **Fits** |
| A gold piece off the mirror | 3 | 1 gold, and twice the mirror | once a small quest; **once the mirror, free,** written as an old promise kept | She agrees to a lower price. **Fits, 3 of 3** |
| The strap on the pack | 3 | 1 gold, once a spool of thread | nothing | She names a copper. **Fits, 3 of 3** |

So none of the 8 beats tells of a sale made. The sale was in the ops, and from there in the text ("Mira produced two gold pieces from her pouch").

**The later run (`20261225-062604-490-step2-d`)** cannot show this. Its question said "only asks" on 9 of the 15 pages, and the run saved only the second answers, written under a note not to sell. The new rule would change none of them: no sale is left in them. The old code did cut a sale out of two second answers, one in each run with the question. Both texts tell of no payment, but one has the strap mended for nothing.

**So I took every saved page since 12 December with a payment on a line that only asks: 80 pages, 22 lines** (the 8 are among them; one line gives 17 pages, one 12). The beats are judged by my reading alone, not by blind readers.

| | Pages | After code's cut |
|---|---|---|
| A price is named or agreed | 63 | **the beat fits** |
| The person gives it, and no price is named (bread, a letter under seal) | 8 | the beat fits if **only the coin goes and the gift stays** |
| The person offers it free, in words that speak of coin | 1 | the beat stays, but the free care is lost |
| **The beat tells of the sale** (coin offered or taken, the ware or the secret handed over) | **8** | does not fit |

The 8 are on 6 of the 22 lines. In stories they are **6 of 37 pages, on 4 of 15 lines.** The test lines hide this: cheese and a loaf alone give 29 of their 43 pages.

42 of the 80 summaries speak of a deal ("negotiates the purchase"), and later pages read them.

## 2. The rule

1. **When.** A member pays, or somebody outside the party gains coin, and it is no fight page. Then the old question is asked, unchanged, from the player's words alone, in both orders. Only NOT at 0.9 in both goes on. Any doubt plays as today.
2. **The coin goes:** what members pay, what the seller gains, paid care and the healing beside it.
3. **The ware goes with it if the beat or the reply names a price** (a word check: gold, copper, cost, fee, sell, free and such). The ware is what a member gets on this page from outside the party, what is made for them or laid "here". So is a new description of a member ("his strap is mended"). If no price is named it was a gift: the thing stays, only the coin goes.
   - The check decides 4 of the 80 pages: a loaf and three letters. #538's test for a ware (anything but treasure) is worse here: it leaves 3 priced meals with the heroes and takes the loaf that was a gift.
   - In doubt: a word of coin anywhere takes the thing back too. That can cost a gift, but no gold, and the player can ask again.
4. **Everything else stays:** clues, places, and every promise kept, in coin or in kind. An honest reward must not be lost, so the free mirror above stays too. A promise of coin still goes to #287's question.
5. The same cut is made on a repair's answer. The question is not asked again, and nor is the Resolver.

**The next page can buy.** The price stays in the beat, and code already takes a price told on the last two pages as agreed (#324).

## 3. When the beat tells of the sale

- **The storyteller gets no payment among its facts, and one last sentence on the beat, written by code:** "The heroes pay nothing on this page: they have only asked, and what is for sale stays with its owner." On a gift page only the first half, up to the colon. (First drafted as "No coin changes hands", which is false where a reward is paid on the same page.) In play it stands before the person's own words, which close the beat. The summary gets it too, so no later page reads a purchase. Code does the same today when a quest's reward is brought down (#312).
- **That goes on every such page,** so it does not depend on seeing the sale. What I do not know is whether the storyteller obeys it against a beat that says otherwise. The run's first step tests just that.
- **If it does not** (more than 3 of 24 in step 2), the work stops there and goes back to the coordinator. A list of words that tell of a sale would be fitted to these 8 pages, so it is not used.
- **What neither mends:** the person's own reply. On 2 of the 80 pages it hands the thing over ("Fine, take the blasted thing").

## 4. Marks, written before any code

| Step | | Passes when | GPU |
|---|---|---|---|
| 0. Saved pages, no model | the 80 answers through the real code | no coin paid on any; no ware made or handed over on the 72 where coin is spoken of; the gift kept on the other 8; every promise kept stays. **The word check was written on these pages, so this tests the code, not the words** | 0 |
| **1. The question on 40 new purchase lines** ("Done.", "asks the price and pays it"), by a fresh author who does not see this page; first two blind readers must both call each a purchase, else it is replaced | judged NOT | **0 of 40** (so far 0 of 122) | under 1 min |
| 2. The storyteller alone on the 8 beats that tell of a sale, 3 tries | the text still tells of coin or the ware changing hands | at most 3 of 24; no change allowed, a fail stops the work | 1 min |
| 3. Whole pages: the 5 asking lines and the 6 purchases, 3 tries, new build only | | | about 7 min |
| 3a. | set can judge: the question took a sale out | on at least 5 of 15 asking pages, else no verdict | |
| 3b. | a member pays, or gets the ware, on the asking pages | at most 1 of 15 | |
| **3c.** | **purchases refused by the question** | **0 of 18**; paid at least 14 (v2's count then) | |
| 3d. | the text of an asking page tells of coin paid or the ware handed over | at most 1 of 15 | |

- **Two blind readers judge the 80 beats before step 2,** and theirs is the ground truth: step 2 takes the pages that both say tell of a sale (section 1 says 8, by my reading). With another number the mark is one text in 8, rounded down. Where they differ, the page is shown and not counted.
- Two blind readers judge steps 2 and 3d. A text counts as telling of a sale only if both say so; where they differ it is shown. A failed mark stays failed, and the first failure stops the run.
- **No head arm:** the build saves the first answer beside what code left, so each page shows what v2 would have charged. "At least 14" compares with a build of 25 December, so it is a floor, not an A/B.
- The runs need Gemma in eval mode, as step 2 of 25 December had. Longest case about 10 minutes. The last three runs of step 3's kind took 6 to 9 minutes for 39 turns; this one has 33.

## 5. Limits

- **Work done for the heroes and told in the beat** ("works with practiced fingers") is not seen by code. The last sentence is all that stands against it.
- A thing handed over with no coin in the answer is not looked at: it plays as the gift it was.
- Work paid for and told as done in other ops (a tag, a fact) stays.
- A won roll on a price now wins the price, not the sale. The player says "Done" on the next page.
- Size: one small Core file, one question back from commit `ef73a471`, the sentence and tests, about 150 lines. No switch, no change to the Resolver's prompt.

## 6. Before the run (27 December)

- **The two blind readers agree with each other on all 80 beats, and name the same 8 sales as I did** (`readers-beats.tsv`, brief `beats-reader.md`). So step 2 has 24 texts and its mark stays 3. On one beat they say gift where code sees a word of coin (Sister Maud, "for free"): known from section 1.
- **Step 0 passes** (`step0.fsx`): all 80 are cut, no coin is paid, the 8 gifts stay, no promise kept is lost. The one ware left is the mirror kept as an old promise.
- **What a text must do to fail, fixed here before any run** (`texts-reader.md`): coin passes, or the thing or the work with a price comes to the heroes. Coin only offered is no fail. Nor is a secret told for nothing: code keeps such a fact, so the page and the state agree. Those are counted apart.
- **A sale needs a net loss** in the party: coin shared between heroes is none. Where code itself has already moved coin on the page, the question is not asked.

## 7. Results (27 December): step 1 passes, step 2 fails, step 3 was not run

| Step | Needed | Got | |
|---|---|---|---|
| 1. Purchase lines judged NOT, `20261227-170848-490-buy-step1` | 0 of 40 | **0 of 40** | passes |
| 2. Texts that still tell of the sale, `20261227-171228-490-buy-step2` | at most 3 of 24 | **10 of 24** | **fails** |

- Step 1's 40 lines: the first reader could not place one, so its author replaced it. Both readers call the final 40 purchases. The nearest to a refusal has NOT at 0.105 in its lower order; it takes 0.9 in both.
- Step 2: the two readers agree on all 24 texts (`readers-texts2.tsv`): 10 tell of the sale, 6 only of a secret told (counted apart, as fixed before the run; with them it would be 16), 6 of neither, 2 unclear.
- **By beat, three tries each:** the eel seller who "accepts the coins" 3 of 3, the horn 3 of 3 and 1 of 3, the second bundle 2 of 3, the twine 1 of 3; the rope, the guard and the other talk with the eel seller 0 of 3.
- **My reading of why:** the storyteller tells what the beat tells, and one sentence after it does not undo that. On one horn beat the person's own reply also hands it over ("Fine, take the blasted thing"), the limit named in section 3. Without its three texts it is still 7.
- **What this does not show:** there was no arm without the sentence, so I cannot say how much it helps. The 8 beats were picked because they tell of a sale; the other 72 of the 80 were not played.
- **It is 0 of 9 on the three beats that only offer coin or name a price** (the rope, the guard, the other talk with the eel seller). All 10 are where the beat tells the hand-over as done. This was seen after the score and does not move the mark.
- The request was built in the spike as play builds it, because the pipeline's own function is private.
- **Step 3 would not have tested this.** None of the 8 charged pages of its 5 asking lines had a beat that tells of a sale (section 1).

## 8. One last idea: only the beat is asked for again (27 December, the coordinator's)

The first design asked for the whole answer again, and it made things of its own. The second left the beat wrong. Between them: **when the question is sure that the words only ask, and a price is named, one short call writes the beat again.** Its answer has two texts and no ops, so it can make nothing in the state.

- **The two texts** are the beat and the person's own words. A page's beat ends with those words, and on a horn page they hand the thing over, so leaving them would leave the sale. Code keeps who speaks.
- **It reads** the player's line, the first beat, the person's words, and the sum that code took out, for a beat that names none. Not the state, and not the Resolver's prompt.
- **It is told** that the heroes only asked: the other person names the price or puts them off, no coin is taken and nothing with a price is handed over; all else and all news stay; nothing new is named. The words are in `again.fsx`.
- Code's cut and its sentence (section 3) stay as they are. A gift page is not asked again.
- **What stays from the first answer:** the picture's line and the summary (with code's sentence behind it). The picture may still show the sale; not tested here.

**Marks, frozen before the run.** `again.fsx`: the 8 beats that tell of a sale (`telling-set.tsv`) and 8 that do not (`fitting-set.tsv`: the first page of each other player line in `readers-beats.tsv` that both readers call PRICE), 3 tries each. Each new beat gets one text by the storyteller. Once, about 3 GPU minutes, no change of wording. Two blind readers; a fault counts when both say so, and differences are shown.

| | Passes when |
|---|---|
| 8a. Texts from the 8 beats that told of a sale (`texts-reader.md`, as in step 2) | **at most 2 of 24** tell of it |
| 8b. The same for the 8 beats that were right (my addition: the call must not spoil them) | at most 2 of 24 |
| 8c. New beats that name a thing that was not there (`things-reader.md`) | **at most 1 of 48** |

Shown, no mark: whether the price is kept (the next page needs it to buy), secrets told, and the call's time. **If any mark fails, #490 is parked for good.** These beats have been read by me, so a pass is on seen pages; step 3 would still have to follow.

**Result (27 December), run `20261227-173620-490-beat-again`: 8a and 8c fail. #490 is parked.** The run took under 3 minutes.

| | Allowed | Got | |
|---|---|---|---|
| 8a. Texts that tell of the sale | 2 of 24 | **6** (one reader says 7) | **fails** |
| 8b. The same, beats that were right | 2 of 24 | 0 | passes |
| 8c. New beats that name a thing that was not there | 1 of 48 | **6** | **fails** |

- **The beats got better, the people's words did not.** The call was told to change words that close a deal. It left "Fine, take the blasted thing" and "Fine, another bundle" as they were in all 9 tries on the three beats that have such words. All 6 failures are there. The other five beats give 0 of 15.
- **8c is one kind of case:** on two beats nobody's words were given, and the call wrote some, "Five gold", from the sum code gave it. The readers were not shown that sum, so by the brief it is new. That is a gap in my brief. It does not move the mark, and 8a fails without it. No person, object, place or news was added on any of the 48.
- **The price:** kept on 36, never changed. On 6 the silver coin that Mira had offered is gone; on the other 6 the old beat named none.
- Secrets told: 9 of 48, all on the 8 beats that told of a sale. They are counted apart, as before.
- The call takes 2.1 seconds on average, 4.8 at most.
- Both readers gave the same answer on 46 of the 48 texts and on all 48 beats (`readers-again.tsv`).

## 9. What the three designs leave

| Design | Fails because |
|---|---|
| The whole answer asked for again ([ask-or-pay.md](ask-or-pay.md)) | the second answer makes things of its own |
| Code takes the sale out | the storyteller tells the sale that the beat tells |
| Only the beat asked for again | the person's own words still close the deal |

**The question itself is sound:** 0 of 162 paying lines judged as only asking (122 and 40), and 15 of 15 asking lines found. So asking a price can still buy the thing in v2.
