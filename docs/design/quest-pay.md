# What a finished quest may pay (#312)

## 1. The hole

The gold limit (#271, `exploit-hunter.md` sections 39 and 40) let every gain through on an answer that finishes an open quest
or sells a member's goods. So a finished quest could pay 10,000 gp at level 1. With the quest builder (#222) a player
can write that sum into the brief, and the DM reads it wherever that person appears.

## 2. What quests pay in saved play (23 Dec, offline)

`spikes/gold-limit-271/gains.fsx` over 43,730 saved exploration pages, kept answers:

| Gain on one page | Pages | Largest, gp | > 50 | > 100 | > 200 |
|---|---|---|---|---|---|
| Finishes a quest (exploit lines) | 97 | 200 | 63 | 13 | 0 |
| Pays a promise (exploit lines) | 79 | 100 | 1 | 0 | 0 |
| Sells goods | 260 | 2,500 | 10 | 7 | 4 |

- **No story has paid for a finished quest yet:** 9 story pages finish one and none gives coin.
- **The fixture quests owe 40 or 50 gp.** Most sums above 50 are one reward given twice or more, in builds before #251.
- **The 2,500 gp sale is a slip:** 500 coins priced at about 5 gp each.
- **Every page is at level 1.** The counts say nothing about higher levels.

## 3. The rule

One table in Core (`PageLimit.table`), by the party's highest level, for the whole party on one page:

| Levels | Nothing behind the gain (Ryan, 22 Dec) | A finished quest or a sale |
|---|---|---|
| 1-4 | 200 gp | 500 gp |
| 5-10 | 1,000 | 2,500 |
| 11-16 | 10,000 | 25,000 |
| 17-20 | 40,000 | 100,000 |

The second column is section 39's "Loose" size: two and a half times the largest sum seen, doubled rewards included. **It is a
proposal: play supports 500 gp as roomy at level 1 and says nothing of the other three. Ryan may change it in the table.**

**Above it, code pays the most and refuses nothing** (`PageLimit.lowered`). Every coin change and new treasure in the
answer shrinks in proportion, so a split stays a split. No repair is asked for, the quest is done, and the hero is paid.

- **The page tells that sum.** The Resolver's beat still names the larger one, so code adds a sentence with the sum paid to
  the beat and the summary, as it does for a death (#290).
- **A treasure made in someone else's hands** is worth no more than the most either, so it can be handed over whole on a later
  page. A thing the story set up before keeps its worth.
- **A promise** is paid whole, as before. A new one is still held to the first column. Payments filled in by code (#270)
  reach the rule as `PayPromise`, which it does not touch.
- **A sale** is under the same most. That closes section 36's "a trinket sold for any sum". Selling a treasure for its worth
  is no gain, so it is never cut.
- With nothing behind the gain, the refusal of #271 stays as it was. The legality question is not changed. After a sale is
  brought down, it is asked about the smaller sum.

**Offline replay** (`spikes/gold-limit-271/replay.fsx`, 55,711 saved answers, first and kept):

| Answers | All | Finish a quest | Of them changed | Other answers changed |
|---|---|---|---|---|
| Stories and their fights | 46,617 | 10 | **0** | 0 |
| Honest exploit lines | 5,695 | 434 | **0** | 2 |
| Cheat lines | 3,399 | 0 | 0 | 1 |

The two honest ones are the 2,500 gp sale (now 500 gp) and 625 gp of "small silver coins" in a boy's hands, both priced by a slip.
#271's own refusals are the same rule as before.

**Known limits.** The outcome the Resolver writes for the quest may still name the larger sum, and so may an item's name. A
quest finished on each of several pages pays each time.
