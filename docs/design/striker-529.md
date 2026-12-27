# Somebody strikes at a hero and stays not hostile (#529)

**27 December: counted again, by the refused blows. The cause of the ticket's own case is found: the storyteller made the creature Hostile, and the encounter budget made it Indifferent. That is in the log, so there is a rule in code. #541 does not mend this case. Nothing is built. See "The second count".**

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

## The second count (27 December): the refused blows

**The question:** a hero strikes at a creature, the blow is refused, and that creature struck at a hero on the page before or on the same page. Runs since 24 December: 259 refused blows by heroes on 10,349 different pages that are no round of a fight (`refused.fsx`). 31 have a reason in the hero (cannot act, no such weapon or spell). Two blind readers read the other 228 (`refused-reader.md`; it and the verdicts, `refused.tsv`, came in one commit). They agree on 28. On 3 more only one says yes: two of them in one new story, one in the hunt's.
**4 of the 28 are pages of older runs, played on from,** and are taken out. **24 are left, in 19 stories.** On 5 of these the page before was the last round of a fight.

| The creature in the log | Blows | #541's rule |
|---|---|---|
| **Here, not hostile;** refused as "not hostile": **the ticket's own kind** | 4 (3 scenes) | no |
| **Here, not hostile;** refused as "nobody here is its target" | 3 | no |
| Made next door by a page, hostile | 6 (3 stories) | mends all 6, if it lands; one of them (the hunt's page 9) only with its named-target part |
| Next door because it fled or the party went on | 5 | no; left on purpose (`next-door.md`) |
| Made next door, not hostile | 1 | no |
| Dead; the page tells it as alive | 2 | no |
| Not in the log at all | 3 | no |

So 18 are left. #541 cannot mend the ticket's own case: it is for hostile foes next door, and this one is here and not hostile.

### The cause of the ticket's own case

**The Iron Scavenger was made Hostile.** The storyteller's first answer on page 12 says `Hostile`, an ogre. The encounter budget (#134) refused it (450 XP, 150 allowed) and offered three ways out; the first is "keep the stat block and set Attitude to Indifferent". The repair took it (`made.fsx`). The page then told an attacking machine, and the log a neutral one. The blow at it is refused unless the player or the plan uses its name.

The Brute (two builds, one scene) is the same. So of the 4, 3 are the budget's; the fourth, an enforcer, had yielded in a fight. The 3 refused as "nobody" are at people of the opening, never hostile.

**How often** (`calmed.fsx`): since 11 December the budget refused 281 foes on 38,538 pages, and 86 were then made Indifferent under the same name, in 83 stories. One of them stood with the party on 546 pages outside a fight.

### The rule

**A blow at a creature that the budget made Indifferent is played as at a hostile one, as long as nothing has changed its attitude since.** The storyteller's own word said that it is an enemy; code only had it calmer for its strength.

- **It starts no fight by itself.** The creature stays Indifferent until a hero strikes, so nothing comes at a slow explorer and the budget still holds.
- **It brings no new danger.** The same blow with the creature's name in it lands today: 35 were rolled.
- **What it changes since 11 December:** 12 blows refused as "not hostile", 7 different lines, 6 of the blows outside a fight. By my own reading (not blind) all 7 lines mean that creature; two only say "prepares to strike", which #509's question should now take away. Of the 25 such refusals outside a fight, the mouse, the ghost, the boy and the gulls of #478 are **not** touched.
- **It also reaches blows answered "nobody here is its target"** when the plan chose that creature, as for hostile foes today: 6 more, not all of them meant for it. One of these is the plan's own mistake (a hero who dives for cover) and must stay refused.
- **What it mends of the 18:** 3 blows, 2 scenes, the ticket's own among them. It is a small rule for a rare fault.
- **To settle when it is built:** the refusal stands on the page (`FirstRejected`), not in the world, so the character must carry the mark, and no prompt may show it.

**Not recommended:** letting every blow at an Indifferent creature with a fighter's stat block land. It would mend one blow more (the enforcer), but it would also strike an armed bystander whom a hero shields. That is the harm for which #478 is parked for good.

### Marks, before any code (no model, no GPU)

1. **Catch:** the 12 saved blows refused as "not hostile" at such a creature are rolled. All 12.
2. **Harm:** two blind readers say whom each changed blow is meant for, "nobody" answers included, each different line once. None may be meant for somebody else; a line on which they differ is counted apart.
3. **Nothing else:** on every saved page since 11 December, only blows at such a creature change, and every request to the model stays the same.

**Weak point:** the lines are few (at most 13 different ones) and I have read them. So a counter should show each time the rule fires, as for #541.

**Limits:** bots wrote the lines; the readers are one model with one brief; a scene played by two builds counts twice. A blow is counted only when the game took it as an attack. `refused.fsx` needs a build with #541 (`Combat.drawnIn`), so this branch's script runs only after that lands.
