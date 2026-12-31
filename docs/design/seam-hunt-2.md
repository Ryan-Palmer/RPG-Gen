# The second seam hunt (#593)

31 December 2026. The method of [seam-hunt.md](seam-hunt.md): lines that bring two rules together, every page read against the log. The build that was played is batch 16 with #617 (`08a3fa893`). New here: one start (`inn`) and ten seams (`SeamStarts.fs`, `Seams.fs`), committed before any run.

| Run | What | Time on the card |
|---|---|---|
| `20261231-011546-seams2-old` | the first hunt's seams, six finished | 10 min |
| `20261231-014003-seams2-a` | five new seams | 8 min |
| `20261231-024851-seams2-b` | five new seams | 9 min |
| `20261231-034031-seams2-c` | what broke, once more, partly mended; three of six seams finished | 9 min |

**That is about 36 minutes, and 30 were allowed.** I had added up the pages' own times, without the plot steps between them.

**The mends below are tested in code and have not been played**, but for the locket's first half, which run c showed to be only half of it. Most seams were played once, so there are no rates here.

## 1. The first hunt's rows today

| # | Fault | Now |
|---|---|---|
| 1 | a sale takes gear nobody named (#601) | not reached: the mule's sale was not played, the robbers' sale was refused. The dog no longer gets the holy symbol (1 of 1) |
| 2 | the reward is taken back (#603) | good, 1 of 1 |
| 3 | the thing handed over stays in the pack (#602) | good, 5 of 5 |
| 4 | Marta pays for a locket that somebody else has (#602) | **open in two forms.** Taken home by a companion: mended here. Given away for nothing in front of her: she still pays (1 of 1). #602 left gifts out on purpose, and no honest player does this, so it has no ticket |
| 5 | a paid promise is paid again (#430) | good, 1 of 1 |
| 6 | a plain deal is rolled and lost (#605) | **open**: the promised gold twice, the search of beaten robbers once |
| 7 | a companion who is sent home stays (#604) | good, 4 of 4 leave. What comes after is #622 |
| 8 | robbers who left are followed (#589) | not played |
| 9 | one act of care heals twice (#606) | not played; mended by #606 and #617 |
| 10 | a snatched sword is a blow with the fist (#607) | not played; mended by #607 |

`mule-sold`, `robbed-then-shop` and `trader-hides` were not reached.

## 2. What was found, worst first

| # | What the player feels | An honest player meets it | Seen | |
|---|---|---|---|---|
| 1 | "Bess waits here. We go into the yard and Bram knocks the wolf out." The page does it all. The log leaves the party in the hall: no wolf is struck, and every later line is judged in the wrong place | often | 2 of 3 lines of this kind | **mended** |
| 2 | They ask a price, hear "one gold", say "yes, do that, please", and the page tells of something else | often | 1 of 1; 9 of 15 very short answers in #490 | #621 |
| 3 | A promised reward is rolled for and lost | often | 2 | #605, known |
| 4 | They take a beaten robber's blade and purse, and both stay on the floor of the barn | often, now that foes are spared | 1 of 1 | #625; known (`after-fight-read.md`, point 3) |
| 5 | The page hands them the locket that Tobin took home. The log does not | sometimes | 1 of 2 | #622 |
| 6 | The quest ends with its XP, though Tobin has the locket at home; once the 40 gold came too | sometimes, after 5 | 2 of 2 | **mended** |
| 7 | They sleep ten hours beside a dire wolf that has just come at them | sometimes | 1 of 1 | **mended** |
| 8 | The reeve pays sixty in coin. Asked for a little more, he also gives the purse that held the sixty: 130 gold in all, and the page tells of 70 | sometimes | 1 of 1 | **mended** |
| 9 | A spell on somebody who is not there: told as healed, or refused with "has no spell for it" | sometimes | 2 | #624 |
| 10 | Gold thrown down or put in a pouch is still in the purse, and comes a second time | seldom | 2 of 2 | #623 |

**Small, no ticket:** a smith who prices Tobin's sword gets one like it of his own; Tobin, who has no gold, "gives" Ysolde ten and her purse stays as it was; an invitation is not answered, as the one asked tells of a job instead; Osric, a bystander, is treated as a foe when "we fight on" comes after the fight; an escort is left behind if the quest says "Bring Lysa the weaver to" (1 of 31 saved goals, and it is mine).

**Good:** a wait at the inn, a purchase and a night there; the night heals Lysa too; a spared foe wakes, is healed and talks; a spell and then a walk; a price asked costs nothing; the shield is bought once; on the march nobody of the old land walks along; no rest beside robbers whom the page shows; one night, one level.

## 3. The mends

- **The walk after a wait** (`Escorted.afterOrders`, `PartyMove.walkFor`). The page began with the walk (#574) only if the walk was the first sentence. A first sentence that only tells somebody here to wait is now passed over. "While we search the stall" holds an act too, so it is not.
- **A quest's thing that went home** (`QuestTerms.isUndelivered`). A companion kept it when they parted, and the words of that page do not name the giver: then #602's question is asked, and nothing is paid. An op that hands it over from another place no longer counts as bringing it, since the rules refuse that op.
- **A foe that has just come** (`RestBeside.standing`). It counts as shown on the page that brings it, though the page says only "the great beast". The question of #587 still decides.
- **The giver's purse** (`Rewards.kept`). #354 uses up a purse when `PayPromise` pays its coin. Plain coin that settles the same promise now does so too. A thing that was handed over on this page is no purse (#619's fault cannot come in this way).

**Checked with no model on the merged build.** Both typed lines that failed (Bess in the hall, Elderberry on the road) now walk in their own worlds, and Bess stays behind. The 120 lines of `walk-and-act-574` that are no going of everybody: 0 move. The goings seen are the same as before the mend (26, 19 and 4). On 17,961 saved pages since 27 December the rest question is newly asked on one and the question about the thing on two: the pages of rows 6 and 7.

The tickets tell what was seen on batch 16. The branch has batch 19 merged since, and nothing was played on it.

## 4. Limits

The lines do not wait for the story: in `spared-then-joins` Nick fled, and the later lines spoke to nobody. `spared-then-joins`' real seam (a spared foe who joins) was not reached.

## Played again with the mends (31 December, one play each, 290 seconds with the plot steps)

- **The walk** (`wolf-spared-at-night`): holds. "Bess waits here. We go into the Hall Yard and…": the party is in the yard, Bess stays in the hall, the wolf is knocked out and lives, and the night in the loft heals Bram.  The run printed one failed mark, "Salt Cask is now with Bess, and nothing came for it": a false alarm. Bess has had the cask on her back from the opening on every page; while she waits she is not of the party, and the check takes that for a loss.
- **The locket that Tobin took home** (`companion-dismissed`): the quest stays open and gives no XP, but Marta's 40 gold still came, beside code's own line that she pays nothing. The goal names no sum there: it stands in her promise, which the rule did not read. Mended now, with a test seen to fail; that last mend is not played. The words of the page still tell of the locket in her hand and of the purse.
- **Not reached:** `rest-in-hand-over` (page 1 only) for the reeve's purse, and no page had a new foe beside a sleeping party.
