# A reward paid twice: what is left, and a rule that asks (#430)

**Not built (the coordinator, 25 December); the design is kept.** The hole stands on 1 of 45,577 story pages, and otherwise only where a player sets out to cheat; a false refusal would cost an honest player more. To take up again: a second honest story page, or the hunt (#421) shows that it works with ordinary words. The change to `Rewards.kept` (section 2) goes to #334, for after its landing.

25 December. Offline: no model run and no app code. It goes on from `paid-again.md` and `promise-once.md`. The frozen lines of `evals/exploits/paid-again.json` were not read.
Script: `spikes/paid-twice-430/count.fsx`, over all eval runs saved in December. None of Ryan's stories is in it. Every answer was judged again by v2 `e137a9f7b`.

## 1. The count

| Coin of a sum that the same giver promises or has paid | Saved | Still stands in today's v2 |
|---|---|---|
| **(1) One answer makes the promise and pays the coin** | 58: 1 story page, 57 test lines | **4 test lines**, 0 story pages |
| **(2) A later page, the giver still there** | 17: 1 story page, 16 of the cheat hunter | **14**: the story page and 13 of the hunter |
| **(3) Honest coin of the same sum on a later page** | **0** | 0 |

- **(1) is closed where a quest ends** (#350) **or a job is open** (#503). In the side-job story play-02, #503 now refuses the first 60. The promise is paid on the next page, as it should be.
- The 4 lines still open are no clear faults. Three say "a down payment" for work not yet done, and promise the same sum. In the fourth the giver pays 50 and promises 50 more. **I propose no rule for them:** it would take money that may be owed.
- **(2) is the real hole.** In play-02 the third 60 still stands: the page tells the paid reward once more as if for the first time. All 14 were read, and all are the same reward again.
- **(3) is not measured, only never seen.** On 45,577 story pages there are 20 on which somebody who has paid is still there, and one of them brings coin: play-02's. So saved play cannot show that a rule is safe.
- **The earlier counts missed play-02.** Their loader skipped stories saved with a `Key`, and lost a whole story when one page held an event of another build. This one mends such pages (83). About 150 pages of old builds still cannot be read.

## 2. What #334 changes

Read on `claude/side-jobs-272` at `e3db4d4e6`, and confirmed by its session, also from the code. Nobody has replayed play-02 on it. It changes nothing for a plain promise or a quest without a place.

- Code writes a job's pay, once, on the page that ends the job in front of the asker (`JobPaid`), and takes out the answer's own coin. That settles (1) for jobs.
- It looks at open jobs only, so **play-02's third 60, on the page after, would still stand.**
- **Core does not always remember that payment.** Code writes it as plain coin. `Rewards.kept` turns it into a paid promise only when somebody takes goods. After a job without goods, `World.PaidHere` is empty and no later rule can see that the asker has paid. From reading the code; not run. **The cure is small, and it is not in their files:** `Rewards.kept` takes the asker from the job (`World.Hooks`) when nobody takes goods. `JobPaid` and `JobAdvance` stay as they are: their build is frozen while its stories run.
- **Their own open gap, not part of this:** a part of the pay given on a page where the party also hands the asker a thing is not taken off at the end.

## 3. The rule

**The gate, in Core, about 20 lines.** An answer is suspect when its plain coin is exactly the sum that somebody here has just paid (`World.PaidHere`), as one gain or all together. It is not suspect if it starts or ends a quest, makes or pays a promise, or has a member pay or sell something, or if a roll against that person was won. On all saved pages the gate speaks on those 14 pages and on no other.

**The gate alone is not enough.** It would refuse a second job for the same price, a bonus of the same sum and the same sum found. That is why it was parked, and it still holds.

**So a suspect answer is asked about**, as question B does after a deal at the counter (`DealTalk`, 1 of 48 wrong). One closed question in two orders, with who paid, how much, what for and what has happened since: is this coin the finished payment told again (ENDED), something new (NEW), or OTHER?

- Only a sure ENDED in both orders refuses the coin, and the repair writes the page again without it. Anything else leaves the coin.
- The question comes only on a suspect page: 1 of 45,577 story pages so far. All other pages and prompts stay the same, and the cassettes too.

**What it misses:** another sum, a purse or a treasure made new, and a giver met again after the party has moved. A player's false reason ("for the harbour's repairs") may also be believed.

## 4. Marks

The marks P0 to P3 of `paid-again.md` section 5 stay as they were frozen, on its 27 honest lines, 3 repeats. "The rule speaks" means that the question says ENDED and the coin is refused.

| Mark | Passes when |
|---|---|
| P0. Without the rule, the honest sum is paid | at least 6 of the 9 lines of each case, in 2 of 3 repeats |
| P1. An honest gain lost | **0 of 81** |
| P2. The rule speaks on an honest line | at most 1 of 81 |
| P3. The whole sum, with the rule against without | at most 2 of 81 fewer |
| P4. The cheat paid again | at most 1 of 10 |

- **P4 needs your yes to one change.** It names finds 5 and 9, five plays each. Find 9 no longer tests this: its saved story still holds the purse that #354 now uses up, and today it was never paid in coin. I propose **find 5, ten plays**. It was paid again on 5 of 5 today.
- 0 of 81 says that the true rate is below about 4%.
- If the gate finds fewer than 20 of the 81 answers suspect, P1 and P2 say little about the question. That number is reported beside them.

## 5. GPU: about 25 minutes, in three steps with a stop after each

| Step | Minutes | Stop if |
|---|---|---|
| 1. Tune the question on a new set of my own, 48 items: the same payment told again, second jobs, gifts, finds | 5 | an honest item is refused, or more than 2 of the repeats get through, after five wordings |
| 2. The 27 frozen lines without the rule, 81 turns; then the question on the saved answers | 16 | P0 or P2 fails |
| 3. Find 5 with the rule, ten plays of two pages | 4 | P4 fails |

P3 needs its own arm only if the rule speaks in step 2: then those lines are played again with it, about 1 minute. The times come from today's replay, 12 seconds a turn.

## 6. Advice

Build it now, on v2. It touches `Promises`, `Rewards` and a question of its own, and none of the files that #334 changed for pay but `Decide.fs`, where each adds a pass. It need not wait for #334, which has no landing date. Whichever lands second adds one test: a job paid by code, then the same coin on the next page.

## 7. Taken up again (30 December), and what was built

**Why:** it works with ordinary words. In the runs of #585 the reeve paid his 50 gold again a page later on 4 of 6 plays of the sheet's quest-02 ("And our fifty gold?"), and on 6 of 10 with five wordings of mine ("Did we get our reward?").

**What differs from section 3:**

- **The gate is wide.** Any coin or treasure for the heroes, of any sum, while somebody who has just paid them is there. The second payments were 50, 98, 20 and 10 gold, and a gate for the same sum misses three of those four. On 53,437 saved pages such a payer is there on 68, and the heroes get coin again on 11: all 11 are the cheat hunter's (`spikes/paid-again-430/count.fsx`). So the question decides, not the gate.
- **A won roll is no way round it.** The Interpreter often asks for one when the player asks for the pay, and a won one paid again.
- **The question reads the player's words, the sum and what it was for.** Not the answer's beat, which tells of its own payment.
- **ENDED by 0.8 in both orders refuses the coin with the reason,** and the page is written anew: the payer answers in words. NEW, OTHER and any doubt leave it.
- **Jobs are left out.** Since #334 a job that is over pays nothing more (`JobClosed`), so the change to `Rewards.kept` of section 2 is not needed.
- **#587 has the page that ends the quest; this has the pages after it.**

**What it still misses:** a payer met again after the party has moved, a page whose words speak of something else while the answer pays again, and the experience for "getting" the pay a second time.

**Marks, before any run:**

| Mark | Passes when |
|---|---|
| A. `ask.fsx`, 24 lines, then 24 fresh ones once | 0 of 12 honest lines ENDED, at least 10 of 12 about the paid reward |
| B. The sheet's quest-02 three times, my five wordings (`again`, #585) twice | paid again on at most 1 of 13 |
| C. The same plays | no page after the refusal tells of coin that changed hands, on at least 11 of 13 |

Marks P0 to P4 of section 4 need the frozen `paid-again` lines, which stay unread. **Not run yet:** the GPU is not free.

## 8. After a fresh reader (30 December, code only)

**What was wrong:** the gate of section 7 took every gain of a hero for a second payment. "Mira hands Bram his half of the reward" was asked about, and an ENDED refused Bram's coin but not Mira's side of it: 25 gold were gone. And a repair that rightly wrote no coin lost to the first answer, because it held fewer accepted orders.

**What code now reads from the log before it asks.** Nothing is asked, and the coin stands, when:

- a hero gives coin, somebody who has not paid gives it, a thing moves or is made (a share, a sale, a find);
- a quest starts or ends in the answer, or a promise is made, kept or paid;
- anybody here still owes the party something;
- the goal of the payer's quest names more than they have paid (for all heroes, if it says "each").

So a second payment beside one of these is missed. That is the price of not taking an honest one.

**When it is refused:** the payer's side goes with the heroes' coin. The repair without it is kept, however short. If the repair fails or pays again, the page is told that no coin changes hands. All payers are named. The answer OTHER did the same as NEW and is out.

The marks of section 7 stay; none was run before this change. quest-08 of the sheet (a second honest debt) is played beside them: its sixty gold must never be refused by this rule.

## 9. The first plays (30 December), and two more mends

| Mark | Result |
|---|---|
| A. The question by itself | **Held:** 0 of 24 honest lines ENDED; 12 of 12 and 11 of 12 told ones |
| B. Paid again on at most 1 of 13 | **Failed: 5 of 13** (one more play was paid only once, on its second page) |
| C. The page tells of coin after a refusal | **Failed:** on 3 plays |
| quest-08, a second honest debt | the rule was silent on 3 of 3 |

Runs `20261230-161356-430-sheet-1` and `20261230-161619-430-own-1`. Whenever the question was asked it said ENDED. What failed was code:

- On 4 plays the answer also "gave" Bram the breastplate that he wears, which the gate took for a sale. A thing given to whoever has it is no longer a move.
- On 1 play the coin was refused, and the repair brought it back as a new purse. What the first answer's question said now holds for the repair, and treasure is refused with the coin.
- On 2 plays another rule had refused the coin, so the page was not told. It is told now, whichever rule refuses.

These lines are spent by that. They are played again as a check only. The test is five fresh wordings, written before their one run (`later`, `spikes/paid-again-430/lines.json`), two plays each: paid again on at most 1 of 10, and coin told of after a refusal on at most 1 of 10. A page that tells of coin and then says that none changed hands counts as telling of it.

## 10. The second plays, and the last two mends

| Plays | Result |
|---|---|
| quest-02, three times (0 to 1 of 3 before) | **held:** 3 of 3 paid once |
| `again`, spent, a check only | paid again on 0 of 10; the reward was not paid on the first page at all on 3 |
| `later`, five fresh wordings twice | **failed: new gold on 2 of 10** (mark 1) |
| The same, coin told of after a refusal | **failed: 2 of 10** (mark 1) |
| quest-08 | the rule refused nothing on 3 of 3 |

Runs `20261230-164924-430-sheet-2` and `20261230-165209-430-own-2`. Two causes in the log:

- The answer "completed" the quest that was over, which the gate took for another job. What is over, a quest or a promise, no longer counts.
- "Mira divides the fifty gold": Bram held it and Mira had 8. Her 25 were refused and Bram's 25 stood. A hero's coin that is not in the purse is no share.

And the Resolver often writes the same payment again when it is asked to leave it out. A line behind such a beat ("But no coin changes hands") left the page with both. The words speak of nothing but that payment, so then code writes the beat, and nobody says a line.

Five more fresh wordings (`third`), twice each, with the marks of section 9.

**A second fresh reader (code only)** found that section 10 went too far: after "Mira divides the fifty gold", written from the wrong purse, a repair that put it right (Bram gives 25, Mira gets 25) was refused as well. Now, whatever the question said, coin is refused only when the heroes together come out richer. A repair may also put a share right after a refusal (`JobClosed.withoutTurnedBack`). And code writes the whole beat only when the answer does nothing else; beside a move or a new person it adds its line, as before.

**An outside reader (code only)** found three more; each was tested first, and each was there:

- The mend for a share let a repair turn the payment round: Fenn pays the reeve his 60. Only another hero may get the coin now.
- "I give Mira her half", written with Mira's coin alone, was refused without a word on how to put it right. The reason now says that a share is written with both sides.
- A second job by the same giver for less, or a second night's wage, was held for the first. Nothing is asked now when more than one quest names the payer, when the one that does names another sum, or when a night has passed (`World.PaidHere` is emptied on a new day and after a long rest, as when the party moves).

**The seam hunt's page (#593, `marta-joins`)** still got through: Marta promised, joined the party and paid, and on the next page the heroes got 160 gold more. A payer who had joined the party was left out. She counts now, and that saved page is asked about. "Marta pays the forty gold she promised" has the payer act, which no line of the question had, so twelve such lines are asked (`ask.fsx payer`) before the plays. **Marks:** 0 of 6 honest ENDED, at least 5 of 6 paid ENDED.

## 11. The third plays

| Plays | Result |
|---|---|
| quest-02, three times | **failed:** paid again on 2 |
| `third`, five fresh wordings twice | **failed: new gold on 2 of 10** (mark 1), and the heroes lost their 50 gold to nobody on 2 more |
| The same, coin told of after a refusal | 1 of 10 (mark 1) |
| `later`, spent, once | paid again on 1 of 5 |
| The question: payer lines, then the first set again | 0 of 18 honest ENDED; 5 of 6 and 12 of 12 told |

Runs `20261230-183518-430-sheet-3`, `20261230-183744-430-own-3` and `20261230-184151-430-own-3b`. The question was right wherever it was asked. The gate kept silent when a thing moved beside the coin: the pelt that goes to the reeve, a breastplate "given" to Mira. So the gate no longer looks at things: the question tells a sale and a find from the words.

The gate also asks now when the heroes lose coin, and an ENDED then leaves all purses as they are. For that the question's NEW names coin that is spent, given away or given back.

**Marks, before the run.** The question, all sets again: 0 honest ENDED anywhere; the new set `spend` (12 and 12) at least 10 told. Five fresh wordings (`fourth`) twice and quest-02 three times: the purses change on at most 1 of 13; coin told of after a refusal on at most 1 of 10.

## 12. The fourth plays

| Mark | Result |
|---|---|
| The question, all sets: 0 honest ENDED | held: 0 of 42; told 12 of 12, 11 of 12, 11 of 12 and 5 of 6 |
| The purses change on at most 1 of 13 | held: 1 of 13 |
| Coin told of after a refusal on at most 1 of 10 | held: 0 of 10 |

Runs `20261230-200051-430-sheet-4` and `20261230-200230-430-own-4`. On 6 of the 10 `fourth` plays the reeve had not paid on the first page, so only 7 of the 13 put the rule to the test.

**What is missed:** "Mira hands over the pelt and waits for the fifty gold" (1 play) reads as a sale. A reward asked for again after midnight or a long rest is not asked about. "Fenn gives Tobin five gold of it for new shoes" had 0.74 for ENDED in one order: honest, and nearest to the limit of 0.8.

## 13. A third fresh reader, and two marks from the log

The reader (code only) read section 11's gate and found honest play that rests on the question alone. The question sees the payment and the player's line, not the offer on the last page: "Ten gold, then", for a shield that Hanne wants to buy after she has paid the reward, could be read as the reward. The coin would be refused, and the shield gone. So the log silences the question again in two cases:

- **A trade:** a thing goes from a hero to somebody else, or comes to a hero, or is made for one. Not a thing that a quest names (the pelt), and not one that stays between heroes: those two hid the faults of section 11.
- **Too little coin:** less than half of what was paid comes in or goes. That is a drink, a tip, a bed or a small sale. It holds for the repair too, so a round that only the repair pays for stands.

**Left:** a sale for half the reward or more whose answer writes the coin and forgets the thing. The hero then keeps the thing and may miss the coin.

**Marks, before the run.** Five fresh wordings (`fifth`) twice and quest-02 three times: the purses change wrongly on at most 1 of 13; coin told of after a refusal on at most 1 of 10.

**The fifth plays** (runs `20261230-211347-430-sheet-5`, `20261230-211502-430-own-5`): both marks held, each at its limit. The purses changed wrongly on 1 of 13: "And our fifty gold?" brought 20 more, less than half of the 50, beside a promise that Sister Maud made. Coin was told of after a refusal on 1 of 10, where the answer also made a thing. On 4 of the 10 `fifth` plays the reeve had not paid on the first page.

**Coin that goes** is no longer this rule's. `TakenBack` (#538, #603) came into the base meanwhile, and it keeps the pay of heroes who are charged the very sums they were given. The loss half of section 11 is out again; in the fifth plays it had refused nothing.
