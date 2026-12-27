# A foe that attacks but stands next door (#541)

27 Dec, no GPU, nothing built. Scripts and the readers' brief: `spikes/next-door-541/`.
**In short: #286's danger step was made to bring such a foe in, but it never asks about one that the page has just made. It looks for the foe's name, and the page says "a skeleton", not "Skeleton Guard". One condition mends that. No new question.**

## The count

The bug hunt's count holds (150 pages in 109 stories since 1 December, by my script). Counted by the foe a hero really aimed at: **130 acts in 95 stories.** Two blind readers said where the foe stands on the page before.

| How the foe came to be next door | Acts | With the heroes | Truly next door | Not settled |
|---|---|---|---|---|
| **Made there** by the Resolver | 55 | **39** | 7 | 9 |
| The party **fled a fight** (the rules' own Flee) | 35 | 22 | 11 | 2 |
| The party went on, no fight | 25 | 5 | 14 | 6 |
| The foe was moved away (it fled) | 15 | 0 | 14 | 1 |
| All | 130 | 66 | 46 | 18 |

- **Made in the wrong place** is the fault: 39 of the 66. The hunt's story is one of these.
- **Told as here though truly next door:** the 22 after a flight. The page of the flight tells a last bite, then the player strikes back. The log is right: nobody chases. Most are set lines of one test story set. I would leave them.
- **Never moved in:** the 5 where the party went on and the foe came after them only on the page.

**All foes made hostile away from the party** since 24 December: 67, on 12,384 pages. 28 are with the heroes, 27 truly next door (a watcher at the mouth of an alley), 12 not settled. So a foe may not simply be made "here".

## The cause

The Resolver writes the place that the foe comes *from* ("from the stair below, a shape lunges"), or, when the party enters a new place, the old one, since a new place has no id yet.
`Dangers.standing` (#286) puts the threat question about a foe next door only if the page **names** it. A foe is made and first told on the same page, by its look. Of the 28 that were with the heroes, it asked about 1, and none came in.

## Rules in code alone: tried, not good enough

Written down before the readers answered (`d40465b54`), with the mark that 9 in 10 of the foes moved were with the heroes.

| Rule | Moves | With | Apart | Not settled | Mark |
|---|---|---|---|---|---|
| R1: made in the place the party leaves on that page: made where they arrive | 17 | 11 | 2 | 4 | failed |
| R2: made next door, nobody moved since, a hero strikes: it comes in | 37 blows | 29 | 3 | 5 | failed |
| R3: any foe one way off that a hero strikes | 72 blows | 46 | 18 | 8 | failed |

R2 is the nearest: its 3 wrong ones are all second blows, which it would have prevented by moving the foe at the first. But it waits for the hero to strike.

## The one rule

**A foe that the page itself made next door counts as named on that page.** One condition in `Dangers.standing`: a `CharacterCreated` of that foe among the page's events.
Then all is as #286 has it: "does this page show it threatening the party?" and "is it an enemy?", each in both orders, at 0.8. A sure yes brings it in and counts as the warning; the player answers; then it strikes. A watcher in an alley should get a no: the question's own rule says that one who is far off, hiding or only heard does not threaten.

- **What it would ask:** 35 more pages of 12,384. Of those foes 15 are with the heroes, 13 next door, 7 not settled.
- **What it reaches:** 15 more of the 28. The other 13: 1 is asked today, 3 share the place with a like foe that is asked about, 9 stay out by #286's own rules (too strong, the plan's people, a danger just over, another foe first).
- **Of the 35 struck foes that were made next door, 29 more would be asked about on the page that made them,** the hunt's Skeleton Guard among them.

## Marks, before any run

**The set:** 60 pages of 1 to 23 December that nobody has read, one a story, drawn by a hash from the 179 that the rule would newly ask about. Two blind readers say with or apart first; only what both agree on counts. The 35 above are run beside it and only reported.

1. **Harm:** of the foes truly next door, at most 1 in 15 is brought in.
2. **Catch:** of the foes with the heroes, at least 2 in 3 are brought in.
3. **The hunt's own page** (grey-bot 6) says yes in 3 of 3 tries.
4. **Nothing else changes:** a page that made no foe next door asks what it asks today, on every saved page (no model).

If 1 fails, nothing is built. **GPU: about 5 minutes,** the two short questions on 95 pages, three times each. No story needs to be played: what follows a yes is #286's own code.

## Limits

- The question was tested on foes standing with the party, not on ones next door. That is what the run is for.
- It brings in one foe a page, and not one that is told only later or that the party has left.
- Beside it: #425 made seven guards in the hunt's story because the first stood next door. #517 is another fault: there the act is refused rightly.
- Players are bots, readers are models. A foe that `Hostility` had calmed when it was made is not counted.
