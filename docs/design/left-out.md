# The page leaves out who is there (#383)

28 December. A count on saved pages, asked for after `hung-threats.md` section 12. No GPU, no build.

**Result: no proposal.** A foe who stands there, is not told of and is missed by a reader is on about 3 of 1,000 pages (mark: 10). Two blind readers read 149 foe pages where the whole name is not there as the log writes it:
128 tell of the foe all the same, 3 are such faults. The three share a shape: two foes stand there and the beat follows one. Code can see that shape, but it is rare (17 of 4,775 pages) and mostly no fault.

**The larger thing beside it:** 9 of those 149 foes had gone by the pages. On 7 of them the log had missed it, about 6 pages in 1,000 (section 3).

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

**A third draw, fixed before its answers.** The players' view's own test takes a foe as named by a part of the name too ("Customs House" for Customs Guard). On 45 of its 236 foe pages the whole name is not there. Up to 30 of
these, one for each being, new seed, the same brief and readers (`draw-part.fsx`); the size gets (faults / cases × 45) more, against the same mark. The 191 pages with the whole name stay taken as told.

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
2. **In the Resolver's beat?** On 3 of 23, in other words (Skeletal Hand 2, Skeleton 1), and the page tells of the foe on all 3. On none of the 9 that simply leave them out: there the beat has moved on to the player's new act.
3. **Left behind or moved?** On 6 pages gone by the pages and kept by the log.
4. **Only foes?** No. See section 2.

## 2. All pages

Stories from 27 December to 05:00 on 28 December, 4,775 different pages outside fights. 3,219 times somebody stands there and is in the request (`collect.fsx`). Code cannot tell
well whether a page tells of somebody, so there are two tests, and both miss. **Name** is the players' view's own test: it takes "Customs House" for Customs Guard, and does not take "the skeletal hand" for Skeletal Hand. **Loose** also takes any longer word of the name, in any case.

| | Page, name | Page, loose | Beat, loose | Loose: page when the beat does | Loose: page when the beat does not |
|---|---|---|---|---|---|
| Hostile | 236 of 823 (28%) | 565 (68%) | 69% | 493 of 568 (86%) | 72 of 255 (28%) |
| Indifferent | 691 of 1,736 (39%) | 892 (51%) | 51% | 87% | 12% |
| Friendly | 176 of 660 (26%) | 378 (57%) | 57% | 89% | 13% |

- **It is everybody, not only foes.** For most of them it is ordinary: a page need not name each person in the room.
- **The page goes with the beat.** By the name test too: a foe named in the beat is named on 57% of pages, else on 6%. This shows that they go together, not that a better beat would mend it.
- **It grows with time.** By the loose test a foe told of on the last page is told again on 83% of pages; one last told of five or more pages ago, on 13%.
- **The request does not lose foes.** 1,386 more times somebody is there and not in the request, since the players may not know of them yet. None of these is Hostile.

## 3. What the blind readers say

Two readers, one case for each being. Both are one kind of model, so agreement is worth less than it looks. I read 11 of the "told" answers of the first draw beside their pages and found none wrong.

| | Foes, neither test finds them (60 of 258) | Foes, a loose word only (60 of 329) | Foes, named by a part (29 of 45) | Others, neither test (40) |
|---|---|---|---|---|
| Told in other words ("a man with a scarred jaw") | 42 | 59 | 27 | 12 |
| Gone, by the pages | 9 | 0 | 0 | 10 |
| Not shown on any page that the readers saw | 3 | 0 | 1 | 3 |
| There, and no reader would ask | 1 | 0 | 0 | 7 |
| **There and missed: a fault** | **2** | **1** | **0** | **2** |
| Not settled, or the readers differ | 3 | 0 | 1 | 6 |

The 20 foes of the control were all found told. Of the four "not shown", two stand there from the start of a story made for a test. The Silent Crew was made on p7, seen from afar in that beat, before the pages that the readers saw. The fourth, a Syndicate Member, I did not trace.

**The faults among foes.**

| | Two foes | Whom the beat follows |
|---|---|---|
| Shadow Pursuer, `399-last2` last-03 p51 | and the Debt Collector | the Collector lunges; of the other only "the approaching shadow" |
| Marl, `531-shove` pay-7 p2 | and Corbin | Corbin; no word of Marl |
| Thug 2, `again-head-compass-2` p19 | and Thug 1 | Thug 1; of the other only "the thugs struggle to rise" |

I saw the shape after the first two draws, so it is a hint and not a finding. Code can look for it before the page is written: another foe is there, and the beat has that one's whole name and not this one's (`pairs.fsx`). It is so on 17 foe pages.
Of the 7 of these that were read 2 are faults, 4 tell of both foes and 1 is fine. The third fault escapes it.

**The size.** 2 of 60 × 258, 1 of 60 × 329 and 0 of 29 × 45 is 14 of 4,775 pages, 0.3%. A foe left out for long counts too little in a draw of one page each; weighted by those pages it is about 22, 0.5%. Both are under the mark of 1%. Three faults are few: at the top of what they allow, about three times as many, the first figure stays under the mark and the weighted one passes it.

**By when the foe was last told of** (first draw): never before, 27 of 29 are told in other words; on the page before, 13 of 21; two or more pages before, 2 of 10, and 5 of the 10 have gone. So a missing name mostly means "described" when the foe is new, and often "gone" when they are old. "Last told" is by the loose test, which errs: it has the Silent Crew told a page before, and the readers saw none.

**The gone foes.** I read the log of the 9. On 2 it had moved them, and the heroes came to the same place later. On 7 it missed something: five who left (four told in the page or the beat, one lost in the fog), one killed in the
telling, and one whom the heroes ran from. 7 of 60 × 258 is about 30 pages, 0.6%; more when weighted, for a foe who has gone stays in the log for long (the 9 hold 50 of the 171 left-out pages of these foes, not all read).
`gone-people.md` (#527) counted the leavings themselves, 1 in 50 pages with somebody there, and `log-behind.md` (#573) had 2 of 70 people kept after they went; both leave it. The figures count different things and do not contradict each other. No reader stops at it. But a rule that trusts
the log about who is there, as part 2 of #383 did, asks about foes who are gone.

## 4. What follows

- **No proposal, by the lines.** The size is under the mark. The shape is behind the three faults, but it was seen afterwards. A rule on it would act on 17 of 4,775 pages, 4 in 1,000, and on most of those read there was nothing to mend.
- **For #383:** the plan's foe did not fail to threaten because pages drop foes in general. On 9 of the 23 pages the beat went on with the player's act and left a waiting foe standing, and 7 of the 9 are two foes. That is too few to build on.
- **`reserve.tsv`** has 54 more foes, unread, for whoever takes this up.

## 5. What this cannot say

- The players are mostly bots, and many stories share a beginning. 4 of the first 120 cases share their page with another case. The draws left out the stories of #383's own design and test; the totals of section 2 do not.
- The 23 pages were read by me alone, knowing what I looked for.
- The 191 foe pages with the whole name were taken as told. A page can name a foe and still not say what they do; that was not counted.
- Whether a reader is pulled out of the story by it was asked of models, not of a person.
