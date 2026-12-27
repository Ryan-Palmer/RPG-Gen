# Somebody strikes at a hero and stays not hostile (#529)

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
