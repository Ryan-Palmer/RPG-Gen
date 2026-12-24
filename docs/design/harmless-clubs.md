# Harmless people hold no clubs (#429)

Everybody made with no other stat block gets the commoner's, whose club is there for a fight's numbers. The storyteller was told of it, so ferrymen and bakers stood on the page with a club in the hand.

## Where the page heard of it

Saved runs since 20 December, pages outside a fight (`count.fsx`):

| A commoner who is not hostile | People and pages | The page names a club that is not in their look |
|---|---|---|
| made on this page, and here | 146 | 141 of 145 (97%) |
| here since before | 8,053 | 459 of 7,845 (6%) |

The ticket's 31% (152 of 497) counts every page that makes such a person, also somewhere else. On the page that meets them it is nearly always. On those pages the beat names the club once in 146: it comes from the Narrator's facts, "there is Club" and "Wenna readies Club". The line of who is here ("carrying Club") feeds the later pages, mostly through the beat (305).

## The rule (`Core/Arms.fs`)

The storyteller is not told of the club that the commoner's block handed out, in the line or in the facts, as long as its holder is alive, not hostile, not in a fight and not in the party, and their look does not name it (as a club or a cudgel). They have it all the time: a fight's numbers, `Asked.holdings` (what can be asked for) and `Objects.known` (what is here) read the world. Nothing is added to the prompt, so it reads as on the road (#348), where such people are made with empty hands.

- **Guards keep their spears, hostile or not.** A guard, bandit or scout is one because the story chose that block, and the look almost never says it is armed (7 of 663 guards who are not hostile). Hiding every block's weapon would disarm them.
- **A weapon the story gave them is told.** It has words of its own, or was put away, or changed hands: the handed-out club is the one in their hand with nothing said of it. With two like that, the second is the story's and is told.
- **Somebody who turns hostile** has it named from the page after which they are hostile.
- **The dead and the fallen:** the club is told, so a search finds it.
- **Someone alive who is searched or robbed:** the club is in the world and its id is still offered to the Resolver, but its state no longer names it, so the Resolver is less likely to think of it. In every saved run a page took such a club 13 times, some of them the same story played twice.

Other readers. The same words: the Interpreter, the Resolver, the notebook and the arc's writer. Not from them: the picture (the person's look and the shot line), Ask the DM, and a person who is asked for something ("You have with you: Club", unchanged). A hero's or companion's sheet is unchanged.

**Check with no model** (`same.fsx`, 19,191 saved pages, both builds): where no such club is about, the state and facts are the same byte for byte (12,286 pages). On all others only the club's words are gone, but for 29 pages of someone with two clubs, who keeps the one that the story made.

## The replay, written before any run

`pages.tsv`, drawn by a fixed order, one page for each different player line: 40 pages that made a harmless commoner (arrive), 30 with one already there that named a club (stay), 40 with a foe or guard beside a harmless commoner that named the foe's or guard's weapon (armed; elsewhere the prompt does not change). Each is played as a whole turn, twice with v2 and twice with this branch, the builds side by side, with the same dice. The pages of stay and armed were chosen for what they said, so both builds will say it less often than the saved pages did: only the two builds are compared.

Two blind readers get the pages of arrive and stay that end with a harmless commoner there, mixed, with those people's names and looks and no word of builds (`reader.md`).

- **M1** Pages where both readers say that a harmless commoner has a weapon: this branch's share is at most a quarter of head's.
- **M2** Pages of armed that tell a foe's or guard's weapon: at most 12 points under head. (One standard error is about 7 points.)
- **M3** Nothing else worse, over all 220 pages of a build: pages repaired, and first answers with a refused op, at most 9 points over head (two standard errors); turns failed, pages outside 80 to 180 words, harmless commoners turned hostile, and weapons made anew for one, each at most 5 points over head.

**Time** (the coordinator's rule, written before the run): at most 40 minutes. The first play of every page runs with both builds side by side. Ten minutes after both have written a page, `run.sh` counts the pages: if 440 at that speed would take more than 40 minutes, the second play is not started, and the marks are read on one play of each page, with the same limits.

A failed mark is recorded and not moved. Not covered: opening pages, whose facts change in the same way, and long play.

## The result (24 December): M1 failed, M2 and M3 passed

Landed on Ryan's word ("Yes, put it in"), told that M1 failed and that opening pages and long play were not tested. M1 stays recorded as failed.

Build `9bb75d25` against v2 `23282352`, eval mode, side by side. After ten minutes 104 pages were played; 440 would have taken 42 minutes, so by the time rule there was one play of each page: 110 in each build, 21 minutes.

| Mark | v2 | This branch | Limit | |
|---|---|---|---|---|
| M1 a harmless commoner has a weapon, both readers | 26 of 50 (52.0%) | 9 of 56 (16.1%) | 13.0% | **failed** |
| of which arrive | 10 of 20 | 0 of 27 | | |
| of which stay | 16 of 30 | 9 of 29 | | |
| M2 a foe's or guard's weapon told | 30 of 36 (83.3%) | 34 of 39 (87.2%) | 71.3% | passed |
| M3 repaired; a first answer with a refused op | 10; 10 of 110 | 9; 9 of 110 | +9 points | passed |
| M3 turns failed; length; turned hostile; weapon made anew | 0 each | 0 each | +5 points | passed |

The readers agreed on all 106 pages, and mostly on which were doubtful. They are the same model, so that is not two independent opinions.

**The nine pages, looked at after the marks were read** (this changes no mark, and v2's 26 were not sorted in the same way). On all nine the state left out the issued club of the harmless people listed.

- Five are people whose club earlier pages had already told: it comes back from the story so far, the last pages or a remembered fact.
- Four show the club of somebody else: a hostile gang, a man who came out of the woods, and two commoners whose own look names a club, who keep it by the rule. The readers gave it to the person listed, who is a group or stood nearby.

So the rule stops the club where it began, on the page that meets somebody, and does not take it out of a story that has already told it. Whether a story begun with this rule stays free of them is not measured.
