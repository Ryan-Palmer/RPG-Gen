# The page leaves out who is there (#383)

28 December. A count on saved pages, asked for after `hung-threats.md` section 12. No GPU, no build.

**Result: no proposal.** By name, a page leaves out 31% of the foes who stand there. But most of those are told in other words, and most of the rest had already gone by the
pages. A foe who is there, is not told of and is missed by a reader: 2 of 60 cases, about 1 page in 500 (mark: 1 in 100). The two do not share a cause.

## Fixed before the readers' answers

Known then: the totals that code gives (section 2), and my own reading of the 23 pages. Not known: any reader's answer.

- **Read:** 60 foes left out by name on a page, 40 others left out, 20 foes told as a control, one case for each being, drawn by a seed from stories since 27 December without those of #383's design and test. Two blind readers, `reader.md`; a case counts when both agree.
- **A fault** is a case with told NO, where HERE and MISSED by both.
- **One cause is clear** when it is behind at least half of the foes' faults, and what is wrong is visible to code before the page is written.
- **A proposal only if** the faults among foes come to at least 1 in 100 of all pages outside fights, scaled from the draw. Else: say so and stop.
- `reserve.tsv`: the foes that were not drawn, unread, kept for a test.

**A second draw, fixed before its answers.** The first draw missed pages: `collect.fsx` took a foe as told when any longer word of the name stood on the page, so "shadows" told of Shadow Skulker. 329 foe pages were
told by such a word alone, and nobody read them. So: 60 of these, one for each being, new seed, the same brief and two readers (`draw-loose.fsx`). The size is then (faults of the first 60 / 60 × 258) + (faults of these / 60 × 329),
against the same mark, 1 in 100 of 4,775 pages. The cause line covers the faults of both draws together.

## 1. The 23 pages of the test

I read these myself, not blind. They come from 8 foes in 8 stories, chosen because the plan waited for the foe.

| What the page does | Pages | Which |
|---|---|---|
| Tells of the foe in other words ("skeletal fingers", "the intruder") | 5 | Skeletal Hand 2, Skeleton 1, Shadowy Figure 2 |
| The heroes are at another place, by the log too | 2 | Customs Watchman |
| The foe had gone by the pages, the log keeps them | 6 | Customs Watchman 4 (he "turned away, leaving them alone"), The Boatman 2 (the log has the tag `departed`, and still has him there) |
| Cannot be told: a large shape under the water | 1 | Drowned Man |
| Simply left out | 9 | The Fallen Guard 4, Shadow Skulker 3, Shadowy Figure 2 |

So "23 of 30 pages leave the foe out" was too strong: it was a test by name. Nine do, and seven of the nine are two foes.

**The four questions, on these pages:**

1. **In the Narrator's request?** Yes on 21 of 23, not on the 2 where the heroes were elsewhere. (Rebuilt with this build: the request itself is not saved.) The line gives the name,
   "Hostile", hit points, conditions, what they carry and one sentence of looks. Nothing in it says what the foe is doing.
2. **In the Resolver's beat?** On none of the 9 pages that simply leave them out. On those the page follows a beat that has moved on to the player's new act.
3. **Left behind or moved?** On 6 pages gone by the pages and kept by the log.
4. **Only foes?** No. See section 2.

## 2. All pages

Stories from 27 December to 05:00 on 28 December, 4,775 different pages outside fights. 3,219 times somebody stands there and is in the request (`collect.fsx`). "Told" is by code: the name or one of its longer words.

| | Page tells | Beat tells | Page tells when the beat does | Page tells when the beat does not |
|---|---|---|---|---|
| Hostile | 565 of 823 (68%) | 69% | 493 of 568 (86%) | 72 of 255 (28%) |
| Indifferent | 892 of 1,736 (51%) | 51% | 87% | 12% |
| Friendly | 378 of 660 (57%) | 57% | 89% | 13% |

- **Foes are left out least.** It is everybody who stands there, and for most of them it is ordinary: a page need not name each person in the room.
- **The page goes with the beat.** This shows that they go together, not that a better beat would mend it.
- **It grows with time.** A foe told of on the last page is told again on 83% of pages; one last told of five or more pages ago, on 13%.
- **The request does not lose foes.** 1,386 more times somebody is there and not in the request, because the plan has them and no page has shown them, or they are marked hidden. None of these is Hostile.
- 258 times a foe is left out by name, on 241 pages.

## 3. What the blind readers say

120 cases, one for each being, two readers. They agree on 118 (told) and 116 (where). Both are one kind of model, so agreement is worth less than it looks. I read 11 of the 42 "told" answers beside their pages and found none wrong.

| | 60 foes left out by name | 40 others |
|---|---|---|
| Told in other words ("a man with a scarred jaw") | 42 | 12 |
| Gone, by the pages | 9 | 10 |
| Not shown yet by any page they saw | 3 | 3 |
| There, and no reader would ask | 1 | 7 |
| **There and missed: a fault** | **2** | **2** |
| Not settled, or the readers differ | 3 | 6 |

All 20 foes of the control were found told.

- **The two faults.** Shadow Pursuer (`399-last2`, last-03, p51): the beat tells of them, the page does not. Marl (`531-shove`, pay-7, p2): neither does. One is the Narrator's, one the Resolver's.
- **The size.** 2 of 60 of 241 pages is about 8 of 4,775 pages, 0.2%. The draw takes one page for each foe, so long gaps count too little; weighted by its left-out pages (12 of 171) it is about 0.4%.
  Both are under the mark of 1%.
- **The gone foes are the larger group of the rest.** I read the log of the 9: on 2 it had moved them, and the heroes came to the same place later. On 7 it missed something: five who left (four told in the page or the
  beat, one lost in the fog), one killed in the telling, and one whom the heroes ran from. This is the side that `gone-people.md` (#527) counted, with the advice to leave it. By pages it weighs more here (50 of 171),
  because a foe who has gone stays in the log for long; not every one of those pages was read.

## 4. What follows

- **No cause is clear, so there is no proposal.** The lines were: behind half of the faults, and at least 1 page in 100. Neither is met.
- **For #383:** the plan's foe did not fail to threaten because pages drop foes in general. On 9 of the 23 pages the beat went on with the player's act and left a waiting foe standing, and 7 of the 9 are two foes. That is too few to build on.
- **`reserve.tsv`** has 54 more foes, unread, for whoever takes this up.

## 5. What this cannot say

- The players are mostly bots, and many stories share a beginning. 4 of the 120 cases share their page with another case. The draw left out the stories of #383's own design and test; the totals of section 2 do not.
- The 23 pages were read by me alone, knowing what I looked for.
- 2 faults are few: up to 7 of 60 would not be surprising, and that is still under 1 page in 100 by the count of foes (0.6%), but not by the weighted one.
- Whether a reader is pulled out of the story by it was asked of models, not of a person.
