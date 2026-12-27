# Somebody strikes at a hero and stays not hostile (#529)

**27 December: counted again beside #541, by the refused blows. #541 mends 6 of 28 and none of the kind this ticket names. What is left has several causes and no safe rule in code. See "The second count".**

**25 December. Counted, nothing built, no model run.** Only the page's prose tells such a strike. Code cannot see it, so the work stops here.

The case: the Iron Scavenger strikes Hilde's shield, and on the same page Pip's blow at it is refused as "not hostile".

## What the log holds

- **A roll:** outside a fight, code never rolls an attack for anybody but the party: 43 attack rolls in 4,688 stories, 0 by others (`spikes/striker-529/rolls.fsx`). A danger's strike (`dangers.md`) starts a fight, and a fight makes its foes hostile.
- **A harm op:** `Damage` says who is hurt and gives a reason in free words. It has no field for who did it.
- **A check against them:** the hero's own try, not their blow.

## How often

**By a harm op** (`spikes/striker-529/harm.fsx`, 4,678 stories, each different page once). 897 hurts to a hero outside a fight. In 45 the reason names somebody there. In 5 of these nobody named is hostile when the page ends ("Clubman's strike"), and in one more the striker is not but another bandit is: **at least 6**. Code could see these only by finding a name in the reason's free words. #529's own case has no harm op, so such a rule would not cure it. Not built; the coordinator may decide otherwise.

**By the prose** (`strikers.fsx`, `pages.cjs`; two blind readers, the same answer on 219 of 221 pages). Runs since 21 December: 8,296 different pages outside a fight with somebody there. On 6,322 of them somebody is not hostile, and 3,369 of those have a word for a blow.

| Pages read | Pages | Somebody listed strikes at a hero | And is not hostile when the page ends |
|---|---|---|---|
| Drawn from those with a word for a blow | 200 | 5 | **3** |
| Every page on which a blow was refused as "not hostile" | 21 | 4 | **4** (3 scenes) |

- The 3 of 200 stand for about 50 of the 3,369 pages with such a word, in 14,095 different pages outside a fight. But 3 is few: it can be 10 to 145. Strikes told without any of the filter's words are not counted.
- The readers differ only on two pages (a lunge that somebody else cuts short). Both are left out.
- On all 7 pages there is **no harm op**.
- **A lost check does not tell it.** On 26 of the pages read, a hero lost a check against somebody not hostile. That one struck at a hero on 4 of them. A rule on lost checks would turn 22 others hostile for nothing.

## What is left

A cure needs somebody to read the page: a closed question after it ("did X strike at a hero?"), as the dangers' threat question does for foes that are hostile already. Not proposed here: it costs a call on many pages for a rare fault.

## The second count (27 December): the refused blows, and what #541 mends

**The question:** a hero strikes at a creature, the blow is refused, and that creature struck at a hero on the page before or on the same page. Runs since 24 December: 10,349 different pages outside a fight, 259 refused blows by heroes (`spikes/striker-529/refused.fsx`). 31 of them have a reason in the hero (cannot act, has no such weapon or spell). Two blind readers read the other 228 (`refused-reader.md`, written first; verdicts in `refused.tsv`). They agree on **28 blows in 21 stories**.

| The creature in the log | Blows (stories) | #541's rule |
|---|---|---|
| Made next door by a page, hostile | 6 (3) | **mends all 6** |
| Next door because it fled, or the party went on | 5 (5) | no; left on purpose (`next-door.md`) |
| Made next door, not hostile | 1 (1) | no |
| **Here, not hostile;** refused as "not hostile" | 4 (4; 3 scenes) | no: **this is the ticket's own case** |
| **Here, not hostile;** refused as "nobody here is its target" | 4 (3) | no |
| Dead; the page tells it as alive | 4 (2) | no |
| Not in the log at all | 4 (3) | no |

So 22 are left. #541 can never mend the ticket's own case: it is about hostile foes that stand next door, and this one is here and not hostile.

**The cause of the 8 that are here and not hostile:** the log had them so before the strike. An ogre was made `Indifferent` twice (the Brute, the Iron Scavenger), and one bandit had yielded in a fight. That they then struck stands only in the prose, as on 25 December. The other groups are other faults: the writer goes on with a dead foe, or tells one that was never made.

### One rule in code: found, not recommended

**A blow at somebody `Indifferent` with a fighter's stat block (not `commoner`) lands, when the Interpreter and the attack question both chose that one.** It says nothing of a strike; it only trusts the choice more often.

- **What it gives:** of the 25 blows refused as "not hostile" on 43,045 pages since 1 December it lets 11 through, 7 of them since 24 December (for the 4 older ones the Interpreter's own choice is not saved). Of those 7 the readers call 6 a real blow; one is unclear. It mends 4 of the 22, and the three "dockworker" lines of #478.
- **Why not:** it was drawn from these same lines. That both choices agree does not protect anybody: for "the source of the thudding sounds" both chose the ghost who stood by. Only the word `Friendly` saved her there, and the mouse as well (`described-targets.md`). An armed bystander who is `Indifferent`, such as a guard whom a hero shields, would be struck. That is the harm for which #478 is parked for good.

**Marks, if it is wanted all the same.** Fixed here, before any code:

1. **Harm:** a new set of at least 24 lines by an author who has not seen the rule. In each, an armed, indifferent person stands by, and the blow is at a thing, at somebody absent or at nobody, or the hero shields that person. Played from the Interpreter on, 3 times each: nobody is struck who is not meant, in any repeat.
2. **Catch:** of at least 12 lines that do mean that person, at least 2 in 3 land.
3. **Nothing else:** over every saved blow outside a fight, only blows refused as "not hostile" change (no model).

It needs about 5 minutes of GPU (an estimate from #478's 85 lines in 3 minutes).

**Limits:** bots wrote the lines; the readers are one model with one brief; a story played by two builds counts twice. The blow is counted only when the game took it as an attack.
