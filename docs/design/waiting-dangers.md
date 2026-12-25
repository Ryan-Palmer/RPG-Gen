# A danger that neither comes nor goes (#383, second design)

25 December 2026. Count and design; nothing is built and no model was asked. The first design (`heard-threats.md`) failed at its question.

**In short.** The danger stalls because no page has to do anything about it. In 3 of the 5 new cases, and 5 of the 7 older threads, the plan's scene question is about the danger, with endings already written. No page is made to use one.
**The shape: when the player has taken the danger on and it came out, the Resolver must choose how the scene ends.**

## 1. The count

The five cases of the rehearsal, and the six old stories beside it (22 December, a build before #286): 12 threads, 163 pages, `spikes/waiting-dangers-383/pages.tsv`. **The labels are mine alone and not blind.** The players are bots.

| | New (58 pages) | Old (105) |
|---|---|---|
| The player did something about the danger | 50 | 80 |
| - goes to it, looks, listens, asks | 19 | 41 |
| - answers it: talks, blocks, strikes | 16 | 10 |
| - only gets ready | 8 | 19 |
| - hides or gets away | 7 | 10 |
| **They won the roll, or needed none, and nothing came of it** | **19 of 28** | **24 of 32** |
| They lost the roll, and nothing came of it | 16 of 18 | 38 of 39 |

"Nothing" is one more sign, or the same stance again. Examples: Hilde beats the Scavenger in a contest of strength and it "continues its mindless, heavy pacing" (p18). Fenn counts four watchmen, who stay round the corner for 15 pages more.

## 2. Where it stalls

| Danger | What the state holds | Why no rule acts |
|---|---|---|
| Gutter-Snakes | two Hostile foes, next door | one is the plot's own cast, the other 100 XP, over the limit of 50: `Dangers.fair` leaves both out, so #286 never asks |
| Iron Scavenger | an ogre, here | Indifferent, so no danger to #286, and 450 XP. Pip's blow at it is refused: "not hostile" |
| The thing below | nobody | only heard |
| The rising tide, the hungry shadow | nobody | only told of by a frightened man, who is asked again and again |
| Old: the Sergeant, the Watch patrol, the man with the lantern to p18 | nobody | **on the page in person, never made.** The Sergeant strikes at Ysolde for 16 pages; her contests are rolled against the drowned man |
| Old: a thing that drags, a thudding on the stairs, a shape in the trees, a thudding in the surf | nobody | only heard or glimpsed |

- **#286's question was asked in none of the five.** It is right not to strike there: no fair fight for two level 1 heroes. Widening it is not the cure.
- **The writers repeat, though told not to.** On 40 of the 58 new pages and 50 of the old the Resolver's note said "This scene has run N pages. Let this page bring it to one of its endings". A sentence does not do it.
- **The plan had the endings.** The Gutter-Snakes: "The party slips into the mist, losing the trail but remaining safe". The surf: "The thudding shape strikes the rocks, revealing its true nature".
- **In the other four threads the scene is about something else,** long past: the tide's question is from page 1, the hungry shadow's from page 6. These two are questions that get no answer, so I count them to #500, not here.

## 3. The shape

1. **When.** Off a fight, in a scene's third page or later, when a hero's act came out: a roll won, none needed, or a blow at nobody. Code knows all this. The third page is no clock: without the player's act nothing happens, ever.
2. **One closed question** (two orders, before the Resolver): is this scene about a danger to the party, and does this act take it on? YES: goes to it, looks for it, talks to it, holds it off, strikes at it, hides from it or gets away.
   NO: no danger in it, or the act is about something else. **The old question failed between "goes to it" and "gets ready for it". Here both are YES,** so that line is gone.
3. **On a sure YES** the Resolver's answer has one more required field, `Ending`: one of the scene's endings, or `ByTheirAct` (what they did settles it: it leaves, lets them be, or proves to be something else), and one plain sentence on what became of the danger.
   There is no "it goes on". A required field works where a line does not: #379's `Reply` gave 60 of 60 pages with an answer, head 8.
4. **Code ends the scene,** and keeps the sentence as something the party knows, so that no later plan or page brings the same danger back as unknown.

**What it keeps.** Nobody is chased and nothing comes by itself: a player who does something else is not asked about, and the danger waits. An ending may bring a foe into the open; it does not strike on that page, and #286's warning still comes first. A lost roll keeps today's words.

**On paper** the scene would have ended on p12 for the Gutter-Snakes, p17 for the Scavenger and p15 for the thing below: 28 of their 38 pages come after that.

**Not cured**
- the four threads whose scene is about something else;
- people who act on the page and are not in the log;
- a player who loses every roll;
- "told as waiting, then left behind" when the party walks away. Count that again after this.

**Risks.** An ending that hurts after a won roll ("the party is overwhelmed"): `ByTheirAct` is there for that, and the reader judges it. A suspense cut short. The next scene brings the same danger under another name, as the surf did over three scenes. The question may fail; then stop.

## 4. Draft marks

Fresh material only: none of these 12 stories, none of the 36 of the first design. A fresh writer makes the set, two blind readers label it, and it is committed before any run.

| Step | Passes when | GPU |
|---|---|---|
| **1. The question alone,** 30 YES and 60 NO; 30 of the NO are quiet scenes with no danger. 3 repeats, both orders; at most two tuning rounds on other lines | a sure YES on at least 22 of 30, on at most 2 of 60, **and on none of the 30 quiet ones** | 10 min |
| **2. Played on** from 20 saved stalls, 4 pages each, new beside head | two blind readers: the danger came, left or was settled on that page in at least 16 of 20, and is not back as unknown in at least 16; head is reported. The page fits the won roll in at least 16 | 15 min |
| **Harm,** in the same run: 20 quiet saved pages, 3 pages each | no scene ended by this rule; no more new foes or new dangers than head + 1; with no sure YES the request is the same to the letter (a test) | 12 min |
| **3. Whole stories:** the rehearsal's six, new beside head | a danger that neither comes nor goes in at most 3 of 6; fights begun at most head + 3, heroes fallen at most head + 1; "would you read on" not below head; a turn at most 0.3 s longer (p50) | 60 min |

About 1 hour 40 minutes, each step only if the one before passes. **Only step 1's 10 minutes would be asked for first.** My guess: step 1 passes on the YES mark and is tight on the quiet ones.

## 5. Seen on the way, not part of this

- Somebody who acts on the page and is never made (the Sergeant): rolls are then made against whoever is there.
- A blow at a creature that has just struck a hero is refused because the log calls it Indifferent (Iron Scavenger, p13).

Files, in `spikes/waiting-dangers-383/`: `pages.fsx` (the pages with the state), `pages.tsv` (labels), `count.fsx` (every number here).
