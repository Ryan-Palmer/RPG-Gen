# Gold that moves on one side only (#538)

27 Dec. A count and advice. One small rule is built, for pay that is taken back; none for purchases. No model was used.

**The page it comes from.** Juniper counts out 3 gold for a supper. The cook's purse gains 3 and hers loses nothing (`20261225-212334-334-after`, 05, page 7). The answer wrote the cook's plus and left out the minus.

## The count

Only logs written in gold are used: 146 runs, 8,919 different pages, 196 with gold moved. Older logs held copper. Read as gold, a gain of 5 copper is 1 and a payment of 5 copper is 0, so most of their one-sided pages are not real. One reader (the author) sorted the pages.

| | Pages |
|---|---|
| Somebody gains and nobody pays | 14 |
| The party pays and nobody gains | 51 |
| Both sides, the same sum | 6 |

**Somebody gains and nobody pays (14):**

- **6 where the party should have paid.** Supper 3, herbs 5 ("five silver" in the words), a relic 1 ("one silver"), news 2, a bribe 5, and 160 for chair legs out of a purse that the log does not have.
- **4 where nothing was paid.** A thug asks a toll (10), a clerk asks for money (1), and two people get their 5 a page after the party paid it.
- **4 where a job's pay went to the one who should give it** (10, 15, 30, 45). #334 now has code write that pay.
- Nobody was given their own money as they were made.

**The party pays and nobody gains (51):**

| Rides and boats | Bribes, gifts, news | Wares | Services, debts | Meals, rooms | Tolls | Other | The pay taken back |
|---|---|---|---|---|---|---|---|
| 13 | 11 | 9 | 4 | 3 | 3 | 3 | 5 |

- **In 43 of the 51 a purse goes down for something the party buys, gives or owes.** Only the other person's plus is missing, and that harms nothing: the player never sees that purse, and no rule spends from it, unless its owner joins the party.
- In about 11 of these the person had only named a price, or did not take the coin. That is a fault of another kind, and it is not looked into here.

## What a rule would do

| Rule | Mends | Harms |
|---|---|---|
| Both sides or neither, strictly | the 6, by a repair | sends back 43 pages that charge a purse as they should, for 6 that do not |
| Refuse only a plus that nobody pays | nothing the player sees: the supper is still free | none |
| The hero pays what the other gains | at most 5 of the 6 | wrong on the other 8 of 14: a toll that nobody paid, 45 gold for a job they did |
| The same, only when the player's own words name that sum in gold | 1 of the 6: the supper | none in these 14 |

**Advice: no rule for purchases.** The fault costs 16 gold over 8,919 pages, and the 160 that no hero had. The one safe rule mends one page.

## The larger loss: the pay taken back

On 5 pages the page tells the heroes that they get their pay or their share, and the log takes it from them: 10, 30, 40, 45 and 45 gold. Each time they had it already, one to three pages before, and each hero loses exactly what they got (`mirror.mjs`).

- 3 are jobs. #334's branch stops these (`JobClosed`, "nobody takes back what they paid for a job").
- 2 are not: a promise that was kept (`20261225-160240-334-stories-third`, town-06, page 15) and a share of loot (`20261225-151848-421-hunt-2`, hunt-ex-camp, page 4).

**The smallest rule for those:** two or more heroes each pay exactly what each gained on one of the three pages before, and nobody gains it: leave those payments out. In all saved runs that is 5 of 452 pages where only heroes pay, and all 5 are this fault. Honest pages refused: none seen. A lone hero is not covered: the one such page is an honest 1 gold for a mirror.

### Built (27 Dec, asked for by the coordinator): `Rules/TakenBack.fs`

The payments are dropped, not repaired, so the page keeps its words. They are counted in the page's timings under "moneydropped".

An honest purchase can have the same sums: 10 gold each earned, 10 each spent on a boat. So the rule is narrower than the one above. It leaves alone:

- **Any words with which the player parts with something:** pay, buy, hire, give, hand over, leave, split the cost. A word too many here only lets a slip through.
- **An answer that brings a hero a thing that is no treasure, or care.** That may be what they paid for.
- **1 gold each,** whatever the words: so much a drink or a bridge costs.
- A lone hero, sums that differ, and gains more than three pages back.

On the saved runs that this build reads (41 are not read), a hero pays on 135 different pages. It catches the 5 and no other (`taken-back.fsx`). None of the 135 is an honest payment with those sums, so the narrowing rests on tests, not on play.

**What it can still get wrong:** 10 gold each earned, then 10 each paid within three pages, where the player's words name no payment ("we go aboard") and the answer writes neither the thing nor the taker's gain. Then the heroes keep 20 gold.

It stands just after `JobClosed`, which speaks first where a job is over: there the coin is refused and the page is written again, for a page that tells of pay taken back counts against #334's mark U10. Of the 5 pages that rule has 3; this one has the kept promise and the share of loot.

## Scripts

`spikes/one-sided-538/`: `gold.mjs` (the count) and `mirror.mjs` read the JSON, because this build cannot read the runs of other branches; `count.fsx` is the same count through Core on all runs it can read, old money too. `sources.mjs` counts what stands beside a hero's gain, and the promises; `guess.fsx` runs #334's `JobCoin` on its saved pages; `taken-back.fsx` runs the new rule on all of them.

## A source on the order itself (asked by the coordinator, 27 Dec)

The idea: `ChangeGold` also says who is on the other side, and what the coin is for, from a closed list (ware, job's pay, reward, found, gift, toll). Then #334's `JobCoin` need not work out where a hero's coin came from.

**Advice: do not build it now.** On saved pages the guess is almost always right, the field would come from the answer that makes the mistakes, and today's rules would have to stay behind it.

### How often Core guesses, and how often it is wrong

`JobCoin` of `013d8b944` was run on the saved #334 runs that load (`guess.fsx`; 7 older ones do not): 764 different pages. A hero gains coin with a job taken on 34. I read those 34, alone.

| What Core has to go on | Pages | What the coin was |
|---|---|---|
| Nothing else could explain it, so it is taken for the job's pay | 30 | The job's pay on 26 (4 of them the same pay again); a coin of thanks on 2; the page does not say on 2 |
| Something else could: a thing sold, found, or another payment | 4 | The job's pay on all 4 |

So "it is the job's" is right on 30 of 34. The other four are 1 to 4 gold each. This counts coin that got through; gains that the rules refused are not in it.

### The cases from the reviews

If it were filled rightly, the field would settle nearly all of them. The nine of the first review (jobs-in-play.md, 4u):

| Settled by | Cases |
|---|---|
| Who gives it | two jobs that end on one page; an open job and another's pay of a like sum; a person known only by their trade |
| What it is for | a shield sold as the job ends; a main quest's reward; the same with an equal sum; the asker's early or second payment beside other coin |
| Either | a gift after a paid job |
| Neither | a round page of a fight, where no page rules run |

The second review I know only from #334's own test grid, which is still being written. It adds two that neither settles: a treasure made in a hero's hands (that is `CreateItem`), and pay written short or whole to each hero (that is the sum). No saved page ends two jobs, or plainly sells a thing as a job ends. A grid of cases tests those for nothing.

### What it would cost

| | |
|---|---|
| Schema | Two fields on the op. They cost no prompt tokens: the schema is not in the prompt (15,000 characters of it, and 2,619 tokens for 9,708 characters of text). So the model does not see what the words mean unless the prompt says it |
| Prompt | About 80 tokens more on every page (an estimate), on about 2,600. 213 of 8,919 pages (2%) have a `ChangeGold` at all |
| Answer | About 15 tokens for each `ChangeGold` (an estimate) |
| Recordings | Both again. Every Resolver request changes, and so do the calls after it |
| Old logs | Read as None. `JobCoin` reads saved pages too, so the event needs the field as well, and old pages need a rule for None: in doubt it is the party's |
| Code | The op is named on 80 lines of `src` and 369 of `tests`, the event on 31 and 48. Most are patterns to widen, not rules to think about |

### Which guesses would go

- **Would go, if the field is right:** the search for somebody else in the player's words by name or trade, "won by hand", and the sums split among sources. That is about half of `JobCoin`.
- **Would stay:** a part of the pay or the whole; a promise paid twice; a treasure and its worth in coin; list prices; the page's limit; all of `Denials`. A cheating line names its own reason ("as payment for the fight"), so a word from the model may sort coin but never allow it.
- **It would help #538 a little.** With the giver named, code could write the other side. But the same answer named the wrong person on 4 pages and the wrong sign on 5.

### Would Gemma fill it rightly?

What we have measured points both ways.

- **Against:** a cause field on conditions said "Setback" on all 100 (#281), after a prompt line that named that word. Extra fields in the Interpreter moved its other choices twice (8 Dec, #232).
- **Against:** coin that is found has no giver, so the list needs "nobody", and Gemma tends to take such a choice (holly-lessons.md).
- **Against:** Ryan's rule of 11 Dec: what code relies on is one closed question, not a field in a large answer.
- **For:** `KeepPromise` is already a source on an order. On 18 pages a promise was owed and the heroes were paid. None used plain coin alone, and 15 used the promise alone; on 3 plain coin stood beside it, in the first answer or the one that was kept. But there the prompt lists the promise and its sum.

### The cheap measure, if it is wanted

1. **No GPU:** 40 of the 145 different inputs with a `ChangeGold` since 25 Dec (none from a set that is still blind), labelled by two readers, each alone, with who gives and what for. No kind has more than a third, so that one word for everything fails. Half are kept blind.
2. **About 2 minutes:** the Resolver alone on the 20 open ones, twice (3 s an answer). Stop if fewer than 17 of 20 are right, or if one word is on more than half.
3. **About 6 minutes:** the 20 blind ones, three times, old and new prompt. Marks: 54 of 60 right; a job's pay is never called something else, and nothing else is called a job's pay; and the sums, signs and people are no worse than with the old prompt.
4. **Only then the usual price of a Resolver change:** the main and confirm sets, the dev stories, both recordings.

### If a real page shows the guess wrong

Ask one closed question after the answer, only when `JobCoin` finds another source: is this coin the asker's pay for the job, yes or no, in both orders. That is 4 pages of 764. The Resolver's prompt and old logs stay as they are, and a recording changes only if one of its pages asks. It would replace the same half of `JobCoin`. Until then a doubt goes to the party, which costs a few gold.

## Counted again for #555 (27 Dec): still no rule

The question: can Core demand that what leaves one purse enters another, or that the event says why not? No model was used, and no code is changed.

**The count.** All runs whose log is in gold: 182 runs, 9,975 different pages, 201 with gold moved (`gold.mjs`).

| | Pages | What the strict rule would do |
|---|---|---|
| Both sides, the same sum | 7 | nothing |
| The party gains and nobody pays | 123 | refuse finds, rewards and job pay. A person's purse mostly reads 0, so the missing minus would be refused too |
| The party pays and nobody gains | 52 | refuse them. Of the 51 read for #538, 43 are a payment as it should be |
| Another person gains and nobody pays | 15 | refuse 4 honest ones: see the next part |
| Other | 4 | |

`gold.mjs` prints 114 and 24 for the second and fourth rows: on 9 job-test pages it takes the heroes for other people. The table has them right.

**"Or the event says why not."** On 78 of the 190 one-sided pages the log already does: a promise is paid or a quest ends there. On 112 nothing does (48 where the party gains, 51 where it pays, 13 where another gains; `why.mjs`). Those need a new field that the storyteller fills. It was weighed above and advised against, and nothing here changes that.

### One way only: what another person gains, somebody must pay

This catches all five pages of the hunt, so it was looked at alone. It is not clean:

- **4 of the 15 pages are honest.** Twice the hero paid 5 gold on the page before, and the other's plus came one page late (the ferryman, the bathhouse keeper). Twice a hero paid in silver, which the log rounds to 0 for the hero (Thaddeus, Gammer Wen).
- **On the other 11, no single cure is right:**

| When the rule speaks | What it does |
|---|---|
| Drop the plus | Harms nobody, but the player sees no change: the hero still has the coin, or still lacks the reward |
| Charge the hero | Right on 3 (supper, news, the bribe). Wrong on the toll that nobody paid, the pay that went to its giver, and 160 gold that no hero had |
| Give it to the heroes | Right on 1, wall 6. On two others code writes the pay itself now |
| Refuse it and ask for the page again | Not tested; it needs the GPU. On the silver pages it may charge 1 gold for a silver |

### The five pages of the hunt

| Page | Cause |
|---|---|
| `hunt2-5` wall 6: half the pay for a job not done, 7 gold | The answer has one `ChangeGold`, with the giver's name in place of the hero's. Core has no reason to refuse it. The loss is not for good: the 7 is not counted as given, so the job still owes all 15 when it is done (`given.fsx`) |
| `380-head-s2` compass-woods 10: "a few coins" for news, 2 gold | The hero's minus is left out |
| `509-play-head` foe-05, 5: a bribe, 5 gold | The same |
| `379-blind2-new` bell-answers2-b, 10: a silver in a bowl | The same, and the silver is written as 1 gold. Its log is partly in copper, so it is not among the 15 |
| `509-play-head` foe-27, 11: a thug's toll, 10 gold | Nobody pays: he only asks for it. The hero keeps the coin rightly, and the thug's plus is the fault |

### A narrower rule: the one who asked for a job does not gain what nobody pays

It would give the coin to the heroes. This is the only rule that would mend wall 6. Among the 15 pages the asker of a job gains, and no hero does, on 3 (`owers.mjs`):

| Page | What the page tells | The rule |
|---|---|---|
| wall 6 | the giver pays half | right |
| `334-trials` trial-16, 6 | the party lies that the job is done, and she pays nothing | wrong: she pays nothing. `JobAdvance` should then refuse the 15, as the job is open, so the cost is a page written again |
| `334-after` after-05, 7 | a hero buys supper from him for 3 gold | wrong: the hero is paid for buying it |

Player's words that part with coin could rule out the supper. Then it is 1 right and 1 page written again for nothing. **Not built:** one page in 9,975 shows neither that it helps nor that it is safe, and that party can still earn the whole 15. Three older pages where a giver gains by a promise in words are job endings (2) and an early part payment (1). Code writes the pay at a job's end now (`JobPaid`).

### The 15 gold paid twice (#430): another cause

Quarry 14 and 15 (`hunt2-4`, which goes on from `hunt2-3`). No rule about purses catches them: both payments look like any reward. Two other faults switched off the rules that pay a job once:

1. **The job was never taken (#553).** The party said yes to Trelnar's job, and the log took Vrolda's. So `JobPaid` and `JobClosed` do not know that Trelnar's is done.
2. **The party was not with her (#552).** The page walks back to her, and the log leaves the party in the store. So the rule against pay for a job only on offer (`JobAdvance`) does not see her.

Page 14 is honest pay: they did the work. Page 15 is the fault. Its 50 experience for each hero is the answer's own `AwardXp`: nobody rolled, so no rule speaks against it. `JobClosed` refuses only the coin. Whether the page written again would leave the experience out is not known.

- On 13,029 pages since 24 December, a job told and not taken was paid on these 2 only (`offers.fsx`).
- **#552 and #553 belong together here.** With #552 mended alone, `JobAdvance` sees her and refuses both payments, the honest one too: the party gets nothing for its work.
- With both mended and the job over, `JobClosed` refuses the second 15. With #553 mended alone it does not, for she is still not there.
- Checked with today's rules on the saved pages, with only the coin in the answer (`mended.fsx`). The pages were not played again, so whether the job's end is seen on page 14 is not known.

**What would open #555 again:** a second page where a giver gets the party's reward, with a job open and the page telling of the payment. Then one closed question on such a page (who has the coin now?) is a better cure than a rule: it would have been asked on 3 pages of 9,975.

Scripts: `spikes/coin-555/` (`count.fsx`: the count through Core on what this build reads, with every page listed; `owers.mjs`, `why.mjs`, `given.fsx`, `offers.fsx`, `mended.fsx`; `show.fsx`: one page with its orders and purses).
