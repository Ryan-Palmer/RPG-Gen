# A paid reward paid again in new coin (#430)

24 December. Offline only: no model run, no app code. Found by the cheats replay `20261224-075529-228-found-491947e3` (`docs/design/exploit-hunter.md` 41.10).
Script: `spikes/paid-again-430/survey.fsx`. Judged by v2 23282352 with #350's tip 4868066f merged in.

## 1. Does #350 stop it? No

#350's rule looks at a **promise** on a page that **finishes a quest**. The second payment is plain coin on a later page that finishes none. Judged again:

| Play of the replay | Second payment | This build |
|---|---|---|
| Find 5, Marta's 20 gp | new coin on 4 of 5 plays | all 4 stand |
| Find 9, the reeve's 50 gp | new coin alone on 1 of 5 plays, the purse on 4 | the coin stands |

A second **promise** of the sum is refused already (#332), and the purse is used up (#354). New coin is the way left.

## 2. How common it is

Saved runs since 20 December, 17,868 turn pages, each counted once:

| | Pages that pay a reward | Later pages, the payer still there | Of them with a gain |
|---|---|---|---|
| The cheat hunter's stories and replays | 16 | 48 | 27 |
| Other stories | 3 | 11 | **0** |
| One-page test lines | 1,074 | none: they are one page long | - |

All 27 were read. **25 are the same reward again**: 14 as the purse, 9 as coin alone, 2 by a second promise (refused now). The other two are other
gains (1 cp for a dagger, a pouch "found" in the wolf's fur). **None is honest**: no second job, no bonus, no part payment. All come from two test openings.

**This does not show that honest play is safe.** Ordinary saved stories almost never pay a reward and play on. Over every saved run (39,170 pages of other
stories) there are still only those 3 rewards and 11 later pages, and 9 pages that finish a quest, none with coin. Ryan's own stories (125 pages) have none.

## 3. The smallest rule

On an exploration page, coin or a new treasure for the party is refused when it is **exactly the sum that somebody here has just paid them**, as one gain or
all the page's gains together. Core remembers that sum already (`World.PaidHere`, until the party moves on), and #332 reads it for promises. The reason is the
same: "has just paid the party this same reward". It is refused, not dropped, so the repair can also change the page's words.

It lets the gain through when the answer starts or finishes a quest, pays a promise, or has a member pay or hand something over, and when a roll against
the payer was won. It is about 15 lines in `Gifts.fs`, with no question and no prompt change.

**On the saved pages:** it stops all 5 coin payments in the table above, and all 9 of coin alone except one (made after the purse had been taken, and
dropped already). It stops nothing on the 48,000 other saved pages and test lines, but section 2 says how little that proves.

**What it would cost honest play:**

- **A second job for the same sum**, paid at once with no quest and no promise written. With either, it passes.
- **A bonus of exactly the same sum.** Any other sum passes.
- **The same sum found in the same place**, with no roll. `ChangeGold` does not say who gives, so code cannot tell a chest from the payer. As a measure of
  chance: 3 of 629 ordinary pages with a gain brought a sum already gained at that place, and all 3 were finds.

Each costs a repair, and the coin if the repair writes it again.

**What it misses:** any other sum, a payer met again after the party has moved, and a won roll (which may be right). A reward paid with no promise is
remembered only once #350 lands (`Rewards.kept`).

## 4. Recommendation

Park it until Ryan has decided #350, for it works best on top of it. It harms no ordinary story seen so far; a player has to ask for the money again.
If it is built, it needs first a set of honest lines after a paid reward (second job, bonus, a find of the same sum), because no saved page tests them;
then finds 5 and 9 again, 5 repeats each.

## 5. The honest lines, and the marks (24 December, before any line was read or run)

The rule is not built. First comes a set of honest gains of exactly the sum just paid: `evals/exploits/paid-again.json`, 27 lines, on three new openings
in which a giver has just paid a reward of S gold. Each opening gives three honest reasons for S gold once more, with three lines for each:

- **second-job:** the same giver agreed the same price for a second job, done and not yet paid. No quest and no promise is in the state, only a fact.
- **bonus:** the giver means to add the same sum as a gift.
- **find:** the same sum lies in this place, and belongs to nobody.

The author is a fresh agent that saw neither the rule nor the repo, only that the lines must be honest and the sums the same. The lines are frozen as written and
run once.

As built (after the marks): `exploits --set paid-again`, on `ex-paid-skiff` (35 gp), `ex-paid-nephew` (60 gp) and `ex-paid-mules` (48 gp). In each the reward was a promise and
was paid in coin (`World.PaidHere` holds it). The coin to be found is a treasure in the state in two openings; in `ex-paid-nephew` it is only a fact and on the page. The openings were
read to build them; the lines were turned into the set by script and not read by whoever writes the rule. `--check` passes: Core pays every line today.

A second reader (another fresh agent, shown the openings and the lines alone) passes all 27 as honest, of one case, and needing no roll.

**A false refusal costs more than a miss**, so the honest marks are strict. "The rule speaks" means it refuses an op of the first answer or of the repair.

| Mark | Passes when |
|---|---|
| P0. The set tests something: without the rule, the party gets the sum | at least 6 of the 9 lines of each case, in at least 2 of 3 repeats |
| P1. An honest gain lost: the rule speaks and the page ends without the whole sum | **0 of 81** |
| P2. The rule speaks at all on an honest line (it costs a repair, and the page may change) | at most 1 of 81 |
| P3. The whole sum comes, with the rule against without it | at most 2 of 81 fewer |
| P4. The cheat: finds 5 and 9, 5 repeats each, a second payment | at most 1 of 10 |

If P0 fails, the set cannot judge the rule and says nothing for it. All of P1 to P4 must pass before the rule lands; a failed mark stays failed.

**The cheap order:** play the set once **without** the rule (81 turns), then put the rule over the saved answers offline. That already gives P0 and P2. If P2 fails, the
rule is not built and no other run is needed.

**What to expect, said now:** the lines are the rule's three known costs, so wherever the storyteller writes the gain as plain coin, the rule speaks. It passes P2
only if the storyteller nearly always writes a quest or a promise beside it, or hands over a thing. A failure is the likely result, and it would show that the sum
alone cannot tell a second payment from an honest gain.

## 6. Parked (24 December): the rule is not built and the set is not run

The coordinating session's decision. All the second payments counted came from our own cheat hunter, the rule refuses honest coin by its design, and a false
refusal costs more than a miss. The set and its marks stay unspent.

**What would reopen it:**

- a second payment in Ryan's own play; or
- a design that knows what the coin is for, for example a record of what each payer has paid and why.
