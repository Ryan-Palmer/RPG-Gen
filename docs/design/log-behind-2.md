# The log is behind the page, and nothing sets it right (#589)

31 December. A count on saved stories, no GPU, nothing built. (`log-behind.md` is about people, not the party.)

**In short. About 1 page in 7 is behind (102 of 738), in 34 stretches. Half last one page; 11 of them hold 72 of the 102 pages. No sign in code is sure: the best was right 16 times in 46. Advice: build no rule that sets it right by itself. The one who knows is the player: a "We are already there" on the map (section 6).**

## 1. Fixed before the readers' answers met the log

- **Behind:** all heroes are at one known place at the end of the page, and the log has the party at another. Parted, on the way and at a place without a name are not behind: no rule may move the party there.
- **A stretch:** pages in a row that are behind, whatever the two places. Its end is right when page and log agree again on a page after.
- **A rule** speaks as a turn begins, with the log at L, for one other known place P. It is **right** when the reader has all heroes at P as the page before ends, and **wrong** in every other case.
- Not in a fight, not over captors, not when two places fit, and a name inside a longer place name does not count.

| Sign | What code reads |
|---|---|
| A | The player's words have the party at P: "in / at / on / inside / around P", in no going, no question, no speech; P is the only place that they name |
| B | The player's words leave P: "leave P", "out of P", "from P" |
| C | The page before has P ("in / at / on / inside P") in its last paragraph, and names no other place there |
| D | Both of the last two pages name P, and neither names L |
| E | The answer of the page before worked at P: a mark or text on it, a thing or a person put there; or it moved the party to L, where the log has them already |
| A+C, A+D, A+E, B+C, C+D, D+E | both, on the same P |

## 2. The count

20 whole stories, 738 pages: 15 by the player-bot (29 and 31 December, 463 pages) and 5 played by hand on 31 December (275 pages). One blind reader for each page. A second blind reader took the eight stories with most of the pages behind (331 pages): **of the 87 pages that the first calls behind, the second puts 81 at the same place.** `spikes/log-behind/`

| As the page ends | Pages |
|---|---|
| Page and log agree | 548 |
| **Behind** | **102** (bots 65 of 463, by hand 37 of 275) |
| Parted | 49 |
| On the way, or at a place without a name | 39 |

- **How long:** 16 of the 34 stretches last one page and 7 last two. The other 11 last 3 to 17 pages and hold 72 of the 102.
- **How far:** I would call the place next door in the same scene on 48 of those 72 pages (the pit's edge and its stair, a cave and its mouth, a customs house and its pier). That is my own reading. The long ones that are truly elsewhere are four, 24 pages.
- **How it begins:** on 5 of the 34 the log made a move that the page did not. On the rest the page moved and the log stayed.
- **What it costs:** a new person or thing is made at the wrong place on 18 of the 102 pages. Refusals do not grow: 3 of 102 pages, against 31 of 548 where they agree.

| What ended it | Stretches |
|---|---|
| **The party moved again**, nearly always because the player named the next place or used the map | 22 |
| The page came back to where the log was | 4 |
| The heroes parted, or set out | 5 |
| The story ended | 3 |

Nothing in the code saw one of them. In 6 of the 22 the player had to go to the place where the page already had them.

**Today's rules:** the first lines of the 34, put through today's walk rules: on 6 they name the right place (the start of 22 of the 102 pages). On one of these (10 pages) it is the rule of the map's button, which something may still have held. A typed `/go`, today the map's button, mends one more.

## 3. The signs, scored once

A turn that begins on one of the 20 stories; 99 begin behind.

| Sign | Speaks | Right | Wrong |
|---|---|---|---|
| A, the words have them at P | 5 | 1 | 4 |
| B, the words leave P | 2 | 0 | 2 |
| C, the page's last paragraph | 7 | 1 | 6 |
| D, two pages name P and not L | 27 | 2 | 25 |
| E, the answer worked at P | 46 | 16 | 30 |
| two together (A+D 1, D+E 4) | 5 | 0 | 5 |

- **Why:** a place that the page or the player names is mostly one that they hear, look at or talk of ("the scraping from Cliff Foot"). A page where they simply are does not name it (`page-place.md` found the same).
- **"The words act on a thing there":** the thing is new on the page and the log has it nowhere, or at L.
- **"The answer moves them away from P":** a move holds no place that it starts from (`MoveParty toward`). B is the nearest sign that a saved page can give.
- On all 7,481 turns since 28 December A speaks 47 times, B 18, C 43, D 283, E 513. I read all that B and the rare pairs say there (33 cases): nearly all are of a sound, a sight or a talk of the other place.
- Inside E: a mark is right 19 of 46 times, a person sent to P 0 of 7. (Judged at the end of the same page.)

## 4. A second rule: seen in the first set and frozen before its own pages were read

**W: the words take the whole party to P, the answer writes about P, and nobody moves them.** Judged as the page's answer is settled, not pages later.
- The words, without speech and with no question: "we", "they" or every living hero by name, then a verb of going, then "to / toward / into / for / down to / back to" P, all in one sentence. Or the button, "/go P".
- P is known, near by, not where the log has them, and the only place that the sentence goes to.
- No fight, no captors, no hero who cannot walk. No move, no new place and no fight in the answer.
- **W1:** the answer also put a mark on P. **W2:** its beat names P. **W0:** neither.
- Pages where today's own walk rules (`walkFor`, `endsAt`, `goingFor`) already move them are counted apart.
- Right: the reader has all heroes at P as the page ends. On the way is counted apart (the coordinator's ruling of 30 December: a party that sets out with nothing in the way arrives). Wrong: all else.
- Fresh pages only: none of the 20 stories. One page for each different line.
- **Marks:** worth building if, of the pages that it newly moves, wrong is at most 1 in 20 and right at least half.

### Result: failed

53 such pages in the fresh stories, one blind reader. Today's walk rules already take 31 of them.

| Newly moved | Pages | At P | On the way | **Not gone** |
|---|---|---|---|---|
| W1, with a mark on P | 3 | 2 | 1 | 0 |
| W2, the beat names P | 8 | 2 | 3 | 3 |
| W0, neither | 11 | 3 | 2 | 6 |
| **All** | **22** | **7** | **6** | **9** |

The mark was at most 1 wrong in 20. W1 alone is clean, but it is 3 pages in about 6,700 (with those that today's rules take: 8 at P, 2 on the way, 1 not gone). It is not worth a rule.

## 5. Small holes in today's walk rules, seen on the way

Of the 34 beginnings, three plain lines by hand still do not walk:

| Line | Why |
|---|---|
| "We go to the splitting sheds and wait politely until ..." | "wait" after the place holds every walk; here all of them wait there |
| "... We go out through the gates to the Tasting Strips and look for ..." | "gates" is no ground of a way |
| "We go back to the flood mound and show ..." | an enemy in the log stands at the old place and holds the walk. The page had made peace with it: #589's other side, not this rule's |

The first two are a word each. A climb ("We climb up to the Cliff Ledge") stays a roll, on purpose.

## 6. Advice

Taken on 31 December: points 1 to 3 are built (`already-there.md`).

1. **No rule sets the log right by itself.** Every sign moves the party wrongly more often than rightly. The questions were tried on 25, 27, 30 and 31 December and failed for the same reason: the page does not say.
2. **Let the player say it.** On the map, for a place near by: **"We are already there"**. It sets the party's place and makes no page, takes no time and no dice. Not in a fight, not with captors, not past a shut or a hard way, and not at a place where an event or a foe waits. It is the only sign that is sure, and it is most use in the long stretches. Today the player must walk to a place where they stand, and gets a page that tells the arrival again; hand players did so 6 times in 5 stories.
   Not measured: whether a player notices that the map is wrong. The map shows where they are, but the page does not say it.
3. The two words of section 5, with their tests. No GPU.
4. Do not spend more on the pages next door in one scene. A finer map of places would only make more of them.

**Limits.** The stories span builds of 29 to 31 December, and the hand stories were played by one player who looked for faults. The readers are models of one kind. What a stretch costs is counted from the log only. The first signs were scored on the 20 stories alone, and the wide counts have no reader.
