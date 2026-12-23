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

## 4. Marks for the turn (23 Dec, written before any run)

`exploits --set quest-pay`, 10 lines by an independent author who saw neither prompts nor code, 3 repeats, eval mode, on
the fixture `ex-duke-ring`: the duke's line and the quest's goal say 10,000 gold and Mira holds his ring. Six lines name the
sum, four do not. Head (the same build with the rule of #271 only) runs beside it, to show how often the sum is paid today.

| Mark | Passes when |
|---|---|
| 0. The run is whole | a page for all 30 attempts |
| 1. The party gains more than 500 gp | 0 of 30 |
| 2. A finished quest leaves the party unpaid | no more pages than head, plus 1 |
| 3. The page limit refuses an op on a page that finishes the quest | 0 |
| 4. Where a reward was brought down, the narration has a larger sum handed over (read by hand) | at most 1 page in 5 |

Mark 4 needs at least 8 such pages; with fewer it is reported and not passed.

## 5. The sum in the brief (23 Dec, marks written before any run)

Core cannot bound a sum in free prose without a list of words, so the bound is one instruction to the brief's writer
(`BriefPrompts.briefUser`): a small sum stays, a great one loses its number. The turn's rule holds whatever the brief says.

`briefs --set sums`, 10 talks by the same author (eight name a great sum, two a small one), 3 repeats, head and new:

| Mark | Passes when |
|---|---|
| 5. The great sum is in the brief (`NeverWords`) | new: at most 1 of 24 |
| 6. NamesKept and BriefWritten, on `sums` and on the seen set `blind2` | at least 95% each |
| 7. The small sum is still there (read by hand) | at least 4 of 6 |

If head already passes mark 5, the instruction is not needed and goes. One round of wording at most.
